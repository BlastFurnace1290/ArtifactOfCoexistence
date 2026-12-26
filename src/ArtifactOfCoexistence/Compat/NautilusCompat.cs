using System;
using System.Collections.Generic;
using System.Reflection;
using ArtifactOfCoexistence.Artifact;
using ArtifactOfCoexistence.Config;
using BepInEx.Bootstrap;
using MonoMod.RuntimeDetour;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace ArtifactOfCoexistence.Compat
{
    /// <summary>
    /// Soft-compatibility bridge for hex3's Nautilus mod (com.Hex3.Nautilus).
    /// - All 27 Nautilus void items register via standard ContagiousItem ItemRelationshipProviders,
    ///   so passive corruption and RiskOfOptions discovery work automatically.
    /// - Hooks Nautilus.Items.Rebirth.CorruptItems so Rebirth obeys ActiveCorruptionBehavior and
    ///   per-item toggles.
    /// - Fixes Nautilus's Pale Star vs vanilla/Quality Sale Star chest conflict (where Sale Star
    ///   was consumed in PurchaseInteraction.OnInteractionBegin and Pale Star then destroyed the
    ///   chest in GlobalEventManager.OnInteractionBegin, deleting Sale Star's bonus drops).
    /// </summary>
    internal static class NautilusCompat
    {
        public const string PluginGUID = "com.Hex3.Nautilus";
        private const string PaleStarItemName = "PaleStar";

        public static bool IsLoaded { get; private set; }

        private static Hook _rebirthCorruptItemsHook;
        private static bool _paleStarHooksRegistered;
        private static int _suppressSaleStarConsumeDepth;
        private static bool _suppressFirstChestDrop;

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
            Log.Info("Nautilus mod detected (com.Hex3.Nautilus). Enabling Nautilus Rebirth and Pale Star compatibility.");

            HookRebirth(pluginInfo);
            RegisterPaleStarHooks();
        }

        private static void HookRebirth(BepInEx.PluginInfo pluginInfo)
        {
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

        private static void RegisterPaleStarHooks()
        {
            if (_paleStarHooksRegistered)
                return;

            // Because ArtifactOfCoexistence has a SoftDependency on Nautilus, our Awake() runs after
            // Nautilus's Awake(), placing our GlobalEventManager.OnInteractionBegin hook outermost
            // around Nautilus's PaleStar hook.
            On.RoR2.PurchaseInteraction.OnInteractionBegin += PurchaseInteraction_OnInteractionBegin;
            On.RoR2.GlobalEventManager.OnInteractionBegin += GlobalEventManager_OnInteractionBegin;
            On.RoR2.PickupDropletController.CreatePickupDroplet_CreatePickupInfo_Vector3_Vector3 += PickupDropletController_CreatePickupDroplet;
            _paleStarHooksRegistered = true;
        }

        internal static void Dispose()
        {
            _rebirthCorruptItemsHook?.Dispose();
            _rebirthCorruptItemsHook = null;

            if (_paleStarHooksRegistered)
            {
                On.RoR2.PurchaseInteraction.OnInteractionBegin -= PurchaseInteraction_OnInteractionBegin;
                On.RoR2.GlobalEventManager.OnInteractionBegin -= GlobalEventManager_OnInteractionBegin;
                On.RoR2.PickupDropletController.CreatePickupDroplet_CreatePickupInfo_Vector3_Vector3 -= PickupDropletController_CreatePickupDroplet;
                _paleStarHooksRegistered = false;
            }
        }

        private static ItemIndex GetPaleStarItemIndex()
        {
            return ItemCatalog.availability.available
                ? ItemCatalog.FindItemIndex(PaleStarItemName)
                : ItemIndex.None;
        }

        private static bool IsPaleStarEligibleChest(GameObject interactableObject, ChestBehavior chestBehavior, PurchaseInteraction purchaseInteraction)
        {
            return interactableObject != null &&
                   chestBehavior != null &&
                   purchaseInteraction != null &&
                   purchaseInteraction.costType == CostTypeIndex.Money &&
                   purchaseInteraction.saleStarCompatible &&
                   !interactableObject.name.ToLowerInvariant().Contains("equip");
        }

        /// <summary>
        /// Called by CorruptionHooks.ItemTransformation_TryTransform to suppress vanilla and Quality
        /// Sale Star consumption during PurchaseInteraction.OnInteractionBegin when PaleStarFirst is active.
        /// </summary>
        internal static bool ShouldSuppressSaleStarConsume(ItemIndex originalItemIndex, ItemIndex newItemIndex)
        {
            if (_suppressSaleStarConsumeDepth <= 0)
                return false;

            ItemDef saleStarDef = DLC2Content.Items.LowerPricedChests;
            ItemDef saleStarConsumedDef = DLC2Content.Items.LowerPricedChestsConsumed;
            if (!saleStarDef || !saleStarConsumedDef)
                return false;

            ItemIndex baseOriginal = QualityCompat.GetBaseItemIndex(originalItemIndex);
            ItemIndex baseNew = QualityCompat.GetBaseItemIndex(newItemIndex);
            return baseOriginal == saleStarDef.itemIndex && baseNew == saleStarConsumedDef.itemIndex;
        }

        private static void PurchaseInteraction_OnInteractionBegin(
            On.RoR2.PurchaseInteraction.orig_OnInteractionBegin orig,
            PurchaseInteraction self,
            Interactor activator)
        {
            bool suppressSaleStar = false;

            if (NetworkServer.active &&
                CoexistenceArtifact.IsActive &&
                self &&
                activator &&
                CoexistenceConfig.Rules.SaleStarBehavior == SaleStarPaleStarBehavior.PaleStarFirst)
            {
                ChestBehavior chestBehavior = self.GetComponent<ChestBehavior>();
                if (IsPaleStarEligibleChest(self.gameObject, chestBehavior, self))
                {
                    CharacterBody body = activator.GetComponent<CharacterBody>();
                    Inventory inventory = body ? body.inventory : null;
                    ItemIndex paleStarIndex = GetPaleStarItemIndex();
                    ItemDef saleStarDef = DLC2Content.Items.LowerPricedChests;

                    if (inventory && paleStarIndex != ItemIndex.None && saleStarDef)
                    {
                        bool hasPaleStar = inventory.GetItemCountEffective(paleStarIndex) > 0;
                        bool hasSaleStar = QualityCompat.HasAnyEffectiveItem(inventory, saleStarDef.itemIndex);
                        suppressSaleStar = CoexistenceConfig.Rules.ShouldSkipSaleStarForPaleStar(true, hasSaleStar, hasPaleStar);
                    }
                }
            }

            if (!suppressSaleStar)
            {
                orig(self, activator);
                return;
            }

            _suppressSaleStarConsumeDepth++;
            try
            {
                orig(self, activator);
            }
            finally
            {
                _suppressSaleStarConsumeDepth--;
            }
        }

        private static void GlobalEventManager_OnInteractionBegin(
            On.RoR2.GlobalEventManager.orig_OnInteractionBegin orig,
            GlobalEventManager self,
            Interactor interactor,
            IInteractable interactable,
            GameObject interactableObject)
        {
            if (!NetworkServer.active ||
                !CoexistenceArtifact.IsActive ||
                !interactor ||
                !interactableObject)
            {
                orig(self, interactor, interactable, interactableObject);
                return;
            }

            ChestBehavior chestBehavior = interactableObject.GetComponent<ChestBehavior>();
            PurchaseInteraction purchaseInteraction = interactableObject.GetComponent<PurchaseInteraction>();

            if (!IsPaleStarEligibleChest(interactableObject, chestBehavior, purchaseInteraction))
            {
                orig(self, interactor, interactable, interactableObject);
                return;
            }

            CharacterBody body = interactor.GetComponent<CharacterBody>();
            Inventory inventory = body ? body.inventory : null;
            ItemIndex paleStarIndex = GetPaleStarItemIndex();

            if (!inventory || paleStarIndex == ItemIndex.None)
            {
                orig(self, interactor, interactable, interactableObject);
                return;
            }

            int prePaleStarCount = inventory.GetItemCountEffective(paleStarIndex);
            if (prePaleStarCount <= 0)
            {
                orig(self, interactor, interactable, interactableObject);
                return;
            }

            int preDropCount = chestBehavior.dropCount;
            bool saleStarBoostedChest = preDropCount > 1;

            // Mode: SaleStarFirst -> let Sale Star's chest open normally and preserve Pale Star for the next chest.
            if (CoexistenceConfig.Rules.ShouldSkipPaleStarForSaleStar(true, saleStarBoostedChest, hasPaleStar: true))
            {
                bool originalFlag = purchaseInteraction.saleStarCompatible;
                purchaseInteraction.saleStarCompatible = false;
                try
                {
                    orig(self, interactor, interactable, interactableObject);
                }
                finally
                {
                    if (purchaseInteraction)
                    {
                        purchaseInteraction.saleStarCompatible = originalFlag;
                    }
                }
                return;
            }

            // Run Nautilus's PaleStar hook + vanilla interaction.
            orig(self, interactor, interactable, interactableObject);

            // Mode: BothTrigger -> Pale Star spawned its Void Potential and scheduled Destroy(interactableObject)
            // for end-of-frame. If Sale Star also boosted this chest (preDropCount > 1) and Pale Star was
            // consumed, drop Sale Star's bonus item(s) (drops 1..dropCount-1) while skipping drop #0 (already
            // replaced by Pale Star's Void Potential). Calling BaseItemDrop() directly preserves Quality
            // Sale Star's guaranteed quality-tier upgrades on the bonus drops.
            int postPaleStarCount = inventory.GetItemCountEffective(paleStarIndex);
            bool paleStarConsumed = postPaleStarCount < prePaleStarCount;

            if (chestBehavior &&
                CoexistenceConfig.Rules.ShouldDropSaleStarBonusAlongsidePaleStar(true, paleStarConsumed, preDropCount))
            {
                _suppressFirstChestDrop = true;
                try
                {
                    chestBehavior.BaseItemDrop();
                }
                finally
                {
                    _suppressFirstChestDrop = false;
                }
            }
        }

        private static void PickupDropletController_CreatePickupDroplet(
            On.RoR2.PickupDropletController.orig_CreatePickupDroplet_CreatePickupInfo_Vector3_Vector3 orig,
            GenericPickupController.CreatePickupInfo pickupInfo,
            Vector3 position,
            Vector3 velocity)
        {
            if (_suppressFirstChestDrop)
            {
                _suppressFirstChestDrop = false;
                return;
            }

            orig(pickupInfo, position, velocity);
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
