using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    [CustomEditor(typeof(VAPFullController))]
    public class VAPFullControllerEditor : VAPExpressionsEditor {
        readonly WrappedEditor wrap = new WrappedEditor(FullControllerSource.FeatureType, "VRCFury Full Controller", "VAP.FullController.Open.");

        VAPFullController Owner => (VAPFullController)wrap.Owner;
        Component Wrapped => wrap.Wrapped;

        void OnEnable() => wrap.Enable(this);

        void OnDisable() => wrap.Disable();

        protected override VisualElement MenuPath() => VAPMenuUI.PathField(() => serializedObject, "menuPath", () => Owner != null ? Owner.DefaultMenuPath : "", false);

        VisualElement Top() {
            var root = new VisualElement();
            var empty = new HelpBox("The Full Controller below has no menu or parameters yet.", HelpBoxMessageType.Info);
            root.Add(empty);
            bool HasContents() => Owner.RootMenus().Count > 0 || Owner.ParameterAssets().Count > 0;
            root.Add(Contents(() => Owner != null && Wrapped != null && HasContents() ? Owner : null));
            void Refresh() {
                bool ready = Owner != null && Wrapped != null;
                if (ready) {
                    FullControllerSource.Resolve(Owner);
                }
                VAPUI.SetVisible(empty, ready && !HasContents());
            }
            Refresh();
            VAPUI.Every(root, 300, Refresh);
            return root;
        }

        IEnumerable<Object> Controllers() => ControllerCopy.FullControllerReferences(Wrapped);

        (string, string, bool) Info() => ("Full Controller", string.Join(", ", Controllers().Where(asset => asset != null).Select(asset => asset.name)), VRCFuryWrap.ContentChanged(Wrapped));

        public override VisualElement CreateInspectorGUI() {
            var top = Top();
            var sections = new ExpressionsSections(this, () => ControllerCopy.FullControllers(Wrapped).ToList());
            var extra = sections.Build();
            var root = wrap.Build(this, top, Info, extra, "The VRCFury Full Controller's own settings.");
            if (top.parent == root) {
                var section = root.ElementAt(root.IndexOf(top) + 1);
                var audio = sections.Audio;
                Group(root, root.IndexOf(top), "The controller and the parameters it adds.", new[] { section, extra }, new[] { top, audio });
            }
            return VAPPrefabLock.AddEditButton(root, this);
        }
    }
}
