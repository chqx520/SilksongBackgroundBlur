using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilksongBackgroundBlur
{
    internal static class FogRenderer
    {
        private static readonly HashSet<string> SpriteNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "fog", "temp fog", "fog temp", "ant_fog", "greymoor fog", "fog_back", "fog_bg",
            "blue fog", "blue fog_far_BG", "fog_far_bg", "fog_far_bg 2", "standard_fog",
            "abyss_fog_02", "understore fog", "understore_fog_simple", "library_fog",
            "peak_fog_01", "windmill_tall_fog", "deepnest_fog_03"
        };
        private static readonly List<Layer> layers = new List<Layer>();
        private static readonly List<Renderer> candidates = new List<Renderer>();
        private static readonly List<GameObject> roots = new List<GameObject>();
        private static readonly int Tint = Shader.PropertyToID("_Color");
        private static Camera main, distant, drawing;
        private static LightBlur lastBlur;
        private static bool dirty = true;
        private static bool fault;
        private static float followUp;
        private static bool checkLateObjects;
        private enum Kind { Original, FogSheet, Haze, Pollen, MaskedFog }
        private static readonly List<MeshRenderer> hiddenPlanes = new List<MeshRenderer>();
        private static float savedFar;
        private static bool extended;
        internal static bool CanDrawDirect => !fault && main && distant &&
            main.isActiveAndEnabled && distant.farClipPlane > main.farClipPlane &&
            BlurPlane.BlurPlaneCount > 0;

        private static bool IsLightSource(Transform node)
        {
            for (var p = node.parent; p != null; p = p.parent)
            {
                string s = p.name.ToLowerInvariant();
                if (s.Contains("lamp") || s.Contains("lantern") || s.Contains("door") ||
                    s.Contains("gate") || s.Contains("beam") || s.Contains("godray") ||
                    s.Contains("sign") || s.Contains("glow") || s.Contains("hero") ||
                    s.Contains("exit") || s.Contains("entrance") || s.Contains("torch") ||
                    s.Contains("remasker") || s.Contains("light ray")) return true;
            }
            return false;
        }

        // The original game performs the same clip extension when no blur plane
        // is registered. Avoid unregistering objects or touching scene scripts.
        private static void DrawDirect()
        {
            if (!CanDrawDirect) return;
            for (int i = 0; i < BlurPlane.BlurPlaneCount; ++i)
            {
                BlurPlane plane = BlurPlane.GetBlurPlane(i);
                if (!plane) continue;
                var mesh = plane.GetComponent<MeshRenderer>();
                if (!mesh || mesh.forceRenderingOff) continue;
                hiddenPlanes.Add(mesh);
                mesh.forceRenderingOff = true;
            }
            savedFar = main.farClipPlane;
            extended = true;
            main.farClipPlane = distant.farClipPlane;
        }

        private static void RestorePlanes(Camera camera)
        {
            if (extended && camera) camera.farClipPlane = savedFar;
            extended = false;
            foreach (var mesh in hiddenPlanes) if (mesh) mesh.forceRenderingOff = false;
            hiddenPlanes.Clear();
        }

        private sealed class Layer
        {
            internal Renderer renderer;
            internal SpriteRenderer sprite;
            internal Transform transform;
            internal MaterialPropertyBlock previous, changed;
            internal Kind kind;
            internal bool plainFog;
            private Color before;
            private bool hidden, tinted;

            internal void Apply(float amount, bool clear)
            {
                if (!clear && kind != Kind.Original) return;
                if (!renderer || !renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                    renderer.forceRenderingOff) return;
                float depth = transform.position.z;
                if (kind == Kind.Haze)
                {
                    if (depth <= 1f || !sprite || !sprite.sprite) return;
                    var size = sprite.bounds.size;
                    if (size.x < 12f || size.y < 5f || size.x * size.y < 200f) return;
                    // Several objects named haze2 are signs or props. Check the
                    // actual sprite even if an animator changes it after loading.
                    string art = sprite.sprite.name;
                    if (art != "light_effect_v02" && art != "white_fader_soft") return;
                    amount = .2f;
                }
                else if (kind == Kind.MaskedFog)
                {
                    // This mesh has its own hero mask. Keep the mask and motion.
                    amount = .18f;
                }
                else if (depth <= .01f)
                {
                    if (!clear || !plainFog || !sprite || !sprite.sprite) return;
                    var size = sprite.bounds.size;
                    if (size.x < 10f || size.y < 3f || size.x * size.y < 72f) return;
                    string art = sprite.sprite.name;
                    if (art != "Fog" && art != "white_fader_soft" && art != "town_layered_0027_10"
                        && art != "Main_Menu_White_Fader") return;
                }
                if (amount <= 0)
                {
                    renderer.forceRenderingOff = true;
                    hidden = true;
                    return;
                }
                if (sprite)
                {
                    before = sprite.color;
                    Color color = before;
                    color.a *= amount;
                    sprite.color = color;
                }
                else
                {
                    Material material = renderer.sharedMaterial;
                    if (!material || !material.HasProperty(Tint)) return;
                    renderer.GetPropertyBlock(previous);
                    renderer.GetPropertyBlock(changed);
                    Color color = previous.HasColor(Tint) ? previous.GetColor(Tint) : material.GetColor(Tint);
                    color.a *= amount;
                    changed.SetColor(Tint, color);
                    renderer.SetPropertyBlock(changed);
                }
                tinted = true;
            }

            internal void Restore()
            {
                if (renderer)
                {
                    if (hidden) renderer.forceRenderingOff = false;
                    if (tinted && sprite) sprite.color = before;
                    else if (tinted) renderer.SetPropertyBlock(previous.isEmpty ? null : previous);
                }
                hidden = tinted = false;
            }
        }

        internal static void Install()
        {
            SceneManager.sceneLoaded += Loaded;
            SceneManager.sceneUnloaded += Unloaded;
            Camera.onPreCull += Begin;
            Camera.onPostRender += End;
        }

        private static void Loaded(Scene s, LoadSceneMode mode)
        {
            dirty = true;
            followUp = Time.realtimeSinceStartup + 0.5f;
            checkLateObjects = true;
        }
        private static void Unloaded(Scene s) { dirty = true; }
        internal static void Refresh() { dirty = true; }

        internal static void Bind(Camera scene, LightBlur effect)
        {
            main = scene;
            if (!ReferenceEquals(effect, lastBlur))
            {
                lastBlur = effect;
                distant = effect ? effect.GetComponent<Camera>() : null;
                dirty = true;
            }
            // Also restore if a render was interrupted before its post-render callback.
            if (!ReferenceEquals(drawing, null)) End(drawing);
            if (fault || Plugin.Mode == 0) return;
            if (followUp != 0 && Time.realtimeSinceStartup >= followUp)
            {
                followUp = checkLateObjects ? Time.realtimeSinceStartup + 3f : 0;
                checkLateObjects = false;
                dirty = true;
            }
            if (!dirty) return;
            try { Rebuild(); }
            catch (Exception ex) { Fail(ex); }
        }

        private static void Rebuild()
        {
            layers.Clear();
            for (int j = 0; j < SceneManager.sceneCount; j++)
            {
                Scene s = SceneManager.GetSceneAt(j);
                if (!s.isLoaded) continue;
                s.GetRootGameObjects(roots);
                foreach (GameObject root in roots)
                {
                    root.GetComponentsInChildren<Renderer>(true, candidates);
                    foreach (Renderer r in candidates)
                    {
                        var sprite = r as SpriteRenderer;
                        if (!sprite && !(r is MeshRenderer)) continue;
                        string name = r.name;
                        int suffix = name.IndexOf('(');
                        if (suffix >= 0) name = name.Substring(0, suffix).TrimEnd();
                        Kind kind = Kind.Original;
                        bool sheet = false;
                        if (sprite)
                        {
                            if (SpriteNames.Contains(name))
                            {
                                string key = name.ToLowerInvariant();
                                sheet = key == "fog" || key == "temp fog" || key == "fog temp" ||
                                    key == "fog_back" || key == "greymoor fog" || key == "ant_fog";
                            }
                            else
                            {
                                switch (name.ToLowerInvariant())
                                {
                                    case "haze": case "haze1": case "haze2": case "haze3":
                                    case "haze4": case "haze5": case "white_haze": case "lava haze":
                                        if (IsLightSource(r.transform)) continue;
                                        kind = Kind.Haze;
                                        break;
                                    case "fog_far_bg 1": case "fog_mid": case "fog_front":
                                        kind = Kind.FogSheet;
                                        sheet = true;
                                        break;
                                    default: continue;
                                }
                            }
                        }
                        else
                        {
                            bool over = name.Equals("Over_Hero", StringComparison.OrdinalIgnoreCase);
                            if (!over && !name.Equals("Fog_BG", StringComparison.OrdinalIgnoreCase)) continue;
                            var mat = r.sharedMaterial;
                            if (!mat || !mat.shader || mat.shader.name != "Custom/Tiled Scrolling Fog") continue;
                            if (over)
                            {
                                if (mat.name != "Dust Fog FG" || !mat.HasProperty("_UseHeroMask") ||
                                    mat.GetFloat("_UseHeroMask") < .5f) continue;
                                kind = Kind.MaskedFog;
                            }
                            else if (mat.name.StartsWith("Pollen Fog Mid", StringComparison.Ordinal)) kind = Kind.Pollen;
                            else if (mat.name.IndexOf("Fog BG", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        }
                        var layer = new Layer { renderer = r, sprite = sprite, transform = r.transform,
                            kind = kind, plainFog = sheet };
                        if (!sprite)
                        {
                            layer.previous = new MaterialPropertyBlock();
                            layer.changed = new MaterialPropertyBlock();
                        }
                        layers.Add(layer);
                    }
                }
            }
            candidates.Clear();
            roots.Clear();
            dirty = false;
            Plugin.Log.LogDebug("Scanned fog layers: " + layers.Count);
        }

        // Only modify the two world-camera draws. Always use the current animated
        // alpha and restore it before another camera or update can observe it.
        private static void Begin(Camera camera)
        {
            if (fault || Plugin.Mode == 0 || (!ReferenceEquals(camera, main) && !ReferenceEquals(camera, distant))) return;
            if (!ReferenceEquals(drawing, null)) return;
            drawing = camera;
            float amount = Plugin.Mode == 1 ? .75f : Plugin.Mode == 2 ? .35f : 0f;
            try
            {
                bool clear = Plugin.Mode == 4;
                if (clear && ReferenceEquals(camera, main)) DrawDirect();
                foreach (Layer item in layers) item.Apply(amount, clear);
            }
            catch (Exception ex) { End(camera); Fail(ex); }
        }

        private static void End(Camera camera)
        {
            if (ReferenceEquals(drawing, null) || !ReferenceEquals(camera, drawing)) return;
            drawing = null;
            RestorePlanes(camera);
            foreach (Layer layer in layers)
            {
                try { layer.Restore(); }
                catch (Exception ex) { Fail(ex); }
            }
        }

        private static void Fail(Exception ex)
        {
            if (!fault) Plugin.Log.LogWarning("Background fog control disabled: " + ex);
            fault = true;
        }
        internal static void Shutdown()
        {
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneUnloaded -= Unloaded;
            Camera.onPreCull -= Begin;
            Camera.onPostRender -= End;
            End(drawing);
            layers.Clear();
            roots.Clear();
            candidates.Clear();
            main = distant = null;
            lastBlur = null;
        }
    }
}
