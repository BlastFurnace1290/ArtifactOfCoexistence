using ArtifactOfCoexistence.Config;
using Xunit;

namespace ArtifactOfCoexistence.Tests
{
    public sealed class CoexistenceRuleEngineTests
    {
        [Fact]
        public void ArtifactDisabled_NeverBlocksPassiveOrActiveCorruption()
        {
            CoexistenceRuleEngine rules = new CoexistenceRuleEngine();
            rules.SetVoidItemCoexistence("ChainLightningVoid", true);

            Assert.False(rules.ShouldBlockPassiveCorruption(artifactActive: false, "ChainLightning", "ChainLightningVoid"));
            Assert.False(rules.ShouldBlockActiveCorruption(artifactActive: false, "ChainLightning", "ChainLightningVoid"));
        }

        [Fact]
        public void ArtifactEnabled_BlocksPassiveCorruptionWhenItemToggleIsOn()
        {
            CoexistenceRuleEngine rules = new CoexistenceRuleEngine();
            rules.SetVoidItemCoexistence("ChainLightningVoid", true);
            rules.SetVoidItemCoexistence("BearVoid", false);

            Assert.True(rules.ShouldBlockPassiveCorruption(artifactActive: true, "ChainLightning", "ChainLightningVoid"));
            Assert.False(rules.ShouldBlockPassiveCorruption(artifactActive: true, "Bear", "BearVoid"));
        }

        [Fact]
        public void ModdedVoidItem_RespectsDefaultCoexistForNewItems()
        {
            CoexistenceRuleEngine rules = new CoexistenceRuleEngine
            {
                DefaultCoexistForNewItems = true
            };

            // Nautilus VoidWatch (corrupts FragileDamageBonus) before explicit override
            Assert.True(rules.ShouldBlockPassiveCorruption(artifactActive: true, "FragileDamageBonus", "VoidWatch"));

            rules.DefaultCoexistForNewItems = false;
            Assert.False(rules.ShouldBlockPassiveCorruption(artifactActive: true, "FragileDamageBonus", "VoidWatch"));

            // Explicit per-item override takes precedence over default
            rules.SetVoidItemCoexistence("VoidWatch", true);
            Assert.True(rules.ShouldBlockPassiveCorruption(artifactActive: true, "FragileDamageBonus", "VoidWatch"));
        }

        [Fact]
        public void SameBaseItemTransformation_IsNeverBlocked_PreservingQualityModUpgrades()
        {
            CoexistenceRuleEngine rules = new CoexistenceRuleEngine
            {
                ActiveCorruptionMode = ActiveCorruptionBehavior.BlockAllActiveCorruption
            };
            rules.SetVoidItemCoexistence("ChainLightningVoid", true);

            // Quality mod's ExtraLifeVoid upgrades an already-void item to a higher quality tier
            // (canonical original == canonical new). Must NEVER be blocked.
            Assert.False(rules.ShouldBlockPassiveCorruption(artifactActive: true, "ChainLightningVoid", "ChainLightningVoid"));
            Assert.False(rules.ShouldBlockActiveCorruption(artifactActive: true, "ChainLightningVoid", "ChainLightningVoid"));
        }

        [Theory]
        [InlineData(ActiveCorruptionBehavior.RespectPerItemToggles, true, true)]
        [InlineData(ActiveCorruptionBehavior.RespectPerItemToggles, false, false)]
        [InlineData(ActiveCorruptionBehavior.AllowAllActiveCorruption, true, false)]
        [InlineData(ActiveCorruptionBehavior.AllowAllActiveCorruption, false, false)]
        [InlineData(ActiveCorruptionBehavior.BlockAllActiveCorruption, true, true)]
        [InlineData(ActiveCorruptionBehavior.BlockAllActiveCorruption, false, true)]
        public void ActiveCorruptionModes_WorkForLarvaAndNautilusRebirth(
            ActiveCorruptionBehavior mode,
            bool itemCoexistEnabled,
            bool expectedBlocked)
        {
            CoexistenceRuleEngine rules = new CoexistenceRuleEngine
            {
                ActiveCorruptionMode = mode
            };
            rules.SetVoidItemCoexistence("MissileVoid", itemCoexistEnabled);

            Assert.Equal(expectedBlocked, rules.ShouldBlockActiveCorruption(artifactActive: true, "Missile", "MissileVoid"));
        }

