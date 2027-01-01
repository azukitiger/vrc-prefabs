using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Serialization;
using VRC.SDKBase;

namespace VAP {
    [HelpURL(VAPAvatar.Docs + "components/vrc-eye-look")]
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

        public enum PupilBehaviorMode {
            LinearAdditive,
            EasedAdditive,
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
            [Range(-1f, 1f)]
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
                if (mode != ForceBlinkMode.Blend && mode != ForceBlinkMode.Additive) {
                    mode = ForceBlinkMode.Blend;
                }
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

        public enum BlinkTreeType {
            Simple1D,
            Cartesian2D,
            Direct,
        }

        [Serializable]
        public class BlinkChild {
            [NotKeyable]
            public float threshold;

            [NotKeyable]
            public Vector2 position;

            [NotKeyable]
            [Range(-1f, 1f)]
            public float blink;

            [NotKeyable]
            public int tree = -1;
        }

        [Serializable]
        public class BlinkTree {
            [NotKeyable]
            public string name = "";

            [NotKeyable]
            public BlinkTreeType type = BlinkTreeType.Simple1D;

            [NotKeyable]
            public string parameter = "";

            [NotKeyable]
            public string parameterY = "";

            [NotKeyable]
            public List<BlinkChild> children = new List<BlinkChild>();
        }

        [NotKeyable]
        public List<BlinkTree> blinkTrees = new List<BlinkTree>();

        [NotKeyable]
        public int blinkEntryLeft = -1;

        [NotKeyable]
        public int blinkEntryRight = -1;

        [NotKeyable]
        public List<int> blinkEasesLeft = new List<int>();

        [NotKeyable]
        public List<int> blinkEasesRight = new List<int>();

        [NotKeyable]
        public List<int> blinkDirectsLeft = new List<int>();

        [NotKeyable]
        public List<int> blinkDirectsRight = new List<int>();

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
        public class EyeRange : ISerializationCallbackReceiver {
            [NotKeyable]
            [HideInInspector]
            public bool overridden;

            [NotKeyable]
            public bool minOverridden;

            [NotKeyable]
            public bool maxOverridden;

            [NotKeyable]
            public float min;

            [NotKeyable]
            public float max;

            public void OnBeforeSerialize() {
            }

            public void OnAfterDeserialize() {
                if (!overridden) {
                    return;
                }
                minOverridden = true;
                maxOverridden = true;
                overridden = false;
            }
        }

        [NotKeyable] public EyeRange leftInOut = new EyeRange();
        [NotKeyable] public EyeRange leftDownUp = new EyeRange();
        [NotKeyable] public EyeRange rightInOut = new EyeRange();
        [NotKeyable] public EyeRange rightDownUp = new EyeRange();

        [Serializable]
        public class EyeShape {
            [NotKeyable]
            public string blendshape = "";

            [NotKeyable]
            public bool useLeft = true;

            [NotKeyable]
            public bool useRight = true;
        }

        [NotKeyable]
        public bool pupilDilation;

        [NotKeyable]
        [FormerlySerializedAs("pupilEyesClosed")]
        public List<EyeShape> pupilBlinks = new List<EyeShape>();

        [NotKeyable]
        public bool pupilEyelidTracking;

        [NotKeyable]
        [Range(0f, 1f)]
        [FormerlySerializedAs("pupilBlinkAmount")]
        public float dilationBlinkAmount = 0.25f;

        [Serializable]
        public class PupilThreshold {
            [NotKeyable]
            public float value;

            [NotKeyable]
            [Range(-1f, 1f)]
            public float dilation;
        }

        [Serializable]
        public class PupilBehavior {
            [NotKeyable]
            public string parameter = "";

            [NotKeyable]
            public List<PupilThreshold> thresholds = new List<PupilThreshold>();

            [NotKeyable]
            public PupilBehaviorMode mode = PupilBehaviorMode.EasedAdditive;

            [NotKeyable]
            public bool useLeft = true;

            [NotKeyable]
            public bool useRight = true;
        }

        [NotKeyable]
        public List<PupilBehavior> pupilBehaviors = new List<PupilBehavior>();

        [NotKeyable]
        public List<BlinkTree> pupilTrees = new List<BlinkTree>();

        [NotKeyable]
        public int pupilEntryLeft = -1;

        [NotKeyable]
        public int pupilEntryRight = -1;

        [NotKeyable]
        public List<int> pupilEasesLeft = new List<int>();

        [NotKeyable]
        public List<int> pupilEasesRight = new List<int>();

        [NotKeyable]
        public List<int> pupilDirectsLeft = new List<int>();

        [NotKeyable]
        public List<int> pupilDirectsRight = new List<int>();

        [Serializable]
        public class DilationRange {
            [NotKeyable]
            [Range(0f, 1f)]
            public float min;

            [NotKeyable]
            [Range(0f, 1f)]
            public float max = 1f;
        }

        [NotKeyable]
        [Range(0.05f, 1f)]
        public float blinkDurationMin = float.NaN;

        [NotKeyable]
        [Range(0.05f, 1f)]
        public float blinkDurationMax = float.NaN;

        [NotKeyable]
        [Range(0f, 1f)]
        public float blinkPhaseUpEnd = float.NaN;

        [NotKeyable]
        [Range(0f, 1f)]
        public float blinkPhaseStayEnd = float.NaN;

        [NotKeyable]
        [Range(0f, 1f)]
        public float blinkRepeatChance = float.NaN;

        [NotKeyable]
        [Range(0, 2)]
        public int blinkMaxRepeats = -1;

        [NotKeyable]
        [Range(0f, 1f)]
        public float blinkRepeatIntervalMin = float.NaN;

        [NotKeyable]
        [Range(0f, 1f)]
        public float blinkRepeatIntervalMax = float.NaN;

        [NotKeyable]
        [Range(0.01f, 0.99f)]
        public float pupilNeutral = 0.5f;

        [NotKeyable]
        public DilationRange pupilRangeLow = new DilationRange { min = 0f, max = 0.75f };

        [NotKeyable]
        public DilationRange pupilRangeNeutral = new DilationRange { min = 0f, max = 1f };

        [NotKeyable]
        public DilationRange pupilRangeHigh = new DilationRange { min = 0.25f, max = 1f };

        void Reset() => VAPComponentDefaults.Apply?.Invoke(this);
    }
}
