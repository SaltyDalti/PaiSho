using PaiSho.Pieces;

namespace PaiSho.Domain
{
    /// <summary>
    /// Garden-class disc body identity for presentation (not Host/Opponent seat).
    /// Hex contracts match WoodTheme / A-list materials bar.
    /// </summary>
    public enum GardenDiscClass
    {
        White,
        Red,
        AccentNeutral,
        SpecialSerene,
        SpecialAggressor
    }

    /// <summary>
    /// Non-hue Colorblind Assist stamp for garden class (rim / badge pattern).
    /// Shape + value, never red-vs-cream hue alone.
    /// </summary>
    public enum GardenClassAssistMark
    {
        None,
        /// <summary>White / serene — open continuous rim ring.</summary>
        OpenRing,
        /// <summary>Red garden — radial hash bars on the rim.</summary>
        HashBars,
        /// <summary>Accents — small square edge badge.</summary>
        SquareBadge,
        /// <summary>Orchid aggressor — diamond edge badge.</summary>
        DiamondBadge
    }

    /// <summary>
    /// Pure disc-color contract so runtime tint can hold after WebGL/ASTC compression
    /// without Meshy-authored albedos. Presentation maps these hexes to Unity colors.
    /// </summary>
    public static class GardenDiscColors
    {
        public const string WhiteHex = "#F4F0EA";
        public const string RedHex = "#9E4A38";
        /// <summary>Neutral tea-house glaze — accents must not read as red-garden terracotta.</summary>
        public const string AccentNeutralHex = "#D2C8BC";
        /// <summary>Lotus — serene / white-leaning special.</summary>
        public const string SpecialSereneHex = "#F4F0EA";
        /// <summary>Orchid — aggressor deep glaze; not seat jersey and not red-garden.</summary>
        public const string SpecialAggressorHex = "#4A3A42";

        public static GardenDiscClass ClassFor(PieceType type)
        {
            if (type == PieceType.Jasmine || type == PieceType.Lily || type == PieceType.Jade)
                return GardenDiscClass.White;

            if (type == PieceType.Rose || type == PieceType.Chrysanthemum || type == PieceType.Rhododendron)
                return GardenDiscClass.Red;

            if (type == PieceType.Lotus)
                return GardenDiscClass.SpecialSerene;

            if (type == PieceType.Orchid)
                return GardenDiscClass.SpecialAggressor;

            if (PieceTraits.IsAccent(type))
                return GardenDiscClass.AccentNeutral;

            return GardenDiscClass.AccentNeutral;
        }

        public static string HexFor(PieceType type) => HexFor(ClassFor(type));

        public static string HexFor(GardenDiscClass gardenClass)
        {
            return gardenClass switch
            {
                GardenDiscClass.White => WhiteHex,
                GardenDiscClass.Red => RedHex,
                GardenDiscClass.AccentNeutral => AccentNeutralHex,
                GardenDiscClass.SpecialSerene => SpecialSereneHex,
                GardenDiscClass.SpecialAggressor => SpecialAggressorHex,
                _ => AccentNeutralHex
            };
        }

        /// <summary>
        /// Colorblind Assist non-hue stamp for a garden class. Pure mapping for tests.
        /// </summary>
        public static GardenClassAssistMark AssistMarkFor(PieceType type) =>
            AssistMarkFor(ClassFor(type));

        public static GardenClassAssistMark AssistMarkFor(GardenDiscClass gardenClass)
        {
            return gardenClass switch
            {
                GardenDiscClass.White or GardenDiscClass.SpecialSerene => GardenClassAssistMark.OpenRing,
                GardenDiscClass.Red => GardenClassAssistMark.HashBars,
                GardenDiscClass.SpecialAggressor => GardenClassAssistMark.DiamondBadge,
                GardenDiscClass.AccentNeutral => GardenClassAssistMark.SquareBadge,
                _ => GardenClassAssistMark.None
            };
        }

        /// <summary>
        /// True when a material name looks like a deliberate class albedo (Meshy/Blender
        /// follow-up). Shared production "Terracotta Rough Red Earth" must not match.
        /// </summary>
        public static bool LooksLikeAuthoredClassAlbedo(string materialName, GardenDiscClass gardenClass)
        {
            if (string.IsNullOrEmpty(materialName))
                return false;

            string name = materialName.ToLowerInvariant();

            return gardenClass switch
            {
                GardenDiscClass.White or GardenDiscClass.SpecialSerene =>
                    name.Contains("whitegarden") || name.Contains("white_garden"),
                GardenDiscClass.Red =>
                    name.Contains("redgarden") || name.Contains("red_garden"),
                GardenDiscClass.AccentNeutral =>
                    name.Contains("accentglaze") || name.Contains("neutralglaze") || name.Contains("accent_glaze"),
                GardenDiscClass.SpecialAggressor =>
                    name.Contains("orchidglaze") || name.Contains("specialaggressor") || name.Contains("dragonorchid"),
                _ => false
            };
        }
    }
}
