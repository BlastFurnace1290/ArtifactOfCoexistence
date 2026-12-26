using System;
using System.Collections.Generic;
using System.Text;

namespace ArtifactOfCoexistence.Config
{
    public enum ActiveCorruptionBehavior
    {
        /// <summary>
        /// Active corruption effects (e.g. Pluripotent Larva revive, Nautilus Rebirth)
        /// respect per-item toggles: items with coexistence enabled are protected.
        /// </summary>
        RespectPerItemToggles = 0,

        /// <summary>
        /// Active corruption effects corrupt normally even when coexistence is enabled;
        /// only passive inventory corruption is prevented.
        /// </summary>
        AllowAllActiveCorruption = 1,

        /// <summary>
        /// All active void corruption effects are blocked while the Artifact is active.
        /// </summary>
        BlockAllActiveCorruption = 2
    }

    public enum TougherTimesSaferSpacesBehavior
    {
        /// <summary>
        /// Tougher Times rolls first; if it blocks, Safer Spaces is preserved and not consumed.
        /// </summary>
        TougherTimesFirst = 0,

        /// <summary>
        /// Safer Spaces triggers first as a guaranteed block; Tougher Times only rolls while Safer Spaces is on cooldown.
        /// </summary>
        SaferSpacesFirst = 1
    }

    public enum AtGPlasmaShrimpBehavior
    {
        /// <summary>
        /// Both AtG Missile Mk. 1 and Plasma Shrimp evaluate independently on hit.
        /// </summary>
        BothFire = 0,

        /// <summary>
        /// Only AtG Missile Mk. 1 evaluates when both are held (matches vanilla else-branch suppression).
        /// </summary>
        AtGOnly = 1,

        /// <summary>
        /// Plasma Shrimp takes precedence while shielded; AtG only rolls when shield is 0.
        /// </summary>
        PlasmaShrimpOnlyWhileShielded = 2
    }

    public enum BandCoexistenceBehavior
    {
        /// <summary>
        /// Runald's/Kjaro's Bands and Singularity Band both fire on the same >=400% hit when both are ready.
        /// </summary>
        BothFireSimultaneously = 0,

        /// <summary>
        /// Vanilla else-if alternating behavior: Runald's/Kjaro's fire first, Singularity Band waits for the next >=400% hit.
        /// </summary>
        RegularFirstAlternating = 1,

        /// <summary>
        /// Alternating behavior with Singularity Band firing first and Runald's/Kjaro's waiting for the next >=400% hit.
        /// </summary>
        SingularityFirstAlternating = 2
    }

    public enum ExtraLifeRevivePriority
    {
        /// <summary>
        /// Dio's Best Friend revives first (vanilla order, preserves non-void build longer).
        /// </summary>
        DiosFirst = 0,

        /// <summary>
        /// Pluripotent Larva revives before Dio's Best Friend.
        /// </summary>
        LarvaFirst = 1
    }

    public enum SaleStarPaleStarBehavior
    {
        /// <summary>
        /// Both trigger on the same chest: Pale Star converts the primary drop into a Void Potential
        /// and Sale Star still drops its bonus item(s) (preserving Quality Sale Star upgrades).
        /// </summary>
        BothTrigger = 0,

        /// <summary>
        /// Pale Star triggers first on a chest; Sale Star is preserved for the next chest.
        /// </summary>
        PaleStarFirst = 1,

        /// <summary>
        /// Sale Star triggers first on a chest; Pale Star is preserved for the next chest.
        /// </summary>
        SaleStarFirst = 2
    }

    /// <summary>
    /// Pure, Unity-independent rule evaluation engine for Artifact of Coexistence.
    /// Encapsulates all corruption-gating, active-corruption, and corner-case decisions
    /// so every edge case can be exhaustively unit-tested outside Unity.
    /// </summary>
    public sealed class CoexistenceRuleEngine
    {
        private readonly Dictionary<string, bool> _voidItemCoexistence = new Dictionary<string, bool>(StringComparer.Ordinal);

        public bool DefaultCoexistForNewItems { get; set; } = true;
        public ActiveCorruptionBehavior ActiveCorruptionMode { get; set; } = ActiveCorruptionBehavior.RespectPerItemToggles;
        public TougherTimesSaferSpacesBehavior BearBehavior { get; set; } = TougherTimesSaferSpacesBehavior.TougherTimesFirst;
        public AtGPlasmaShrimpBehavior MissileBehavior { get; set; } = AtGPlasmaShrimpBehavior.BothFire;
        public BandCoexistenceBehavior BandBehavior { get; set; } = BandCoexistenceBehavior.BothFireSimultaneously;
        public ExtraLifeRevivePriority RevivePriority { get; set; } = ExtraLifeRevivePriority.DiosFirst;
        public SaleStarPaleStarBehavior SaleStarBehavior { get; set; } = SaleStarPaleStarBehavior.BothTrigger;

        public void SetVoidItemCoexistence(string canonicalVoidItemName, bool allowCoexistence)
        {
            if (string.IsNullOrEmpty(canonicalVoidItemName))
                return;

            _voidItemCoexistence[canonicalVoidItemName] = allowCoexistence;
        }

        public bool IsCoexistenceEnabledForVoidItem(string canonicalVoidItemName)
        {
            if (string.IsNullOrEmpty(canonicalVoidItemName))
                return false;

            if (_voidItemCoexistence.TryGetValue(canonicalVoidItemName, out bool enabled))
                return enabled;

            return DefaultCoexistForNewItems;
        }

