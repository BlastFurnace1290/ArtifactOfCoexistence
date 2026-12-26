using System;
using System.Collections.Generic;
using System.Linq;
using ArtifactOfCoexistence.Artifact;
using ArtifactOfCoexistence.Compat;
using BepInEx.Configuration;
using RoR2;
using RoR2.Items;
using UnityEngine.Networking;

namespace ArtifactOfCoexistence.Config
{
    internal static class CoexistenceConfig
    {
        private const string SectionGeneral = "1. General";
        private const string SectionCornerCases = "2. Corner Cases";

        private static ConfigFile _configFile;
        private static readonly Dictionary<string, ConfigEntry<bool>> _voidItemEntries = new Dictionary<string, ConfigEntry<bool>>(StringComparer.Ordinal);
        private static readonly HashSet<string> _registeredOptionKeys = new HashSet<string>(StringComparer.Ordinal);

        public static CoexistenceRuleEngine Rules { get; } = new CoexistenceRuleEngine();

        public static ConfigEntry<bool> DefaultCoexistForNewItems { get; private set; }
        public static ConfigEntry<ActiveCorruptionBehavior> ActiveCorruptionMode { get; private set; }
        public static ConfigEntry<TougherTimesSaferSpacesBehavior> BearBehavior { get; private set; }
        public static ConfigEntry<AtGPlasmaShrimpBehavior> MissileBehavior { get; private set; }
        public static ConfigEntry<BandCoexistenceBehavior> BandBehavior { get; private set; }
        public static ConfigEntry<ExtraLifeRevivePriority> RevivePriority { get; private set; }
        public static ConfigEntry<SaleStarPaleStarBehavior> SaleStarBehavior { get; private set; }

