using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace ArtifactOfCoexistence.Assets
{
    internal static class AssetLoader
    {
        private const string EnabledIconResource = "ArtifactOfCoexistence.Assets.texArtifactCoexistenceEnabled.png";
        private const string DisabledIconResource = "ArtifactOfCoexistence.Assets.texArtifactCoexistenceDisabled.png";
        private const string ModIconResource = "ArtifactOfCoexistence.Assets.texModIcon.png";

        internal static Sprite ArtifactEnabledSprite { get; private set; }
        internal static Sprite ArtifactDisabledSprite { get; private set; }
        internal static Sprite ModIconSprite { get; private set; }

        internal static void Init()
        {
            ArtifactEnabledSprite = LoadEmbeddedSprite(EnabledIconResource, 128, 128);
            ArtifactDisabledSprite = LoadEmbeddedSprite(DisabledIconResource, 128, 128);
            ModIconSprite = LoadEmbeddedSprite(ModIconResource, 256, 256);
        }

        private static Sprite LoadEmbeddedSprite(string resourceName, int fallbackWidth, int fallbackHeight)
        {
            try
            {
                Assembly assembly = Assembly.GetExecutingAssembly();
                using Stream stream = assembly.GetManifestResourceStream(resourceName);
                if (stream == null)
                {
                    Log.Warning($"Embedded sprite resource not found: {resourceName}");
                    return CreateFallbackSprite(fallbackWidth, fallbackHeight);
                }

                byte[] bytes = new byte[stream.Length];
                int offset = 0;
                while (offset < bytes.Length)
                {
                    int read = stream.Read(bytes, offset, bytes.Length - offset);
                    if (read <= 0)
                        break;
                    offset += read;
                }

                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = resourceName
                };

                if (!ImageConversion.LoadImage(tex, bytes, markNonReadable: false))
                {
                    Log.Warning($"Failed to decode embedded PNG resource: {resourceName}");
                    UnityEngine.Object.Destroy(tex);
                    return CreateFallbackSprite(fallbackWidth, fallbackHeight);
                }

                tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);

                Sprite sprite = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f),
                    100f);
                sprite.name = resourceName;
                return sprite;
            }
            catch (Exception ex)
            {
                Log.Error($"Exception loading embedded sprite {resourceName}: {ex}");
                return CreateFallbackSprite(fallbackWidth, fallbackHeight);
            }
        }

        private static Sprite CreateFallbackSprite(int width, int height)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[width * height];
            Color fill = new Color(0.6f, 0.3f, 0.85f, 1f);
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = fill;
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
