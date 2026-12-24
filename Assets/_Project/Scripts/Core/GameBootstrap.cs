using System;
using UnityEngine;

namespace Relicfall.Core
{
    /// <summary>
    /// Root persistent bootstrapper configuring 60-120fps mobile rendering,
    /// offline-first service initialization, and clean lifecycle persistence.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }

        public OfflineSaveService SaveService { get; private set; }
        public MonetizationIAPService IAPService { get; private set; }
        public AdaptiveAudioDirector AudioDirector { get; private set; }
        public AddressableBiomeLoader BiomeLoader { get; private set; }

        [Header("Mobile Performance")]
        [SerializeField] private int targetFrameRate = 60;
        [SerializeField] private bool preventScreenSleep = true;

        private float _regenTimer;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            ConfigureMobileRuntime();
            InitializeServices();
        }

        private void ConfigureMobileRuntime()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = targetFrameRate;
            if (preventScreenSleep)
            {
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
            }
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.orientation = ScreenOrientation.AutoRotation;
        }

        private void InitializeServices()
        {
            SaveService = new OfflineSaveService();
            SaveService.LoadOrCreate();

            IAPService = gameObject.AddComponent<MonetizationIAPService>();
            IAPService.Initialize(SaveService);

            AudioDirector = gameObject.GetComponentInChildren<AdaptiveAudioDirector>();
            if (AudioDirector == null)
            {
                var audioObj = new GameObject("AdaptiveAudioDirector");
                audioObj.transform.SetParent(transform);
                AudioDirector = audioObj.AddComponent<AdaptiveAudioDirector>();
            }
            AudioDirector.ApplySettings(SaveService.Data.settings);

            BiomeLoader = gameObject.AddComponent<AddressableBiomeLoader>();
        }

        private void Update()
        {
            _regenTimer += Time.unscaledDeltaTime;
            if (_regenTimer >= 15f)
            {
                _regenTimer = 0f;
                SaveService?.TickOfflineFuelRegen();
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                SaveService?.Persist();
            }
            else
            {
                SaveService?.TickOfflineFuelRegen();
            }
        }

        private void OnApplicationQuit()
        {
            SaveService?.Persist();
        }
    }
}
