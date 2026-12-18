using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using VRC.SDKBase;

namespace VAP {
    [HelpURL(VAPAvatar.Docs + "#-vrc-random-trigger")]
    [AddComponentMenu("VAP/VRC Random Trigger (VAP)")]
    [Icon(VAPFaceTrackingDebug.IconPath)]
    public class VAPRandomTrigger : MonoBehaviour, IEditorOnly {
        public enum ValueChange {
            Static,
            Linear,
            Logarithmic,
        }

        public enum SyncMode {
            AnimatorOnly,
            Synced,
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
        public float intervalMin = 5f;

        [NotKeyable]
        public float intervalMax = 10f;

        [NotKeyable]
        public float duration = 0.15f;

        [NotKeyable]
        public ValueChange valueChange = ValueChange.Static;

        [NotKeyable]
        [Range(0f, 1f)]
        public float repeatChance = 0.25f;

        [NotKeyable]
        [Min(1)]
        [UnityEngine.Serialization.FormerlySerializedAs("repeatCount")]
        public int maxRepeats = 1;

        [NotKeyable]
        public string activeParameter = "";

        [NotKeyable]
        public SyncMode sync = SyncMode.AnimatorOnly;
    }
}
