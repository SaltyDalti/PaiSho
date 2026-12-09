#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace PaiSho.EditorTools
{
    /// <summary>
    /// Editor playtest helper — reset Game view zoom to the fit/default scale and recenter.
    /// Forcing absolute 1× with zero translation often pans onto empty Free-Aspect padding.
    /// </summary>
    public static class GameViewScaleMenu
    {
        [InitializeOnLoadMethod]
        private static void AutoResetOnPlay()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                EditorApplication.delayCall += ScaleOne;
                EditorApplication.delayCall += () => EditorApplication.delayCall += ScaleOne;
            }
        }

        [MenuItem("Pai Sho/Dev/Game View Scale 1x")]
        public static void ScaleOne()
        {
            Type gameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (gameViewType == null)
            {
                Debug.LogWarning("GameView type missing");
                return;
            }

            UnityEngine.Object[] views = Resources.FindObjectsOfTypeAll(gameViewType);
            if (views == null || views.Length == 0)
            {
                Debug.LogWarning("No GameView window");
                return;
            }

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            foreach (UnityEngine.Object obj in views)
            {
                if (obj is not EditorWindow gameView)
                    continue;

                FieldInfo zoomField = gameViewType.GetField("m_ZoomArea", flags);
                FieldInfo defaultScaleField = gameViewType.GetField("m_defaultScale", flags);
                object zoom = zoomField?.GetValue(gameView);
                if (zoom == null)
                    continue;

                Type zoomType = zoom.GetType();
                FieldInfo scaleField = zoomType.GetField("m_Scale", flags);
                if (scaleField == null || scaleField.FieldType != typeof(Vector2))
                {
                    Debug.LogWarning("ZoomArea.m_Scale missing");
                    continue;
                }

                Vector2 before = (Vector2)scaleField.GetValue(zoom);

                float fit = 1f;
                if (defaultScaleField != null && defaultScaleField.FieldType == typeof(float))
                {
                    float d = (float)defaultScaleField.GetValue(gameView);
                    if (d > 0.05f && d < 16f)
                        fit = d;
                }

                // Prefer GameView's own configure path so translation matches the render target.
                MethodInfo configure = gameViewType.GetMethod("ConfigureZoomArea", flags, null, Type.EmptyTypes, null)
                    ?? gameViewType.GetMethod("UpdateZoomAreaAndParent", flags, null, Type.EmptyTypes, null);
                configure?.Invoke(gameView, null);

                // Re-read default after configure (it recomputes fit).
                if (defaultScaleField != null && defaultScaleField.FieldType == typeof(float))
                {
                    float d = (float)defaultScaleField.GetValue(gameView);
                    if (d > 0.05f && d < 16f)
                        fit = d;
                }

                Vector2 target = new Vector2(fit, fit);
                MethodInfo setTransform = zoomType.GetMethod(
                    "SetTransform",
                    flags,
                    null,
                    new[] { typeof(Vector2), typeof(Vector2) },
                    null);
                if (setTransform != null)
                    setTransform.Invoke(zoom, new object[] { Vector2.zero, target });
                else
                    scaleField.SetValue(zoom, target);

                gameView.Repaint();
                Vector2 after = (Vector2)scaleField.GetValue(zoom);
                Debug.Log($"[Dev] Game view scale {before} → {after} (fit={fit:0.###})");
            }
        }
    }
}
#endif
