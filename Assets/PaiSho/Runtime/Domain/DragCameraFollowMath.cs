namespace PaiSho.Domain
{
    /// <summary>
    /// Pure screen-edge math for gentle camera follow while dragging a tile.
    /// Zero push inside the safe inset; ramps to ±1 at the screen rim.
    /// </summary>
    public static class DragCameraFollowMath
    {
        public const float DefaultEdgeInsetFraction = 0.2f;

        /// <summary>
        /// Computes normalized edge push (-1..1 per axis) from a screen-space pointer.
        /// <paramref name="edgeInsetFraction"/> is the outer band that triggers follow
        /// (e.g. 0.2 = outer 20% of each side). Values are clamped to (0.05, 0.45).
        /// </summary>
        public static void ComputeEdgePush(
            float screenX,
            float screenY,
            float screenWidth,
            float screenHeight,
            float edgeInsetFraction,
            out float pushX,
            out float pushY)
        {
            pushX = 0f;
            pushY = 0f;

            if (screenWidth <= 1f || screenHeight <= 1f)
                return;

            float inset = edgeInsetFraction;
            if (inset < 0.05f)
                inset = 0.05f;
            else if (inset > 0.45f)
                inset = 0.45f;

            float nx = screenX / screenWidth;
            float ny = screenY / screenHeight;

            pushX = AxisPush(nx, inset);
            pushY = AxisPush(ny, inset);
        }

        /// <summary>True when either axis has a non-zero edge push.</summary>
        public static bool IsOutsideSafeInset(
            float screenX,
            float screenY,
            float screenWidth,
            float screenHeight,
            float edgeInsetFraction)
        {
            ComputeEdgePush(screenX, screenY, screenWidth, screenHeight, edgeInsetFraction, out float x, out float y);
            return x != 0f || y != 0f;
        }

        private static float AxisPush(float normalized, float inset)
        {
            if (normalized < inset)
            {
                float t = 1f - (normalized / inset);
                return -Clamp01(t);
            }

            float high = 1f - inset;
            if (normalized > high)
            {
                float t = (normalized - high) / inset;
                return Clamp01(t);
            }

            return 0f;
        }

        private static float Clamp01(float value)
        {
            if (value < 0f)
                return 0f;
            if (value > 1f)
                return 1f;
            return value;
        }
    }
}
