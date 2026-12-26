using ArtifactOfCoexistence.Artifact;
using ArtifactOfCoexistence.Assets;
using ArtifactOfCoexistence.Compat;
using ArtifactOfCoexistence.Config;
using ArtifactOfCoexistence.Hooks;
using BepInEx;
using R2API;
using R2API.ContentManagement;
using R2API.Utils;
using RoR2;

namespace ArtifactOfCoexistence
{
    [BepInDependency(R2APIContentManager.PluginGUID, BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency(LanguageAPI.PluginGUID, BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency(RiskOfOptionsCompat.PluginGUID, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(QualityCompat.PluginGUID, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(NautilusCompat.PluginGUID, BepInDependency.DependencyFlags.SoftDependency)]
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.EveryoneNeedSameModVersion)]
    [BepInPlugin(PluginGUID, PluginName, PluginVersion)]
    public sealed class ArtifactOfCoexistencePlugin : BaseUnityPlugin
    {
        public const string PluginAuthor = "BlastFurnace1290";
        public const string PluginName = "ArtifactOfCoexistence";
        public const string DisplayName = "Artifact of Coexistence";
        public const string PluginGUID = "com." + PluginAuthor + "." + PluginName;
        public const string PluginVersion = "1.0.0";

        public static ArtifactOfCoexistencePlugin Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            Log.Init(Logger);

            AssetLoader.Init();
            CoexistenceArtifact.Init();

            QualityCompat.Init();
            NautilusCompat.Init();
            CoexistenceConfig.Init(Config);

            CorruptionHooks.Init();
            CornerCaseHooks.Init();

            // Discover all vanilla + modded void items once every SystemInitializer
            // (ItemCatalog, ContagiousItemManager, QualityCatalog, Language, Nautilus, Starstorm2)
            // has finished loading.
            RoR2Application.onLoad += OnGameLoadFinished;

            Log.Info($"{DisplayName} v{PluginVersion} initialized.");
        }

        private void OnGameLoadFinished()
        {
            CoexistenceConfig.DiscoverAndRegisterVoidItems();
        }

        private void OnDestroy()
        {
            RoR2Application.onLoad -= OnGameLoadFinished;
            CornerCaseHooks.Dispose();
            CorruptionHooks.Dispose();
            NautilusCompat.Dispose();
        }
    }
}
