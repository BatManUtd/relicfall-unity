using System.Collections;
using UnityEngine;

namespace Relicfall.Core
{
    public enum MusicStemState { HangarAmbient, SkirmishCombat, BossClimax, Victory }

    /// <summary>
    /// 3-Stem Adaptive Offline Audio Director with built-in procedural AudioClip synthesis fallback.
    /// Plays cinematic D-Dorian Hangar pads, driving combat percussion, boss climax brass,
    /// and weighted UI/slash/crit/ultimate SFX immediately out of the box (and seamlessly uses
    /// studio .ogg/.wav clips whenever assigned in the Inspector).
    /// </summary>
    public sealed class AdaptiveAudioDirector : MonoBehaviour
    {
        [Header("Synchronized Offline Music Stems (Optional — Synthesized Automatically If Empty)")]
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
            EnsureProceduralFallbackClips();

            _stemHangar = CreateMusicSource("Stem_Hangar", hangarAmbientStem);
            _stemSkirmish = CreateMusicSource("Stem_Skirmish", skirmishPercussionStem);
            _stemBoss = CreateMusicSource("Stem_Boss", bossClimaxStem);

            _sfxBus = gameObject.AddComponent<AudioSource>();
            _sfxBus.playOnAwake = false;
            _sfxBus.spatialBlend = 0f;

            SetMusicState(MusicStemState.HangarAmbient, 0.2f);
        }

        private void EnsureProceduralFallbackClips()
        {
            if (hangarAmbientStem == null) hangarAmbientStem = SynthHangarPadLoop();
            if (skirmishPercussionStem == null) skirmishPercussionStem = SynthCombatPulseLoop(false);
            if (bossClimaxStem == null) bossClimaxStem = SynthCombatPulseLoop(true);

            if (uiClickClip == null) uiClickClip = SynthToneBurst("UI_Click", 0.06f, 680f, 240f, 0.35f, false);
            if (slashClip == null) slashClip = SynthNoiseSwoosh("SFX_Slash", 0.14f, 0.55f);
            if (critImpactClip == null) critImpactClip = SynthToneBurst("SFX_Crit", 0.18f, 360f, 58f, 0.65f, true);
            if (perfectDodgeClip == null) perfectDodgeClip = SynthToneBurst("SFX_PerfectDodge", 0.22f, 740f, 1280f, 0.55f, false);
            if (ultimateBurstClip == null) ultimateBurstClip = SynthToneBurst("SFX_Ultimate", 0.55f, 220f, 48f, 0.75f, true);
        }

        private static AudioClip SynthHangarPadLoop()
        {
            const int sr = 22050;
            const float dur = 6.0f;
            int len = Mathf.RoundToInt(sr * dur);
            float[] data = new float[len];
            // Warm D-Dorian cinematic chord (D3, A3, C4, E4)
            float[] freqs = { 146.83f, 220.0f, 261.63f, 329.63f };
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float lfo = 0.72f + 0.28f * Mathf.Sin(t * Mathf.PI * 2f / dur);
                float sample = 0f;
                for (int f = 0; f < freqs.Length; f++)
                {
                    sample += Mathf.Sin(2f * Mathf.PI * freqs[f] * t) * (0.14f / (f + 1));
                }
                // Gentle wind swell
                float loopFade = Mathf.Sin((t / dur) * Mathf.PI);
                data[i] = sample * lfo * (0.45f + 0.55f * loopFade);
            }
            var clip = AudioClip.Create("Procedural_HangarAmbient", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthCombatPulseLoop(bool bossMode)
        {
            const int sr = 22050;
            const float dur = 4.0f;
            int len = Mathf.RoundToInt(sr * dur);
            float[] data = new float[len];
            float beatSec = bossMode ? 0.25f : 0.5f;
            float[] bassLine = { 73.42f, 73.42f, 87.31f, 98.0f, 110.0f, 98.0f, 87.31f, 65.41f };

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float beatPos = (t % beatSec) / beatSec;
                int stepIdx = Mathf.FloorToInt(t / 0.5f) % bassLine.Length;

                // Taiko kick pulse
                float kickFreq = Mathf.Lerp(125f, 44f, Mathf.Clamp01(beatPos * 3.5f));
                float kickEnv = Mathf.Exp(-beatPos * 7.5f);
                float kick = Mathf.Sin(2f * Mathf.PI * kickFreq * beatPos * beatSec) * kickEnv * 0.36f;

                // Driving sub bass saw approximation
                float f = bassLine[stepIdx];
                float bass = (Mathf.Sin(2f * Mathf.PI * f * t) + 0.4f * Mathf.Sin(4f * Mathf.PI * f * t)) * 0.16f;

                // Boss urgency lead
                float brass = bossMode
                    ? Mathf.Sin(2f * Mathf.PI * (f * 4f) * t) * Mathf.Exp(-beatPos * 4f) * 0.12f
                    : 0f;

                data[i] = Mathf.Clamp(kick + bass + brass, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create(bossMode ? "Procedural_BossClimax" : "Procedural_Skirmish", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthToneBurst(string name, float dur, float fStart, float fEnd, float amp, bool gritty)
        {
            const int sr = 22050;
            int len = Mathf.Max(64, Mathf.RoundToInt(sr * dur));
            float[] data = new float[len];
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float p = i / (float)len;
                float freq = Mathf.Lerp(fStart, fEnd, p);
                phase += (2f * Mathf.PI * freq) / sr;
                float env = Mathf.Exp(-p * 5.2f) * (1f - p);
                float w = Mathf.Sin(phase);
                if (gritty) w = Mathf.Clamp(w * 2.2f, -1f, 1f);
                data[i] = w * env * amp;
            }
            var clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthNoiseSwoosh(string name, float dur, float amp)
        {
            const int sr = 22050;
            int len = Mathf.Max(64, Mathf.RoundToInt(sr * dur));
            float[] data = new float[len];
            var rng = new System.Random(1337);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float p = i / (float)len;
                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                float alpha = Mathf.Lerp(0.35f, 0.06f, p);
                lp += (raw - lp) * alpha;
                float env = Mathf.Sin(p * Mathf.PI);
                data[i] = lp * env * amp;
            }
            var clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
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
            float tHangar = state == MusicStemState.HangarAmbient || state == MusicStemState.Victory ? 0.45f : 0.12f;
            float tSkirmish = state == MusicStemState.SkirmishCombat ? 0.55f : state == MusicStemState.BossClimax ? 0.35f : 0f;
            float tBoss = state == MusicStemState.BossClimax ? 0.65f : 0f;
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
        public void PlayCritImpact() { PlaySfx(critImpactClip, 0.95f, Random.Range(0.95f, 1.08f)); TriggerHaptic(); }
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
