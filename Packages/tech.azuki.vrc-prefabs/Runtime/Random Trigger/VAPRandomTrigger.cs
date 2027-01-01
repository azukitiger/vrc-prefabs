using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using VRC.SDKBase;

namespace VAP {
    [HelpURL(VAPAvatar.Docs + "components/vrc-random-trigger")]
    [AddComponentMenu("VAP/VRC Random Trigger (VAP)")]
    [Icon(VAPFaceTrackingDebug.IconPath)]
    public class VAPRandomTrigger : MonoBehaviour, IEditorOnly {
        public enum PhaseTransition {
            Linear,
            Logarithmic,
        }

        [Serializable]
        public class Output {
            [NotKeyable]
            public string parameter = "";

            [NotKeyable]
            public float value = 1f;
        }

        [NotKeyable]
        public List<Output> outputs = new List<Output>();

        [NotKeyable]
        [Min(0f)]
        public float intervalMin = 5f;

        [NotKeyable]
        [Min(0f)]
        public float intervalMax = 5f;

        [NotKeyable]
        public bool splitInterval;

        [NotKeyable]
        [Min(0f)]
        public float duration = 0.15f;

        [NotKeyable]
        [Min(0f)]
        [UnityEngine.Serialization.FormerlySerializedAs("duration")]
        public float durationMax = 0.15f;

        [NotKeyable]
        public bool splitDuration;

        [NotKeyable]
        public PhaseTransition phaseTransition = PhaseTransition.Logarithmic;

        [NotKeyable]
        [Range(0f, 1f)]
        public float phaseUpEnd = 0.5f;

        [NotKeyable]
        [Range(0f, 1f)]
        public float phaseStayEnd = 0.5f;

        [NotKeyable]
        [Range(0f, 1f)]
        public float repeatChance = 0.25f;

        [NotKeyable]
        [Min(0)]
        [UnityEngine.Serialization.FormerlySerializedAs("repeatCount")]
        public int maxRepeats;

        [NotKeyable]
        [Min(0f)]
        public float repeatIntervalMin = 0f;

        [NotKeyable]
        [Min(0f)]
        public float repeatIntervalMax = 1f;

        [NotKeyable]
        public string activeParameter = "";

        [NotKeyable]
        [UnityEngine.Serialization.FormerlySerializedAs("sync")]
        public bool remoteSyncedTriggers;

        void Reset() => VAPComponentDefaults.Apply?.Invoke(this);
    }
}
