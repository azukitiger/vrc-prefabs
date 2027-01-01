using UnityEngine;
using UnityEngine.Animations;
using VRC.SDKBase;

namespace VAP {
    [HelpURL(VAPAvatar.Docs + "components/vrcfury-toggle")]
    [AddComponentMenu("VAP/VRCFury Toggle (VAP)")]
    [Icon(IconPath)]
    public class VAPToggle : MonoBehaviour, IEditorOnly, IVRCFuryWrapper {
        public const string IconPath = "Packages/tech.azuki.vrc-prefabs/Editor/Icons/VAP Toggle Icon.png";

        [NotKeyable]
        [HideInInspector] public Component toggle;
        [NotKeyable]
        public string menuPath = "";

        public Component Wrapped {
            get => toggle;
            set => toggle = value;
        }

        [NotKeyable]
        public bool overrideDefault;
        [NotKeyable]
        public bool defaultOn;
        [NotKeyable]
        [Range(0, 1)] public float defaultValue;
    }
}
