using UnityEngine;
using UnityEngine.Animations;
using VRC.SDKBase;

namespace VAP {
    [HelpURL(VAPAvatar.Docs + "components/rig-floor-adjuster")]
    [AddComponentMenu("VAP/Rig Floor Adjuster (VAP)")]
    [Icon(IconPath)]
    public class VAPFloorAdjuster : MonoBehaviour, IEditorOnly {
        public const string IconPath = "Packages/tech.azuki.vrc-prefabs/Editor/Icons/VAP Rig Floor Adjuster Icon.png";

        [Tooltip("How far to move the armature, in meters. Positive moves the avatar up, negative moves it down. The view position moves by the same amount.")]
        [NotKeyable]
        public float height;
    }
}
