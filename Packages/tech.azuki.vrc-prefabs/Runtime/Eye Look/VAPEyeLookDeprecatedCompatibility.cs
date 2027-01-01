using UnityEngine;
using UnityEngine.Animations;
using VRC.SDKBase;

namespace VAP {
    [HelpURL(VAPAvatar.Docs + "components/vrc-eye-look-deprecated-compatibility")]
    [AddComponentMenu("VAP/VRC Eye Look Deprecated Compatibility (VAP)")]
    [Icon(VAPFaceTrackingDebug.IconPath)]
    public class VAPEyeLookDeprecatedCompatibility : MonoBehaviour, IEditorOnly {
        [NotKeyable]
        public bool betterBlink = true;

        [NotKeyable]
        public bool eyeRotation = true;
    }
}
