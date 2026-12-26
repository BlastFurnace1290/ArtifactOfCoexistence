using ArtifactOfCoexistence.Assets;
using R2API;
using RoR2;
using UnityEngine;

namespace ArtifactOfCoexistence.Artifact
{
    public static class CoexistenceArtifact
    {
        public const string ArtifactCachedName = "Coexistence";
        public const string NameToken = "ARTIFACT_COEXISTENCE_NAME";
        public const string DescriptionToken = "ARTIFACT_COEXISTENCE_DESCRIPTION";

        public static ArtifactDef ArtifactDef { get; private set; }

        public static bool IsActive =>
            ArtifactDef != null &&
            RunArtifactManager.instance != null &&
            RunArtifactManager.instance.IsArtifactEnabled(ArtifactDef);

        internal static void Init()
        {
            LanguageAPI.Add(NameToken, "Artifact of Coexistence");
            LanguageAPI.Add(
                DescriptionToken,
                "Void items no longer corrupt their uncorrupted counterparts, allowing both to function side-by-side.");

            ArtifactDef = ScriptableObject.CreateInstance<ArtifactDef>();
            ArtifactDef.cachedName = ArtifactCachedName;
            ArtifactDef.nameToken = NameToken;
            ArtifactDef.descriptionToken = DescriptionToken;
#pragma warning disable CS0618 // Runtime-loaded embedded sprites have no Addressables GUID; legacy sprite fields are still used by modded ArtifactDefs (e.g. Starstorm2).
            ArtifactDef.smallIconSelectedSprite = AssetLoader.ArtifactEnabledSprite;
            ArtifactDef.smallIconDeselectedSprite = AssetLoader.ArtifactDisabledSprite;
#pragma warning restore CS0618
            ArtifactDef.unlockableDef = null;
            ArtifactDef.requiredExpansion = null;

            if (!ContentAddition.AddArtifactDef(ArtifactDef))
            {
                Log.Error("Failed to register Artifact of Coexistence via R2API.ContentAddition.");
                return;
            }

            Log.Info("Registered Artifact of Coexistence.");
        }
    }
}
