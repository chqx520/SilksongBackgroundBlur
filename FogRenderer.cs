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
        private sealed class Layer
        {
            internal Renderer renderer;
            internal SpriteRenderer sprite;
            internal Transform transform;
            internal MaterialPropertyBlock previous, changed;
            private Color before;
            private bool hidden, tinted;

            internal void Apply(float amount)
            {
                if (!renderer || !renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                    renderer.forceRenderingOff) return;
                if (transform.position.z <= .01f) return;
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
                        if (sprite)
                        {
                            if (!SpriteNames.Contains(name)) continue;
                        }
                        else
                        {
                            if (!name.Equals("Fog_BG", StringComparison.OrdinalIgnoreCase)) continue;
                            var mat = r.sharedMaterial;
                            if (!mat || !mat.shader || mat.shader.name != "Custom/Tiled Scrolling Fog" ||
                                mat.name.StartsWith("Pollen Fog Mid", StringComparison.Ordinal) ||
                                mat.name.IndexOf("Fog BG", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        }
                        var layer = new Layer { renderer = r, sprite = sprite, transform = r.transform };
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
                foreach (Layer item in layers) item.Apply(amount);
            }
            catch (Exception ex) { End(camera); Fail(ex); }
        }

        private static void End(Camera camera)
        {
            if (ReferenceEquals(drawing, null) || !ReferenceEquals(camera, drawing)) return;
            drawing = null;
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
