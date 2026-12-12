#if UNITY_EDITOR
using System;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
#if VAP_NDMF
using nadena.dev.ndmf;
#endif
using Object = UnityEngine.Object;

#if VAP_NDMF
[assembly: ExportsPlugin(typeof(VAP.Editor.FloorAdjusterPlugin))]
#endif

namespace VAP.Editor {
    internal static class FloorAdjusterBuild {
        const string Log = "[VAP Rig Floor Adjuster] ";

        static readonly System.Reflection.FieldInfo ParentName =
            typeof(SkeletonBone).GetField("parentName", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

        internal static void Process(GameObject avatarRoot, Action<Object> saveAsset) {
            var all = avatarRoot.GetComponentsInChildren<VAPFloorAdjuster>(true);
            if (all.Length == 0) {
                return;
            }

            var used = VAPAvatar.First<VAPFloorAdjuster>(all[0], false);
            foreach (var adjuster in avatarRoot.GetComponentsInChildren<VAPFloorAdjuster>(false)) {
                if (adjuster != used) {
                    Debug.LogWarning(Log + $"{adjuster.name}: does nothing because \"{used.name}\" game object already has a Rig Floor Adjuster.", adjuster);
                }
            }

            if (used != null) {
                Apply(avatarRoot, used, saveAsset);
            }

            foreach (var adjuster in all) {
                Object.DestroyImmediate(adjuster);
            }
        }

        static void Apply(GameObject avatarRoot, VAPFloorAdjuster adjuster, Action<Object> saveAsset) {
            var root = avatarRoot.transform;
            var animator = avatarRoot.GetComponent<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman) {
                Debug.LogWarning(Log + "The avatar needs a humanoid Animator; skipped.", avatarRoot);
                return;
            }

            Transform hips = null;
            try { hips = animator.GetBoneTransform(HumanBodyBones.Hips); } catch (Exception) { }
            var armature = hips != null ? hips.parent : null;
            if (armature == null || armature == root) {
                Debug.LogWarning(Log + "The hips need a parent object (the armature) under the avatar root; skipped.", avatarRoot);
                return;
            }

            float height = adjuster.height;
            if (Mathf.Abs(height) < 0.00001f) {
                return;
            }

            armature.position += root.TransformVector(new Vector3(0f, height, 0f));

            var descriptor = avatarRoot.GetComponent<VRCAvatarDescriptor>();
            if (descriptor != null) {
                descriptor.ViewPosition.y += height;
            }

            var oldAvatar = animator.avatar;
            var human = oldAvatar.humanDescription;
            var skeleton = human.skeleton;
            if (skeleton != null && skeleton.Length > 0) {
                skeleton[0].name = avatarRoot.name;
                for (int index = 0; index < skeleton.Length; index++) {
                    if (skeleton[index].name == armature.name) {
                        skeleton[index].position = armature.localPosition;
                    }
                }
                human.skeleton = skeleton;
            }

            var armaturePosition = armature.localPosition;
            var rebuilt = BuildOnCleanCopy(root, armature, human, out string problem);
            if (rebuilt == null || !rebuilt.isValid || !rebuilt.isHuman) {
                Debug.LogError(Log + "Couldn't rebuild the humanoid Avatar, so the rig still uses the original one" +
                               (problem != null ? $" ({problem})" : "") + ". Only the armature and view position were moved.", avatarRoot);
                return;
            }
            rebuilt.name = oldAvatar.name + " (Floor Adjusted)";
            saveAsset?.Invoke(rebuilt);
            animator.avatar = rebuilt;
            armature.localPosition = armaturePosition;

            Debug.Log(Log + $"Moved the armature {(height > 0 ? "up" : "down")} {Mathf.Abs(height) * 100f:0.0} cm and rebuilt the rig as \"{rebuilt.name}\".", avatarRoot);
        }

        internal static Avatar BuildOnCleanCopy(Transform root, Transform armature, HumanDescription human, out string problem) {
            problem = null;
            var scratchRig = new GameObject(root.name) { hideFlags = HideFlags.HideAndDontSave };
            scratchRig.SetActive(false);
            try {
                Transform parent = scratchRig.transform;
                string path = UnityEditor.AnimationUtility.CalculateTransformPath(armature.parent, root);
                if (!string.IsNullOrEmpty(path)) {
                    foreach (string part in path.Split('/')) {
                        var gameObject = new GameObject(part);
                        gameObject.transform.SetParent(parent, false);
                        parent = gameObject.transform;
                    }
                }

                var copy = Object.Instantiate(armature.gameObject, parent, false);
                copy.name = armature.name;
                copy.transform.localPosition = armature.localPosition;
                copy.transform.localRotation = armature.localRotation;
                copy.transform.localScale = armature.localScale;

                var names = new System.Collections.Generic.HashSet<string> { scratchRig.name };
                foreach (var transform in scratchRig.GetComponentsInChildren<Transform>(true)) {
                    names.Add(transform.name);
                }

                var skeleton = new System.Collections.Generic.List<SkeletonBone>();
                string rootName = human.skeleton.Length > 0 ? human.skeleton[0].name : null;
                for (int index = 0; index < human.skeleton.Length; index++) {
                    var bone = human.skeleton[index];
                    if (index == 0) {
                        bone.name = scratchRig.name;
                    } else if (ParentName != null && (bone.name == armature.name || (string)ParentName.GetValue(bone) == rootName)) {
                        object boxed = bone;
                        ParentName.SetValue(boxed, bone.name == armature.name ? parent.name : scratchRig.name);
                        bone = (SkeletonBone)boxed;
                    }

                    if (names.Contains(bone.name)) {
                        skeleton.Add(bone);
                    }
                }
                human.skeleton = skeleton.ToArray();

                var missing = System.Linq.Enumerable.FirstOrDefault(human.human, bone => !names.Contains(bone.boneName));
                if (!string.IsNullOrEmpty(missing.boneName)) {
                    problem = $"bone \"{missing.boneName}\" ({missing.humanName}) isn't under the armature";
                    return null;
                }
                var avatar = AvatarBuilder.BuildHumanAvatar(scratchRig, human);
                if (avatar == null || !avatar.isValid || !avatar.isHuman) {
                    problem = "Unity's AvatarBuilder rejected it; see the Console for its message";
                }

                return avatar;
            } finally {
                Object.DestroyImmediate(scratchRig);
            }
        }
    }

#if VAP_NDMF
    public class FloorAdjusterPlugin : Plugin<FloorAdjusterPlugin> {
        public override string QualifiedName => "tech.azuki.vrc-prefabs.floor-adjuster";
        public override string DisplayName => "VAP Rig Floor Adjuster";

        protected override void Configure() {
            InPhase(BuildPhase.Transforming)
                .Run("Adjust floor height", context => FloorAdjusterBuild.Process(context.AvatarRootObject, context.AssetSaver.SaveAsset));
        }
    }
#endif
}
#endif
