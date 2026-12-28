using UnityEngine;
using UnityEngine.Rendering;

namespace Relicfall.Rendering
{
    /// <summary>
    /// High-Performance GPU Instancing Renderer for Mobile & Tablets.
    /// Draws hundreds of sculpted Blender canyon boulders, monoliths, and crystal clusters
    /// in a SINGLE GPU draw call via Graphics.RenderMeshInstanced.
    /// </summary>
    public sealed class InstancedPropRenderer : MonoBehaviour
    {
        [SerializeField] private Mesh propMesh;
        [SerializeField] private Material instancedMaterial;
        [SerializeField] private int instanceCount = 120;
        [SerializeField] private float innerRadius = 18f;
        [SerializeField] private float outerRadius = 46f;
        [SerializeField] private int deterministicSeed = 42;

        private Matrix4x4[] _matrices;
        private RenderParams _renderParams;

        private void Start()
        {
            if (propMesh == null || instancedMaterial == null) return;
            instancedMaterial.enableInstancing = true;

            var rng = new System.Random(deterministicSeed);
            _matrices = new Matrix4x4[instanceCount];
            for (int i = 0; i < instanceCount; i++)
            {
                float ang = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                float dist = Mathf.Lerp(innerRadius, outerRadius, (float)rng.NextDouble());
                float scale = Mathf.Lerp(0.65f, 2.25f, (float)rng.NextDouble());
                Vector3 pos = new(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                Quaternion rot = Quaternion.Euler(
                    (float)(rng.NextDouble() * 14 - 7),
                    (float)(rng.NextDouble() * 360),
                    (float)(rng.NextDouble() * 14 - 7)
                );
                _matrices[i] = Matrix4x4.TRS(pos, rot, Vector3.one * scale);
            }

            _renderParams = new RenderParams(instancedMaterial)
            {
                shadowCastingMode = ShadowCastingMode.On,
                receiveShadows = true,
                worldBounds = new Bounds(Vector3.zero, Vector3.one * (outerRadius * 2.5f))
            };
        }

        private void Update()
        {
            if (propMesh == null || instancedMaterial == null || _matrices == null) return;
            Graphics.RenderMeshInstanced(_renderParams, propMesh, 0, _matrices, _matrices.Length);
        }
    }
}