        internal static void Init(ConfigFile configFile)
        {
            _configFile = configFile;

            RiskOfOptionsCompat.SetupModMetadata(ArtifactOfCoexistencePlugin.PluginGUID, ArtifactOfCoexistencePlugin.DisplayName);

            DefaultCoexistForNewItems = _configFile.Bind(
                SectionGeneral,
                "Default Coexistence for Newly Discovered Void Items",
                true,
                "Default toggle value for newly discovered vanilla or modded void items (such as Nautilus items).");

            ActiveCorruptionMode = _configFile.Bind(
                SectionGeneral,
                "Active Corruption Behavior",
                ActiveCorruptionBehavior.RespectPerItemToggles,
                "Controls active void-corruption effects such as Pluripotent Larva's revive corruption and Nautilus's Rebirth item while the Artifact is active.\n" +
                "- RespectPerItemToggles: Only corrupts items whose coexistence toggle is OFF.\n" +
                "- AllowAllActiveCorruption: Active corruption effects still corrupt all items normally.\n" +
                "- BlockAllActiveCorruption: Blocks all active void corruption while the Artifact is active.");

            BearBehavior = _configFile.Bind(
                SectionCornerCases,
                "Tougher Times vs Safer Spaces",
                TougherTimesSaferSpacesBehavior.TougherTimesFirst,
                "Prevents a single hit from wasting Safer Spaces when Tougher Times blocks it, and sets block check priority.\n" +
                "- TougherTimesFirst: Tougher Times rolls first; if it blocks, Safer Spaces keeps its charge.\n" +
                "- SaferSpacesFirst: Safer Spaces blocks first when ready; Tougher Times rolls while Safer Spaces is on cooldown.");

            MissileBehavior = _configFile.Bind(
                SectionCornerCases,
                "AtG Missile Mk. 1 vs Plasma Shrimp",
                AtGPlasmaShrimpBehavior.BothFire,
                "Fixes vanilla's else-branch that disables Plasma Shrimp whenever AtG Missile Mk. 1 is held.\n" +
                "- BothFire: Both AtG Missile Mk. 1 and Plasma Shrimp evaluate independently on hit.\n" +
                "- AtGOnly: Only AtG Missile Mk. 1 evaluates when both are held (vanilla else behavior).\n" +
                "- PlasmaShrimpOnlyWhileShielded: Plasma Shrimp fires while shielded; AtG rolls only when shields are depleted.");

            BandBehavior = _configFile.Bind(
                SectionCornerCases,
                "Runalds and Kjaros Bands vs Singularity Band",
                BandCoexistenceBehavior.BothFireSimultaneously,
                "Controls how Runald's/Kjaro's Bands and Singularity Band trigger on >=400% damage hits when both are ready.\n" +
                "- BothFireSimultaneously: Both regular bands and Singularity Band trigger on the same >=400% hit.\n" +
                "- RegularFirstAlternating: Regular bands trigger first; Singularity Band triggers on the next >=400% hit (vanilla else-if).\n" +
                "- SingularityFirstAlternating: Singularity Band triggers first; regular bands trigger on the next >=400% hit.");

            RevivePriority = _configFile.Bind(
                SectionCornerCases,
                "Dios Best Friend vs Pluripotent Larva",
                ExtraLifeRevivePriority.DiosFirst,
                "Controls which extra-life item triggers first when holding both Dio's Best Friend and Pluripotent Larva.\n" +
                "- DiosFirst: Dio's Best Friend revives first (vanilla order, preserves uncorrupted items longer).\n" +
                "- LarvaFirst: Pluripotent Larva revives before Dio's Best Friend.");

            SaleStarBehavior = _configFile.Bind(
                SectionCornerCases,
                "Sale Star vs Pale Star (Nautilus)",
                SaleStarPaleStarBehavior.BothTrigger,
                "Fixes Nautilus's Pale Star destroying a chest after Sale Star has already been consumed.\n" +
                "- BothTrigger: Pale Star spawns its Void Potential AND Sale Star still drops its bonus item(s) (preserving Quality Sale Star upgrades).\n" +
                "- PaleStarFirst: Pale Star triggers on the chest and Sale Star is saved for the next chest.\n" +
                "- SaleStarFirst: Sale Star triggers on the chest and Pale Star is saved for the next chest.");

            SyncStaticRulesFromConfig();

            DefaultCoexistForNewItems.SettingChanged += (_, _) => SyncStaticRulesFromConfig();
            ActiveCorruptionMode.SettingChanged += (_, _) => SyncStaticRulesFromConfig();
            BearBehavior.SettingChanged += (_, _) => SyncStaticRulesFromConfig();
            MissileBehavior.SettingChanged += (_, _) => SyncStaticRulesFromConfig();
            BandBehavior.SettingChanged += (_, _) => SyncStaticRulesFromConfig();
            RevivePriority.SettingChanged += (_, _) => SyncStaticRulesFromConfig();
            SaleStarBehavior.SettingChanged += (_, _) => SyncStaticRulesFromConfig();

            RiskOfOptionsCompat.AddChoice(ActiveCorruptionMode, ArtifactOfCoexistencePlugin.PluginGUID, ArtifactOfCoexistencePlugin.DisplayName);
            RiskOfOptionsCompat.AddCheckBox(DefaultCoexistForNewItems, ArtifactOfCoexistencePlugin.PluginGUID, ArtifactOfCoexistencePlugin.DisplayName);
            RiskOfOptionsCompat.AddButton(
                "Enable All Void Items",
                SectionGeneral,
                "Enable coexistence for every discovered vanilla and modded void item.",
                "Enable All",
                () => SetAllDiscoveredItems(true),
                ArtifactOfCoexistencePlugin.PluginGUID,
                ArtifactOfCoexistencePlugin.DisplayName);
            RiskOfOptionsCompat.AddButton(
                "Disable All Void Items",
                SectionGeneral,
                "Disable coexistence for every discovered vanilla and modded void item (restores vanilla corruption for all).",
                "Disable All",
                () => SetAllDiscoveredItems(false),
                ArtifactOfCoexistencePlugin.PluginGUID,
                ArtifactOfCoexistencePlugin.DisplayName);

            RiskOfOptionsCompat.AddChoice(BearBehavior, ArtifactOfCoexistencePlugin.PluginGUID, ArtifactOfCoexistencePlugin.DisplayName);
            RiskOfOptionsCompat.AddChoice(MissileBehavior, ArtifactOfCoexistencePlugin.PluginGUID, ArtifactOfCoexistencePlugin.DisplayName);
            RiskOfOptionsCompat.AddChoice(BandBehavior, ArtifactOfCoexistencePlugin.PluginGUID, ArtifactOfCoexistencePlugin.DisplayName);
            RiskOfOptionsCompat.AddChoice(RevivePriority, ArtifactOfCoexistencePlugin.PluginGUID, ArtifactOfCoexistencePlugin.DisplayName);
            if (NautilusCompat.IsLoaded)
            {
                RiskOfOptionsCompat.AddChoice(SaleStarBehavior, ArtifactOfCoexistencePlugin.PluginGUID, ArtifactOfCoexistencePlugin.DisplayName);
            }
        }

