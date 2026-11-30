#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    [CustomEditor(typeof(VAPEyeLookDeprecatedCompatibility))]
    public class VAPEyeLookDeprecatedCompatibilityEditor : UnityEditor.Editor {
        static readonly GUIContent BetterBlinkLabel = new GUIContent("VAP Better Blink");
        static readonly GUIContent EyeRotationLabel = new GUIContent("VAP Eye Rotation");

        public override VisualElement CreateInspectorGUI() => VAPPrefabLock.AddEditButton(VAPInspectorHeader.Create("VRC Eye Look Deprecated Compatibility", DrawFields, this), this);

        void DrawFields() {
            if (target == null) {
                return;
            }

            serializedObject.Update();
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(VAPEyeLookDeprecatedCompatibility.betterBlink)), BetterBlinkLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(VAPEyeLookDeprecatedCompatibility.eyeRotation)), EyeRotationLabel);
            serializedObject.ApplyModifiedProperties();
        }
    }
}
#endif
