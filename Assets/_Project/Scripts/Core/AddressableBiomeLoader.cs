using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Relicfall.Core
{
    /// <summary>
    /// Streams heavy local offline biome scenes cleanly on phones and tablets,
    /// releasing unused high-res textures and meshes between runs to keep RAM optimal.
    /// Ready to swap directly to Addressables.LoadSceneAsync for Play Asset Delivery / Apple ODR.
    /// </summary>
    public sealed class AddressableBiomeLoader : MonoBehaviour
    {
        public event Action<float> OnLoadProgress;
        public bool IsLoading { get; private set; }

        public void LoadSceneOffline(string sceneName, Action onComplete = null)
        {
            if (IsLoading) return;
            StartCoroutine(LoadRoutine(sceneName, onComplete));
        }

        private IEnumerator LoadRoutine(string sceneName, Action onComplete)
        {
            IsLoading = true;
            OnLoadProgress?.Invoke(0f);

            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (op == null)
            {
                Debug.LogError($"[BiomeLoader] Scene '{sceneName}' is not registered in Build Settings.");
                IsLoading = false;
                yield break;
            }

            while (!op.isDone)
            {
                OnLoadProgress?.Invoke(Mathf.Clamp01(op.progress / 0.9f));
                yield return null;
            }

            // Reclaim memory cleanly for smooth 60-120fps on mobile devices
            yield return Resources.UnloadUnusedAssets();
            GC.Collect();

            OnLoadProgress?.Invoke(1f);
            IsLoading = false;
            onComplete?.Invoke();
        }
    }
}
