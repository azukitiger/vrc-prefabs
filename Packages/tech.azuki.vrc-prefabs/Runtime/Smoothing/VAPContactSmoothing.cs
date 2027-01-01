using UnityEngine;
using UnityEngine.Animations;

namespace VAP {
    [HelpURL(VAPAvatar.Docs + "components/vrc-contact-smoothing--vrc-physbone-smoothing")]
    [AddComponentMenu("VAP/VRC Contact Smoothing (VAP)")]
    [Icon(VAPSmoothing.IconPath)]
    public class VAPContactSmoothing : VAPSmoothing {
        [Tooltip("Parameter of a VRC Contact Receiver on this object. If empty, the first one found is used.")]
        [NotKeyable]
        public string contactParameter = "";

        public override string InputParameter => contactParameter;
    }
}
