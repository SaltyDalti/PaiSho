using UnityEngine;

namespace PaiSho.Game
{
    /// <summary>Short-lived on-screen message for invalid clicks and other player feedback.</summary>
    public static class GameplayFeedback
    {
        private static string message;
        private static float showUntil;
        private static float showStart;
        private static float popScale = 1f;
        private static float popVelocity;
        private static bool isError;

        /// <summary>True while the active toast is an illegal / reject banner.</summary>
        public static bool IsErrorActive =>
            isError && !string.IsNullOrEmpty(message) && Time.unscaledTime <= showUntil;

        public static void Show(string text, float durationSeconds = 4f)
        {
            ShowInternal(text, durationSeconds, error: false);
        }

        /// <summary>Stronger illegal / reject feedback — longer dwell, harder pop, danger toast tint.</summary>
        public static void ShowError(string text, float durationSeconds = 4.5f)
        {
            ShowInternal(text, durationSeconds, error: true);
        }

        private static void ShowInternal(string text, float durationSeconds, bool error)
        {
            if (string.IsNullOrWhiteSpace(text))
                return;

            // Headless self-play can fire thousands of these — skip UI/audio/log spam.
            if (HeadlessActionExecutor.IsActive)
                return;

            message = text;
            isError = error;
            showStart = Time.unscaledTime;
            float dwell = GameSession.ReduceMotion
                ? Mathf.Min(durationSeconds, error ? 3.2f : 2.6f)
                : durationSeconds;
            showUntil = showStart + dwell;
            popScale = error ? 0.72f : 0.82f;
            popVelocity = 0f;
            DebugLogger.LogWarning(text);
            UiAudio.Instance?.PlayBack();
        }

        public static bool TryGetMessage(out string text)
        {
            if (string.IsNullOrEmpty(message) || Time.unscaledTime > showUntil)
            {
                text = null;
                return false;
            }

            text = message;
            return true;
        }

        public static float GetDisplayAlpha()
        {
            if (string.IsNullOrEmpty(message) || Time.unscaledTime > showUntil)
                return 0f;

            float age = Time.unscaledTime - showStart;
            float fadeIn = UiFeel.OutBack(Mathf.Clamp01(age / (isError ? 0.18f : 0.28f)));
            float fadeOut = Mathf.Clamp01((showUntil - Time.unscaledTime) / 0.45f);
            return fadeIn * fadeOut;
        }

        public static float GetSlideOffset()
        {
            if (GameSession.ReduceMotion)
                return 0f;

            float alpha = GetDisplayAlpha();
            float distance = isError ? 28f : 18f;
            return Mathf.Lerp(distance, 0f, alpha);
        }

        public static float GetPopScale()
        {
            if (string.IsNullOrEmpty(message) || Time.unscaledTime > showUntil)
                return 1f;

            if (GameSession.ReduceMotion)
                return 1f;

            float frequency = isError ? 9.5f : 7f;
            float damping = isError ? 0.52f : 0.62f;
            UiFeel.Spring(ref popScale, 1f, ref popVelocity, Time.unscaledDeltaTime, frequency, damping);
            return popScale;
        }

        public static void Clear()
        {
            message = null;
            showUntil = 0f;
            showStart = 0f;
            popScale = 1f;
            popVelocity = 0f;
            isError = false;
        }
    }
}
