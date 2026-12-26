using System;
using ArtifactOfCoexistence.Artifact;
using ArtifactOfCoexistence.Compat;
using ArtifactOfCoexistence.Config;
using RoR2;
using RoR2.Items;
using UnityEngine.Networking;

namespace ArtifactOfCoexistence.Hooks
{
    /// <summary>
    /// Hooks RoR2's ContagiousItemManager and pickup notification pipeline so void items
    /// and their uncorrupted counterparts can coexist cleanly without breaking Quality's
    /// IL hooks on OnInventoryChangedGlobal, StepInventoryInfection, or HandlePickupMessage.
    /// </summary>
    internal static class CorruptionHooks
    {
        private static bool _inHandlePickupMessage;
        private static int _stepInventoryInfectionDepth;

        internal static void Init()
        {
            On.RoR2.Items.ContagiousItemManager.InitTransformationTable += ContagiousItemManager_InitTransformationTable;
            On.RoR2.Items.ContagiousItemManager.TryQueueReplacement += ContagiousItemManager_TryQueueReplacement;
            On.RoR2.Items.ContagiousItemManager.TryForceReplacement += ContagiousItemManager_TryForceReplacement;
            On.RoR2.Items.ContagiousItemManager.StepInventoryInfection += ContagiousItemManager_StepInventoryInfection;
            On.RoR2.Items.ContagiousItemManager.GetTransformedItemIndex += ContagiousItemManager_GetTransformedItemIndex;
            On.RoR2.GenericPickupController.HandlePickupMessage += GenericPickupController_HandlePickupMessage;
            On.RoR2.Inventory.ItemTransformation.TryTransform += ItemTransformation_TryTransform;
        }

        internal static void Dispose()
        {
            On.RoR2.Items.ContagiousItemManager.InitTransformationTable -= ContagiousItemManager_InitTransformationTable;
            On.RoR2.Items.ContagiousItemManager.TryQueueReplacement -= ContagiousItemManager_TryQueueReplacement;
            On.RoR2.Items.ContagiousItemManager.TryForceReplacement -= ContagiousItemManager_TryForceReplacement;
            On.RoR2.Items.ContagiousItemManager.StepInventoryInfection -= ContagiousItemManager_StepInventoryInfection;
            On.RoR2.Items.ContagiousItemManager.GetTransformedItemIndex -= ContagiousItemManager_GetTransformedItemIndex;
            On.RoR2.GenericPickupController.HandlePickupMessage -= GenericPickupController_HandlePickupMessage;
            On.RoR2.Inventory.ItemTransformation.TryTransform -= ItemTransformation_TryTransform;
        }

        private static void ContagiousItemManager_InitTransformationTable(On.RoR2.Items.ContagiousItemManager.orig_InitTransformationTable orig)
        {
            orig();

            // During startup, discovery runs on RoR2Application.onLoad once QualityCatalog
            // and Language have finished initializing. If another mod rebuilds the table later,
            // refresh immediately.
            if (RoR2Application.loadFinished)
            {
                CoexistenceConfig.DiscoverAndRegisterVoidItems();
            }
        }

        private static void ContagiousItemManager_TryQueueReplacement(
            On.RoR2.Items.ContagiousItemManager.orig_TryQueueReplacement orig,
            Inventory inventory,
            ItemIndex originalItemIndex,
            ItemIndex transformedItemIndex,
            bool isForced)
        {
            if (isForced)
            {
                if (CoexistenceConfig.ShouldBlockActiveCorruption(originalItemIndex, transformedItemIndex))
                    return;
            }
            else
            {
                if (CoexistenceConfig.ShouldBlockPassiveCorruption(originalItemIndex, transformedItemIndex))
                    return;
            }

            orig(inventory, originalItemIndex, transformedItemIndex, isForced);
        }