        [Fact]
        public void TougherTimesVsSaferSpaces_PreventsDoubleConsumeAndHonorsOrder()
        {
            CoexistenceRuleEngine rules = new CoexistenceRuleEngine();

            // Default: TougherTimesFirst
            Assert.False(rules.ShouldSkipTougherTimesForSaferSpaces(true, hasBearVoidReady: true, damageRejected: false, damage: 25f, bypassBlock: false));
            Assert.True(rules.ShouldPreventSaferSpacesDoubleConsume(true, damageAlreadyRejected: true));
            Assert.False(rules.ShouldPreventSaferSpacesDoubleConsume(true, damageAlreadyRejected: false));
            Assert.False(rules.ShouldPreventSaferSpacesDoubleConsume(false, damageAlreadyRejected: true));

            // SaferSpacesFirst
            rules.BearBehavior = TougherTimesSaferSpacesBehavior.SaferSpacesFirst;
            Assert.True(rules.ShouldSkipTougherTimesForSaferSpaces(true, hasBearVoidReady: true, damageRejected: false, damage: 25f, bypassBlock: false));
            Assert.False(rules.ShouldSkipTougherTimesForSaferSpaces(true, hasBearVoidReady: false, damageRejected: false, damage: 25f, bypassBlock: false));
            Assert.False(rules.ShouldSkipTougherTimesForSaferSpaces(true, hasBearVoidReady: true, damageRejected: false, damage: 0f, bypassBlock: false));
            Assert.False(rules.ShouldSkipTougherTimesForSaferSpaces(true, hasBearVoidReady: true, damageRejected: false, damage: 25f, bypassBlock: true));
        }

        [Fact]
        public void AtGVsPlasmaShrimp_EvaluatesAllModesCorrectly()
        {
            CoexistenceRuleEngine rules = new CoexistenceRuleEngine();

            // Default: BothFire
            Assert.True(rules.ShouldAllowPlasmaShrimpAfterAtG(artifactActive: true));
            Assert.False(rules.ShouldAllowPlasmaShrimpAfterAtG(artifactActive: false));
            Assert.False(rules.ShouldSkipAtGForPlasmaShrimp(true, hasPlasmaShrimp: true, attackerShield: 50f));

            // AtGOnly
            rules.MissileBehavior = AtGPlasmaShrimpBehavior.AtGOnly;
            Assert.False(rules.ShouldAllowPlasmaShrimpAfterAtG(artifactActive: true));
            Assert.False(rules.ShouldSkipAtGForPlasmaShrimp(true, hasPlasmaShrimp: true, attackerShield: 50f));

            // PlasmaShrimpOnlyWhileShielded
            rules.MissileBehavior = AtGPlasmaShrimpBehavior.PlasmaShrimpOnlyWhileShielded;
            Assert.False(rules.ShouldAllowPlasmaShrimpAfterAtG(artifactActive: true));
            Assert.True(rules.ShouldSkipAtGForPlasmaShrimp(true, hasPlasmaShrimp: true, attackerShield: 10f));
            Assert.False(rules.ShouldSkipAtGForPlasmaShrimp(true, hasPlasmaShrimp: true, attackerShield: 0f));
            Assert.False(rules.ShouldSkipAtGForPlasmaShrimp(true, hasPlasmaShrimp: false, attackerShield: 50f));
        }

        [Fact]
        public void BandsVsSingularityBand_EvaluatesAllModesCorrectly()
        {
            CoexistenceRuleEngine rules = new CoexistenceRuleEngine();

            // Default: BothFireSimultaneously
            Assert.True(rules.ShouldAllowSingularityAfterRegularBands(artifactActive: true));
            Assert.False(rules.ShouldSkipRegularBandsForSingularity(true, hasSingularityReady: true));

            // RegularFirstAlternating
            rules.BandBehavior = BandCoexistenceBehavior.RegularFirstAlternating;
            Assert.False(rules.ShouldAllowSingularityAfterRegularBands(artifactActive: true));
            Assert.False(rules.ShouldSkipRegularBandsForSingularity(true, hasSingularityReady: true));

            // SingularityFirstAlternating
            rules.BandBehavior = BandCoexistenceBehavior.SingularityFirstAlternating;
            Assert.False(rules.ShouldAllowSingularityAfterRegularBands(artifactActive: true));
            Assert.True(rules.ShouldSkipRegularBandsForSingularity(true, hasSingularityReady: true));
            Assert.False(rules.ShouldSkipRegularBandsForSingularity(true, hasSingularityReady: false));
        }

