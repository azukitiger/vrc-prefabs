#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    [CustomEditor(typeof(VAPRemoveEmptySubMenus))]
    public class VAPRemoveEmptySubMenusEditor : UnityEditor.Editor {
        static readonly GUIContent Status = new GUIContent("Empty sub menus are removed at build time",
            "Runs after VRCFury. Sub menu items whose menu is missing, has no items, or only leads to other empty menus (including menus that only link to each other) are removed. Menu files are never changed.");

        public override VisualElement CreateInspectorGUI() {
            var content = new VisualElement();
            var remover = target as VAPRemoveEmptySubMenus;
            var root = VAPUI.OnlyOne("VRC Remove Empty SubMenus", () => remover != null ? VAPAvatar.Other(remover) : null, content);
            var label = new Label(Status.text) { tooltip = Status.tooltip, style = { fontSize = 10f } };
            content.Add(label);
            void Refresh() => label.style.display = remover != null && VAPAvatar.Descriptor(remover) != null ? DisplayStyle.Flex : DisplayStyle.None;
            Refresh();
            VAPUI.Every(content, 500, Refresh);
            VAPInspectorHeader.Attach(root, "VRC Remove Empty SubMenus", this);
            return root;
        }
    }
}
#endif
