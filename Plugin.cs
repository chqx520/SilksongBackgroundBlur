using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

[assembly: System.Reflection.AssemblyVersion("1.2.1.0")]

namespace SilksongBackgroundBlur
{
    [BepInPlugin(Id, "Silksong Background Blur", "1.2.1")]
    [BepInProcess("Hollow Knight Silksong.exe")]
    [BepInIncompatibility("disablefogandblur")]
    [BepInIncompatibility("local.silksong.backgroundblur")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private const string Id = "ch.silksong.backgroundblur";
        private static ConfigEntry<int> setting;
        internal static ManualLogSource Log { get; private set; }
        private Harmony patches;
        internal static int Mode
        {
            get { return setting.Value; }
            set
            {
                if (setting.Value == value || value < 0 || value > 4) return;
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
                    new ConfigDescription("背景模糊和雾气 / Background blur and fog. 0 = 原版, 1 = 略微减弱, 2 = 大幅减弱, 3 = 关闭, 4 = 通透.",
                        new AcceptableValueList<int>(0, 1, 2, 3, 4)));
            }
            finally { Config.SaveOnConfigSet = autoSave; }
            Config.Save();
            patches = new Harmony(Id);
            try
            {
                BlurRenderer.Install(patches);
                BlurMenu.Install(patches);
                FogRenderer.Install();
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
            try { FogRenderer.Shutdown(); BlurRenderer.Shutdown(); BlurMenu.Shutdown(); }
            finally { patches.UnpatchSelf(); }
        }
    }
}