        [Fact]
        public void DiosVsPluripotentLarva_EvaluatesRevivePriorityCorrectly()
        {
            CoexistenceRuleEngine rules = new CoexistenceRuleEngine();

            // Default: DiosFirst
            Assert.False(rules.ShouldPreferLarvaOverDios(true, hasExtraLife: true, hasExtraLifeVoid: true));

            // LarvaFirst
            rules.RevivePriority = ExtraLifeRevivePriority.LarvaFirst;
            Assert.True(rules.ShouldPreferLarvaOverDios(true, hasExtraLife: true, hasExtraLifeVoid: true));
            Assert.False(rules.ShouldPreferLarvaOverDios(true, hasExtraLife: true, hasExtraLifeVoid: false));
            Assert.False(rules.ShouldPreferLarvaOverDios(true, hasExtraLife: false, hasExtraLifeVoid: true));
            Assert.False(rules.ShouldPreferLarvaOverDios(false, hasExtraLife: true, hasExtraLifeVoid: true));
        }

        [Fact]
        public void SaleStarVsPaleStar_EvaluatesAllThreeModesCorrectly()
        {
            CoexistenceRuleEngine rules = new CoexistenceRuleEngine();

            // Default: BothTrigger
            Assert.True(rules.ShouldDropSaleStarBonusAlongsidePaleStar(true, paleStarConsumedOnChest: true, chestDropCount: 2));
            Assert.False(rules.ShouldDropSaleStarBonusAlongsidePaleStar(true, paleStarConsumedOnChest: true, chestDropCount: 1));
            Assert.False(rules.ShouldDropSaleStarBonusAlongsidePaleStar(true, paleStarConsumedOnChest: false, chestDropCount: 2));
            Assert.False(rules.ShouldSkipSaleStarForPaleStar(true, hasSaleStar: true, hasPaleStar: true));
            Assert.False(rules.ShouldSkipPaleStarForSaleStar(true, saleStarTriggeredOnChest: true, hasPaleStar: true));

            // PaleStarFirst
            rules.SaleStarBehavior = SaleStarPaleStarBehavior.PaleStarFirst;
            Assert.True(rules.ShouldSkipSaleStarForPaleStar(true, hasSaleStar: true, hasPaleStar: true));
            Assert.False(rules.ShouldSkipSaleStarForPaleStar(true, hasSaleStar: true, hasPaleStar: false));
            Assert.False(rules.ShouldSkipSaleStarForPaleStar(false, hasSaleStar: true, hasPaleStar: true));
            Assert.False(rules.ShouldDropSaleStarBonusAlongsidePaleStar(true, paleStarConsumedOnChest: true, chestDropCount: 2));

            // SaleStarFirst
            rules.SaleStarBehavior = SaleStarPaleStarBehavior.SaleStarFirst;
            Assert.True(rules.ShouldSkipPaleStarForSaleStar(true, saleStarTriggeredOnChest: true, hasPaleStar: true));
            Assert.False(rules.ShouldSkipPaleStarForSaleStar(true, saleStarTriggeredOnChest: false, hasPaleStar: true));
            Assert.False(rules.ShouldSkipPaleStarForSaleStar(false, saleStarTriggeredOnChest: true, hasPaleStar: true));
            Assert.False(rules.ShouldDropSaleStarBonusAlongsidePaleStar(true, paleStarConsumedOnChest: true, chestDropCount: 2));
        }

        [Theory]
        [InlineData("Lost Seer's Lenses", "Lost Seers Lenses")]
        [InlineData("Collector's Appraisal [Void]", "Collectors Appraisal Void")]
        [InlineData("Bad=Key\tWith\nChars\"\\", "BadKeyWithChars")]
        [InlineData("   ", "Fallback")]
        public void SanitizeConfigText_RemovesBepInExForbiddenChars(string input, string expected)
        {
            Assert.Equal(expected, CoexistenceRuleEngine.SanitizeConfigText(input, "Fallback"));
        }
    }
}