        /// <summary>
        /// Determines whether passive inventory corruption from an original item into a void item
        /// should be blocked.
        /// </summary>
        public bool ShouldBlockPassiveCorruption(bool artifactActive, string canonicalOriginalItemName, string canonicalVoidItemName)
        {
            if (!artifactActive)
                return false;

            if (string.IsNullOrEmpty(canonicalVoidItemName))
                return false;

            // Never block same-base transformations (e.g., Quality mod upgrading an already-void item's quality tier).
            if (string.Equals(canonicalOriginalItemName, canonicalVoidItemName, StringComparison.Ordinal))
                return false;

            return IsCoexistenceEnabledForVoidItem(canonicalVoidItemName);
        }

        /// <summary>
        /// Determines whether an active void-corruption effect (e.g. Pluripotent Larva revive,
        /// Nautilus Rebirth) should be blocked for a given original->void pair.
        /// </summary>
        public bool ShouldBlockActiveCorruption(bool artifactActive, string canonicalOriginalItemName, string canonicalVoidItemName)
        {
            if (!artifactActive)
                return false;

            if (string.IsNullOrEmpty(canonicalVoidItemName))
                return false;

            // Never block same-base transformations (e.g., Quality mod upgrading an already-void item's quality tier).
            if (string.Equals(canonicalOriginalItemName, canonicalVoidItemName, StringComparison.Ordinal))
                return false;

            return ActiveCorruptionMode switch
            {
                ActiveCorruptionBehavior.RespectPerItemToggles => IsCoexistenceEnabledForVoidItem(canonicalVoidItemName),
                ActiveCorruptionBehavior.AllowAllActiveCorruption => false,
                ActiveCorruptionBehavior.BlockAllActiveCorruption => true,
                _ => IsCoexistenceEnabledForVoidItem(canonicalVoidItemName)
            };
        }

        public bool ShouldSkipTougherTimesForSaferSpaces(bool artifactActive, bool hasBearVoidReady, bool damageRejected, float damage, bool bypassBlock)
        {
            if (!artifactActive || BearBehavior != TougherTimesSaferSpacesBehavior.SaferSpacesFirst)
                return false;

            return !bypassBlock && !damageRejected && damage > 0f && hasBearVoidReady;
        }

        public bool ShouldPreventSaferSpacesDoubleConsume(bool artifactActive, bool damageAlreadyRejected)
        {
            return artifactActive && damageAlreadyRejected;
        }

        public bool ShouldSkipAtGForPlasmaShrimp(bool artifactActive, bool hasPlasmaShrimp, float attackerShield)
        {
            if (!artifactActive || MissileBehavior != AtGPlasmaShrimpBehavior.PlasmaShrimpOnlyWhileShielded)
                return false;

            return hasPlasmaShrimp && attackerShield > 0f;
        }

        public bool ShouldAllowPlasmaShrimpAfterAtG(bool artifactActive)
        {
            return artifactActive && MissileBehavior == AtGPlasmaShrimpBehavior.BothFire;
        }

        public bool ShouldSkipRegularBandsForSingularity(bool artifactActive, bool hasSingularityReady)
        {
            return artifactActive &&
                   BandBehavior == BandCoexistenceBehavior.SingularityFirstAlternating &&
                   hasSingularityReady;
        }

        public bool ShouldAllowSingularityAfterRegularBands(bool artifactActive)
        {
            return artifactActive && BandBehavior == BandCoexistenceBehavior.BothFireSimultaneously;
        }

        public bool ShouldPreferLarvaOverDios(bool artifactActive, bool hasExtraLife, bool hasExtraLifeVoid)
        {
            return artifactActive &&
                   RevivePriority == ExtraLifeRevivePriority.LarvaFirst &&
                   hasExtraLife &&
                   hasExtraLifeVoid;
        }

        public bool ShouldSkipSaleStarForPaleStar(bool artifactActive, bool hasSaleStar, bool hasPaleStar)
        {
            return artifactActive &&
                   SaleStarBehavior == SaleStarPaleStarBehavior.PaleStarFirst &&
                   hasSaleStar &&
                   hasPaleStar;
        }

        public bool ShouldSkipPaleStarForSaleStar(bool artifactActive, bool saleStarTriggeredOnChest, bool hasPaleStar)
        {
            return artifactActive &&
                   SaleStarBehavior == SaleStarPaleStarBehavior.SaleStarFirst &&
                   saleStarTriggeredOnChest &&
                   hasPaleStar;
        }

        public bool ShouldDropSaleStarBonusAlongsidePaleStar(bool artifactActive, bool paleStarConsumedOnChest, int chestDropCount)
        {
            return artifactActive &&
                   SaleStarBehavior == SaleStarPaleStarBehavior.BothTrigger &&
                   paleStarConsumedOnChest &&
                   chestDropCount > 1;
        }

        /// <summary>
        /// Sanitizes an arbitrary mod/localized string into a valid BepInEx ConfigDefinition key or section.
        /// BepInEx forbids: = \n \t \ " ' [ ]
        /// </summary>
        public static string SanitizeConfigText(string input, string fallback = "UnknownItem")
        {
            if (string.IsNullOrWhiteSpace(input))
                return fallback;

            StringBuilder sb = new StringBuilder(input.Length);
            foreach (char ch in input)
            {
                if (ch == '=' || ch == '\n' || ch == '\r' || ch == '\t' ||
                    ch == '\\' || ch == '"' || ch == '\'' || ch == '[' || ch == ']')
                {
                    continue;
                }

                sb.Append(ch);
            }

            string result = sb.ToString().Trim();
            return string.IsNullOrEmpty(result) ? fallback : result;
        }
    }
}
