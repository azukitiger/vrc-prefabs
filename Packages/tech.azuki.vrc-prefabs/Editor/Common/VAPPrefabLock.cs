using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    public static class VAPPrefabLock {
        public static bool IsFromPrefab(Object target) {
            if (!(target is Component component) || component == null || !PrefabUtility.IsPartOfPrefabInstance(component)) {
                return false;
            }

            return !PrefabUtility.IsAddedComponentOverride(component);
        }

        public static VisualElement AddEditButton(VisualElement root, UnityEditor.Editor editor) {
            VAPInspectorHeader.AddEditButton(root, editor);
            return root;
        }

        public static void Open(Object target) {
            var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(target) as Component;
            if (source == null) {
                return;
            }

            EditorUtility.OpenPropertyEditor(source);
        }
    }
}
