namespace PaiSho.Domain
{
    /// <summary>
    /// Board garden / path / port wood hex contracts for phone-distance silhouette.
    /// Presentation maps these to Unity colors; tests lock luminance separation so light vs
    /// dark gardens still read under foreshortening without Meshy remeshes.
    /// </summary>
    public static class BoardGardenColors
    {
        /// <summary>Light (white-garden) hinoki wedge — warmer/brighter for phone distance.</summary>
        public const string LightHex = "#EDD9A8";
        /// <summary>Dark (red-garden) oak wedge — richer/deeper so it separates from light.</summary>
        public const string DarkHex = "#4A2C18";
        /// <summary>Neutral path between gardens.</summary>
        public const string NeutralHex = "#D8C08A";
        /// <summary>Ceremonial port / gate wood — darker than gardens, distinct from path.</summary>
        public const string PortHex = "#3E2818";
        /// <summary>Gate trim — slightly inkier than port body.</summary>
        public const string GateHex = "#2E1C12";
        /// <summary>Player-stand crescent — mid warm oak (avoids matte-black FrameWood×oak).</summary>
        public const string StandHex = "#9A6B45";

        /// <summary>
        /// Minimum Rec.709 luminance delta between light and dark garden hexes so wedges
        /// separate at ~phone foreshortening (~18° elevation risk).
        /// </summary>
        public const float MinLightDarkLuminanceDelta = 0.28f;

        public static float LuminanceOfHex(string hex)
        {
            ParseRgb01(hex, out float r, out float g, out float b);
            return (0.2126f * r) + (0.7152f * g) + (0.0722f * b);
        }

        public static float LightDarkLuminanceDelta()
        {
            return LuminanceOfHex(LightHex) - LuminanceOfHex(DarkHex);
        }

        private static void ParseRgb01(string hex, out float r, out float g, out float b)
        {
            r = g = b = 0f;
            if (string.IsNullOrEmpty(hex) || hex[0] != '#' || hex.Length < 7)
                return;

            r = ParseByte(hex, 1) / 255f;
            g = ParseByte(hex, 3) / 255f;
            b = ParseByte(hex, 5) / 255f;
        }

        private static int ParseByte(string hex, int start)
        {
            int hi = FromHex(hex[start]);
            int lo = FromHex(hex[start + 1]);
            if (hi < 0 || lo < 0)
                return 0;
            return (hi << 4) | lo;
        }

        private static int FromHex(char c)
        {
            if (c >= '0' && c <= '9')
                return c - '0';
            if (c >= 'a' && c <= 'f')
                return 10 + (c - 'a');
            if (c >= 'A' && c <= 'F')
                return 10 + (c - 'A');
            return -1;
        }
    }
}
