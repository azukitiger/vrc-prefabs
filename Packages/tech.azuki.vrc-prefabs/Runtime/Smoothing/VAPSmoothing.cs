using UnityEngine;
using UnityEngine.Animations;
using VRC.SDKBase;

namespace VAP {
    public abstract class VAPSmoothing : MonoBehaviour, IEditorOnly {
        public const string None = "None";
        public const string IconPath = "Packages/tech.azuki.vrc-prefabs/Editor/Icons/VAP Smoothing Icon.png";

        void Reset() => VAPComponentDefaults.Apply?.Invoke(this);

        public enum PassMode {
            Double,
            Single,
        }

        [Tooltip("Animator parameter that receives the smoothed value. If empty, VAP/ followed by the input parameter.")]
        [NotKeyable]
        public string outputParameter = "";

        [Tooltip("How fast the output follows the input. Custom sets a speed, None follows the input directly.")]
        [NotKeyable]
        public string smoothing = "Touch";

        [Tooltip("Higher follows faster. Touch is 8, Gesture is 20.")]
        [NotKeyable]
        public float customSpeed = 12f;

        [Tooltip("Use a different smoothing when the value goes down than when it goes up.")]
        [NotKeyable]
        public bool splitSmoothing = false;

        [Tooltip("Smoothing used when the value goes down, when Split is on.")]
        [NotKeyable]
        public string decreaseSmoothing = "Touch";

        [Tooltip("Higher follows faster. Touch is 8, Gesture is 20.")]
        [NotKeyable]
        public float decreaseCustomSpeed = 12f;

        [Tooltip("Double smooths through an extra hidden step for a softer curve. Single moves the output straight toward the input.")]
        [NotKeyable]
        public PassMode passes = PassMode.Double;

        [Tooltip("Also count, in seconds, how long the input is above 0. Goes back to 0 when it is.")]
        [NotKeyable]
        public bool timer = false;

        [Tooltip("Animator parameter that receives the time. If empty, the output parameter followed by Timer.")]
        [NotKeyable]
        public string timerParameter = "";

        [Tooltip("The timer counts while the input is above this value.")]
        [NotKeyable]
        public float timerStart = 0f;

        [Tooltip("Use a separate, lower value the input must drop under for the timer to reset.")]
        [NotKeyable]
        public bool splitTimer = false;

        [Tooltip("The timer resets when the input is at or below this value. Between this and the start value, a timer that has started keeps counting.")]
        [NotKeyable]
        public float timerReset = 0f;

        public abstract string InputParameter { get; }
    }
}
