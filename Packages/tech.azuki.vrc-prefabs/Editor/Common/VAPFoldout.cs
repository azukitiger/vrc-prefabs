using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    internal static class VAPFoldout {
        internal static void Style(VisualElement root, Foldout foldout) {
            var style = root.style;
            style.marginTop = 6f;
            style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = Border;
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = 1f;
            style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = 3f;
            var body = foldout.contentContainer.style;
            body.marginLeft = 0f;
            body.paddingLeft = body.paddingRight = body.paddingTop = body.paddingBottom = 4f;
            body.borderTopWidth = 1f;
            body.borderTopColor = Border;
            var toggle = foldout.Q<Toggle>().style;
            toggle.height = 26f;
            toggle.marginLeft = toggle.marginRight = toggle.marginTop = toggle.marginBottom = 0f;
            toggle.paddingLeft = 4f;
        }

        internal static Color Border => VAPUI.Separator;

        internal static Color DisabledText => VAPUI.SkinColor(new Color(0.6f, 0.6f, 0.6f), new Color(1f, 1f, 1f, 0.45f));
    }
}
