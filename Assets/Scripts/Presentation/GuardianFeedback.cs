using System;
using UnityEngine;

namespace ContinentGuardian
{
    public enum GuardianFeedbackCue
    {
        Confirm,
        Error,
        Phase,
        Production,
        Combat,
        Victory,
        Defeat,
    }

    /// <summary>
    /// Lightweight presentation feedback that works without external audio assets. The clips
    /// are synthesized once at runtime so the prototype has usable interaction, phase and
    /// outcome feedback while authored music and effects are still being produced.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public sealed class GuardianFeedback : MonoBehaviour
    {
        private static GuardianFeedback instance;

        private GuardianGameController game;
        private AudioSource source;
        private AudioSource musicSource;
        private AudioClip ambientClip;
        private readonly AudioClip[] clips = new AudioClip[Enum.GetValues(typeof(GuardianFeedbackCue)).Length];
        private GamePhase lastPhase = (GamePhase)(-1);
        private int lastPrestige = -1;
        private object lastAttackResult;
        private bool lastGameOver;
        private string phaseBanner = string.Empty;
        private float bannerUntil;
        private GUIStyle bannerStyle;

        public void Initialize(GuardianGameController controller)
        {
            if (game != null)
            {
                game.StateChanged -= HandleStateChanged;
                game.MessageRaised -= HandleMessage;
            }

            game = controller;
            if (game != null)
            {
                game.StateChanged += HandleStateChanged;
                game.MessageRaised += HandleMessage;
                HandleStateChanged();
            }
        }

        public static void Play(GuardianFeedbackCue cue)
        {
            if (instance == null || instance.source == null) return;
            int index = (int)cue;
            if (index < 0 || index >= instance.clips.Length || instance.clips[index] == null) return;
            instance.source.PlayOneShot(instance.clips[index],
                GuardianPlayerSettings.MasterVolume * GuardianPlayerSettings.EffectsVolume);
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(this);
                return;
            }

            instance = this;
            GuardianPlayerSettings.EnsureLoaded();
            source = gameObject.GetComponent<AudioSource>();
            if (source == null) source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
            CreateClips();
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.spatialBlend = 0f;
            musicSource.ignoreListenerPause = true;
            ambientClip = CreateAmbientLoop();
            musicSource.clip = ambientClip;
            GuardianPlayerSettings.Changed += RefreshVolumes;
            RefreshVolumes();
            if (ambientClip != null) musicSource.Play();
        }

