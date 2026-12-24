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

        VAPDescriptorExpressions Owner => target as VAPDescriptorExpressions;

        bool Usable => Owner != null && Owner.Descriptor != null && Owner.Other() == null;

        IEnumerable<AnimatorController> Controllers() => ControllerCopy.DescriptorControllers(Owner != null ? Owner.Descriptor : null).ToList();

        public override VisualElement CreateInspectorGUI() {
            var content = new VisualElement();
            var root = VAPUI.OnlyOne(Title, () => Owner != null ? Owner.Other() : null, content);
            var empty = new HelpBox("The descriptor has no Expressions Menu or Parameters.", HelpBoxMessageType.Info);
            var menu = Contents(() => Usable && (Owner.RootMenus().Count > 0 || Owner.ParameterAssets().Count > 0) ? Owner : null);
            var sections = new ExpressionsSections(this, Controllers);
            var extra = sections.Build(() => Owner != null && Owner.Other() == null);
            Group(content, 0, new[] { extra }, new[] { empty, menu }, sections.Audio);
            void Refresh() {
                bool none = Usable && Owner.RootMenus().Count == 0 && Owner.ParameterAssets().Count == 0;
                VAPUI.SetVisible(empty, none);
            }
            Refresh();
            VAPUI.Every(content, 300, Refresh);
            VAPInspectorHeader.Attach(root, Title, this, warnInPrefabs: true);
            content.Add(sections.Preview);
            return VAPPrefabLock.AddEditButton(root, this);
        }
    }
}
