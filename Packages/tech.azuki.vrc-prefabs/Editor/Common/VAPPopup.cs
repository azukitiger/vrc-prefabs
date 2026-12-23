using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    internal abstract class VAPPopup : PopupWindowContent {
        public override void OnGUI(Rect rect) { }

        public override void OnOpen() {
            var root = editorWindow.rootVisualElement;
            VAPUI.Padding(root.style, 4f);
            Build(root);
        }

        protected abstract void Build(VisualElement root);
    }
}
