#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    internal static class VAPFoldout {
        internal static void StyleBox(VisualElement root, VisualElement body, bool enabled) {
            var style = root.style;
            style.marginTop = 6f;
            style.backgroundColor = Background(enabled);
            var border = new Color(0f, 0f, 0f, 0.35f);
            style.borderTopColor = style.borderBottomColor = border;
            style.borderLeftColor = style.borderRightColor = border;
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = 1f;
            style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = 3f;
            body.style.paddingLeft = 4f;
            body.style.paddingRight = 4f;
            body.style.paddingBottom = 4f;
        }

        internal static Color DisabledText => EditorGUIUtility.isProSkin ? new Color(0.6f, 0.6f, 0.6f) : new Color(1f, 1f, 1f, 0.45f);

        internal static Color Background(bool enabled) {
            if (!enabled) {
                return EditorGUIUtility.isProSkin ? new Color(1f, 1f, 1f, 0.11f) : new Color(1f, 1f, 1f, 0.6f);
            } else {
                return EditorGUIUtility.isProSkin ? new Color(1f, 1f, 1f, 0.05f) : new Color(1f, 1f, 1f, 0.35f);
            }
        }
    }
}
#endif
