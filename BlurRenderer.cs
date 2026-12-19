using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SilksongBackgroundBlur
{
    internal static class BlurRenderer
    {
        private static MethodInfo resize;
        private static LightBlurredBackground owner;
        private static LightBlur bypass;
        private static int originalHeight;
        private static bool failed;

        internal static void Install(Harmony h)
        {
            Type bg = typeof(LightBlurredBackground);
            resize = AccessTools.Method(bg, "OnCameraAspectChanged", new[] { typeof(float) });
            if (resize == null) throw new MissingMethodException(bg.Name, "OnCameraAspectChanged");
            h.Patch(AccessTools.Method(bg, "LateUpdate"),
                postfix: new HarmonyMethod(typeof(BlurRenderer), nameof(AfterUpdate)));
            h.Patch(AccessTools.Method(bg, "OnDisable"),
                prefix: new HarmonyMethod(typeof(BlurRenderer), nameof(BeforeDisable)));
            h.Patch(AccessTools.Method(typeof(LightBlur), "OnRenderImage"),
                prefix: new HarmonyMethod(typeof(BlurRenderer), nameof(BeforeBlur)));
        }

        // Only the LightBlur owned by the active background camera is eligible.
        // Zero passes would leave the destination unwritten.
        private static bool BeforeBlur(LightBlur __instance, RenderTexture __0, RenderTexture __1)
        {
            if (!ReferenceEquals(__instance, bypass)) return true;
            Graphics.Blit(__0, __1);
            return false;
        }

        private static void AfterUpdate(LightBlurredBackground __instance, Camera ___sceneCamera,
            LightBlur ___lightBlur, RenderTexture ___renderTexture, bool ___cancelEnable)
        {
            if (failed || ___cancelEnable) return;
            FogRenderer.Bind(___sceneCamera, ___lightBlur);
            int mode = Plugin.Mode;
            if (mode == 0 && ReferenceEquals(owner, null)) return;
            if (!___lightBlur || !___sceneCamera || !___renderTexture) return;
            float aspect = ForceCameraAspect.CurrentViewportAspect;
            int viewport = ___sceneCamera.pixelHeight;
            if (!(aspect > 0) || viewport < 1) return;

            if (!ReferenceEquals(owner, __instance))
            {
                owner = __instance;
                originalHeight = owner.RenderTextureHeight;
            }
            // The shader offsets are inverse texture dimensions. 1.5x resolution
            // keeps the pass sequence but reduces its on-screen sampling interval.
            int target = originalHeight;
            if (mode == 1) target = originalHeight + originalHeight / 2;
            if (mode == 2) target = originalHeight * 5 / 2;
            // Clear draws the far scenery on the main camera. The unused backup
            // texture can stay at its original height rather than duplicating 4K work.
            if (mode == 3 || (mode == 4 && !FogRenderer.CanDrawDirect)) target = viewport;
            if (mode != 0)
            {
                int limit = SystemInfo.maxTextureSize;
                target = Math.Min(target, Math.Min(limit, (int)(limit / aspect)));
                if (target < 1) return;
            }
            try
            {
                if (owner.RenderTextureHeight != target || ___renderTexture.height != target)
                    Resize(owner, target, aspect);
                bypass = mode >= 3 ? ___lightBlur : null;
                if (mode == 0) owner = null;
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Log.LogError("Failed to resize the background, reverting: " + e);
                Shutdown();
            }
        }

        private static void Resize(LightBlurredBackground instance, int height, float aspect)
        {
            instance.RenderTextureHeight = height;
            // Let the game rebuild its own target and reconnect the blit material.
            resize.Invoke(instance, new object[] { aspect });
            Plugin.Log.LogDebug("Background height = " + height);
        }

        private static void BeforeDisable(LightBlurredBackground __instance)
        {
            if (!ReferenceEquals(owner, __instance)) return;
            // The game discards the texture itself in OnDisable.
            __instance.RenderTextureHeight = originalHeight;
            owner = null;
            bypass = null;
        }

        internal static void Shutdown()
        {
            bypass = null;
            try
            {
                if (owner && owner.isActiveAndEnabled && owner.RenderTextureHeight != originalHeight)
                    Resize(owner, originalHeight, ForceCameraAspect.CurrentViewportAspect);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Could not restore background height: " + e.Message); }
            finally { owner = null; }
        }
    }
}
