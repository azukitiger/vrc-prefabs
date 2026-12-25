using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.PhysBone.Components;
#if VAP_NDMF
using nadena.dev.ndmf;
#endif
using Object = UnityEngine.Object;

#if VAP_NDMF
[assembly: ExportsPlugin(typeof(VAP.Editor.PhysBoneColliderLinkPlugin))]
#endif

namespace VAP.Editor {
    internal static class PhysBoneColliderLinkBuild {
        const string Log = "[VAP PhysBone Collider Link] ";

        internal static string PhysBoneProblem(VAPPhysBoneColliderLink link) {
            return link.GetComponents<VRCPhysBone>().Length == 0 ? "Needs a VRC PhysBone on this game object." : null;
        }

        static Transform AvatarRoot(Component component) {
            var descriptor = VAPAvatar.Descriptor(component);
            return descriptor != null ? descriptor.transform : component.transform.root;
        }

        static Transform FindByName(Transform parent, string name) {
            foreach (Transform child in parent) {
                if (child.name == name) {
                    return child;
                }
                var found = FindByName(child, name);
                if (found != null) {
                    return found;
                }
            }
            return null;
        }

        static Transform Bone(VAPPhysBoneColliderLink link, HumanBodyBones bone) {
            var animator = VAPAvatar.Humanoid(AvatarRoot(link).gameObject);
            if (animator == null || bone < 0 || bone >= HumanBodyBones.LastBone) {
                return null;
            }
            return animator.GetBoneTransform(bone);
        }

        static Transform Armature(VAPPhysBoneColliderLink link) {
            var root = AvatarRoot(link);
            var current = Bone(link, HumanBodyBones.Hips);
            while (current != null && current.parent != root) {
                current = current.parent;
            }
            return current;
        }

        internal static Transform Target(VAPPhysBoneColliderLink link, VAPPhysBoneColliderLink.Entry entry) {
            if (entry == null) {
                return null;
            }
            if (entry.mode == VAPPhysBoneColliderLink.Mode.Bone) {
                return Bone(link, entry.bone);
            }
            if (string.IsNullOrEmpty(entry.targetName)) {
                return null;
            } else if (entry.mode == VAPPhysBoneColliderLink.Mode.BoneName) {
                var armature = Armature(link);
                return armature != null ? FindByName(armature, entry.targetName) : null;
            }
            return FindByName(AvatarRoot(link), entry.targetName);
        }

        static Transform Root(VRCPhysBoneColliderBase collider) => collider.rootTransform != null ? collider.rootTransform : collider.transform;

        internal static List<VRCPhysBoneColliderBase> Colliders(VAPPhysBoneColliderLink link, VAPPhysBoneColliderLink.Entry entry) {
            var target = Target(link, entry);
            if (target == null) {
                return new List<VRCPhysBoneColliderBase>();
            } else if (entry.mode == VAPPhysBoneColliderLink.Mode.Name) {
                return target.GetComponents<VRCPhysBoneColliderBase>().ToList();
            }
            return AvatarRoot(link).GetComponentsInChildren<VRCPhysBoneColliderBase>(true).Where(collider => Root(collider) == target).ToList();
        }

        internal static string EntryProblem(VAPPhysBoneColliderLink link, VAPPhysBoneColliderLink.Entry entry) {
            var target = Target(link, entry);
            if (target == null) {
                if (entry.mode == VAPPhysBoneColliderLink.Mode.Bone) {
                    return $"The avatar has no {BoneName(entry.bone)} bone.";
                } else if (string.IsNullOrEmpty(entry.targetName)) {
                    return null;
                } else if (entry.mode == VAPPhysBoneColliderLink.Mode.BoneName) {
                    return Armature(link) == null ? "The avatar has no humanoid armature." : $"Nothing named \"{entry.targetName}\" in the armature.";
                } else {
                    return $"Nothing named \"{entry.targetName}\" on the avatar.";
                }
            }
            if (Colliders(link, entry).Count > 0) {
                return null;
            }
            return entry.mode == VAPPhysBoneColliderLink.Mode.Name ? $"{target.name} has no VRC PhysBone Collider." : $"{target.name} is not the Root Transform of any VRC PhysBone Collider.";
        }

