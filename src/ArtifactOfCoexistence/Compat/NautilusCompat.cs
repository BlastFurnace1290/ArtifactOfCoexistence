using System;
using System.Collections.Generic;
using System.Reflection;
using ArtifactOfCoexistence.Artifact;
using ArtifactOfCoexistence.Config;
using BepInEx.Bootstrap;
using MonoMod.RuntimeDetour;
using RoR2;

namespace ArtifactOfCoexistence.Compat
{
    /// <summary>
    /// Soft-compatibility bridge for hex3's Nautilus mod (com.Hex3.Nautilus).
    /// All 27 Nautilus void items register via standard ContagiousItem ItemRelationshipProviders,
    /// so passive corruption and RiskOfOptions discovery work automatically.
    /// This bridge additionally handles Nautilus's Rebirth item (which actively corrupts random
    /// items on pickup and per stage via its own CorruptItems method) so it respects the user's
    /// ActiveCorruptionBehavior and per-item toggles.
    /// </summary>
    internal static class NautilusCompat
    {
        public const string PluginGUID = "com.Hex3.Nautilus";

        public static bool IsLoaded { get; private set; }

        private static Hook _rebirthCorruptItemsHook;

        private delegate void OrigRebirthCorruptItems(object self, CharacterMaster characterMaster, int amount);

        internal static void Init()
        {
            if (!Chainloader.PluginInfos.TryGetValue(PluginGUID, out BepInEx.PluginInfo pluginInfo) ||
                pluginInfo?.Instance == null)
            {
                IsLoaded = false;
                return;
            }

            IsLoaded = true;
            Log.Info("Nautilus mod detected (com.Hex3.Nautilus). Enabling Nautilus Rebirth active-corruption compatibility.");

            try
            {
                Assembly nautilusAssembly = pluginInfo.Instance.GetType().Assembly;
                Type rebirthType = nautilusAssembly.GetType("Nautilus.Items.Rebirth");
                if (rebirthType == null)
                {
                    Log.Debug("Nautilus.Items.Rebirth type not found; skipping Rebirth hook.");
                    return;
                }

                MethodInfo corruptItemsMethod = rebirthType.GetMethod(
                    "CorruptItems",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                    null,
                    new[] { typeof(CharacterMaster), typeof(int) },
                    null);

                if (corruptItemsMethod == null)
                {
                    Log.Debug("Nautilus.Items.Rebirth.CorruptItems method not found; skipping Rebirth hook.");
                    return;
                }

                MethodInfo hookMethod = typeof(NautilusCompat).GetMethod(
                    nameof(Rebirth_CorruptItems_Hook),
                    BindingFlags.NonPublic | BindingFlags.Static);

                _rebirthCorruptItemsHook = new Hook(corruptItemsMethod, hookMethod);
                Log.Info("Hooked Nautilus.Items.Rebirth.CorruptItems for ActiveCorruptionBehavior support.");
            }
            catch (Exception ex)
            {
                Log.Warning($"Failed to hook Nautilus.Items.Rebirth.CorruptItems (passive Nautilus void items still work normally): {ex}");
            }
        }

        internal static void Dispose()
        {
            _rebirthCorruptItemsHook?.Dispose();
            _rebirthCorruptItemsHook = null;
        }

        private static void Rebirth_CorruptItems_Hook(OrigRebirthCorruptItems orig, object self, CharacterMaster characterMaster, int amount)
        {
            if (!CoexistenceArtifact.IsActive ||
                CoexistenceConfig.Rules.ActiveCorruptionMode == ActiveCorruptionBehavior.AllowAllActiveCorruption)
            {
                orig(self, characterMaster, amount);
                return;
            }

            if (CoexistenceConfig.Rules.ActiveCorruptionMode == ActiveCorruptionBehavior.BlockAllActiveCorruption)
            {
                return;
            }

            // ActiveCorruptionBehavior.RespectPerItemToggles:
            // Only corrupt items whose void counterpart does NOT have coexistence enabled.
            if (!characterMaster || !characterMaster.inventory || !Run.instance || amount <= 0)
            {
                return;
            }

            Inventory inventory = characterMaster.inventory;
            Xoroshiro128Plus rng = new Xoroshiro128Plus(Run.instance.stageRng.nextUlong);
            List<ItemIndex> itemList = new List<ItemIndex>(inventory.itemAcquisitionOrder);
            Util.ShuffleList(itemList, rng);
            rng.Next();

            var pairs = ItemCatalog.GetItemPairsForRelationship(DLC1Content.ItemRelationshipTypes.ContagiousItem);

            foreach (ItemIndex itemIndex in itemList)
            {
                if (amount <= 0)
                    break;

                ItemDef itemDef = ItemCatalog.GetItemDef(itemIndex);
                if (!itemDef)
                    continue;

                foreach (ItemDef.Pair pair in pairs)
                {
                    if (pair.itemDef1 != itemDef || !pair.itemDef2)
                        continue;

                    if (CoexistenceConfig.ShouldBlockActiveCorruption(itemIndex, pair.itemDef2.itemIndex))
                    {
                        break;
                    }

                    Inventory.ItemTransformation itemTransformation = new Inventory.ItemTransformation
                    {
                        originalItemIndex = itemIndex,
                        newItemIndex = pair.itemDef2.itemIndex,
                        transformationType = (ItemTransformationTypeIndex)CharacterMasterNotificationQueue.TransformationType.ContagiousVoid
                    };

                    if (itemTransformation.TryTake(inventory, out Inventory.ItemTransformation.TakeResult takeResult))
                    {
                        takeResult.GiveTakenItem(inventory, itemTransformation.newItemIndex);
                        amount--;
                    }

                    break;
                }
            }
        }
    }
}
