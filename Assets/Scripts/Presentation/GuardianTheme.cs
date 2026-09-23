using System;
using System.Collections.Generic;
using UnityEngine;

namespace ContinentGuardian
{
    /// <summary>
    /// Shared visual tokens for the Guardian presentation layer.
    /// The palette is deliberately high-contrast so it remains readable over a busy board.
    /// </summary>
    public static class GuardianTheme
    {
        // Core atlas-navy surfaces. These remain dark so existing light-text styles stay readable.
        public static readonly Color BackgroundDeep = Rgb(10, 24, 34);
        public static readonly Color Background = Rgb(16, 35, 48);
        public static readonly Color Surface = Rgb(20, 45, 60);
        public static readonly Color SurfaceRaised = Rgb(28, 58, 74);
        public static readonly Color Border = Rgb(70, 91, 99);
        public static readonly Color Shadow = Rgba(3, 9, 13, 148);

        // Historical material tokens for parchment cards and restrained metal details.
        // Light surfaces must use InkText/InkMuted rather than the existing light text tokens.
        public static readonly Color Parchment = Rgb(232, 223, 200);
        public static readonly Color ParchmentRaised = Rgb(243, 236, 217);
        public static readonly Color ParchmentEdge = Rgb(201, 185, 145);
        public static readonly Color InkText = Rgb(37, 50, 57);
        public static readonly Color InkMuted = Rgb(100, 102, 95);
        public static readonly Color AgedBrass = Rgb(170, 130, 74);
        public static readonly Color BrassHighlight = Rgb(210, 176, 108);
        public static readonly Color Patina = Rgb(75, 124, 117);

        // Compatibility accents. Existing callers keep their names while adopting the atlas palette.
        public static readonly Color TealMuted = Rgb(56, 101, 96);
        public static readonly Color Teal = Rgb(88, 145, 137);
        public static readonly Color TealBright = Rgb(128, 183, 172);
        public static readonly Color GoldDark = Rgb(126, 91, 48);
        public static readonly Color Gold = AgedBrass;
        public static readonly Color GoldBright = BrassHighlight;

        // Semantic and typography colors.
        public static readonly Color TextPrimary = Rgb(244, 236, 220);
        public static readonly Color TextSecondary = Rgb(188, 200, 197);
        public static readonly Color TextMuted = Rgb(141, 157, 155);
        public static readonly Color Success = Rgb(99, 142, 98);
        public static readonly Color Warning = Rgb(197, 139, 69);
        public static readonly Color Danger = Rgb(224, 123, 114);
        public static readonly Color Info = Rgb(106, 145, 170);

        // Resource tokens. These are intentionally named rather than tied to a game enum.
        public static readonly Color ResourceFood = Rgb(116, 194, 105);
        public static readonly Color ResourceWood = Rgb(151, 103, 64);
        public static readonly Color ResourceStone = Rgb(146, 157, 166);
        public static readonly Color ResourceMetal = Rgb(100, 142, 172);
        public static readonly Color ResourceMana = Rgb(155, 112, 219);
        public static readonly Color ResourceGold = Gold;

        // Region tokens.
        public static readonly Color RegionPlains = Rgb(98, 157, 103);
        public static readonly Color RegionForest = Rgb(43, 111, 83);
        public static readonly Color RegionMountain = Rgb(100, 112, 125);
        public static readonly Color RegionCoast = Rgb(47, 129, 157);
        public static readonly Color RegionDesert = Rgb(188, 147, 83);
        public static readonly Color RegionTundra = Rgb(165, 194, 203);
        public static readonly Color RegionCorrupted = Rgb(118, 66, 139);

        private static readonly Color[] PlayerPalette =
        {
            Rgb(52, 206, 190),
            Rgb(235, 91, 103),
            Rgb(112, 153, 238),
            Rgb(242, 185, 73),
            Rgb(170, 112, 224),
            Rgb(109, 198, 111),
        };

        // These palettes keep the four competitive kingdoms distinguishable without relying
        // on red/green alone. They are selected by the persisted accessibility setting and
        // are deliberately ordered to preserve each kingdom's identity across modes.
        private static readonly Color[] DeuteranopiaPlayerPalette =
        {
            Rgb(60, 185, 222),
            Rgb(236, 156, 56),
            Rgb(125, 112, 216),
            Rgb(241, 218, 84),
            Rgb(214, 105, 179),
            Rgb(104, 185, 137),
        };

        private static readonly Color[] ProtanopiaPlayerPalette =
        {
            Rgb(55, 190, 209),
            Rgb(222, 170, 62),
            Rgb(107, 132, 224),
            Rgb(239, 221, 104),
            Rgb(191, 116, 214),
            Rgb(97, 178, 153),
        };

