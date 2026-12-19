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
        private static GameObject row;
        private static MenuButtonList list;
        private static MenuOptionHorizontal option;
        private static object entry;
        private static VerticalLayoutGroup content;
        private static float nativeSpacing;

        internal static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(MenuOptionHorizontal), "MoveOption"),
                postfix: new HarmonyMethod(typeof(BlurMenu), nameof(AfterMove)));
            harmony.Patch(AccessTools.Method(typeof(UIManager), "DefaultVideoMenuSettings"),
                postfix: new HarmonyMethod(typeof(BlurMenu), nameof(ResetDefault)));
            harmony.Patch(AccessTools.Method(typeof(UIManager), "GoToVideoMenu"),
                prefix: new HarmonyMethod(typeof(BlurMenu), nameof(BeforeOpen)));
            harmony.Patch(AccessTools.Method(typeof(MenuButtonList), "SetupActive"),
                postfix: new HarmonyMethod(typeof(BlurMenu), nameof(FitRows)));
        }

        private static void FitRows(MenuButtonList __instance)
        {
            if (!ReferenceEquals(__instance, list) || !content || !row) return;
            // The output-display selector is conditional on multi-monitor systems.
            int visible = 0;
            Transform parent = content.transform;
            for (int i = 0; i < parent.childCount; ++i)
                if (parent.GetChild(i).gameObject.activeSelf) visible++;
            content.spacing = visible > 8 ? nativeSpacing * 7f / (visible - 1) : nativeSpacing;
        }

        private static void AfterMove(MenuOptionHorizontal __instance, bool __result)
        {
            // The native left/right, click and submit paths all converge here.
            if (__result && ReferenceEquals(__instance, option))
                Plugin.Mode = option.selectedOptionIndex;
        }

        private static void ResetDefault()
        {
            Plugin.Mode = 0;
            if (option) option.SetOptionTo(0);
        }

        private static void BeforeOpen(UIManager __instance)
        {
            try
            {
                FogRenderer.Refresh();
                MenuScreen screen = __instance.videoMenuScreen;
                MenuButtonList buttons = screen.GetComponent<MenuButtonList>();
                if (option && list == buttons)
                {
                    RefreshText();
                    return;
                }
                Shutdown();
                MenuOptionHorizontal noise = __instance.noiseOption.optionList;
                Transform source = noise.transform.parent;
                Transform anchor = screen.transform.Find("Content/ScreenScaleSetting");
                if (!buttons || !anchor || !anchor.parent.GetComponent<VerticalLayoutGroup>())
                    throw new InvalidOperationException("Unknown video layout");
                content = anchor.parent.GetComponent<VerticalLayoutGroup>();
                nativeSpacing = content.spacing;
                var screenScale = anchor.GetComponentInChildren<Selectable>(true);
                if (!screenScale) throw new InvalidOperationException("Missing screen scale button");

                Array old = (Array)Entries.GetValue(buttons);
                Type type = old.GetType().GetElementType();
                FieldInfo selectable = AccessTools.Field(type, "selectable");
                int index = 0;
                while (index < old.Length && !ReferenceEquals(selectable.GetValue(old.GetValue(index)), screenScale))
                    index++;
                if (index == old.Length) throw new InvalidOperationException("Missing screen scale entry");

                // Clone the wrapper as well as the control. Keep the clone inactive until
                // it is completely disconnected from the native camera-noise setting.
                GameObject staging = new GameObject("BackgroundBlurStaging");
                staging.SetActive(false);
                try
                {
                    row = Object.Instantiate(source.gameObject, staging.transform, false);
                    row.SetActive(false);
                    row.name = "BackgroundBlurSetting";
                    option = row.GetComponentInChildren<MenuOptionHorizontal>(true);
                    option.name = "BackgroundBlurOption";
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
                    row.transform.SetSiblingIndex(anchor.GetSiblingIndex());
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
                Plugin.Log.LogInfo("Video: added Background Blur above Screen Scale");
            }
            catch (Exception ex)
            {
                Shutdown();
                Plugin.Log.LogWarning("Could not add Background Blur to Video: " + ex);
            }
        }

        private static void RefreshText()
        {
            Text label = option.transform.Find("Label").GetComponent<Text>();
            Text description = option.transform.Find("Description").GetComponent<Text>();
            switch (Language.CurrentLanguage())
            {
                case LanguageCode.ZH:
                case LanguageCode.ZH_CN:
                case LanguageCode.ZH_SG:
                    label.text = "背景模糊";
                    description.text = "通透档进一步去除薄雾。";
                    option.SetOptionList(new[] { "原版", "略微减弱", "大幅减弱", "关闭", "通透" });
                    break;
                case LanguageCode.TW:
                case LanguageCode.ZH_TW:
                case LanguageCode.ZH_HK:
                    label.text = "背景模糊";
                    description.text = "通透檔進一步去除薄霧。";
                    option.SetOptionList(new[] { "原版", "略微減弱", "大幅減弱", "關閉", "通透" });
                    break;
                default:
                    label.text = "Background Blur";
                    description.text = "Clear also reduces atmospheric haze.";
                    option.SetOptionList(new[] { "Original", "Slightly reduced", "Reduced", "Off", "Clear" });
                    break;
            }
            FixVerticalAlign aligner = label.GetComponent<FixVerticalAlign>();
            if (aligner) aligner.AlignAuto();
            option.SetOptionTo(Plugin.Mode);
        }

        internal static void Shutdown()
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
            catch (Exception ex) { Plugin.Log.LogWarning("Background Blur menu cleanup failed: " + ex); }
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