        internal static string IgnoreProblem(VAPPhysBoneColliderLink link, VAPPhysBoneColliderLink.Entry entry) {
            if (EntryProblem(link, entry) is string problem) {
                return problem;
            }
            var target = Target(link, entry);
            if (target == null || Colliders(link, entry).Any(IsGlobal)) {
                return null;
            }
            return entry.mode == VAPPhysBoneColliderLink.Mode.Name ? $"{target.name} has no global VRC PhysBone Collider." : $"{target.name} is not the Root Transform of any global VRC PhysBone Collider.";
        }

        static bool IsGlobal(VRCPhysBoneColliderBase collider) {
            using (var serializedObject = new SerializedObject(collider)) {
                var global = serializedObject.FindProperty("globalCollision");
                return global != null && serializedObject.FindProperty("globalIgnoredPhysBones") != null && global.intValue != 0;
            }
        }

        static void Ignore(VRCPhysBoneColliderBase collider, VRCPhysBone[] physBones) {
            using (var serializedObject = new SerializedObject(collider)) {
                var ignored = serializedObject.FindProperty("globalIgnoredPhysBones");
                if (ignored == null) {
                    return;
                }
                var present = new HashSet<Object>();
                for (int index = 0; index < ignored.arraySize; index++) {
                    present.Add(ignored.GetArrayElementAtIndex(index).objectReferenceValue);
                }
                foreach (var physBone in physBones) {
                    if (present.Add(physBone)) {
                        ignored.arraySize++;
                        ignored.GetArrayElementAtIndex(ignored.arraySize - 1).objectReferenceValue = physBone;
                    }
                }
                serializedObject.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static string BoneName(HumanBodyBones bone) => UnityEditor.ObjectNames.NicifyVariableName(bone.ToString());

        internal static void Process(GameObject avatarRoot) {
            var links = avatarRoot.GetComponentsInChildren<VAPPhysBoneColliderLink>(true);
            foreach (var link in links) {
                Apply(link);
            }
            foreach (var link in links) {
                Object.DestroyImmediate(link);
            }
        }

        static void Apply(VAPPhysBoneColliderLink link) {
            if (PhysBoneProblem(link) is string problem) {
                Debug.LogWarning(Log + $"{link.name}: {problem} Skipped.", link);
                return;
            }
            var physBones = link.GetComponents<VRCPhysBone>();
            foreach (var entry in link.entries) {
                if (EntryProblem(link, entry) is string entryProblem) {
                    Debug.LogWarning(Log + $"{link.name}: {entryProblem} Skipped.", link);
                    continue;
                }
                foreach (var collider in Colliders(link, entry)) {
                    foreach (var physBone in physBones) {
                        if (physBone.colliders == null) {
                            physBone.colliders = new List<VRCPhysBoneColliderBase>();
                        }
                        if (!physBone.colliders.Contains(collider)) {
                            physBone.colliders.Add(collider);
                        }
                    }
                }
            }
            foreach (var entry in link.ignoreGlobalCollision) {
                if (IgnoreProblem(link, entry) is string ignoreProblem) {
                    Debug.LogWarning(Log + $"{link.name}: {ignoreProblem} Skipped.", link);
                    continue;
                }
                foreach (var collider in Colliders(link, entry).Where(IsGlobal)) {
                    Ignore(collider, physBones);
                }
            }
        }
    }

#if VAP_NDMF
    public class PhysBoneColliderLinkPlugin : Plugin<PhysBoneColliderLinkPlugin> {
        public override string QualifiedName => "tech.azuki.vrc-prefabs.physbone-collider-link";
        public override string DisplayName => "VAP PhysBone Collider Link";

        protected override void Configure() {
            InPhase(BuildPhase.Resolving)
                .Run("Link PhysBone colliders", context => PhysBoneColliderLinkBuild.Process(context.AvatarRootObject));
        }
    }
#endif
}
