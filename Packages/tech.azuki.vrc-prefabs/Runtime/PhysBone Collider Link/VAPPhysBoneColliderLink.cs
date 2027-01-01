using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using VRC.SDKBase;

namespace VAP {
    [HelpURL(VAPAvatar.Docs + "components/vrc-physbone-collider-link")]
    [AddComponentMenu("VAP/VRC PhysBone Collider Link (VAP)")]
    [Icon(IconPath)]
    public class VAPPhysBoneColliderLink : MonoBehaviour, IEditorOnly {
        public const string IconPath = "Packages/tech.azuki.vrc-prefabs/Editor/Icons/VAP PhysBone Collider Link Icon.png";

        public enum Mode {
            [InspectorName("By Bone")]
            Bone = 0,
            [InspectorName("By Bone Name")]
            BoneName = 2,
            [InspectorName("By Name")]
            Name = 1,
        }

        [Serializable]
        public class Entry {
            [NotKeyable]
            public Mode mode;
            [NotKeyable]
            public HumanBodyBones bone = HumanBodyBones.Hips;
            [NotKeyable]
            public string targetName = "";
        }

        [NotKeyable]
        public List<Entry> entries = new List<Entry>();

        [NotKeyable]
        public List<Entry> ignoreGlobalCollision = new List<Entry>();
    }
}
