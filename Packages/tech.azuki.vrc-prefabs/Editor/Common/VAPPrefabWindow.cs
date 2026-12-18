using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    public class VAPPrefabWindow : EditorWindow {
        [SerializeField] Component target;

        string focusedText;

        string Path => target != null ? AssetDatabase.GetAssetPath(target) : null;

        internal static void Open(Component source) {
            var window = CreateInstance<VAPPrefabWindow>();
            window.target = source;
            window.titleContent = new GUIContent(source.transform.root.name, EditorGUIUtility.IconContent("Prefab Icon").image);
            window.Show();
        }

        void CreateGUI() {
            if (target == null) {
                return;
            }

            rootVisualElement.RegisterCallback<FocusInEvent>(focus => focusedText = Text(focus.target as VisualElement), TrickleDown.TrickleDown);
            rootVisualElement.RegisterCallback<FocusOutEvent>(_ => focusedText = null, TrickleDown.TrickleDown);
            var scroll = new ScrollView();
            scroll.Add(new InspectorElement(target));
            rootVisualElement.Add(scroll);
        }

        void OnInspectorUpdate() {
            if (target == null) {
                Close();
                return;
            }

            string text = Text(rootVisualElement.focusController?.focusedElement as VisualElement);
            bool typing = text != null && focusedText != null && text != focusedText;
            hasUnsavedChanges = typing || AssetDatabase.LoadAllAssetsAtPath(Path).Any(EditorUtility.IsDirty);
            saveChangesMessage = "Prefab '" + target.transform.root.name + "' has been modified. Do you want to save the changes?";
        }

        static string Text(VisualElement element) {
            for (; element != null; element = element.parent) {
                if (element is TextField textField) {
                    return textField.text;
                }
                if (element is FloatField floatField) {
                    return floatField.text;
                }
                if (element is IntegerField integerField) {
                    return integerField.text;
                }
            }
            return null;
        }

        void Commit() {
            (rootVisualElement.focusController?.focusedElement as VisualElement)?.Blur();
        }

        public override void SaveChanges() {
            Commit();
            AssetDatabase.SaveAssetIfDirty(AssetDatabase.GUIDFromAssetPath(Path));
            base.SaveChanges();
        }

        public override void DiscardChanges() {
            Commit();
            AssetDatabase.ImportAsset(Path, ImportAssetOptions.ForceUpdate);
            base.DiscardChanges();
        }
    }
}
