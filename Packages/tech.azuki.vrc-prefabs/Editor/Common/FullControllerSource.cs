#if UNITY_EDITOR
using UnityEditor;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace VAP.Editor {
    internal static class FullControllerSource {
        internal const string FeatureType = "VF.Model.Feature.FullController";

        internal static void WriteMenuPath(VAPFullController fullController, bool record) {
            if (fullController.wrapped == null || MenuPaths.Clean(fullController.menuPath).Length == 0) {
                return;
            }

            Resolve(fullController);
            string common = fullController.DefaultMenuPath;
            if (common.Length == 0) {
                return;
            }

            using var serializedObject = new SerializedObject(fullController.wrapped);
            var menus = VRCFuryWrap.Content(serializedObject)?.FindPropertyRelative("menus");
            for (int index = 0; menus != null && index < menus.arraySize; index++) {
                var prefix = menus.GetArrayElementAtIndex(index).FindPropertyRelative("prefix");
                if (prefix != null) {
                    prefix.stringValue = MenuPaths.Apply(MenuPaths.Clean(prefix.stringValue), common, fullController.menuPath);
                }
            }
            VAPEditorGUI.ApplyProperties(serializedObject, record);

            fullController.menuPath = "";
            Resolve(fullController);
        }

        internal static void Resolve(VAPFullController fullController) {
            fullController.menus.Clear();
            fullController.menuPrefixes.Clear();
            fullController.parameterFiles.Clear();
            if (fullController.wrapped == null) {
                return;
            }

            using var serializedObject = new SerializedObject(fullController.wrapped);
            var content = VRCFuryWrap.Content(serializedObject);
            if (!VRCFuryWrap.IsFeature(content, FeatureType)) {
                return;
            }

            var menus = content.FindPropertyRelative("menus");
            for (int index = 0; menus != null && index < menus.arraySize; index++) {
                var entry = menus.GetArrayElementAtIndex(index);
                if (entry.FindPropertyRelative("menu.objRef")?.objectReferenceValue is VRCExpressionsMenu menu) {
                    fullController.menus.Add(menu);
                    fullController.menuPrefixes.Add(entry.FindPropertyRelative("prefix")?.stringValue ?? "");
                }
            }
            var parameterEntries = content.FindPropertyRelative("prms");
            for (int index = 0; parameterEntries != null && index < parameterEntries.arraySize; index++) {
                if (parameterEntries.GetArrayElementAtIndex(index).FindPropertyRelative("parameters.objRef")?.objectReferenceValue is VRCExpressionParameters parameters) {
                    fullController.parameterFiles.Add(parameters);
                }
            }
        }
    }
}
#endif
