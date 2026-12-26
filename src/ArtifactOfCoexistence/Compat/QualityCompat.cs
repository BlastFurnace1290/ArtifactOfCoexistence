using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using RoR2;

namespace ArtifactOfCoexistence.Compat
{
    /// <summary>
    /// Soft-compatibility bridge for Goorakh's Quality mod (com.Gorakh.ItemQualities).
    /// Keeps all Quality variants (Uncommon/Rare/Epic/Legendary) grouped under their
    /// base ItemIndex so RiskOfOptions is never flooded with 5x duplicate entries and
    /// coexistence/corner-case checks seamlessly recognize Quality item variants.
    /// </summary>
    internal static class QualityCompat
    {
        public const string PluginGUID = "com.Gorakh.ItemQualities";

        public static bool IsLoaded { get; private set; }

        private static MethodInfo _getItemIndexOfQualityMethod;
        private static object _qualityTierNone;
        private static object[] _allQualityTierValues = Array.Empty<object>();
        private static FieldInfo _availabilityField;
        private static PropertyInfo _availableProp;

        internal static void Init()
        {
            if (!Chainloader.PluginInfos.TryGetValue(PluginGUID, out BepInEx.PluginInfo pluginInfo) ||
                pluginInfo?.Instance == null)
            {
                IsLoaded = false;
                return;
            }

            try
            {
                Assembly qualityAssembly = pluginInfo.Instance.GetType().Assembly;
                Type qualityCatalogType = qualityAssembly.GetType("ItemQualities.QualityCatalog");
                Type qualityTierType = qualityAssembly.GetType("ItemQualities.QualityTier");

                if (qualityCatalogType == null || qualityTierType == null)
                {
                    Log.Warning("Quality mod detected, but QualityCatalog/QualityTier types were not found.");
                    return;
                }

                _getItemIndexOfQualityMethod = qualityCatalogType.GetMethod(
                    "GetItemIndexOfQuality",
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new[] { typeof(ItemIndex), qualityTierType },
                    null);

                if (_getItemIndexOfQualityMethod == null)
                {
                    Log.Warning("Quality mod detected, but QualityCatalog.GetItemIndexOfQuality was not found.");
                    return;
                }

                _qualityTierNone = Enum.Parse(qualityTierType, "None");

                List<object> tiers = new List<object>();
                foreach (object val in Enum.GetValues(qualityTierType))
                {
                    string name = val.ToString();
                    if (!string.Equals(name, "Count", StringComparison.Ordinal))
                    {
                        tiers.Add(val);
                    }
                }
                _allQualityTierValues = tiers.ToArray();

                _availabilityField = qualityCatalogType.GetField("Availability", BindingFlags.Public | BindingFlags.Static);
                if (_availabilityField != null)
                {
                    _availableProp = _availabilityField.FieldType.GetProperty("available", BindingFlags.Public | BindingFlags.Instance);
                }

                IsLoaded = true;
                Log.Info("Quality mod detected (com.Gorakh.ItemQualities). Enabled Quality-aware item grouping and compatibility.");
            }
            catch (Exception ex)
            {
                IsLoaded = false;
                Log.Warning($"Failed to initialize Quality mod compatibility bridge: {ex}");
            }
        }

        private static bool IsCatalogAvailable()
        {
            if (!IsLoaded || _getItemIndexOfQualityMethod == null)
                return false;

            if (_availabilityField != null && _availableProp != null)
            {
                try
                {
                    object availability = _availabilityField.GetValue(null);
                    if (availability != null && _availableProp.GetValue(availability) is bool available)
                        return available;
                }
                catch
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Normalizes any Quality-variant ItemIndex back to its base (QualityTier.None) ItemIndex.
        /// Returns the input unchanged if Quality is not loaded or if the item has no quality group.
        /// </summary>
        public static ItemIndex GetBaseItemIndex(ItemIndex itemIndex)
        {
            if (itemIndex == ItemIndex.None || !IsCatalogAvailable())
                return itemIndex;

            try
            {
                ItemIndex baseIndex = (ItemIndex)_getItemIndexOfQualityMethod.Invoke(null, new object[] { itemIndex, _qualityTierNone });
                return baseIndex != ItemIndex.None ? baseIndex : itemIndex;
            }
            catch
            {
                return itemIndex;
            }
        }

        /// <summary>
        /// Returns true if the inventory holds at least one effective stack of the given base item
        /// OR any of its Quality variants (Uncommon, Rare, Epic, Legendary).
        /// </summary>
        public static bool HasAnyEffectiveItem(Inventory inventory, ItemIndex baseItemIndex)
        {
            if (!inventory || baseItemIndex == ItemIndex.None)
                return false;

            if (inventory.GetItemCountEffective(baseItemIndex) > 0)
                return true;

            if (!IsCatalogAvailable())
                return false;

            try
            {
                for (int i = 0; i < _allQualityTierValues.Length; i++)
                {
                    ItemIndex variantIndex = (ItemIndex)_getItemIndexOfQualityMethod.Invoke(
                        null,
                        new object[] { baseItemIndex, _allQualityTierValues[i] });

                    if (variantIndex != ItemIndex.None &&
                        variantIndex != baseItemIndex &&
                        inventory.GetItemCountEffective(variantIndex) > 0)
                    {
                        return true;
                    }
                }
            }
            catch
            {
                // Fall back to base check already evaluated above.
            }

            return false;
        }
    }
}
