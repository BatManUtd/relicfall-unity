using System.Collections;
using UnityEngine;

namespace Relicfall.Core
{
    public enum MusicStemState { HangarAmbient, SkirmishCombat, BossClimax, Victory }

    /// <summary>
    /// 3-Stem Adaptive Offline Audio Director.
    /// Synchronizes Hangar, Skirmish, and Boss Climax music stems seamlessly on beat
    /// and drives weighted UI/combat foley plus mobile haptic impulses.
    /// </summary>
    public sealed class AdaptiveAudioDirector : MonoBehaviour
    {
        [Header("Synchronized Offline Music Stems")]
        [SerializeField] private AudioClip hangarAmbientStem;
        [SerializeField] private AudioClip skirmishPercussionStem;
        [SerializeField] private AudioClip bossClimaxStem;

        [Header("Combat & Mechanical UI Foley")]
        [SerializeField] private AudioClip uiClickClip;
        [SerializeField] private AudioClip slashClip;
        [SerializeField] private AudioClip critImpactClip;
        [SerializeField] private AudioClip perfectDodgeClip;
        [SerializeField] private AudioClip ultimateBurstClip;

        private AudioSource _stemHangar;
        private AudioSource _stemSkirmish;
        private AudioSource _stemBoss;
        private AudioSource _sfxBus;

        private float _masterVolume = 0.85f;
        private bool _musicEnabled = true;
        private bool _sfxEnabled = true;
        private bool _hapticsEnabled = true;
        private Coroutine _fadeRoutine;

        private void Awake()
        {
            _stemHangar = CreateMusicSource("Stem_Hangar", hangarAmbientStem);
            _stemSkirmish = CreateMusicSource("Stem_Skirmish", skirmishPercussionStem);
            _stemBoss = CreateMusicSource("Stem_Boss", bossClimaxStem);

            _sfxBus = gameObject.AddComponent<AudioSource>();
            _sfxBus.playOnAwake = false;
            _sfxBus.spatialBlend = 0f;

            SetMusicState(MusicStemState.HangarAmbient, 0.1f);
        }

        private AudioSource CreateMusicSource(string label, AudioClip clip)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.volume = 0f;
            if (clip != null) src.Play();
            return src;
        }

        public void ApplySettings(UserSettingsData settings)
        {
            _masterVolume = settings.masterVolume;
            _musicEnabled = settings.musicEnabled;
            _sfxEnabled = settings.sfxEnabled;
            _hapticsEnabled = settings.hapticsEnabled;
            AudioListener.volume = _masterVolume;
            if (!_musicEnabled)
            {
                _stemHangar.volume = 0f;
                _stemSkirmish.volume = 0f;
                _stemBoss.volume = 0f;
            }
        }

        public void SetMusicState(MusicStemState state, float fadeDuration = 1.25f)
        {
            if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);
            float tHangar = state == MusicStemState.HangarAmbient || state == MusicStemState.Victory ? 0.65f : 0.15f;
            float tSkirmish = state == MusicStemState.SkirmishCombat ? 0.72f : state == MusicStemState.BossClimax ? 0.45f : 0f;
            float tBoss = state == MusicStemState.BossClimax ? 0.82f : 0f;
            _fadeRoutine = StartCoroutine(CrossfadeRoutine(tHangar, tSkirmish, tBoss, fadeDuration));
        }

        private IEnumerator CrossfadeRoutine(float targetH, float targetS, float targetB, float duration)
        {
            float startH = _stemHangar.volume;
            float startS = _stemSkirmish.volume;
            float startB = _stemBoss.volume;
            float t = 0f;

            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / Mathf.Max(0.01f, duration));
                float scale = _musicEnabled ? 1f : 0f;
                _stemHangar.volume = Mathf.Lerp(startH, targetH * scale, k);
                _stemSkirmish.volume = Mathf.Lerp(startS, targetS * scale, k);
                _stemBoss.volume = Mathf.Lerp(startB, targetB * scale, k);
                yield return null;
            }
        }

        public void PlayUIClick() => PlaySfx(uiClickClip, 0.7f, 1.0f);
        public void PlaySlash(int comboIndex) => PlaySfx(slashClip, 0.85f, 0.92f + comboIndex * 0.12f);
        public void PlayCritImpact() { PlaySfx(critImpactClip, 1.0f, Random.Range(0.95f, 1.08f)); TriggerHaptic(); }
        public void PlayPerfectDodge() { PlaySfx(perfectDodgeClip, 0.95f, 1.0f); TriggerHaptic(); }
        public void PlayUltimate() { PlaySfx(ultimateBurstClip, 1.0f, 1.0f); TriggerHaptic(); }

        private void PlaySfx(AudioClip clip, float volume, float pitch)
        {
            if (!_sfxEnabled || clip == null) return;
            _sfxBus.pitch = pitch;
            _sfxBus.PlayOneShot(clip, volume);
        }

        public void TriggerHaptic()
        {
            if (!_hapticsEnabled) return;
#if UNITY_IOS || UNITY_ANDROID
            Handheld.Vibrate();
#endif
        }
    }
}
