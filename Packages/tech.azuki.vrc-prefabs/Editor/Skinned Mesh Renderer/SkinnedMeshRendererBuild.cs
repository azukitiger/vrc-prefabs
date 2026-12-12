#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.Rendering;
#if VAP_NDMF
using nadena.dev.ndmf;
#endif

#if VAP_NDMF
[assembly: ExportsPlugin(typeof(VAP.Editor.SkinnedMeshRendererPlugin))]
#endif

namespace VAP.Editor {
    internal static class SkinnedMeshRendererBuild {
        internal static void Enforce(SkinnedMeshRenderer skinnedMeshRenderer) {
            skinnedMeshRenderer.updateWhenOffscreen = false;
            skinnedMeshRenderer.receiveShadows = true;
            skinnedMeshRenderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            skinnedMeshRenderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            skinnedMeshRenderer.quality = SkinQuality.Auto;
            skinnedMeshRenderer.skinnedMotionVectors = false;
            skinnedMeshRenderer.allowOcclusionWhenDynamic = true;
        }

        internal static void Process(GameObject avatarRoot) {
            foreach (var skinnedMesh in avatarRoot.GetComponentsInChildren<VAPSkinnedMeshRenderer>(true)) {
                var skinnedMeshRenderer = skinnedMesh.wrapped != null ? skinnedMesh.wrapped : skinnedMesh.GetComponent<SkinnedMeshRenderer>();
                if (skinnedMeshRenderer != null) {
                    Enforce(skinnedMeshRenderer);
                }

                Object.DestroyImmediate(skinnedMesh);
            }
        }
    }

#if VAP_NDMF
    public class SkinnedMeshRendererPlugin : Plugin<SkinnedMeshRendererPlugin> {
        public override string QualifiedName => "tech.azuki.vrc-prefabs.skinned-mesh-renderer";
        public override string DisplayName => "VAP Skinned Mesh Renderer";

        protected override void Configure() {
            InPhase(BuildPhase.Transforming)
                .AfterPlugin("tech.azuki.vrc-prefabs.blendshape-normals")
                .Run("Apply renderer settings", context => SkinnedMeshRendererBuild.Process(context.AvatarRootObject));
        }
    }
#endif
}
#endif
