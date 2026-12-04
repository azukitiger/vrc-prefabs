#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    [CustomEditor(typeof(VAPFloorAdjuster))]
    [CanEditMultipleObjects]
    public class VAPFloorAdjusterEditor : UnityEditor.Editor {
        static readonly GUIContent HeightLabel = new GUIContent("Armature Height Offset (m)",
            "How far to move the armature, in meters. Positive moves the avatar up, negative moves it down. The view position moves by the same amount.");

        public override VisualElement CreateInspectorGUI() {
            var content = new VisualElement();
            var root = VAPUI.OnlyOne("Rig Floor Adjuster", () => {
                var adjuster = target as VAPFloorAdjuster;
                return adjuster != null && targets.Length == 1 && VAPAvatar.Descriptor(adjuster) != null ? VAPAvatar.Other(adjuster, false) : null;
            }, content);
            var height = new PropertyField(serializedObject.FindProperty(nameof(VAPFloorAdjuster.height)), HeightLabel.text) { tooltip = HeightLabel.tooltip };
            content.Add(height);
            var note = new Label { style = { whiteSpace = WhiteSpace.Normal } };
            content.Add(note);
            void Refresh() {
                if (target == null) {
                    return;
                }
                serializedObject.Update();
                var prop = serializedObject.FindProperty(nameof(VAPFloorAdjuster.height));
                bool show = !prop.hasMultipleDifferentValues && Mathf.Abs(prop.floatValue) >= 0.0005f;
                note.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                if (show) {
                    float currentHeight = prop.floatValue;
                    note.text = $"The armature moves {(currentHeight > 0 ? "up" : "down")} {Mathf.Abs(currentHeight) * 100f:0.0} cm at build time.";
                }
            }
            Refresh();
            VAPUI.Every(content, 250, Refresh);
            VAPInspectorHeader.Attach(root, "Rig Floor Adjuster", this);
            return root;
        }
    }
}
#endif
