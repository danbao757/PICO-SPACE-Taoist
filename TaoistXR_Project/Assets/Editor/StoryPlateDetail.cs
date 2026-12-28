using System;
using UnityEditor;
using UnityEngine;

// Rebuild the held frames from their original PNGs at import. Both the hemisphere
// and the UV-matched props then sample the same plate. No runtime texture copies.
internal sealed class StoryPlateDetail : AssetPostprocessor
{
    public override uint GetVersion() => 2;

    const string Art = "Assets/Art/StoryRuntime/";
    const string Duel = "Assets/Art/PICO_Story_180/Level2_Duel/Anchors/";
    // Reserve the smaller ASTC block for the backgrounds held during interaction.
    static bool Hero(string path) => path == Art + "HallArrival_Poster.png" ||
        path == Art + "HallArrival_Tail.png" || path == Art + "C03_Tail.png" ||
        path == Art + "C04_C07_Tail.png" ||
        path == Duel + "D01_TailFrame.png" || path == Duel + "D02_TailFrame.png" ||
        path == Duel + "D03_TailFrame.png" ||
        path == Art + "E01_E02_Tail.png" || path == Art + "E06_E08_Poster.png" ||
        path == Art + "E19_E21_Tail.png";

    static bool OtherPlate(string path) => path is
        "Assets/Resources/StoryProps/HallLanding.png" or
        Art + "C01_C02_Poster.png" or Art + "C01_C02_Tail.png" or Art + "C09_C11_Tail.png" or
        Duel + "D00a_TailFrame.png" or Duel + "D00b_TailFrame.png" or Duel + "D04_TailFrame.png" or
        Art + "E06_E08_Tail.png" or Art + "E09_E10_Tail.png" or Art + "E11_E12_Tail.png" or
        Art + "E13_E15_Tail.png" or Art + "E16_E18_Tail.png" or
        Art + "F01_F03_Poster.png" or Art + "F01_F03_Tail.png" or Art + "F04_Tail.png";

    void OnPreprocessTexture()
    {
        bool hero = Hero(assetPath);
        if (!hero && !OtherPlate(assetPath)) return;
        var importer = (TextureImporter)assetImporter;
        importer.mipmapEnabled = false;
        if (!hero) return;
        var android = importer.GetPlatformTextureSettings("Android");
        android.overridden = true;
        android.maxTextureSize = 4096;
        android.format = TextureImporterFormat.ASTC_4x4;
        importer.SetPlatformTextureSettings(android);
    }

    void OnPostprocessTexture(Texture2D plate)
    {
        if (!Hero(assetPath) && !OtherPlate(assetPath)) return;
        bool courtyard = assetPath == Art + "F04_Tail.png" && plate.width == 1440;
        if ((!courtyard && plate.width != 4096) || plate.height != plate.width || plate.mipmapCount != 1) return;
        var pixels = plate.GetPixels32(0);
        Restore(pixels, plate.width, plate.height, courtyard);
        plate.SetPixels32(pixels, 0);
        Debug.Log($"[HD] Restored {plate.width} plate {assetPath}");
    }

    // Work in the source's perceptual colour space. Lift narrow edges and
    // broader facial/stone relief separately, without boosting single-pixel noise.
    // One summed-area table gives constant-cost windows at all three scales.
    static int Luma(Color32 c) => (54 * c.r + 183 * c.g + 19 * c.b + 128) >> 8;
    static byte Channel(int v) => (byte)Math.Min(255, Math.Max(0, v));

    static void Restore(Color32[] pixels, int w, int h, bool courtyard)
    {
        int stride = w + 1;
        // Even a completely white 4096-square image fits within uint.
        var sums = new uint[stride * (h + 1)];
        for (int y = 0; y < h; y++)
        {
            uint row = 0;
            for (int x = 0; x < w; x++)
            {
                row += (uint)Luma(pixels[y*w + x]);
                int index = (y+1)*stride + x+1;
                sums[index] = sums[index-stride] + row;
            }
        }
        float Mean(int x, int y, int r)
        {
            int a = Math.Max(0, x-r), b = Math.Min(w, x+r+1);
            int c = Math.Max(0, y-r), d = Math.Min(h, y+r+1);
            uint bottom = sums[d*stride+b] - sums[d*stride+a];
            uint top = sums[c*stride+b] - sums[c*stride+a];
            return (bottom-top) / (float)((d-c)*(b-a));
        }
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int i = y*w + x;
            Color32 p = pixels[i];
            int level = Luma(p);
            float fine = Mean(x,y,1), shape = Mean(x,y,courtyard ? 2 : 3), local = Mean(x,y,courtyard ? 4 : 10);
            float detail = (level-fine)*.83f + (fine-shape)*.68f + (shape-local)*.28f;
            if (courtyard) detail *= .60f;
            // Suppress noise on flat walls, roll off halos at hard edges and lamps.
            float strength = Math.Min(1f, (Math.Abs(fine-shape)+Math.Abs(shape-local))*.45f);
            float limit = Math.Min(15f, Math.Min(level, 255-level)*.27f);
            if (limit < .5f) continue;
            int shift = (int)Math.Round(strength * detail * limit / (limit + Math.Abs(detail)));
            if (shift == 0) continue;
            pixels[i] = new Color32(Channel(p.r + shift), Channel(p.g + shift), Channel(p.b + shift), p.a);
        }
    }
}
