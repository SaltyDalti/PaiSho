#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace PaiSho.EditorTools
{
    /// <summary>Editor playtest helper — Unity 6 Game view often sticks at 2× and crops the board.</summary>
    public static class GameViewScaleMenu
    {
        [MenuItem("Pai Sho/Dev/Game View Scale 1x")]
        public static void ScaleOne()
        {
            Type gameViewType = Type.GetType("UnityEditor.GameView,UnityEditor");
            if (gameViewType == null)
            {
                Debug.LogWarning("GameView type missing");
                return;
            }

            EditorWindow gameView = EditorWindow.GetWindow(gameViewType, false, null, false);
            if (gameView == null)
            {
                Debug.LogWarning("No GameView window");
                return;
            }

            FieldInfo zoomField = gameViewType.GetField("m_ZoomArea", BindingFlags.Instance | BindingFlags.NonPublic);
            object zoom = zoomField?.GetValue(gameView);
            FieldInfo scaleField = zoom?.GetType().GetField(
                "m_Scale", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (scaleField == null || scaleField.FieldType != typeof(Vector2))
            {
                Debug.LogWarning("ZoomArea.m_Scale missing");
                return;
            }

            Vector2 before = (Vector2)scaleField.GetValue(zoom);
            scaleField.SetValue(zoom, Vector2.one);
            gameView.Repaint();
            Debug.Log($"[Dev] Game view scale {before} → {scaleField.GetValue(zoom)}");
        }
    }
}
#endif
