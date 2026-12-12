#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
#if VAP_NDMF
using nadena.dev.ndmf;
#endif

#if VAP_NDMF
[assembly: ExportsPlugin(typeof(VAP.Editor.FaceTrackingDebugPlugin))]
#endif

namespace VAP.Editor {
    internal static class FaceTrackingDebugBuild {
        internal const string ErrorTitle = "VAP BlendShape Set";

        internal static string Process(GameObject avatarRoot) {
            var components = avatarRoot.GetComponentsInChildren<VAPFaceTrackingDebug>(true);
            if (components.Length == 0) {
                return null;
            }

            var descriptor = avatarRoot.GetComponent<VRCAvatarDescriptor>();
            var conflicts = components.Select(debug => BlendshapeSetNameCheck.Conflict(debug, descriptor))
                .Where(item => item != null).Distinct().ToList();
            if (conflicts.Count > 0) {
                string error = $"{avatarRoot.name} can't be built: a BlendShape Set component uses a Blendshapes Set name " +
                               "that is already taken. Rename it.\n\n" + string.Join("\n", conflicts);
                Debug.LogError("[VAP Face Tracking Debug] " + error, avatarRoot);
                return error;
            }

            if (descriptor == null) {
                Debug.LogWarning("[VAP Face Tracking Debug] No VRC Avatar Descriptor on the avatar root; skipped.", avatarRoot);
            } else {
                foreach (var debug in components) {
                    string format = FaceTrackingDebugSetFiller.Normalize(debug.nameFormat);
                    var set = debug.blendshapesSet ?? new VRCAvatarDescriptor.FaceTrackingBlendshapesSet { setWeight = 1f };
                    if (string.IsNullOrEmpty(set.setName)) {
                        set.setName = FaceTrackingDebugSetFiller.DefaultSetName;
                    }

                    string setName = set.setName;
                    var meshes = MeshesFor(debug, format);
                    var result = FaceTrackingDebugSetFiller.Apply(descriptor, meshes, set, format, false);
                    string message = FaceTrackingDebugSetFiller.Describe(result, setName, format, avatarRoot.name).Replace("\n\n", " ");
                    if (result.mapped == 0) {
                        Debug.LogWarning("[VAP Face Tracking Debug] " + message, avatarRoot);
                    } else {
                        Debug.Log("[VAP Face Tracking Debug] " + message, avatarRoot);
                    }
                }
            }

            foreach (var debug in components) {
                Object.DestroyImmediate(debug);
            }

            return null;
        }

        internal static IEnumerable<SkinnedMeshRenderer> MeshesFor(VAPBlendshapeSetBase set, string format) {
            var listed = (set.meshes ?? new SkinnedMeshRenderer[0]).Where(renderer => renderer != null).ToList();
            if (listed.Count > 0) {
                return listed;
            }

            var used = new HashSet<string>();
            if (set.blendshapesSet?.faceTrackingBlendshapeNames != null) {
                used.UnionWith(set.blendshapesSet.faceTrackingBlendshapeNames.Where(name => !string.IsNullOrEmpty(name)));
            }

            return set.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Where(skinnedMeshRenderer => Blendshapes.Names(skinnedMeshRenderer.sharedMesh).Any(name => used.Contains(name) || FaceTrackingDebugSetFiller.Matches(format, name)))
                .ToList();
        }
    }

#if VAP_NDMF
    public class FaceTrackingDebugPlugin : Plugin<FaceTrackingDebugPlugin> {
        public override string QualifiedName => "tech.azuki.vrc-prefabs.face-tracking-debug";
        public override string DisplayName => "VAP Face Tracking Debug";

        protected override void Configure() {
            InPhase(BuildPhase.Transforming)
                .Run("Add face tracking debug set", context => {
                    string error = FaceTrackingDebugBuild.Process(context.AvatarRootObject);
                    if (error != null) {
                        throw new System.InvalidOperationException(error);
                    }
                });
        }
    }
#endif
}
#endif
