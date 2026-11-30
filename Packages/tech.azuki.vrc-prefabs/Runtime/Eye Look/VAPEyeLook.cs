using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;

namespace VAP {
    [HelpURL(VAPAvatar.Docs + "#-vrc-eye-look")]
    [AddComponentMenu("VAP/VRC Eye Look")]
    [Icon(VAPFaceTrackingDebug.IconPath)]
    public class VAPEyeLook : MonoBehaviour, IEditorOnly {
        public static bool UsesDescriptor(VRCAvatarDescriptor descriptor) =>
            descriptor != null && (descriptor.customEyeLookSettings.leftEye != null || descriptor.customEyeLookSettings.rightEye != null);
    }
}
