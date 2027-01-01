using UnityEngine;

namespace VAP {
    [HelpURL(VAPAvatar.Docs + "components/vrc-face-tracking-blendshape-set")]
    [AddComponentMenu("VAP/VRC Face Tracking BlendShape Set (VAP)")]
    [Icon(FaceTrackingIconPath)]
    public class VAPFaceTrackingDebug : VAPBlendshapeSetBase {
        protected override string DefaultSetName => "Debug";

        void Reset() => blendshapesSet = NewSet();
    }
}