        private void OnDestroy()
        {
            if (game != null)
            {
                game.StateChanged -= HandleStateChanged;
                game.MessageRaised -= HandleMessage;
            }
            if (instance == this) instance = null;
            GuardianPlayerSettings.Changed -= RefreshVolumes;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null) Destroy(clips[i]);
            }
            if (ambientClip != null) Destroy(ambientClip);
        }

        private void HandleStateChanged()
        {
            if (game == null || !game.HasGame || game.State == null)
            {
                lastPhase = (GamePhase)(-1);
                lastPrestige = -1;
                lastAttackResult = null;
                lastGameOver = false;
                return;
            }

            GamePhase phase = game.State.Phase;
            if (lastPhase != (GamePhase)(-1) && phase != lastPhase)
            {
                phaseBanner = game.GetPhaseLabel();
                bannerUntil = Time.unscaledTime + (GuardianPlayerSettings.ReduceMotion ? 0.7f : 1.6f);
                Play(phase == GamePhase.Production ? GuardianFeedbackCue.Production : GuardianFeedbackCue.Phase);
            }
            lastPhase = phase;

            int prestige = game.State.Players != null && game.State.Players.Count > 0 &&
                           game.State.Players[0] != null
                ? game.State.Players[0].Prestige
                : 0;
            if (lastPrestige >= 0 && prestige > lastPrestige) Play(GuardianFeedbackCue.Confirm);
            lastPrestige = prestige;

            object attackResult = game.LastAttackResult;
            if (attackResult != null && !ReferenceEquals(attackResult, lastAttackResult))
            {
                Play(GuardianFeedbackCue.Combat);
            }
            lastAttackResult = attackResult;

            if (!lastGameOver && game.IsGameOver)
            {
                bool humanWon = game.CurrentVictoryResult != null &&
                                game.CurrentVictoryResult.WinnerPlayerIds != null &&
                                game.CurrentVictoryResult.WinnerPlayerIds.Contains(0);
                Play(humanWon ? GuardianFeedbackCue.Victory : GuardianFeedbackCue.Defeat);
            }
            lastGameOver = game.IsGameOver;
        }

        private static void HandleMessage(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            bool error = message.Contains("부족") || message.Contains("실패") ||
                         message.Contains("없습니다") || message.Contains("수 없습니다");
            Play(error ? GuardianFeedbackCue.Error : GuardianFeedbackCue.Confirm);
        }

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(phaseBanner) || Time.unscaledTime >= bannerUntil) return;
            if (bannerStyle == null)
            {
                bannerStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 30,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = new Color32(241, 229, 196, 255) },
                };
            }

            float fade = Mathf.Clamp01((bannerUntil - Time.unscaledTime) / 0.35f);
            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade);
            Rect rect = new Rect(Screen.width * 0.5f - 210f, Screen.height * 0.16f, 420f, 58f);
            GUI.Box(rect, GUIContent.none);
            GUI.Label(rect, phaseBanner, bannerStyle);
            GUI.color = previous;
        }

        private void CreateClips()
        {
            clips[(int)GuardianFeedbackCue.Confirm] = CreateTone("Confirm", 660f, 880f, 0.09f);
            clips[(int)GuardianFeedbackCue.Error] = CreateTone("Error", 220f, 165f, 0.16f);
            clips[(int)GuardianFeedbackCue.Phase] = CreateTone("Phase", 440f, 660f, 0.18f);
            clips[(int)GuardianFeedbackCue.Production] = CreateTone("Production", 520f, 780f, 0.20f);
            clips[(int)GuardianFeedbackCue.Combat] = CreateTone("Combat", 150f, 95f, 0.22f);
            clips[(int)GuardianFeedbackCue.Victory] = CreateTone("Victory", 523.25f, 1046.5f, 0.42f);
            clips[(int)GuardianFeedbackCue.Defeat] = CreateTone("Defeat", 260f, 110f, 0.42f);
        }

        private void RefreshVolumes()
        {
            if (musicSource != null)
            {
                musicSource.volume = GuardianPlayerSettings.MasterVolume *
                                     GuardianPlayerSettings.MusicVolume;
            }
        }

        private static AudioClip CreateAmbientLoop()
        {
            const float duration = 8f;
            int sampleRate = Mathf.Clamp(AudioSettings.outputSampleRate, 22050, 48000);
            int sampleCount = Mathf.CeilToInt(sampleRate * duration);
            var samples = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleRate;
                float loopEnvelope = 0.5f - 0.5f * Mathf.Cos(Mathf.PI * 2f * t / duration);
                float slowPulse = 0.72f + Mathf.Sin(Mathf.PI * 2f * t / 4f) * 0.12f;
                float chord = Mathf.Sin(Mathf.PI * 2f * 110f * t) * 0.50f +
                              Mathf.Sin(Mathf.PI * 2f * 164.8138f * t) * 0.30f +
                              Mathf.Sin(Mathf.PI * 2f * 220f * t) * 0.20f;
                samples[i] = chord * loopEnvelope * slowPulse * 0.035f;
            }

            AudioClip clip = AudioClip.Create("Guardian Ambient Strategy", sampleCount, 1,
                sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip CreateTone(string name, float startFrequency, float endFrequency,
            float duration)
        {
            int sampleRate = Mathf.Clamp(AudioSettings.outputSampleRate, 22050, 48000);
            int sampleCount = Mathf.Max(128, Mathf.CeilToInt(sampleRate * duration));
            var samples = new float[sampleCount];
            double phase = 0d;
            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)Mathf.Max(1, sampleCount - 1);
                float frequency = Mathf.Lerp(startFrequency, endFrequency, t);
                phase += Math.PI * 2d * frequency / sampleRate;
                float envelope = Mathf.Sin(Mathf.PI * t) * Mathf.Lerp(0.32f, 0.12f, t);
                samples[i] = (float)Math.Sin(phase) * envelope;
            }

            AudioClip clip = AudioClip.Create("Guardian " + name, sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
