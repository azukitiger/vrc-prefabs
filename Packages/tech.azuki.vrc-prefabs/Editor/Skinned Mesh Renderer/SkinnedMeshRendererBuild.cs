using System;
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
        internal static readonly (string name, string label, Type type)[] Settings = {
            (nameof(VAPSkinnedMeshRenderer.receiveShadows), "Receive Shadows", typeof(bool)),
            (nameof(VAPSkinnedMeshRenderer.lightProbeUsage), "Light Probes", typeof(LightProbeUsage)),
            (nameof(VAPSkinnedMeshRenderer.reflectionProbeUsage), "Reflection Probes", typeof(ReflectionProbeUsage)),
            (nameof(VAPSkinnedMeshRenderer.quality), "Quality", typeof(SkinQuality)),
            (nameof(VAPSkinnedMeshRenderer.updateWhenOffscreen), "Update When Offscreen", typeof(bool)),
            (nameof(VAPSkinnedMeshRenderer.skinnedMotionVectors), "Skinned Motion Vectors", typeof(bool)),
            (nameof(VAPSkinnedMeshRenderer.dynamicOcclusion), "Dynamic Occlusion", typeof(bool)),
        };

        internal static int Recommended(string name, Type type) {
            object value = typeof(VAPConfiguration.RendererSettings).GetField(name).GetValue(VAPConfiguration.Current.rendererSettings);
            if (value is bool on) {
                return on ? 1 : 0;
            }
            return Enum.TryParse(type, value as string, out object parsed) ? Convert.ToInt32(parsed) : 0;
        }

        internal static int Value(VAPSkinnedMeshRenderer settings, string name, Type type) {
            int stored = settings == null ? -1 : (int)typeof(VAPSkinnedMeshRenderer).GetField(name).GetValue(settings);
            return stored < 0 ? Recommended(name, type) : stored;
        }

        internal static void Enforce(SkinnedMeshRenderer skinnedMeshRenderer, VAPSkinnedMeshRenderer settings) {
            int Pick(string name, Type type) => Value(settings, name, type);
            skinnedMeshRenderer.receiveShadows = Pick(nameof(VAPSkinnedMeshRenderer.receiveShadows), typeof(bool)) == 1;
            skinnedMeshRenderer.lightProbeUsage = (LightProbeUsage)Pick(nameof(VAPSkinnedMeshRenderer.lightProbeUsage), typeof(LightProbeUsage));
            skinnedMeshRenderer.reflectionProbeUsage = (ReflectionProbeUsage)Pick(nameof(VAPSkinnedMeshRenderer.reflectionProbeUsage), typeof(ReflectionProbeUsage));
            skinnedMeshRenderer.quality = (SkinQuality)Pick(nameof(VAPSkinnedMeshRenderer.quality), typeof(SkinQuality));
            skinnedMeshRenderer.updateWhenOffscreen = Pick(nameof(VAPSkinnedMeshRenderer.updateWhenOffscreen), typeof(bool)) == 1;
            skinnedMeshRenderer.skinnedMotionVectors = Pick(nameof(VAPSkinnedMeshRenderer.skinnedMotionVectors), typeof(bool)) == 1;
            skinnedMeshRenderer.allowOcclusionWhenDynamic = Pick(nameof(VAPSkinnedMeshRenderer.dynamicOcclusion), typeof(bool)) == 1;
        }

        internal static void Process(GameObject avatarRoot) {
            foreach (var skinnedMesh in avatarRoot.GetComponentsInChildren<VAPSkinnedMeshRenderer>(true)) {
                var skinnedMeshRenderer = skinnedMesh.wrapped != null ? skinnedMesh.wrapped : skinnedMesh.GetComponent<SkinnedMeshRenderer>();
                if (skinnedMeshRenderer != null) {
                    Enforce(skinnedMeshRenderer, skinnedMesh);
                }

                UnityEngine.Object.DestroyImmediate(skinnedMesh);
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