        private static void ContagiousItemManager_TryForceReplacement(
            On.RoR2.Items.ContagiousItemManager.orig_TryForceReplacement orig,
            Inventory inventory,
            ItemIndex originalItemIndex)
        {
            ItemIndex transformedItemIndex = ContagiousItemManager.GetTransformedItemIndex(originalItemIndex);
            if (transformedItemIndex != ItemIndex.None &&
                CoexistenceConfig.ShouldBlockActiveCorruption(originalItemIndex, transformedItemIndex))
            {
                return;
            }

            orig(inventory, originalItemIndex);
        }

        private static bool ContagiousItemManager_StepInventoryInfection(
            On.RoR2.Items.ContagiousItemManager.orig_StepInventoryInfection orig,
            Inventory inventory,
            ItemIndex originalItem,
            int limit,
            bool isForced)
        {
            ItemIndex transformedItem = ContagiousItemManager.GetTransformedItemIndex(originalItem);
            if (transformedItem != ItemIndex.None)
            {
                if (isForced)
                {
                    if (CoexistenceConfig.ShouldBlockActiveCorruption(originalItem, transformedItem))
                        return false;
                }
                else
                {
                    if (CoexistenceConfig.ShouldBlockPassiveCorruption(originalItem, transformedItem))
                        return false;
                }
            }

            _stepInventoryInfectionDepth++;
            try
            {
                return orig(inventory, originalItem, limit, isForced);
            }
            finally
            {
                _stepInventoryInfectionDepth--;
            }
        }

        /// <summary>
        /// Intercepts direct ContagiousVoid ItemTransformation.TryTransform calls (such as Quality mod's
        /// ExtraLifeVoid revive corruption loop) while leaving same-base quality upgrades and already-approved
        /// StepInventoryInfection calls intact.
        /// </summary>
        private static bool ItemTransformation_TryTransform(
            On.RoR2.Inventory.ItemTransformation.orig_TryTransform orig,
            ref Inventory.ItemTransformation self,
            Inventory inventory,
            out Inventory.ItemTransformation.TryTransformResult result)
        {
            if (NautilusCompat.ShouldSuppressSaleStarConsume(self.originalItemIndex, self.newItemIndex))
            {
                result = default;
                return false;
            }

            if (_stepInventoryInfectionDepth == 0 &&
                self.transformationType == (ItemTransformationTypeIndex)CharacterMasterNotificationQueue.TransformationType.ContagiousVoid &&
                CoexistenceArtifact.IsActive &&
                CoexistenceConfig.ShouldBlockActiveCorruption(self.originalItemIndex, self.newItemIndex))
            {
                result = default;
                return false;
            }

            return orig(ref self, inventory, out result);
        }

        private static void GenericPickupController_HandlePickupMessage(
            On.RoR2.GenericPickupController.orig_HandlePickupMessage orig,
            NetworkMessage netMsg)
        {
            bool previous = _inHandlePickupMessage;
            _inHandlePickupMessage = true;
            try
            {
                orig(netMsg);
            }
            finally
            {
                _inHandlePickupMessage = previous;
            }
        }

        /// <summary>
        /// Only during GenericPickupController.HandlePickupMessage (which both vanilla and
        /// Quality's PickupNotificationTransformationPatch use to suppress pickup banners for
        /// items about to be corrupted), report ItemIndex.None for coexisting pairs so the
        /// pickup notification toast still appears normally.
        /// </summary>
        private static ItemIndex ContagiousItemManager_GetTransformedItemIndex(
            On.RoR2.Items.ContagiousItemManager.orig_GetTransformedItemIndex orig,
            ItemIndex itemIndex)
        {
            ItemIndex transformed = orig(itemIndex);
            if (_inHandlePickupMessage &&
                transformed != ItemIndex.None &&
                CoexistenceConfig.ShouldBlockPassiveCorruption(itemIndex, transformed))
            {
                return ItemIndex.None;
            }

            return transformed;
        }
    }
}
