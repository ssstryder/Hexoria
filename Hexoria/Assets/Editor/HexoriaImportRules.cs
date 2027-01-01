using UnityEditor;
using UnityEngine;

namespace Hexoria.Editor
{
    /// <summary>Import settings for everything the Blender pipeline and the audio script export, so re-exports never need manual clicks.</summary>
    internal sealed class HexoriaImportRules : AssetPostprocessor
    {
        private const string Models = "Assets/Art/Models/";
        private const string Cards = "Assets/Art/Cards/";
        private const string Palette = "Assets/Art/Textures/TEX_HexoriaPalette.png";

        // Players on the Web download everything before the first match, so that version gets lighter copies.
        private const string Web = "WebGL";
        private const float WebMusicQuality = 0.4f;
        private const int WebCardSize = 512; // a card in the hand is at most 408 pixels tall, also on a sharp screen
        private static readonly string[] ShownLarge = { "Levy", "Windfall", "Landmark", "Back" }; // these pictures have more detail to lose

        public override uint GetVersion() => 3;

        private bool ForWeb => context.selectedBuildTarget == BuildTarget.WebGL;

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Models)) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None; // no normal maps in this art style
            importer.materialImportMode = ModelImporterMaterialImportMode.None; // prefabs assign the shared material
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.isReadable = false;
        }

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Audio/")) return;
            var importer = (AudioImporter)assetImporter;
            bool effect = assetPath.StartsWith("Assets/Audio/SFX/");
            importer.forceToMono = effect;
            importer.loadInBackground = !effect;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            // Effects must start at once, so they wait in memory. Long pieces are read from disk while they play.
            settings.loadType = effect ? AudioClipLoadType.DecompressOnLoad : AudioClipLoadType.Streaming;
            settings.compressionFormat = effect ? AudioCompressionFormat.ADPCM : AudioCompressionFormat.Vorbis;
            settings.quality = ForWeb && !effect ? WebMusicQuality : 0.6f; // the Web platform takes no settings of its own for sound
            importer.defaultSampleSettings = settings;
        }

        private void OnPreprocessTexture()
        {
            var importer = (TextureImporter)assetImporter;
            if (assetPath.StartsWith(Cards))
            {
                // The Web only compresses pictures with small copies when both sides are powers of two. The card stretches them back.
                importer.npotScale = ForWeb ? TextureImporterNPOTScale.ToNearest : TextureImporterNPOTScale.None;
                importer.mipmapEnabled = true; // the same picture is shown small in a hand and large in a dialog
                importer.filterMode = FilterMode.Trilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                // Without naming the format, the Web gets these pictures uncompressed.
                if (!assetPath.StartsWith(Cards + "CARD_")) return;
                bool large = System.Array.Exists(ShownLarge, name => assetPath.StartsWith(Cards + "CARD_" + name));
                importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                {
                    name = Web, overridden = true, maxTextureSize = large ? 1024 : WebCardSize, format = TextureImporterFormat.BC7,
                    compressionQuality = (int)TextureCompressionQuality.Best
                });
                return;
            }
            if (assetPath != Palette) return;
            importer.mipmapEnabled = false; // mips would blend neighbouring palette columns
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.sRGBTexture = true;
        }
    }
}
