#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using AnimatorController = UnityEditor.Animations.AnimatorController;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    [CustomEditor(typeof(VAPDescriptorExpressions))]
    public class VAPDescriptorExpressionsEditor : VAPExpressionsEditor {
        const string Title = "VRC Avatar Descriptor Enhancements";
        static readonly GUIContent FoundLabel = new GUIContent("Avatar Descriptor found",
            "The menu, parameters and playable layers come from the avatar's descriptor. The files are never changed; values set below are applied to copies at build time.");

        VAPDescriptorExpressions Owner => target as VAPDescriptorExpressions;

        bool Usable => Owner != null && Owner.Descriptor != null && Owner.Other() == null;

        IEnumerable<AnimatorController> Controllers() => ControllerCopy.DescriptorControllers(Owner != null ? Owner.Descriptor : null).ToList();

        public override VisualElement CreateInspectorGUI() {
            var content = new VisualElement();
            var root = VAPUI.OnlyOne(Title, () => Owner != null ? Owner.Other() : null, content);
            var found = new Label(FoundLabel.text) { tooltip = FoundLabel.tooltip, style = { fontSize = 10f } };
            content.Add(found);
            content.Add(new ExpressionsSections(this, Controllers).Build(() => Owner != null && Owner.Other() == null));
            var empty = new HelpBox("The descriptor has no Expressions Menu or Parameters.", HelpBoxMessageType.Info) { style = { marginTop = 6f } };
            content.Add(empty);
            var menu = Contents(() => Usable && (Owner.RootMenus().Count > 0 || Owner.ParameterAssets().Count > 0) ? Owner : null);
            menu.style.marginTop = 2f;
            content.Add(menu);
            void Refresh() {
                found.style.display = Owner != null && Owner.Descriptor != null ? DisplayStyle.Flex : DisplayStyle.None;
                bool none = Usable && Owner.RootMenus().Count == 0 && Owner.ParameterAssets().Count == 0;
                empty.style.display = none ? DisplayStyle.Flex : DisplayStyle.None;
            }
            Refresh();
            VAPUI.Every(content, 300, Refresh);
            VAPInspectorHeader.Attach(root, Title, this);
            return VAPPrefabLock.AddEditButton(root, this);
        }
    }
}
#endif
