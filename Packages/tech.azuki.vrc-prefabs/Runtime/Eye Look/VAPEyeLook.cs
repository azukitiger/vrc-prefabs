using UnityEngine;
using UnityEngine.Animations;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;

namespace VAP {
    [HelpURL(VAPAvatar.Docs + "#-vrc-eye-look")]
    [AddComponentMenu("VAP/VRC Eye Look")]
    [Icon(VAPFaceTrackingDebug.IconPath)]
    public class VAPEyeLook : MonoBehaviour, IEditorOnly {
        [HideInInspector]
        [NotKeyable]
        public bool oldBetterBlink;

        [HideInInspector]
        [NotKeyable]
        public bool oldEyeRotation;

        [HideInInspector]
        [NotKeyable]
        public string[] oldPrefabPaths = new string[0];

        public static bool UsesDescriptor(VRCAvatarDescriptor descriptor) =>
            descriptor != null && (descriptor.customEyeLookSettings.leftEye != null || descriptor.customEyeLookSettings.rightEye != null);
    }
}
