using System.IO;
using UnityEditor;
using UnityEngine;

namespace ApexDrive.Build
{
    /// <summary>How pictures and sounds of the game are packed for a phone. Goes by their names, so nothing has to be set by hand.</summary>
    public sealed class ImportRules : AssetPostprocessor
    {
        const string Home = "Assets/ApexDrive/";
        public override uint GetVersion() => 14;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Home + "Textures/")) return; var n = Path.GetFileNameWithoutExtension(assetPath); var t = (TextureImporter)assetImporter; var s = new TextureImporterSettings(); t.ReadTextureSettings(s);
            bool data = n == "waves" || n == "blades" || n.StartsWith("asphalt_") || n.EndsWith("_info") || n.EndsWith("_n") || n == "plants" || n == "net" || n == "weave" || n == "far_edge" || n.StartsWith("sky_"), tower = n == "town_day" || n == "town_night" || n == "ground" || n == "ground_n", sky = n.StartsWith("sky_"), around = n.StartsWith("around_"), hold = sky || n.StartsWith("far_") || n == "asphalt_marks" || n == "plants" || n == "fx" || n.StartsWith("open_");
            s.textureType = TextureImporterType.Default; s.textureShape = tower ? TextureImporterShape.Texture2DArray : TextureImporterShape.Texture2D; if (tower) { s.flipbookColumns = 1; s.flipbookRows = n.StartsWith("ground") ? 10 : 16; }
            s.sRGBTexture = !data; s.npotScale = TextureImporterNPOTScale.None; s.readable = false; s.mipmapEnabled = !sky; s.mipmapFilter = n == "net" || n == "blades" || n == "plants" || n == "lace" ? TextureImporterMipFilter.KaiserFilter : TextureImporterMipFilter.BoxFilter; s.filterMode = sky ? FilterMode.Bilinear : FilterMode.Trilinear;
            s.aniso = sky || around || n == "fx" || n == "plants" || n == "blades" ? 1 : n == "asphalt_wide" || n == "asphalt_marks" ? 6 : n.StartsWith("asphalt_") || n == "ground_n" ? 3 : n == "trackside_n" ? 2 : n == "highway" || n == "livery" ? 6 : n.StartsWith("car_") || n.StartsWith("w17_") ? 6 : 4; s.wrapMode = hold ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; if (n.StartsWith("far_") || sky) { s.wrapModeU = TextureWrapMode.Mirror; s.wrapModeV = TextureWrapMode.Clamp; } if (n == "blades") { s.wrapModeU = TextureWrapMode.Repeat; s.wrapModeV = TextureWrapMode.Clamp; }
            bool alpha = around || n.StartsWith("people_") || n == "asphalt_grain" || n == "asphalt_streaks" || n == "trackside_n" || n == "highway_n" || n == "town_day" || n == "crowd" || n == "lace" || n == "plants" || n == "blades"; s.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None; s.alphaIsTransparency = n == "crowd" || n == "lace"; if (n == "plants" || n == "blades" || n == "crowd" || n == "lace" || n.StartsWith("people_")) { s.mipMapsPreserveCoverage = true; s.alphaTestReferenceValue = .45f; }
            int most = 8192; t.SetTextureSettings(s); t.maxTextureSize = most;
            var a = t.GetPlatformTextureSettings("Android"); a.overridden = true; a.maxTextureSize = most; a.compressionQuality = 50; a.format = n.EndsWith("_info") || n == "rivals_n" || n == "waves" || n.StartsWith("asphalt_") || sky ? TextureImporterFormat.ASTC_4x4 : n.StartsWith("car_") || n.StartsWith("w17_") || n == "rivals" || n.StartsWith("trackside") || n == "highway" || n == "traffic" || n == "livery" || n == "ground_n" ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6; t.SetPlatformTextureSettings(a);
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Home + "Audio/")) return; var n = Path.GetFileNameWithoutExtension(assetPath); var a = (AudioImporter)assetImporter; a.forceToMono = true; a.loadInBackground = false; var s = a.defaultSampleSettings; s.loadType = AudioClipLoadType.DecompressOnLoad; s.preloadAudioData = true; s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            // Music: in stereo, packed, and only read when it is played.
            if (n.StartsWith("music_")) { a.forceToMono = false; a.loadInBackground = true; s.loadType = AudioClipLoadType.CompressedInMemory; s.preloadAudioData = false; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = .6f; a.defaultSampleSettings = s; return; }
            // Loops stay as they are: packing puts a click at their seam.
            s.compressionFormat = n.StartsWith("engine_") || n.StartsWith("loop_") ? AudioCompressionFormat.PCM : AudioCompressionFormat.ADPCM; a.defaultSampleSettings = s;
        }
    }
}
