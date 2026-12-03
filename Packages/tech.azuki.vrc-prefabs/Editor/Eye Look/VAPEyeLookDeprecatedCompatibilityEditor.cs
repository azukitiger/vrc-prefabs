#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace VAP.Editor {
    [CustomEditor(typeof(VAPEyeLookDeprecatedCompatibility))]
    public class VAPEyeLookDeprecatedCompatibilityEditor : UnityEditor.Editor {
        public override VisualElement CreateInspectorGUI() {
            var root = new VisualElement();
            root.Add(new PropertyField(serializedObject.FindProperty(nameof(VAPEyeLookDeprecatedCompatibility.betterBlink)), "VAP Better Blink") { tooltip = "Uses the parameter names of the old VAP Better Blink prefab." });
            root.Add(new PropertyField(serializedObject.FindProperty(nameof(VAPEyeLookDeprecatedCompatibility.eyeRotation)), "VAP Eye Rotation") { tooltip = "Uses the parameter names of the old VAP Eye Rotation prefab." });
            VAPInspectorHeader.Attach(root, "VRC Eye Look Deprecated Compatibility", this);
            return VAPPrefabLock.AddEditButton(root, this);
        }
    }
}
#endif
