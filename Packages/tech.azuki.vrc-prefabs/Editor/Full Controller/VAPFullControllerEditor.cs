#if UNITY_EDITOR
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
                empty.style.display = ready && !HasContents() ? DisplayStyle.Flex : DisplayStyle.None;
            }
            Refresh();
            VAPUI.Every(root, 300, Refresh);
            return root;
        }

        IEnumerable<Object> Controllers() {
            if (Wrapped == null) {
                yield break;
            }

            using var so = new SerializedObject(Wrapped);
            var controllers = so.FindProperty("content.controllers");
            for (int index = 0; index < (controllers?.arraySize ?? 0); index++) {
                yield return controllers.GetArrayElementAtIndex(index).FindPropertyRelative("controller.objRef")?.objectReferenceValue;
            }
        }

        (string, string, bool) Info() => ("Full Controller", string.Join(", ", Controllers().Where(asset => asset != null).Select(asset => asset.name)), VRCFuryWrap.ContentChanged(Wrapped));

        public override VisualElement CreateInspectorGUI() => VAPPrefabLock.AddEditButton(wrap.Build(this, Top(), Info,
            new ExpressionsSections(this, () => ControllerCopy.FullControllers(Wrapped).ToList()).Build(), false,
            "The VRCFury Full Controller's own settings: its controllers, menus and parameters."), this);
    }
}
#endif
