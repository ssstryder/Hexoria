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

        public override uint GetVersion() => 1;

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
            settings.quality = 0.6f;
            importer.defaultSampleSettings = settings;
        }

        private void OnPreprocessTexture()
        {
            var importer = (TextureImporter)assetImporter;
            if (assetPath.StartsWith(Cards))
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.mipmapEnabled = true; // the same picture is shown small in a hand and large in a dialog
                importer.filterMode = FilterMode.Trilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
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
