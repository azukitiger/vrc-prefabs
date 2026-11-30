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
        [Serializable]
        public class VerticalEaseOut : ISerializationCallbackReceiver {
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
            [HideInInspector]
            public float left = -1f;

            [NotKeyable]
            [HideInInspector]
            public float right = -1f;

            public float Left => useLeft ? amount : 0f;

            public float Right => useRight ? amount : 0f;

            public void OnBeforeSerialize() {
            }

            public void OnAfterDeserialize() {
                if (left < 0f && right < 0f) {
                    return;
                }
                float l = Mathf.Max(0f, left);
                float r = Mathf.Max(0f, right);
                amount = Mathf.Max(l, r);
                useLeft = l > 0f || r <= 0f;
                useRight = r > 0f || l <= 0f;
                left = -1f;
                right = -1f;
            }
        }

        [NotKeyable]
        public List<VerticalEaseOut> verticalEaseOuts = new List<VerticalEaseOut>();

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
