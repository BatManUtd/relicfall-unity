using UnityEngine;

namespace Relicfall.Data
{
    [CreateAssetMenu(fileName = "BiomeConfig", menuName = "RELICFALL/Biome Config")]
    public sealed class BiomeConfigSO : ScriptableObject
    {
        public BiomeId biomeId;
        public string displayName;
        public string sectorCode;
        [TextArea] public string description;
        public string environmentalHazard;
        public Vector2 mapNormalizedCoords;

        [Header("URP Atmosphere & Lighting")]
        public Material skyboxMaterial;
        public Color fogColor = new(0.79f, 0.51f, 0.33f);
        public float fogDensity = 0.014f;
        public Color sunColor = new(1f, 0.84f, 0.6f);
        public float sunIntensity = 2.6f;
        public Color energyAccentColor = new(0.21f, 0.89f, 0.97f);
    }
}