        private static readonly Color[] TritanopiaPlayerPalette =
        {
            Rgb(54, 202, 156),
            Rgb(230, 91, 111),
            Rgb(75, 161, 218),
            Rgb(232, 151, 58),
            Rgb(183, 108, 210),
            Rgb(127, 190, 84),
        };

        private static readonly Color[] HighContrastPlayerPalette =
        {
            Rgb(0, 229, 255),
            Rgb(255, 72, 72),
            Rgb(120, 155, 255),
            Rgb(255, 214, 0),
            Rgb(226, 108, 255),
            Rgb(94, 255, 132),
        };

        private static readonly Color[] ResourcePalette =
        {
            ResourceFood,
            ResourceWood,
            ResourceStone,
            ResourceMetal,
            ResourceMana,
            ResourceGold,
        };

        private static readonly Color[] RegionPalette =
        {
            RegionPlains,
            RegionForest,
            RegionMountain,
            RegionCoast,
            RegionDesert,
            RegionTundra,
            RegionCorrupted,
        };

        private static readonly string[] PreferredKoreanFonts =
        {
            "Malgun Gothic",
            "맑은 고딕",
            "Arial Unicode MS",
            "Arial",
        };

        private static readonly Dictionary<int, Font> DynamicFontCache = new Dictionary<int, Font>();
        private static Font bundledKoreanFont;
        private static bool didLoadBundledKoreanFont;
        private static string resolvedKoreanFontName;
        private static bool didResolveFontName;

        public static IReadOnlyList<Color> PlayerColors => PlayerPalette;
        public static IReadOnlyList<Color> ResourceColors => ResourcePalette;
        public static IReadOnlyList<Color> RegionColors => RegionPalette;

        /// <summary>Convenient default font for world labels and compact UI text.</summary>
        public static Font KoreanFont => GetKoreanFont(48);

        /// <summary>The actual installed OS font name selected by the resolver.</summary>
        public static string ResolvedKoreanFontName => TryLoadBundledKoreanFont() != null
            ? "Noto Sans KR (bundled)"
            : ResolveKoreanFontName();

        public static Color GetPlayerColor(int index)
        {
            Color[] palette = ResolveAccessiblePlayerPalette();
            return palette[WrapIndex(index, palette.Length)];
        }

        public static Color GetResourceColor(int index)
        {
            Color color = ResourcePalette[WrapIndex(index, ResourcePalette.Length)];
            return ApplyColorVision(color);
        }

        public static Color GetRegionColor(int index)
        {
            Color color = RegionPalette[WrapIndex(index, RegionPalette.Length)];
            return ApplyColorVision(color);
        }

        /// <summary>
        /// Applies the active accessibility transform to arbitrary semantic colours. Kingdom
        /// colours use curated palettes above; this matrix transform covers terrain, resources
        /// and status accents while preserving luminance and alpha.
        /// </summary>
        public static Color ApplyColorVision(Color color)
        {
            GuardianPlayerSettings.EnsureLoaded();
            float red = color.r;
            float green = color.g;
            float blue = color.b;
            float newRed = red;
            float newGreen = green;
            float newBlue = blue;

            switch (GuardianPlayerSettings.ColorVisionMode)
            {
                case GuardianColorVisionMode.Deuteranopia:
                    newRed = 0.625f * red + 0.375f * green;
                    newGreen = 0.70f * red + 0.30f * green;
                    newBlue = 0.30f * green + 0.70f * blue;
                    break;
                case GuardianColorVisionMode.Protanopia:
                    newRed = 0.567f * red + 0.433f * green;
                    newGreen = 0.558f * red + 0.442f * green;
                    newBlue = 0.242f * green + 0.758f * blue;
                    break;
                case GuardianColorVisionMode.Tritanopia:
                    newRed = 0.95f * red + 0.05f * green;
                    newGreen = 0.433f * green + 0.567f * blue;
                    newBlue = 0.475f * green + 0.525f * blue;
                    break;
                case GuardianColorVisionMode.HighContrast:
                    Color.RGBToHSV(color, out float hue, out float saturation, out float value);
                    saturation = Mathf.Clamp01(Mathf.Max(0.72f, saturation * 1.18f));
                    value = value < 0.46f ? Mathf.Max(0.22f, value * 0.72f) :
                        Mathf.Min(1f, value * 1.16f);
                    Color highContrast = Color.HSVToRGB(hue, saturation, value);
                    highContrast.a = color.a;
                    return highContrast;
            }

            return new Color(Mathf.Clamp01(newRed), Mathf.Clamp01(newGreen),
                Mathf.Clamp01(newBlue), color.a);
        }

