using System;
using System.Collections.Generic;
using UnityEngine;
using GlobalEnums;

namespace SilksongBackgroundBlur
{
    // Leave DarknessRegion and the hero FSM running. Only hide their visual output
    // while a world camera draws, so restoring the option keeps the current region.
    internal static class DarknessRenderer
    {
        private static Camera main, distant, drawing;
        private static LightBlur blur;
        private static SpriteRenderer root;
        private static readonly List<SpriteRenderer> masks = new List<SpriteRenderer>();
        private static readonly List<SpriteRenderer> hidden = new List<SpriteRenderer>();
        private static bool adjusted, failed;
        private static Color original;
        private const float MinimumLight = .55f;

        internal static void Install()
        {
            Camera.onPreCull += Begin;
            Camera.onPostRender += End;
        }

        internal static void Bind(Camera scene, LightBlur effect)
        {
            if (!ReferenceEquals(drawing, null)) End(drawing);
            main = scene;
            if (ReferenceEquals(blur, effect)) return;
            blur = effect;
            distant = effect ? effect.GetComponent<Camera>() : null;
        }

        private static void Begin(Camera camera)
        {
            if (failed || Plugin.DarkScenes || !ReferenceEquals(drawing, null)) return;
            if (!ReferenceEquals(camera, main) && !ReferenceEquals(camera, distant))
            {
                if (main || !GameCameras.SilentInstance || GameCameras.SilentInstance.mainCamera != camera) return;
            }
            try
            {
                var gm = GameManager.SilentInstance;
                var scene = gm ? gm.sm : null;
                if (!scene || scene.sceneType != SceneType.GAMEPLAY) return;
                var hero = HeroController.SilentInstance;
                if (!hero || !hero.vignette) return;
                drawing = camera;
                Apply(hero.vignette, scene);
            }
            catch (Exception ex)
            {
                End(camera);
                failed = true;
                Plugin.Log.LogWarning("Dark Scenes override disabled: " + ex);
            }
        }

        private static void Apply(SpriteRenderer vignette, CustomSceneManager scene)
        {
            if (!ReferenceEquals(root, vignette))
            {
                root = vignette;
                masks.Clear();
                masks.Add(root);
                // Only the two named branches of the hero's Darkness Control.
                // Low health, ink, frost and screen transitions are separate.
                foreach (string name in new[] { "Darkness Border", "Darkness Plates" })
                {
                    var group = root.transform.Find(name);
                    if (group) masks.AddRange(group.GetComponentsInChildren<SpriteRenderer>(true));
                }
            }
            foreach (var mask in masks)
            {
                if (!mask || mask.forceRenderingOff) continue;
                hidden.Add(mask);
                mask.forceRenderingOff = true;
            }

            original = RenderSettings.ambientLight;
            Color baseline = scene.defaultColor *
                Mathf.Lerp(1f, scene.defaultIntensity, CustomSceneManager.AmbientIntesityMix);
            Color target = Lift(original, baseline);
            if (original == target) return;
            adjusted = true;
            RenderSettings.ambientLight = target;
        }

        private static float Luma(Color c) => .2126f * c.r + .7152f * c.g + .0722f * c.b;

        // Match the room's normal ambient level in dim subregions. Keep the tint
        // and never darken brighter areas or change the game's own fade targets.
        private static Color Lift(Color current, Color baseline)
        {
            float y = Luma(current);
            float floor = Mathf.Max(MinimumLight, Luma(baseline));
            if (y >= floor) return current;
            Color tint = y > .01f ? current : baseline;
            if (Luma(tint) <= .01f) tint = Color.white;
            Color result = tint * (floor / Luma(tint));
            if (result.maxColorComponent > 1f)
            {
                float t = (result.maxColorComponent - 1f) / (result.maxColorComponent - floor);
                result = Color.Lerp(result, new Color(floor, floor, floor), t);
            }
            result.a = current.a;
            return result;
        }

        private static void End(Camera camera)
        {
            if (ReferenceEquals(drawing, null) || !ReferenceEquals(drawing, camera)) return;
            drawing = null;
            foreach (var item in hidden) if (item) item.forceRenderingOff = false;
            hidden.Clear();
            if (adjusted) RenderSettings.ambientLight = original;
            adjusted = false;
        }

        internal static void Shutdown()
        {
            Camera.onPreCull -= Begin;
            Camera.onPostRender -= End;
            End(drawing);
            masks.Clear();
            root = null;
            main = distant = null;
            blur = null;
        }
    }
}
