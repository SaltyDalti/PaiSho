using PaiSho.Pieces;

namespace PaiSho.Domain
{
    /// <summary>
    /// Flower-family identity for Colorblind Assist and taxonomy (RULES white/red flowers).
    /// Disc body tint is seat jersey via <see cref="GardenDiscColors.HexForSeat"/> —
    /// Host white ceramic / Opponent terracotta — not this enum.
    /// Board regions are light / neutral / dark (RULES may still say white/red gardens).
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
    /// Non-hue Colorblind Assist stamp for flower family (rim / badge pattern).
    /// Shape + value, never cream-vs-terracotta seat hue alone.
    /// </summary>
    public enum GardenClassAssistMark
    {
        None,
        /// <summary>Light flower family / serene — open continuous rim ring.</summary>
        OpenRing,
        /// <summary>Dark flower family — radial hash bars on the rim.</summary>
        HashBars,
        /// <summary>Accents — small square edge badge.</summary>
        SquareBadge,
        /// <summary>Orchid aggressor — diamond edge badge.</summary>
        DiamondBadge
    }

    /// <summary>
    /// Seat jersey disc hexes + flower-family assist taxonomy.
    /// Disc body SoT is <see cref="HexForSeat"/> only (Host white / Opponent terracotta).
    /// <see cref="HexFor(PieceType)"/> / <see cref="ClassFor"/> are flower-family taxonomy
    /// for Colorblind Assist — never disc body paint (PR #96 restored seat jerseys after
    /// #47/#62 wrongly tinted discs by garden class).
    /// </summary>
    public static class GardenDiscColors
    {
        /// <summary>Host seat jersey — white ceramic. Also a White-family taxonomy anchor.</summary>
        public const string WhiteHex = "#F4F0EA";
        /// <summary>Opponent seat jersey — terracotta. Also a Red-family taxonomy anchor.</summary>
        public const string RedHex = "#9E4A38";
        /// <summary>Neutral tea-house glaze — flower-family taxonomy for accents.</summary>
        public const string AccentNeutralHex = "#D2C8BC";
        /// <summary>Lotus — serene / white-leaning special (assist taxonomy).</summary>
        public const string SpecialSereneHex = "#F4F0EA";
        /// <summary>Orchid — aggressor deep glaze (assist taxonomy; not seat jersey).</summary>
        public const string SpecialAggressorHex = "#4A3A42";

        /// <summary>Disc body SoT — Host white ceramic / Opponent terracotta seat jersey.</summary>
        public static string HexForSeat(Seat seat) =>
            seat == Seat.Host ? WhiteHex : RedHex;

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

        /// <summary>
        /// Flower-family taxonomy glaze anchor (assist / docs). Do not use for disc bodies —
        /// those follow <see cref="HexForSeat"/>.
        /// </summary>
        public static string HexFor(PieceType type) => HexFor(ClassFor(type));

        /// <summary>
        /// Flower-family taxonomy glaze anchor. Disc bodies use <see cref="HexForSeat"/>.
        /// </summary>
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
