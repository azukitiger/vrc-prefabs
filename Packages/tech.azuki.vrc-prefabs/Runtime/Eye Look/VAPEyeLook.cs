using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using VRC.SDKBase;

namespace VAP {
    [HelpURL(VAPAvatar.Docs + "#-vrc-eye-look")]
    [AddComponentMenu("VAP/VRC Eye Look (VAP)")]
    [Icon(IconPath)]
    public class VAPEyeLook : MonoBehaviour, IEditorOnly {
        public const string IconPath = "Packages/tech.azuki.vrc-prefabs/Editor/Icons/VAP Eye Look Icon.png";

        public enum FadeDirection {
            Vertical,
            All,
        }

        public enum ForceBlinkMode {
            Blend,
            Additive,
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
        public class Threshold {
            [NotKeyable]
            public float value;

            [NotKeyable]
            [Range(0f, 1f)]
            public float blink;
        }

        [Serializable]
        public class ForceBlink : ISerializationCallbackReceiver {
            [NotKeyable]
            public string parameter = "";

            [NotKeyable]
            public List<Threshold> thresholds = new List<Threshold>();

            [NotKeyable]
            public ForceBlinkMode mode = ForceBlinkMode.Blend;

            [NotKeyable]
            public bool useLeft = true;

            [NotKeyable]
            public bool useRight = true;

            [NotKeyable]
            [HideInInspector]
            public bool migrated;

            [NotKeyable]
            [HideInInspector]
            public float inputFrom;

            [NotKeyable]
            [HideInInspector]
            public float inputTo = 1f;

            [NotKeyable]
            [HideInInspector]
            public float outputFrom;

            [NotKeyable]
            [HideInInspector]
            public float outputTo = 1f;

            public void OnBeforeSerialize() {
            }

            public void OnAfterDeserialize() {
                if (migrated) {
                    return;
                }
                thresholds = new List<Threshold> {
                    new Threshold { value = inputFrom, blink = outputFrom },
                    new Threshold { value = inputTo, blink = outputTo },
                };
                migrated = true;
            }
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

        [Serializable]
        public class EyeRange {
            [NotKeyable]
            public bool overridden;

            [NotKeyable]
            public float min;

            [NotKeyable]
            public float max;
        }

        [NotKeyable] public EyeRange leftInOut = new EyeRange();
        [NotKeyable] public EyeRange leftDownUp = new EyeRange();
        [NotKeyable] public EyeRange rightInOut = new EyeRange();
        [NotKeyable] public EyeRange rightDownUp = new EyeRange();
    }
}
