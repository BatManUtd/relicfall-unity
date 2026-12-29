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
        public Texture2D metallicSmoothness;
        public Texture2D ao;
    }

    /// <summary>
    /// Procedural PBR Material Synthesizer powered by Auburn/FastNoiseLite.
    /// Uses OpenSimplex2 FBm + Cellular Voronoi cracks + Domain Warping to generate
    /// crisp seamless Albedo, Tangent Normal, Roughness, URP MetallicGlossMap (R=Metallic, A=Smoothness),
    /// Ambient Occlusion, and Voronoi Water Caustics textures.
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
            int size = 512,
            float metallicBase = 0.15f)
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
            Color[] metSmoothPixels = new Color[size * size];
            Color[] aoPixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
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

                    float r = Mathf.Clamp01(Mathf.Lerp(roughMin, roughMax, 1f - h * 0.75f));
                    roughPixels[idx] = new Color(r, r, r, 1f);

                    float met = Mathf.Clamp01(metallicBase * Mathf.Lerp(0.4f, 1.15f, crack));
                    float smoothness = Mathf.Clamp01(1f - r);
                    metSmoothPixels[idx] = new Color(met, 0f, 0f, smoothness);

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
                albedo = SaveOrCreateTex($"{prefix}_Albedo", size, albedoPixels, false, true),
                normal = SaveOrCreateTex($"{prefix}_Normal", size, normalPixels, true, false),
                roughness = SaveOrCreateTex($"{prefix}_Roughness", size, roughPixels, false, false),
                metallicSmoothness = SaveOrCreateTex($"{prefix}_MetallicSmoothness", size, metSmoothPixels, false, false),
                ao = SaveOrCreateTex($"{prefix}_AO", size, aoPixels, false, false)
            };
            return set;
        }

        public static Texture2D SynthesizeCausticsTexture(string name = "FN_WaterCaustics", int size = 512, int seed = 707)
        {
            var cellA = new FastNoiseLite(seed);
            cellA.SetNoiseType(FastNoiseLite.NoiseType.Cellular);
            cellA.SetCellularDistanceFunction(FastNoiseLite.CellularDistanceFunction.Euclidean);
            cellA.SetCellularReturnType(FastNoiseLite.CellularReturnType.Distance2Sub);
            cellA.SetFrequency(0.032f);

            var cellB = new FastNoiseLite(seed + 41);
            cellB.SetNoiseType(FastNoiseLite.NoiseType.Cellular);
            cellB.SetCellularDistanceFunction(FastNoiseLite.CellularDistanceFunction.Euclidean);
            cellB.SetCellularReturnType(FastNoiseLite.CellularReturnType.Distance2Sub);
            cellB.SetFrequency(0.052f);

            var warp = new FastNoiseLite(seed + 99);
            warp.SetDomainWarpType(FastNoiseLite.DomainWarpType.OpenSimplex2);
            warp.SetDomainWarpAmp(18f);
            warp.SetFrequency(0.02f);

            Color[] pixels = new Color[size * size];
            Color deepTeal = new Color(0.05f, 0.24f, 0.34f, 1f);
            Color shallowCyan = new Color(0.14f, 0.62f, 0.72f, 1f);
            Color causticBright = new Color(0.58f, 0.98f, 1.0f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float wx = x;
                    float wy = y;
                    warp.DomainWarp(ref wx, ref wy);

                    float d1 = Mathf.Clamp01(cellA.GetNoise(wx, wy) + 1f);
                    float d2 = Mathf.Clamp01(cellB.GetNoise(wx * 1.15f + 17f, wy * 1.15f - 11f) + 1f);

                    // Ridge caustics where Voronoi edges pinch near zero
                    float web1 = Mathf.Pow(1f - Mathf.SmoothStep(0.0f, 0.22f, d1), 2.2f);
                    float web2 = Mathf.Pow(1f - Mathf.SmoothStep(0.0f, 0.20f, d2), 2.4f);
                    float caustic = Mathf.Clamp01(web1 * 0.75f + web2 * 0.55f);

                    Color baseCol = Color.Lerp(deepTeal, shallowCyan, Mathf.Clamp01(d1 * 0.7f));
                    pixels[y * size + x] = Color.Lerp(baseCol, causticBright, caustic);
                }
            }

            return SaveOrCreateTex(name, size, pixels, false, true);
        }

        private static Texture2D SaveOrCreateTex(string name, int size, Color[] pixels, bool isNormal, bool isSrgb)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, !isSrgb);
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
                imp.sRGBTexture = isSrgb;
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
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