        private static void SyncStaticRulesFromConfig()
        {
            Rules.DefaultCoexistForNewItems = DefaultCoexistForNewItems.Value;
            Rules.ActiveCorruptionMode = ActiveCorruptionMode.Value;
            Rules.BearBehavior = BearBehavior.Value;
            Rules.MissileBehavior = MissileBehavior.Value;
            Rules.BandBehavior = BandBehavior.Value;
            Rules.RevivePriority = RevivePriority.Value;
            Rules.SaleStarBehavior = SaleStarBehavior.Value;
        }

        private static void SetAllDiscoveredItems(bool allowCoexistence)
        {
            foreach (ConfigEntry<bool> entry in _voidItemEntries.Values)
            {
                if (entry.Value != allowCoexistence)
                {
                    entry.Value = allowCoexistence;
                }
            }
        }

        /// <summary>
        /// Dynamically discovers all registered ContagiousItem pairs (vanilla, Nautilus, and any
        /// other void-item mods), deduplicates Quality mod tiers to their canonical base item,
        /// binds a BepInEx ConfigEntry per void item, and registers checkboxes in RiskOfOptions.
        /// </summary>
        internal static void DiscoverAndRegisterVoidItems()
        {
            if (_configFile == null)
                return;

            // Group all transformation pairs by canonical (base, non-Quality) void item.
            Dictionary<ItemIndex, HashSet<ItemIndex>> voidToOriginals = new Dictionary<ItemIndex, HashSet<ItemIndex>>();

            foreach (ContagiousItemManager.TransformationInfo info in ContagiousItemManager.transformationInfos)
            {
                ItemIndex baseVoidIndex = QualityCompat.GetBaseItemIndex(info.transformedItem);
                ItemIndex baseOriginalIndex = QualityCompat.GetBaseItemIndex(info.originalItem);

                if (baseVoidIndex == ItemIndex.None || baseOriginalIndex == ItemIndex.None || baseVoidIndex == baseOriginalIndex)
                    continue;

                if (!voidToOriginals.TryGetValue(baseVoidIndex, out HashSet<ItemIndex> originals))
                {
                    originals = new HashSet<ItemIndex>();
                    voidToOriginals[baseVoidIndex] = originals;
                }

                originals.Add(baseOriginalIndex);
            }

            // Sort deterministically by tier category then display name so RiskOfOptions is clean & easy to scan.
            List<(ItemDef voidDef, string section, string displayName, List<ItemDef> originals)> discovered =
                new List<(ItemDef, string, string, List<ItemDef>)>();

            foreach (KeyValuePair<ItemIndex, HashSet<ItemIndex>> kvp in voidToOriginals)
            {
                ItemDef voidDef = ItemCatalog.GetItemDef(kvp.Key);
                if (!voidDef || string.IsNullOrEmpty(voidDef.name))
                    continue;

                string displayName = GetFriendlyItemName(voidDef);
                string section = GetTierSectionName(voidDef.tier);
                List<ItemDef> originals = kvp.Value
                    .Select(ItemCatalog.GetItemDef)
                    .Where(d => d != null)
                    .OrderBy(GetFriendlyItemName, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                discovered.Add((voidDef, section, displayName, originals));
            }

            discovered.Sort((a, b) =>
            {
                int secCmp = string.Compare(a.section, b.section, StringComparison.Ordinal);
                if (secCmp != 0)
                    return secCmp;
                return string.Compare(a.displayName, b.displayName, StringComparison.OrdinalIgnoreCase);
            });

            int newlyRegistered = 0;
            foreach (var (voidDef, section, displayName, originals) in discovered)
            {
                string canonicalName = voidDef.name;
                string configKey = BuildConfigKey(displayName, canonicalName);
                string counterpartSummary = BuildCounterpartSummary(originals);
                string description =
                    $"Allow {displayName} ({canonicalName}) to coexist with {counterpartSummary} when the Artifact of Coexistence is active.\n" +
                    "Disable to restore standard void corruption for this item.";

                if (!_voidItemEntries.TryGetValue(canonicalName, out ConfigEntry<bool> entry))
                {
                    entry = _configFile.Bind(section, configKey, DefaultCoexistForNewItems.Value, description);
                    _voidItemEntries[canonicalName] = entry;
                    Rules.SetVoidItemCoexistence(canonicalName, entry.Value);

                    string capturedName = canonicalName;
                    entry.SettingChanged += (_, _) =>
                    {
                        bool newVal = entry.Value;
                        Rules.SetVoidItemCoexistence(capturedName, newVal);
                        if (!newVal)
                        {
                            TriggerDeferredCorruptionRecheck();
                        }
                    };
                }
                else
                {
                    Rules.SetVoidItemCoexistence(canonicalName, entry.Value);
                }

                if (_registeredOptionKeys.Add(canonicalName))
                {
                    RiskOfOptionsCompat.AddCheckBox(
                        entry,
                        ArtifactOfCoexistencePlugin.PluginGUID,
                        ArtifactOfCoexistencePlugin.DisplayName,
                        displayName: displayName,
                        category: section);
                    newlyRegistered++;
                }
            }

            Log.Info($"Discovered {discovered.Count} unique void items ({newlyRegistered} registered in RiskOfOptions).");
        }

        /// <summary>
        /// If a player turns coexistence OFF for an item mid-run while holding both items,
        /// re-run ContagiousItemManager's check on active server inventories so corruption applies promptly.
        /// </summary>
        private static void TriggerDeferredCorruptionRecheck()
        {
            if (!NetworkServer.active || !Run.instance)
                return;

            foreach (CharacterMaster master in CharacterMaster.readOnlyInstancesList)
            {
                if (master && master.inventory)
                {
                    ContagiousItemManager.OnInventoryChangedGlobal(master.inventory);
                }
            }
        }

        public static string GetCanonicalItemName(ItemIndex itemIndex)
        {
            if (itemIndex == ItemIndex.None)
                return string.Empty;

            ItemIndex baseIndex = QualityCompat.GetBaseItemIndex(itemIndex);
            ItemDef def = ItemCatalog.GetItemDef(baseIndex);
            return def != null ? def.name : string.Empty;
        }

        public static bool ShouldBlockPassiveCorruption(ItemIndex originalItemIndex, ItemIndex transformedItemIndex)
        {
            if (!CoexistenceArtifact.IsActive)
                return false;

            string originalName = GetCanonicalItemName(originalItemIndex);
            string voidName = GetCanonicalItemName(transformedItemIndex);
            return Rules.ShouldBlockPassiveCorruption(true, originalName, voidName);
        }

        public static bool ShouldBlockActiveCorruption(ItemIndex originalItemIndex, ItemIndex transformedItemIndex)
        {
            if (!CoexistenceArtifact.IsActive)
                return false;

            string originalName = GetCanonicalItemName(originalItemIndex);
            string voidName = GetCanonicalItemName(transformedItemIndex);
            return Rules.ShouldBlockActiveCorruption(true, originalName, voidName);
        }

        private static string GetFriendlyItemName(ItemDef itemDef)
        {
            if (!itemDef)
                return "Unknown Item";

            if (!string.IsNullOrEmpty(itemDef.nameToken))
            {
                string localized = Language.GetString(itemDef.nameToken);
                if (!string.IsNullOrEmpty(localized) && !string.Equals(localized, itemDef.nameToken, StringComparison.Ordinal))
                {
                    return localized;
                }
            }

            return itemDef.name;
        }

        private static string GetTierSectionName(ItemTier tier)
        {
            return tier switch
            {
                ItemTier.VoidTier1 => "3. Void Items - Common",
                ItemTier.VoidTier2 => "4. Void Items - Uncommon",
                ItemTier.VoidTier3 => "5. Void Items - Legendary",
                ItemTier.VoidBoss => "6. Void Items - Boss",
                _ => "7. Void Items - Other"
            };
        }

        private static string BuildConfigKey(string displayName, string canonicalName)
        {
            string cleanDisplay = CoexistenceRuleEngine.SanitizeConfigText(displayName, canonicalName);
            string cleanCanonical = CoexistenceRuleEngine.SanitizeConfigText(canonicalName, "VoidItem");

            if (string.Equals(cleanDisplay, cleanCanonical, StringComparison.OrdinalIgnoreCase))
                return cleanDisplay;

            return $"{cleanDisplay} ({cleanCanonical})";
        }

        private static string BuildCounterpartSummary(List<ItemDef> originals)
        {
            if (originals == null || originals.Count == 0)
                return "its uncorrupted counterpart(s)";

            if (originals.Count <= 4)
            {
                return string.Join(", ", originals.Select(GetFriendlyItemName));
            }

            bool allBoss = originals.All(d => d.tier == ItemTier.Boss);
            if (allBoss)
            {
                return $"all Boss items ({originals.Count} items)";
            }

            string preview = string.Join(", ", originals.Take(3).Select(GetFriendlyItemName));
            return $"{preview}, and {originals.Count - 3} more items";
        }
    }
}
