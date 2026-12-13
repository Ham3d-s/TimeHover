using System;
using System.Windows.Media;

namespace TimeHover
{
    public class ThemePalette
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public bool IsLight { get; set; }

        public string BgTopHex { get; set; }
        public string BgBottomHex { get; set; }
        public string CardBgHex { get; set; }
        public string CardBorderHex { get; set; }
        public string RootBorderHex { get; set; }
        public string DividerHex { get; set; }

        public string TextPrimaryHex { get; set; }
        public string TextSecondaryHex { get; set; }
        public string TextMutedHex { get; set; }

        public string AccentHex { get; set; }
        public string AccentSoftHex { get; set; }
        public string AccentTextOnHex { get; set; }
        public string ButtonBgHex { get; set; }
        public string ButtonHoverHex { get; set; }

        public static readonly ThemePalette[] Presets = new ThemePalette[]
        {
            new ThemePalette
            {
                Id = "emerald", DisplayName = "زمرد شب", IsLight = false,
                BgTopHex = "#131722", BgBottomHex = "#0B0F19",
                CardBgHex = "#0EFFFFFF", CardBorderHex = "#1AFFFFFF", RootBorderHex = "#28FFFFFF", DividerHex = "#16FFFFFF",
                TextPrimaryHex = "#F8FAFC", TextSecondaryHex = "#CBD5E1", TextMutedHex = "#8B9BB4",
                AccentHex = "#10B981", AccentSoftHex = "#2210B981", AccentTextOnHex = "#042F1E",
                ButtonBgHex = "#12FFFFFF", ButtonHoverHex = "#26FFFFFF"
            },
            new ThemePalette
            {
                Id = "sapphire", DisplayName = "آبی اقیانوسی", IsLight = false,
                BgTopHex = "#0F172A", BgBottomHex = "#080E1E",
                CardBgHex = "#1038BDF8", CardBorderHex = "#2238BDF8", RootBorderHex = "#3038BDF8", DividerHex = "#1A38BDF8",
                TextPrimaryHex = "#F8FAFC", TextSecondaryHex = "#CBD5E1", TextMutedHex = "#94A3B8",
                AccentHex = "#38BDF8", AccentSoftHex = "#2238BDF8", AccentTextOnHex = "#082F49",
                ButtonBgHex = "#14FFFFFF", ButtonHoverHex = "#28FFFFFF"
            },
            new ThemePalette
            {
                Id = "violet", DisplayName = "بنفش کیهانی", IsLight = false,
                BgTopHex = "#171326", BgBottomHex = "#0E0B1A",
                CardBgHex = "#10A78BFA", CardBorderHex = "#22A78BFA", RootBorderHex = "#30A78BFA", DividerHex = "#1AA78BFA",
                TextPrimaryHex = "#FAF5FF", TextSecondaryHex = "#DDD6FE", TextMutedHex = "#A78BFA",
                AccentHex = "#A78BFA", AccentSoftHex = "#24A78BFA", AccentTextOnHex = "#1E1038",
                ButtonBgHex = "#14FFFFFF", ButtonHoverHex = "#28FFFFFF"
            },
            new ThemePalette
            {
                Id = "amber", DisplayName = "طلایی کهربایی", IsLight = false,
                BgTopHex = "#1C1712", BgBottomHex = "#120E0B",
                CardBgHex = "#10F59E0B", CardBorderHex = "#22F59E0B", RootBorderHex = "#30F59E0B", DividerHex = "#1AF59E0B",
                TextPrimaryHex = "#FFFBEB", TextSecondaryHex = "#FDE68A", TextMutedHex = "#B8A58C",
                AccentHex = "#F59E0B", AccentSoftHex = "#24F59E0B", AccentTextOnHex = "#291802",
                ButtonBgHex = "#14FFFFFF", ButtonHoverHex = "#28FFFFFF"
            },
            new ThemePalette
            {
                Id = "sunset", DisplayName = "غروب خورشیدی", IsLight = false,
                BgTopHex = "#23151B", BgBottomHex = "#150D14",
                CardBgHex = "#14FB923C", CardBorderHex = "#28FB923C", RootBorderHex = "#38F97316", DividerHex = "#1EFB923C",
                TextPrimaryHex = "#FFF7ED", TextSecondaryHex = "#FED7AA", TextMutedHex = "#C29B89",
                AccentHex = "#FB923C", AccentSoftHex = "#26FB923C", AccentTextOnHex = "#2E1003",
                ButtonBgHex = "#14FFFFFF", ButtonHoverHex = "#28FFFFFF"
            },
            new ThemePalette
            {
                Id = "rose", DisplayName = "رز گلد", IsLight = false,
                BgTopHex = "#1D1319", BgBottomHex = "#120B10",
                CardBgHex = "#10FB7185", CardBorderHex = "#22FB7185", RootBorderHex = "#30FB7185", DividerHex = "#1AFB7185",
                TextPrimaryHex = "#FFF1F2", TextSecondaryHex = "#FECDD3", TextMutedHex = "#B794A1",
                AccentHex = "#FB7185", AccentSoftHex = "#24FB7185", AccentTextOnHex = "#2E0710",
                ButtonBgHex = "#14FFFFFF", ButtonHoverHex = "#28FFFFFF"
            },
            new ThemePalette
            {
                Id = "light", DisplayName = "روشن شیشه‌ای", IsLight = true,
                BgTopHex = "#F8FAFC", BgBottomHex = "#EEF2F7",
                CardBgHex = "#CCFFFFFF", CardBorderHex = "#180F172A", RootBorderHex = "#240F172A", DividerHex = "#140F172A",
                TextPrimaryHex = "#0F172A", TextSecondaryHex = "#334155", TextMutedHex = "#64748B",
                AccentHex = "#059669", AccentSoftHex = "#1E059669", AccentTextOnHex = "#FFFFFF",
                ButtonBgHex = "#100F172A", ButtonHoverHex = "#220F172A"
            }
        };

        public static ThemePalette GetById(string id)
        {
            for (int i = 0; i < Presets.Length; i++)
            {
                if (string.Equals(Presets[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    return Presets[i];
                }
            }
            return Presets[0];
        }

        public static Color WithOpacity(string rgbHex, double opacity)
        {
            Color c = (Color)ColorConverter.ConvertFromString(rgbHex);
            byte alpha = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(opacity * 255.0)));
            return Color.FromArgb(alpha, c.R, c.G, c.B);
        }

        public uint GetAcrylicAbgr(double opacity)
        {
            Color c = (Color)ColorConverter.ConvertFromString(BgTopHex);
            byte a = (byte)Math.Max(110, Math.Min(245, (int)Math.Round(opacity * 235.0)));
            return ((uint)a << 24) | ((uint)c.B << 16) | ((uint)c.G << 8) | c.R;
        }
    }
}
