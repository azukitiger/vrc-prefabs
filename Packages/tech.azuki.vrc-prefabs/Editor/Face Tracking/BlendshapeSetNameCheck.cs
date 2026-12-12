#if UNITY_EDITOR
using UnityEditor;
using VRC.SDK3.Avatars.Components;

namespace VAP.Editor {
    internal static class BlendshapeSetNameCheck {
        internal static string EffectiveName(VAPFaceTrackingDebug debug) =>
            string.IsNullOrEmpty(debug.blendshapesSet?.setName) ? FaceTrackingDebugSetFiller.DefaultSetName : debug.blendshapesSet.setName;

        internal static string Conflict(VAPFaceTrackingDebug debug, VRCAvatarDescriptor descriptor) {
            if (debug == null || descriptor == null) {
                return null;
            }

            string name = EffectiveName(debug);
            using (var serializedObject = new SerializedObject(descriptor)) {
                var sets = serializedObject.FindProperty("faceTrackingBlendshapesSetList");
                if (sets != null) {
                    for (int index = 0; index < sets.arraySize; index++) {
                        if (sets.GetArrayElementAtIndex(index).FindPropertyRelative("setName").stringValue == name) {
                            return $"The avatar descriptor already has a Blendshapes Set named \"{name}\".";
                        }
                    }
                }
            }
            foreach (var other in descriptor.GetComponentsInChildren<VAPFaceTrackingDebug>(true)) {
                if (other != debug && EffectiveName(other) == name) {
                    return $"Another BlendShape Set component ({other.name}) on this avatar already uses the name \"{name}\".";
                }
            }

            return null;
        }
    }
}
#endif
