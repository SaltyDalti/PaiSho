using UnityEngine;
using TMPro;
using UnityEngine.TextCore.LowLevel;

namespace PaiSho.UI
{
    /// <summary>
    /// Design tokens — 8pt grid, warm tea-house chrome (cream / coral).
    /// One language with JapaneseTheme UI cream; board stays the hero.
    /// </summary>
    public static class HudDesignSystem
    {
        public const float Unit = 8f;
        public const float Safe = 20f;
        public const float TouchMin = 48f;
        public const float DockHeight = 52f;
        public const float PillHeight = 40f;
        public const float ReferenceWidth = 1920f;
        public const float ReferenceHeight = 1080f;
        public const float MaxDockWidth = 920f;

        // Warm cream / coral chrome — Nintendo tea-house, not Switch night-mode frost.
        // Hexes mirror JapaneseTheme.Ui* / ShojiPaper / Vermillion so title + HUD share one set.
        public static readonly Color TextPrimary = Hex("#2F2A24");
        public static readonly Color TextSecondary = Hex("#6A6258");
        public static readonly Color TextOnAccent = Hex("#FFF8F2");
        public static readonly Color Surface = new Color(0.99f, 0.97f, 0.94f, 0.90f);
        public static readonly Color SurfaceRaised = new Color(1f, 0.99f, 0.97f, 0.96f);
        public static readonly Color SurfaceMuted = new Color(0.98f, 0.96f, 0.92f, 0.86f);
        // Near-opaque warm sumi for title / end cards.
        public static readonly Color Scrim = new Color(0.10f, 0.07f, 0.05f, 0.92f);
        // Soft hotseat handoff curtain — board stays readable; racks still hide via IsPassScrimShowing.
        public static readonly Color SoftCurtain = new Color(0.10f, 0.07f, 0.05f, 0.48f);
        public static readonly Color Accent = Hex("#E85D4C");
        public static readonly Color AccentStrong = Hex("#C23B22");
        public static readonly Color Warning = Hex("#E0A04A");
        public static readonly Color Danger = Hex("#C23B22");
        public static readonly Color Success = Hex("#5B8F6A");
        public static readonly Color ToastInfo = new Color(0.99f, 0.96f, 0.92f, 0.96f);
        public static readonly Color ToastDanger = new Color(0.76f, 0.28f, 0.22f, 0.96f);

        private static Sprite whiteSprite;
        private static Sprite panelSprite;
        private static Sprite pillSprite;
        private static Sprite dockButtonSprite;
        private static Sprite dockButtonPrimarySprite;
        private static TMP_FontAsset fontAsset;

        public static TMP_FontAsset Font
        {
            get
            {
                EnsureDefaultFont();
                return fontAsset;
            }
        }

        public static void EnsureDefaultFont()
        {
            if (fontAsset != null)
                return;

            fontAsset = TMP_Settings.defaultFontAsset;
            if (fontAsset != null)
                return;

            fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (fontAsset != null)
                return;

            foreach (TMP_FontAsset asset in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            {
                if (asset != null && asset.atlasTexture != null)
                {
                    fontAsset = asset;
                    return;
                }
            }

            UnityEngine.Font osFont = UnityEngine.Font.CreateDynamicFontFromOSFont(
                new[] { "Segoe UI", "Helvetica Neue", "Arial", "Sans Serif" }, 32);
            if (osFont == null)
                return;

            fontAsset = TMP_FontAsset.CreateFontAsset(
                osFont,
                32,
                4,
                GlyphRenderMode.SDFAA,
                512,
                512);
        }

        public static Sprite WhiteSprite => whiteSprite ??= CreateSolidSprite(Color.white);

        public static Sprite PanelSprite => panelSprite ??= CreateRoundedSprite(128, SurfaceRaised, 0.14f, 10f);
        public static Sprite PillSprite => pillSprite ??= CreateRoundedSprite(64, SurfaceMuted, 0.44f, 8f);
        public static Sprite DockButtonSprite => dockButtonSprite ??= CreateRoundedSprite(96, Surface, 0.4f, 8f);
        public static Sprite DockButtonPrimarySprite => dockButtonPrimarySprite ??= CreateRoundedSprite(96, AccentStrong, 0.4f, 8f);

        private static Sprite CreateSolidSprite(Color color)
        {
            var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var pixels = new Color[16];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = color;
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite CreateRoundedSprite(int size, Color fill, float radius01, float borderPx)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            float radius = size * radius01;
            var pixels = new Color[size * size];
            // Warm ink whisper edge — readable on cream, soft on coral primary.
            Color edge = new Color(0.42f, 0.34f, 0.26f, 0.22f);
            bool lightFill = fill.r + fill.g + fill.b > 1.6f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float sdf = RoundedBoxSdf(x + 0.5f, y + 0.5f, size - 1f, size - 1f, radius);
                    float alpha = Mathf.Clamp01(0.5f - sdf);
                    Color c = fill;

                    if (sdf > -borderPx && sdf < 0.5f)
                    {
                        float t = Mathf.Clamp01(1f - Mathf.Abs(sdf) / borderPx);
                        c = Color.Lerp(c, edge, t * (lightFill ? 0.65f : 0.4f));
                    }

                    if (sdf < 0f)
                    {
                        if (y > size * 0.78f)
                            c = Color.Lerp(c, lightFill ? new Color(0.55f, 0.42f, 0.30f, 1f) : Color.black, lightFill ? 0.06f : 0.12f);
                        else if (y < size * 0.12f)
                            c = Color.Lerp(c, Color.white, lightFill ? 0.10f : 0.06f);
                    }

                    c.a = alpha * fill.a;
                    pixels[y * size + x] = c;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();

            float slice = Mathf.Max(radius + 2f, borderPx + 2f);
            return Sprite.Create(
                texture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(slice, slice, slice, slice));
        }

        private static float RoundedBoxSdf(float px, float py, float width, float height, float radius)
        {
            float cx = width * 0.5f;
            float cy = height * 0.5f;
            float dx = Mathf.Abs(px - cx) - width * 0.5f + radius;
            float dy = Mathf.Abs(py - cy) - height * 0.5f + radius;
            float ax = Mathf.Max(dx, 0f);
            float ay = Mathf.Max(dy, 0f);
            return Mathf.Sqrt(ax * ax + ay * ay) - radius + Mathf.Min(Mathf.Max(dx, dy), 0f);
        }

        public static Color Hex(string hex)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color color))
                return color;
            return Color.white;
        }
    }
}
