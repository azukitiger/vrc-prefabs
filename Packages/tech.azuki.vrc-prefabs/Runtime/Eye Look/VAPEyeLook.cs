using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;

namespace VAP {
    [HelpURL(VAPAvatar.Docs + "#-vrc-eye-look")]
    [AddComponentMenu("VAP/VRC Eye Look")]
    [Icon(VAPFaceTrackingDebug.IconPath)]
    public class VAPEyeLook : MonoBehaviour, IEditorOnly {
        public enum FadeDirection {
            Vertical,
            All,
        }

        [Serializable]
        public class Fade {
            [NotKeyable]
            public string blendshape = "";

            [NotKeyable]
            [Range(0f, 1f)]
            public float amount;

            [NotKeyable]
            public bool useLeft = true;

            [NotKeyable]
            public bool useRight = true;

            [NotKeyable]
            public FadeDirection direction = FadeDirection.Vertical;

            public float Left => useLeft ? amount : 0f;

            public float Right => useRight ? amount : 0f;
        }

        [NotKeyable]
        public List<Fade> verticalEaseOuts = new List<Fade>();

        [Serializable]
        public class ForceBlink {
            [NotKeyable]
            public string parameter = "";

            [NotKeyable]
            public float inputFrom;

            [NotKeyable]
            public float inputTo = 1f;

            [NotKeyable]
            public float outputFrom;

            [NotKeyable]
            public float outputTo = 1f;

            [NotKeyable]
            public bool useLeft = true;

            [NotKeyable]
            public bool useRight = true;
        }

        [NotKeyable]
        public List<ForceBlink> forceBlinks = new List<ForceBlink>();

        [NotKeyable] public string lookUpLeft = "";
        [NotKeyable] public string lookDownLeft = "";
        [NotKeyable] public string lookInLeft = "";
        [NotKeyable] public string lookOutLeft = "";
        [NotKeyable] public string lookUpRight = "";
        [NotKeyable] public string lookDownRight = "";
        [NotKeyable] public string lookInRight = "";
        [NotKeyable] public string lookOutRight = "";
        [NotKeyable] public string rotateUpLeft = "";
        [NotKeyable] public string rotateDownLeft = "";
        [NotKeyable] public string rotateInLeft = "";
        [NotKeyable] public string rotateOutLeft = "";
        [NotKeyable] public string rotateUpRight = "";
        [NotKeyable] public string rotateDownRight = "";
        [NotKeyable] public string rotateInRight = "";
        [NotKeyable] public string rotateOutRight = "";

        public static bool UsesDescriptor(VRCAvatarDescriptor descriptor) =>
            descriptor != null && (descriptor.customEyeLookSettings.leftEye != null || descriptor.customEyeLookSettings.rightEye != null);
    }
}
