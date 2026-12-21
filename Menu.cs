using System;
using System.Reflection;
using HarmonyLib;
using TeamCherry.Localization;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SilksongBackgroundBlur
{
    internal static class BlurMenu
    {
        private static readonly FieldInfo Entries = AccessTools.Field(typeof(MenuButtonList), "entries");
        private static readonly MenuRow Blur = new MenuRow(false);
        private static readonly MenuRow Darkness = new MenuRow(true);

        internal static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(MenuOptionHorizontal), "MoveOption"),
                postfix: new HarmonyMethod(typeof(BlurMenu), nameof(AfterMove)));
            harmony.Patch(AccessTools.Method(typeof(UIManager), "DefaultVideoMenuSettings"),
                postfix: new HarmonyMethod(typeof(BlurMenu), nameof(ResetDefault)));
            harmony.Patch(AccessTools.Method(typeof(UIManager), "GoToVideoMenu"),
                prefix: new HarmonyMethod(typeof(BlurMenu), nameof(BeforeOpen)));
            harmony.Patch(AccessTools.Method(typeof(UIManager), "GoToAdvancedVideoMenu"),
                prefix: new HarmonyMethod(typeof(BlurMenu), nameof(BeforeOpenAdvanced)));
            harmony.Patch(AccessTools.Method(typeof(UIManager), "DefaultAdvancedVideoMenuSettings"),
                postfix: new HarmonyMethod(typeof(BlurMenu), nameof(ResetAdvanced)));
            harmony.Patch(AccessTools.Method(typeof(MenuButtonList), "SetupActive"),
                postfix: new HarmonyMethod(typeof(BlurMenu), nameof(FitRows)));
        }

        private static void FitRows(MenuButtonList __instance) => Blur.Fit(__instance);

        private static void AfterMove(MenuOptionHorizontal __instance, bool __result)
        {
            if (!__result) return;
            if (ReferenceEquals(__instance, Blur.option)) Plugin.Mode = __instance.selectedOptionIndex;
            if (ReferenceEquals(__instance, Darkness.option)) Plugin.DarkScenes = __instance.selectedOptionIndex == 1;
        }

        private static void ResetDefault()
        {
            Plugin.Mode = 0;
            if (Blur.option) Blur.option.SetOptionTo(0);
        }

        private static void ResetAdvanced()
        {
            Plugin.DarkScenes = true;
            if (Darkness.option) Darkness.option.SetOptionTo(1);
        }

        private static void BeforeOpen(UIManager __instance)
        {
            FogRenderer.Refresh();
            Blur.Open(__instance);
        }

        private static void BeforeOpenAdvanced(UIManager __instance) => Darkness.Open(__instance);

        internal static void Shutdown()
        {
            Blur.Shutdown();
            Darkness.Shutdown();
        }

        private sealed class MenuRow
        {
            private readonly bool advanced;
            private readonly string id;
            private GameObject row;
            private MenuButtonList list;
            internal MenuOptionHorizontal option;
            private object entry;
            private VerticalLayoutGroup content;
            private float nativeSpacing;

            internal MenuRow(bool advanced)
            {
                this.advanced = advanced;
                id = advanced ? "DarkScenes" : "BackgroundBlur";
            }

            internal void Fit(MenuButtonList __instance)
            {
                if (!ReferenceEquals(__instance, list) || !content || !row) return;
                // The output-display selector is conditional on multi-monitor systems.
                int visible = 0;
                Transform parent = content.transform;
                for (int i = 0; i < parent.childCount; ++i)
                    if (parent.GetChild(i).gameObject.activeSelf) visible++;
                content.spacing = visible > 8 ? nativeSpacing * 7f / (visible - 1) : nativeSpacing;
            }

            internal void Open(UIManager ui)
            {
                try
                {
                    MenuScreen screen = advanced ? ui.advancedVideoMenuScreen : ui.videoMenuScreen;
                    MenuButtonList buttons = screen.GetComponent<MenuButtonList>();
                    if (option && list == buttons)
                    {
                        RefreshText();
                        return;
                    }
                    Shutdown();
                    MenuOptionHorizontal noise = ui.noiseOption.optionList;
                    Transform source = noise.transform.parent;
                    Transform anchor = advanced ? source : screen.transform.Find("Content/ScreenScaleSetting");
                    if (!buttons || !anchor || !anchor.parent.GetComponent<VerticalLayoutGroup>())
                        throw new InvalidOperationException("Unknown video layout");
                    content = anchor.parent.GetComponent<VerticalLayoutGroup>();
                    nativeSpacing = content.spacing;
                    var target = advanced ? noise : anchor.GetComponentInChildren<Selectable>(true);
                    if (!target) throw new InvalidOperationException("Missing menu button");

                    Array old = (Array)Entries.GetValue(buttons);
                    Type type = old.GetType().GetElementType();
                    FieldInfo selectable = AccessTools.Field(type, "selectable");
                    int index = 0;
                    while (index < old.Length && !ReferenceEquals(selectable.GetValue(old.GetValue(index)), target))
                        index++;
                    if (index == old.Length) throw new InvalidOperationException("Missing menu entry");

                    if (advanced) ++index; // Immediately after film grain.

                    // Clone the wrapper as well as the control. Keep the clone inactive until
                    // it is completely disconnected from the native camera-noise setting.
                    GameObject staging = new GameObject(id + "Staging");
                    staging.SetActive(false);
                    try
                    {
                        row = Object.Instantiate(source.gameObject, staging.transform, false);
                        row.SetActive(false);
                        row.name = id + "Setting";
                        option = row.GetComponentInChildren<MenuOptionHorizontal>(true);
                        option.name = id + "Option";
                        option.menuSetting = null;
                        option.applyButton = null;
                        option.refreshListOnChange = null;
                        option.applySettingOn = MenuOptionHorizontal.ApplyOnType.Scroll;
                        option.localizeText = false;
                        option.interactable = true;
                        foreach (MenuSetting setting in row.GetComponentsInChildren<MenuSetting>(true))
                        {
                            setting.enabled = false;
                            Object.Destroy(setting);
                        }
                        foreach (AutoLocalizeTextUI localizer in row.GetComponentsInChildren<AutoLocalizeTextUI>(true))
                            localizer.enabled = false;
                        RefreshText();
                        row.transform.SetParent(anchor.parent, false);
                        row.transform.SetSiblingIndex(anchor.GetSiblingIndex() + (advanced ? 1 : 0));
                    }
                    finally { Object.Destroy(staging); }

                    entry = Activator.CreateInstance(type);
                    selectable.SetValue(entry, option);
                    AccessTools.Field(type, "alsoAffectParent").SetValue(entry, true);
                    Array expanded = Array.CreateInstance(type, old.Length + 1);
                    Array.Copy(old, expanded, index);
                    expanded.SetValue(entry, index);
                    Array.Copy(old, index, expanded, index + 1, old.Length - index);
                    list = buttons;
                    Entries.SetValue(list, expanded);
                    row.SetActive(true);
                    // UIManager.ShowMenu calls SetupActive after the screen is enabled.
                    Plugin.Log.LogInfo("Added video setting " + id);
                }
                catch (Exception ex)
                {
                    Shutdown();
                    Plugin.Log.LogWarning("Could not add " + id + ": " + ex);
                }
            }

            private void RefreshText()
            {
                Text label = option.transform.Find("Label").GetComponent<Text>();
                Text description = option.transform.Find("Description").GetComponent<Text>();
                var lang = Language.CurrentLanguage();
                bool zh = lang == LanguageCode.ZH || lang == LanguageCode.ZH_CN || lang == LanguageCode.ZH_SG;
                bool tw = lang == LanguageCode.TW || lang == LanguageCode.ZH_TW || lang == LanguageCode.ZH_HK;
                if (advanced)
                {
                    label.text = zh ? "黑暗场景" : tw ? "黑暗場景" : "Dark Scenes";
                    description.text = zh ? "关闭后移除黑暗遮罩，提亮暗处。" :
                        tw ? "關閉後移除黑暗遮罩，提亮暗處。" : "Turn off to remove darkness masks and brighten dim areas.";
                    option.SetOptionList(zh ? new[] { "关", "开" } :
                        tw ? new[] { "關", "開" } : new[] { "Off", "On" });
                }
                else
                {
                    label.text = zh || tw ? "背景模糊" : "Background Blur";
                    description.text = zh ? "调整远景模糊和背景雾气。" :
                        tw ? "調整遠景模糊和背景霧氣。" : "Adjust background blur and fog.";
                    option.SetOptionList(zh ? new[] { "原版", "略微减弱", "大幅减弱", "关闭" } :
                        tw ? new[] { "原版", "略微減弱", "大幅減弱", "關閉" } :
                        new[] { "Original", "Slightly reduced", "Reduced", "Off" });
                }
                FixVerticalAlign aligner = label.GetComponent<FixVerticalAlign>();
                if (aligner) aligner.AlignAuto();
                option.SetOptionTo(advanced ? (Plugin.DarkScenes ? 1 : 0) : Plugin.Mode);
            }

            internal void Shutdown()
            {
                if (content) content.spacing = nativeSpacing;
                content = null;
                try
                {
                    if (list && entry != null)
                    {
                        // Remove only this entry so additions from other mods survive.
                        Array current = (Array)Entries.GetValue(list);
                        int i = Array.IndexOf(current, entry);
                        if (i >= 0)
                        {
                            Array trimmed = Array.CreateInstance(current.GetType().GetElementType(), current.Length - 1);
                            Array.Copy(current, trimmed, i);
                            Array.Copy(current, i + 1, trimmed, i, current.Length - i - 1);
                            Entries.SetValue(list, trimmed);
                            if (list.isActiveAndEnabled) list.SetupActive();
                        }
                    }
                }
                catch (Exception ex) { Plugin.Log.LogWarning(id + " menu cleanup failed: " + ex); }
                finally
                {
                    if (row)
                    {
                        row.SetActive(false);
                        Object.Destroy(row);
                    }
                    row = null;
                    option = null;
                    list = null;
                    entry = null;
                }
            }
        }
    }
}
