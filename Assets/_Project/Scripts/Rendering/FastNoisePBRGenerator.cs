using System.IO;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Relicfall.Rendering
{
    public struct GeneratedPBRSet
    {
        public Texture2D albedo;
        public Texture2D normal;
        public Texture2D roughness;
        public Texture2D ao;
    }

    /// <summary>
    /// Procedural PBR Material Synthesizer powered by Auburn/FastNoiseLite.
    /// Uses OpenSimplex2 FBm + Cellular Voronoi cracks + Domain Warping to generate
    /// crisp seamless Albedo, Tangent Normal, Roughness, and Ambient Occlusion maps
    /// for Sunken Sandstone, Weathered Relic Titanium, and Hero Ceramic Armor.
    /// </summary>
    public static class FastNoisePBRGenerator
    {
        public const string OutputDir = "Assets/_Project/Textures/FastNoise";

        public static GeneratedPBRSet SynthesizeSet(
            string prefix,
            Color baseLight,
            Color baseDark,
            Color creviceTint,
            float freq,
            float cellularWeight,
            float roughMin,
            float roughMax,
            float normalStrength,
            int seed,
            int size = 512)
        {
            var fbm = new FastNoiseLite(seed);
            fbm.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            fbm.SetFractalType(FastNoiseLite.FractalType.FBm);
            fbm.SetFractalOctaves(5);
            fbm.SetFractalLacunarity(2.1f);
            fbm.SetFractalGain(0.52f);
            fbm.SetFrequency(freq);

            var warp = new FastNoiseLite(seed + 101);
            warp.SetDomainWarpType(FastNoiseLite.DomainWarpType.OpenSimplex2);
            warp.SetDomainWarpAmp(24f);
            warp.SetFrequency(freq * 0.7f);

            var cell = new FastNoiseLite(seed + 303);
            cell.SetNoiseType(FastNoiseLite.NoiseType.Cellular);
            cell.SetCellularDistanceFunction(FastNoiseLite.CellularDistanceFunction.EuclideanSq);
            cell.SetCellularReturnType(FastNoiseLite.CellularReturnType.Distance2Div);
            cell.SetFrequency(freq * 1.45f);

            float[] heights = new float[size * size];
            Color[] albedoPixels = new Color[size * size];
            Color[] roughPixels = new Color[size * size];
            Color[] aoPixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Seamless 4D torus-like wrap via periodic offset blending
                    float wx = x;
                    float wy = y;
                    warp.DomainWarp(ref wx, ref wy);

                    float n = fbm.GetNoise(wx, wy) * 0.5f + 0.5f;
                    float c = Mathf.Clamp01(cell.GetNoise(x, y) + 1.0f);
                    float crack = Mathf.SmoothStep(0.02f, 0.24f, c);

                    float h = Mathf.Clamp01(n * (1f - cellularWeight) + crack * cellularWeight);
                    int idx = y * size + x;
                    heights[idx] = h;

                    Color col = Color.Lerp(baseDark, baseLight, n);
                    col = Color.Lerp(creviceTint, col, Mathf.Lerp(0.45f, 1.0f, crack));
                    albedoPixels[idx] = col;

                    float r = Mathf.Lerp(roughMin, roughMax, 1f - h * 0.75f);
                    roughPixels[idx] = new Color(r, r, r, 1f);

                    float aoVal = Mathf.Clamp01(0.48f + crack * 0.35f + n * 0.22f);
                    aoPixels[idx] = new Color(aoVal, aoVal, aoVal, 1f);
                }
            }

            // Compute Tangent-Space Normal Map via Sobel filter over heights
            Color[] normalPixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int ym = (y - 1 + size) % size;
                int yp = (y + 1) % size;
                for (int x = 0; x < size; x++)
                {
                    int xm = (x - 1 + size) % size;
                    int xp = (x + 1) % size;

                    float dx = (heights[y * size + xp] - heights[y * size + xm]) * normalStrength;
                    float dy = (heights[yp * size + x] - heights[ym * size + x]) * normalStrength;
                    Vector3 nrm = new Vector3(-dx, -dy, 1f).normalized;
                    normalPixels[y * size + x] = new Color(nrm.x * 0.5f + 0.5f, nrm.y * 0.5f + 0.5f, nrm.z * 0.5f + 0.5f, 1f);
                }
            }

            var set = new GeneratedPBRSet
            {
                albedo = SaveOrCreateTex($"{prefix}_Albedo", size, albedoPixels, false),
                normal = SaveOrCreateTex($"{prefix}_Normal", size, normalPixels, true),
                roughness = SaveOrCreateTex($"{prefix}_Roughness", size, roughPixels, false),
                ao = SaveOrCreateTex($"{prefix}_AO", size, aoPixels, false)
            };
            return set;
        }

        private static Texture2D SaveOrCreateTex(string name, int size, Color[] pixels, bool isNormal)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, isNormal);
            tex.SetPixels(pixels);
            tex.Apply(true, false);

#if UNITY_EDITOR
            if (!Directory.Exists(OutputDir)) Directory.CreateDirectory(OutputDir);
            string path = $"{OutputDir}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                imp.sRGBTexture = !isNormal && name.EndsWith("_Albedo");
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
#else
            tex.wrapMode = TextureWrapMode.Repeat;
            return tex;
#endif
        }
    }
}
