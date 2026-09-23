using System;
using UnityEngine;

namespace ContinentGuardian
{
    public enum GuardianColorVisionMode
    {
        Standard = 0,
        Deuteranopia = 1,
        Protanopia = 2,
        Tritanopia = 3,
        HighContrast = 4,
    }

    /// <summary>
    /// Small, version-tolerant preference store for presentation and accessibility options.
    /// Gameplay saves deliberately remain separate from these machine-local preferences.
    /// </summary>
    public static class GuardianPlayerSettings
    {
        public static readonly Vector2Int[] SupportedResolutions =
        {
            new Vector2Int(1024, 768),
            new Vector2Int(1600, 900),
            new Vector2Int(1920, 1080),
            new Vector2Int(2560, 1440),
        };

        public static readonly int[] SupportedFrameRates = { 30, 60, 120 };

        private const string Prefix = "ContinentGuardian.Settings.";
        private const float MinimumUiScale = 0.80f;
        private const float MaximumUiScale = 1.50f;

        private static bool loaded;
        private static float uiScale = 1f;
        private static float masterVolume = 0.85f;
        private static float musicVolume = 0.55f;
        private static float effectsVolume = 0.85f;
        private static bool reduceMotion;
        private static bool confirmDangerousActions = true;
        private static bool tutorialEnabled = true;
        private static bool showYieldOverlay = true;
        private static bool fullscreen;
        private static bool vSync = true;
        private static int resolutionWidth = 1920;
        private static int resolutionHeight = 1080;
        private static int targetFrameRate = 60;
        private static GuardianColorVisionMode colorVisionMode;

        public static event Action Changed;

        public static float UiScale
        {
            get { EnsureLoaded(); return uiScale; }
            set { SetFloat(ref uiScale, Mathf.Clamp(value, MinimumUiScale, MaximumUiScale), "UiScale"); }
        }

        public static float MasterVolume
        {
            get { EnsureLoaded(); return masterVolume; }
            set { SetFloat(ref masterVolume, Mathf.Clamp01(value), "MasterVolume"); }
        }

        public static float MusicVolume
        {
            get { EnsureLoaded(); return musicVolume; }
            set { SetFloat(ref musicVolume, Mathf.Clamp01(value), "MusicVolume"); }
        }

        public static float EffectsVolume
        {
            get { EnsureLoaded(); return effectsVolume; }
            set { SetFloat(ref effectsVolume, Mathf.Clamp01(value), "EffectsVolume"); }
        }

        public static bool ReduceMotion
        {
            get { EnsureLoaded(); return reduceMotion; }
            set { SetBool(ref reduceMotion, value, "ReduceMotion"); }
        }

        public static bool ConfirmDangerousActions
        {
            get { EnsureLoaded(); return confirmDangerousActions; }
            set { SetBool(ref confirmDangerousActions, value, "ConfirmDangerousActions"); }
        }

        public static bool TutorialEnabled
        {
            get { EnsureLoaded(); return tutorialEnabled; }
            set { SetBool(ref tutorialEnabled, value, "TutorialEnabled"); }
        }

        public static bool ShowYieldOverlay
        {
            get { EnsureLoaded(); return showYieldOverlay; }
            set { SetBool(ref showYieldOverlay, value, "ShowYieldOverlay"); }
        }

        public static GuardianColorVisionMode ColorVisionMode
        {
            get { EnsureLoaded(); return colorVisionMode; }
            set
            {
                EnsureLoaded();
                GuardianColorVisionMode safeValue = Enum.IsDefined(typeof(GuardianColorVisionMode), value)
                    ? value
                    : GuardianColorVisionMode.Standard;
                if (colorVisionMode == safeValue) return;
                colorVisionMode = safeValue;
                PlayerPrefs.SetInt(Prefix + "ColorVisionMode", (int)colorVisionMode);
                Commit();
            }
        }

        public static bool Fullscreen
        {
            get { EnsureLoaded(); return fullscreen; }
            set { SetBool(ref fullscreen, value, "Fullscreen"); }
        }

        public static bool VSync
        {
            get { EnsureLoaded(); return vSync; }
            set { SetBool(ref vSync, value, "VSync"); }
        }

        public static int ResolutionWidth
        {
            get { EnsureLoaded(); return resolutionWidth; }
            set { SetInt(ref resolutionWidth, Mathf.Clamp(value, 1024, 7680), "ResolutionWidth"); }
        }

        public static int ResolutionHeight
        {
            get { EnsureLoaded(); return resolutionHeight; }
            set { SetInt(ref resolutionHeight, Mathf.Clamp(value, 576, 4320), "ResolutionHeight"); }
        }

