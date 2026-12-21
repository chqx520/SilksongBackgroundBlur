using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

[assembly: System.Reflection.AssemblyVersion("2.0.0.0")]

namespace SilksongBackgroundBlur
{
    [BepInPlugin(Id, "Silksong Background Blur", "2.0.0")]
    [BepInProcess("Hollow Knight Silksong.exe")]
    [BepInIncompatibility("disablefogandblur")]
    [BepInIncompatibility("local.silksong.backgroundblur")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private const string Id = "ch.silksong.backgroundblur";
        private static ConfigEntry<int> setting;
        private static ConfigEntry<bool> darkScenes;
        internal static bool DarkScenes
        {
            get { return darkScenes.Value; }
            set
            {
                if (darkScenes.Value == value) return;
                try { darkScenes.Value = value; }
                catch (Exception e) { Log.LogWarning("Could not persist Dark Scenes: " + e.Message); }
            }
        }

        internal static ManualLogSource Log { get; private set; }
        private Harmony patches;
        internal static int Mode
        {
            get { return setting.Value; }
            set
            {
                if (setting.Value == value || value < 0 || value > 3) return;
                try
                {
                    setting.Value = value;
                    Log.LogInfo("Background blur mode = " + value);
                }
                catch (Exception e) { Log.LogWarning("Could not persist blur mode: " + e.Message); }
            }
        }
        private void Awake()
        {
            Log = Logger;
            // Keep the v1.0 key intact for rollback. Read it only as a migration default.
            bool autoSave = Config.SaveOnConfigSet;
            Config.SaveOnConfigSet = false;
            try
            {
                var old = Config.Bind("Video", "BackgroundBlur", 0, "Legacy 1.0 value, ignored after upgrade.");
                var key = new ConfigDefinition("Video", "BackgroundBlurAndFog");
                int initial = old.Value == 2 ? 3 : old.Value == 1 ? 1 : 0;
                setting = Config.Bind(key, initial,
                    new ConfigDescription("背景模糊和雾气 / Background blur and fog. 0 = 原版, 1 = 略微减弱, 2 = 大幅减弱, 3 = 关闭.",
                        // Clamp the retired Clear preset (4) to Off (3) when reading v1.2 saves.
                        new AcceptableValueRange<int>(0, 3)));
                darkScenes = Config.Bind("AdvancedVideo", "DarkScenes", true,
                    "黑暗场景 / Dark scenes. Disable to remove the visibility mask and lift dim ambient light.");
            }
            finally { Config.SaveOnConfigSet = autoSave; }
            Config.Save();
            patches = new Harmony(Id);
            try
            {
                BlurRenderer.Install(patches);
                BlurMenu.Install(patches);
                FogRenderer.Install();
                DarknessRenderer.Install();
                Logger.LogInfo("Ready, background blur mode = " + Mode);
            }
            catch (Exception e)
            {
                patches.UnpatchSelf();
                Logger.LogError("Could not initialize on this game build: " + e);
            }
        }

        private void OnDestroy()
        {
            if (patches == null) return;
            try { DarknessRenderer.Shutdown(); FogRenderer.Shutdown(); BlurRenderer.Shutdown(); BlurMenu.Shutdown(); }
            finally { patches.UnpatchSelf(); }
        }
    }
}
