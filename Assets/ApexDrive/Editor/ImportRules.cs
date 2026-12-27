using System.IO;
using UnityEditor;
using UnityEngine;

namespace ApexDrive.Build
{
    /// <summary>How pictures and sounds of the game are packed for a phone. Goes by their names, so nothing has to be set by hand.</summary>
    public sealed class ImportRules : AssetPostprocessor
    {
        const string Home = "Assets/ApexDrive/";
        public override uint GetVersion() => 6;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Home + "Textures/")) return; var n = Path.GetFileNameWithoutExtension(assetPath); var t = (TextureImporter)assetImporter; var s = new TextureImporterSettings(); t.ReadTextureSettings(s);
            bool data = n == "waves" || n.StartsWith("asphalt_") || n.EndsWith("_info") || n == "rivals_n" || n == "plants" || n == "net" || n == "weave" || n == "far_edge" || n == "sf_shape" || n == "sf_light", sf = n == "sf_day" || n == "sf_shape" || n == "sf_ground" || n == "sf_things" || n == "sf_trees", tower = sf || n == "town_day" || n == "town_night" || n == "ground", sky = n.StartsWith("sky_"), hold = sky || n.StartsWith("far_") || n == "asphalt_marks" || n == "plants" || n == "fx" || n == "city_map" || n == "road_cars" || n == "sf_light" || n == "sf_trees";
            s.textureType = TextureImporterType.Default; s.textureShape = tower ? TextureImporterShape.Texture2DArray : TextureImporterShape.Texture2D; if (tower) { s.flipbookColumns = !sf || n == "sf_trees" ? 1 : n == "sf_ground" ? 4 : 8; s.flipbookRows = n == "sf_trees" || n == "sf_ground" ? 3 : n == "sf_things" ? 4 : sf || n == "ground" ? 8 : 16; }
            s.sRGBTexture = !data; s.npotScale = TextureImporterNPOTScale.None; s.readable = false; s.mipmapEnabled = !sky; s.mipmapFilter = n == "net" || n == "plants" || n == "lace" || n == "sf_trees" ? TextureImporterMipFilter.KaiserFilter : TextureImporterMipFilter.BoxFilter; s.filterMode = sky ? FilterMode.Bilinear : FilterMode.Trilinear;
            s.aniso = sky || n == "fx" || n == "plants" ? 1 : n.StartsWith("asphalt_") || n == "ground" || n == "sf_ground" ? 8 : n.StartsWith("car_") ? 6 : 4; s.wrapMode = hold ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; if (n.StartsWith("far_") || sky) { s.wrapModeU = TextureWrapMode.Mirror; s.wrapModeV = TextureWrapMode.Clamp; }
            bool alpha = n == "sf_trees" || n == "road_cars" || n == "town_day" || n == "crowd" || n == "lace" || n == "plants"; s.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None; s.alphaIsTransparency = n == "crowd" || n == "lace"; if (n == "plants" || n == "crowd" || n == "lace" || n == "sf_trees") { s.mipMapsPreserveCoverage = true; s.alphaTestReferenceValue = .45f; }
            int most = 8192; t.SetTextureSettings(s); t.maxTextureSize = most;
            var a = t.GetPlatformTextureSettings("Android"); a.overridden = true; a.maxTextureSize = most; a.compressionQuality = 50; a.format = n.EndsWith("_info") || n == "rivals_n" || n == "waves" || n.StartsWith("asphalt_") || sky ? TextureImporterFormat.ASTC_4x4 : n.StartsWith("car_") || n == "rivals" || n == "trackside" || n == "road_cars" ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6; t.SetPlatformTextureSettings(a);
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Home + "Audio/")) return; var n = Path.GetFileNameWithoutExtension(assetPath); var a = (AudioImporter)assetImporter; a.forceToMono = true; a.loadInBackground = false; var s = a.defaultSampleSettings; s.loadType = AudioClipLoadType.DecompressOnLoad; s.preloadAudioData = true; s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            // Loops stay as they are: packing puts a click at their seam.
            s.compressionFormat = n.StartsWith("engine_") || n.StartsWith("loop_") ? AudioCompressionFormat.PCM : AudioCompressionFormat.ADPCM; a.defaultSampleSettings = s;
        }
    }
}
