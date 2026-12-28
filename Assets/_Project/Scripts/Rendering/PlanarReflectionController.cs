using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Relicfall.Rendering
{
    /// <summary>
    /// Real-Time Planar Reflection Controller for Glass Salt Flats & Canyon Oasis Water.
    /// Renders a mirrored oblique-clipped URP reflection camera into _PlanarReflectionTex
    /// consumed by Relicfall/PlanarWaterCaustics.
    /// </summary>
    [ExecuteAlways]
    public sealed class PlanarReflectionController : MonoBehaviour
    {
        private static readonly int PlanarReflectionTexId = Shader.PropertyToID("_PlanarReflectionTex");

        [SerializeField] private int textureResolution = 512;
        [SerializeField] private float clipPlaneOffset = 0.05f;
        [SerializeField] private LayerMask reflectLayers = ~0;

        private Camera _reflectionCamera;
        private RenderTexture _reflectionRT;

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            if (_reflectionRT != null)
            {
                _reflectionRT.Release();
                DestroyImmediate(_reflectionRT);
                _reflectionRT = null;
            }
            if (_reflectionCamera != null)
            {
                DestroyImmediate(_reflectionCamera.gameObject);
                _reflectionCamera = null;
            }
        }

        private void EnsureResources()
        {
            if (_reflectionRT == null)
            {
                _reflectionRT = new RenderTexture(textureResolution, textureResolution, 16, RenderTextureFormat.DefaultHDR)
                {
                    name = "Relicfall_PlanarReflectionRT",
                    useMipMap = false
                };
            }
            if (_reflectionCamera == null)
            {
                var go = new GameObject("Relicfall_PlanarReflectionCam") { hideFlags = HideFlags.HideAndDontSave };
                _reflectionCamera = go.AddComponent<Camera>();
                _reflectionCamera.enabled = false;
                _reflectionCamera.cullingMask = reflectLayers;
            }
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera mainCam)
        {
            if (mainCam.cameraType != CameraType.Game && mainCam.cameraType != CameraType.SceneView) return;
            if (mainCam == _reflectionCamera) return;

            EnsureResources();

            Vector3 planePos = transform.position;
            Vector3 planeNormal = transform.up;
            float d = -Vector3.Dot(planeNormal, planePos) - clipPlaneOffset;
            Vector4 reflectionPlane = new(planeNormal.x, planeNormal.y, planeNormal.z, d);

            Matrix4x4 reflection = CalculateReflectionMatrix(reflectionPlane);
            _reflectionCamera.CopyFrom(mainCam);
            _reflectionCamera.cullingMask = reflectLayers;
            _reflectionCamera.worldToCameraMatrix = mainCam.worldToCameraMatrix * reflection;

            Vector4 clipPlaneCamSpace = CameraSpacePlane(_reflectionCamera, planePos, planeNormal, 1.0f);
            _reflectionCamera.projectionMatrix = mainCam.CalculateObliqueMatrix(clipPlaneCamSpace);
            _reflectionCamera.targetTexture = _reflectionRT;

            bool oldInvert = GL.invertCulling;
            GL.invertCulling = true;
            UniversalRenderPipeline.RenderSingleCamera(context, _reflectionCamera);
            GL.invertCulling = oldInvert;

            Shader.SetGlobalTexture(PlanarReflectionTexId, _reflectionRT);
        }

        private static Matrix4x4 CalculateReflectionMatrix(Vector4 p)
        {
            Matrix4x4 m = Matrix4x4.identity;
            m.m00 = 1f - 2f * p.x * p.x; m.m01 = -2f * p.x * p.y;     m.m02 = -2f * p.x * p.z;     m.m03 = -2f * p.w * p.x;
            m.m10 = -2f * p.y * p.x;     m.m11 = 1f - 2f * p.y * p.y; m.m12 = -2f * p.y * p.z;     m.m13 = -2f * p.w * p.y;
            m.m20 = -2f * p.z * p.x;     m.m21 = -2f * p.z * p.y;     m.m22 = 1f - 2f * p.z * p.z; m.m23 = -2f * p.w * p.z;
            return m;
        }

        private Vector4 CameraSpacePlane(Camera cam, Vector3 pos, Vector3 normal, float sideSign)
        {
            Vector3 offsetPos = pos + normal * clipPlaneOffset;
            Matrix4x4 m = cam.worldToCameraMatrix;
            Vector3 cPos = m.MultiplyPoint(offsetPos);
            Vector3 cNormal = m.MultiplyVector(normal).normalized * sideSign;
            return new Vector4(cNormal.x, cNormal.y, cNormal.z, -Vector3.Dot(cPos, cNormal));
        }
    }
}
