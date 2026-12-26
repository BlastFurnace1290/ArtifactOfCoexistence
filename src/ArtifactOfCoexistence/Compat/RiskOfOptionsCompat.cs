using System;
using System.Runtime.CompilerServices;
using ArtifactOfCoexistence.Assets;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using RiskOfOptions;
using RiskOfOptions.OptionConfigs;
using RiskOfOptions.Options;

namespace ArtifactOfCoexistence.Compat
{
    /// <summary>
    /// Isolated soft-dependency wrapper for RiskOfOptions (com.rune580.riskofoptions).
    /// All RiskOfOptions types are confined to NoInlining methods so the mod runs cleanly
    /// even if RiskOfOptions is not installed.
    /// </summary>
    internal static class RiskOfOptionsCompat
    {
        public const string PluginGUID = "com.rune580.riskofoptions";

        public static bool IsLoaded => Chainloader.PluginInfos.ContainsKey(PluginGUID);

        internal static void SetupModMetadata(string modGuid, string modName)
        {
            if (!IsLoaded)
                return;

            SetupModMetadataInternal(modGuid, modName);
        }

        internal static void AddCheckBox(ConfigEntry<bool> entry, string modGuid, string modName, string displayName = null, string category = null)
        {
            if (!IsLoaded)
                return;

            AddCheckBoxInternal(entry, modGuid, modName, displayName, category);
        }

        internal static void AddChoice<T>(ConfigEntry<T> entry, string modGuid, string modName, string displayName = null, string category = null) where T : Enum
        {
            if (!IsLoaded)
                return;

            AddChoiceInternal(entry, modGuid, modName, displayName, category);
        }

        internal static void AddButton(string name, string category, string description, string buttonText, Action onClick, string modGuid, string modName)
        {
            if (!IsLoaded)
                return;

            AddButtonInternal(name, category, description, buttonText, onClick, modGuid, modName);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void SetupModMetadataInternal(string modGuid, string modName)
        {
            ModSettingsManager.SetModDescription(
                "Adds the Artifact of Coexistence: void items can coexist side-by-side with their uncorrupted counterparts, with per-item toggles and vanilla/modded corner-case controls.",
                modGuid,
                modName);

            if (AssetLoader.ModIconSprite != null)
            {
                ModSettingsManager.SetModIcon(AssetLoader.ModIconSprite, modGuid, modName);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AddCheckBoxInternal(ConfigEntry<bool> entry, string modGuid, string modName, string displayName, string category)
        {
            CheckBoxConfig config = new CheckBoxConfig
            {
                restartRequired = false
            };

            if (!string.IsNullOrEmpty(displayName))
                config.name = displayName;

            if (!string.IsNullOrEmpty(category))
                config.category = category;

            ModSettingsManager.AddOption(new CheckBoxOption(entry, config), modGuid, modName);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AddChoiceInternal<T>(ConfigEntry<T> entry, string modGuid, string modName, string displayName, string category) where T : Enum
        {
            ChoiceConfig config = new ChoiceConfig
            {
                restartRequired = false
            };

            if (!string.IsNullOrEmpty(displayName))
                config.name = displayName;

            if (!string.IsNullOrEmpty(category))
                config.category = category;

            ModSettingsManager.AddOption(new ChoiceOption(entry, config), modGuid, modName);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AddButtonInternal(string name, string category, string description, string buttonText, Action onClick, string modGuid, string modName)
        {
            ModSettingsManager.AddOption(
                new GenericButtonOption(name, category, description, buttonText, () => onClick?.Invoke()),
                modGuid,
                modName);
        }
    }
}