        /// <summary>
        /// Resolves a dynamic Korean-capable OS font. Windows uses Malgun Gothic when available;
        /// Arial is the final named fallback, followed by Unity's built-in runtime font.
        /// </summary>
        public static Font GetKoreanFont(int size = 48)
        {
            int safeSize = Mathf.Clamp(size, 8, 256);
            Font cachedFont;
            if (DynamicFontCache.TryGetValue(safeSize, out cachedFont) && cachedFont != null)
            {
                return cachedFont;
            }

            // Keep line breaks and glyph metrics deterministic in Windows builds and on other
            // machines. The OFL-licensed font lives at Resources/Fonts/NotoSansKR-VF.otf.
            Font font = TryLoadBundledKoreanFont();
            string selectedName = font == null ? ResolveKoreanFontName() : "Noto Sans KR";
            if (font == null)
            {
                font = TryCreateDynamicFont(selectedName, safeSize);
            }

            if (font == null && !string.Equals(selectedName, "Arial", StringComparison.OrdinalIgnoreCase))
            {
                font = TryCreateDynamicFont("Arial", safeSize);
            }

            if (font == null)
            {
                try
                {
                    font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }
                catch (Exception)
                {
                    // The built-in font path differs on a few Unity installations.
                }
            }

            if (font != null)
            {
                DynamicFontCache[safeSize] = font;
            }

            return font;
        }

        public static Color WithAlpha(Color color, float alpha)
        {
            color.a = Mathf.Clamp01(alpha);
            return color;
        }

        public static Color Lighten(Color color, float amount)
        {
            return Color.Lerp(color, Color.white, Mathf.Clamp01(amount));
        }

        public static Color Darken(Color color, float amount)
        {
            return Color.Lerp(color, BackgroundDeep, Mathf.Clamp01(amount));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRuntimeCache()
        {
            DynamicFontCache.Clear();
            bundledKoreanFont = null;
            didLoadBundledKoreanFont = false;
            resolvedKoreanFontName = null;
            didResolveFontName = false;
        }

        private static Font TryCreateDynamicFont(string fontName, int size)
        {
            if (string.IsNullOrEmpty(fontName))
            {
                return null;
            }

            try
            {
                return Font.CreateDynamicFontFromOSFont(fontName, size);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static Font TryLoadBundledKoreanFont()
        {
            if (didLoadBundledKoreanFont)
            {
                return bundledKoreanFont;
            }

            didLoadBundledKoreanFont = true;
            try
            {
                bundledKoreanFont = Resources.Load<Font>("Fonts/NotoSansKR-VF");
            }
            catch (Exception)
            {
                bundledKoreanFont = null;
            }
            return bundledKoreanFont;
        }

        private static string ResolveKoreanFontName()
        {
            if (didResolveFontName)
            {
                return resolvedKoreanFontName;
            }

            didResolveFontName = true;
            string[] installedFonts = Array.Empty<string>();

            try
            {
                installedFonts = Font.GetOSInstalledFontNames();
            }
            catch (Exception)
            {
                // Some headless platforms cannot enumerate fonts; named creation is still attempted.
            }

            for (int preferredIndex = 0; preferredIndex < PreferredKoreanFonts.Length; preferredIndex++)
            {
                string preferred = PreferredKoreanFonts[preferredIndex];
                for (int installedIndex = 0; installedIndex < installedFonts.Length; installedIndex++)
                {
                    if (string.Equals(installedFonts[installedIndex], preferred, StringComparison.OrdinalIgnoreCase))
                    {
                        resolvedKoreanFontName = installedFonts[installedIndex];
                        return resolvedKoreanFontName;
                    }
                }
            }

            // Malgun Gothic is the intended Windows font; Arial remains the portable named fallback.
            resolvedKoreanFontName = installedFonts.Length == 0 ? "Malgun Gothic" : "Arial";
            return resolvedKoreanFontName;
        }

        private static int WrapIndex(int index, int count)
        {
            int wrapped = index % count;
            return wrapped < 0 ? wrapped + count : wrapped;
        }

        private static Color[] ResolveAccessiblePlayerPalette()
        {
            GuardianPlayerSettings.EnsureLoaded();
            switch (GuardianPlayerSettings.ColorVisionMode)
            {
                case GuardianColorVisionMode.Deuteranopia:
                    return DeuteranopiaPlayerPalette;
                case GuardianColorVisionMode.Protanopia:
                    return ProtanopiaPlayerPalette;
                case GuardianColorVisionMode.Tritanopia:
                    return TritanopiaPlayerPalette;
                case GuardianColorVisionMode.HighContrast:
                    return HighContrastPlayerPalette;
                default:
                    return PlayerPalette;
            }
        }

        private static Color Rgb(byte red, byte green, byte blue)
        {
            return new Color32(red, green, blue, 255);
        }

        private static Color Rgba(byte red, byte green, byte blue, byte alpha)
        {
            return new Color32(red, green, blue, alpha);
        }
    }
}
