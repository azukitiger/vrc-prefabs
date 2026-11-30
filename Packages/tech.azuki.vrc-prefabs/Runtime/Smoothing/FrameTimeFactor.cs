using System;
using UnityEngine;
using UnityEngine.Animations;

namespace VAP {
    public static class VAPFrameTime {
        public enum Kind {
            Smoothing,
            Linear,
        }

        [Serializable]
        public class Factor {
            [Tooltip("Animator parameter that receives the value every frame.")]
            [NotKeyable]
            public string parameter = "";

            [Tooltip("Smoothing gives a smoothing factor for the given speed. Linear gives the value multiplied by the frame time.")]
            [NotKeyable]
            public Kind kind = Kind.Smoothing;

            [Tooltip("Speed for Smoothing, or the amount per second for Linear.")]
            [NotKeyable]
            public float value = 8f;
        }
    }
}