        public static int TargetFrameRate
        {
            get { EnsureLoaded(); return targetFrameRate; }
            set { SetInt(ref targetFrameRate, Mathf.Clamp(value, 30, 240), "TargetFrameRate"); }
        }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            uiScale = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "UiScale", 1f),
                MinimumUiScale, MaximumUiScale);
            masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "MasterVolume", 0.85f));
            musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "MusicVolume", 0.55f));
            effectsVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "EffectsVolume", 0.85f));
            reduceMotion = PlayerPrefs.GetInt(Prefix + "ReduceMotion", 0) != 0;
            confirmDangerousActions = PlayerPrefs.GetInt(Prefix + "ConfirmDangerousActions", 1) != 0;
            tutorialEnabled = PlayerPrefs.GetInt(Prefix + "TutorialEnabled", 1) != 0;
            showYieldOverlay = PlayerPrefs.GetInt(Prefix + "ShowYieldOverlay", 1) != 0;
            fullscreen = PlayerPrefs.GetInt(Prefix + "Fullscreen", 0) != 0;
            vSync = PlayerPrefs.GetInt(Prefix + "VSync", 1) != 0;
            resolutionWidth = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "ResolutionWidth", 1920),
                1024, 7680);
            resolutionHeight = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "ResolutionHeight", 1080),
                576, 4320);
            targetFrameRate = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "TargetFrameRate", 60),
                30, 240);
            int storedMode = PlayerPrefs.GetInt(Prefix + "ColorVisionMode", 0);
            colorVisionMode = Enum.IsDefined(typeof(GuardianColorVisionMode), storedMode)
                ? (GuardianColorVisionMode)storedMode
                : GuardianColorVisionMode.Standard;
        }

        public static void ResetToDefaults()
        {
            loaded = true;
            uiScale = 1f;
            masterVolume = 0.85f;
            musicVolume = 0.55f;
            effectsVolume = 0.85f;
            reduceMotion = false;
            confirmDangerousActions = true;
            tutorialEnabled = true;
            showYieldOverlay = true;
            colorVisionMode = GuardianColorVisionMode.Standard;
            fullscreen = false;
            vSync = true;
            resolutionWidth = 1920;
            resolutionHeight = 1080;
            targetFrameRate = 60;
            foreach (string key in new[]
                     {
                         "UiScale", "MasterVolume", "MusicVolume", "EffectsVolume",
                         "ReduceMotion", "ConfirmDangerousActions", "TutorialEnabled",
                         "ShowYieldOverlay", "ColorVisionMode", "Fullscreen", "VSync",
                         "ResolutionWidth", "ResolutionHeight", "TargetFrameRate",
                     })
            {
                PlayerPrefs.DeleteKey(Prefix + key);
            }
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void ApplyDisplaySettings()
        {
            EnsureLoaded();
            QualitySettings.vSyncCount = vSync ? 1 : 0;
            Application.targetFrameRate = targetFrameRate;
            if (!Application.isEditor)
            {
                Screen.SetResolution(
                    resolutionWidth,
                    resolutionHeight,
                    fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            }
        }

        public static void SelectResolution(int width, int height)
        {
            EnsureLoaded();
            int safeWidth = Mathf.Clamp(width, 1024, 7680);
            int safeHeight = Mathf.Clamp(height, 576, 4320);
            if (resolutionWidth == safeWidth && resolutionHeight == safeHeight) return;
            resolutionWidth = safeWidth;
            resolutionHeight = safeHeight;
            PlayerPrefs.SetInt(Prefix + "ResolutionWidth", resolutionWidth);
            PlayerPrefs.SetInt(Prefix + "ResolutionHeight", resolutionHeight);
            Commit();
        }

        private static void SetFloat(ref float field, float value, string key)
        {
            EnsureLoaded();
            if (Mathf.Approximately(field, value)) return;
            field = value;
            PlayerPrefs.SetFloat(Prefix + key, value);
            Commit();
        }

        private static void SetBool(ref bool field, bool value, string key)
        {
            EnsureLoaded();
            if (field == value) return;
            field = value;
            PlayerPrefs.SetInt(Prefix + key, value ? 1 : 0);
            Commit();
        }

        private static void SetInt(ref int field, int value, string key)
        {
            EnsureLoaded();
            if (field == value) return;
            field = value;
            PlayerPrefs.SetInt(Prefix + key, value);
            Commit();
        }

        private static void Commit()
        {
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
