#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
#if VAP_NDMF
using nadena.dev.ndmf;
#endif
using Object = UnityEngine.Object;

#if VAP_NDMF
[assembly: ExportsPlugin(typeof(VAP.Editor.BlendshapeSetHookPlugin))]
#endif

namespace VAP.Editor {
    internal static class BlendshapeSetHookBuild {
        const string Log = "[VAP Face Tracking BlendShape Set Hook] ";
        const int MaxFaceTrackingMeshes = 16;
        static readonly (string names, string multipliers)[] Arrays =
        {
            ("faceTrackingBlendshapeNames", "faceTrackingBlendshapeMultipliers"),
            ("visemeBlendshapeNames", "visemeBlendshapeMultipliers"),
        };

        internal static void Process(GameObject avatarRoot, Action<Object> saveAsset) {
            var hooks = avatarRoot.GetComponentsInChildren<VAPBlendshapeSetHook>(true);
            if (hooks.Length == 0) {
                return;
            }

            var descriptor = avatarRoot.GetComponent<VRCAvatarDescriptor>();
            if (descriptor == null) {
                Debug.LogWarning(Log + "No VRC Avatar Descriptor on the avatar root; skipped.", avatarRoot);
            } else {
                foreach (var hook in hooks) {
                    Apply(descriptor, hook, saveAsset);
                }
            }

            foreach (var hook in hooks) {
                Object.DestroyImmediate(hook);
            }
        }

        static void Apply(VRCAvatarDescriptor descriptor, VAPBlendshapeSetHook hook, Action<Object> saveAsset) {
            string target = hook.blendshapesSet?.setName ?? "";
            if (string.IsNullOrEmpty(target)) {
                Debug.LogWarning(Log + $"{hook.name}: no Target Blendshapes Set; skipped.", hook);
                return;
            }

            using var descriptorObject = new SerializedObject(descriptor);
            var sets = descriptorObject.FindProperty("faceTrackingBlendshapesSetList");
            SerializedProperty targetSet = null;
            for (int index = 0; sets != null && index < sets.arraySize; index++) {
                var property = sets.GetArrayElementAtIndex(index);
                if (property.FindPropertyRelative("setName").stringValue == target) {
                    targetSet = property;
                    break;
                }
            }
            if (targetSet == null) {
                Debug.LogWarning(Log + $"{hook.name}: the avatar has no Blendshapes Set named \"{target}\"; skipped.", hook);
                return;
            }

            string format = FaceTrackingDebugSetFiller.Normalize(hook.nameFormat);
            if (format.Length == 0) {
                Debug.LogWarning(Log + $"{hook.name}: no Blendshape Format; skipped.", hook);
                return;
            }
            var meshes = HookMeshes(hook);
            using var hookObject = new SerializedObject(hook);
            var hookSet = hookObject.FindProperty("blendshapesSet");
            FaceTrackingDebugSetFiller.Clear(hookSet);
            FaceTrackingDebugSetFiller.AutoFill(hookSet, format, FaceTrackingDebugSetFiller.BlendshapeNames(meshes));
            hookObject.ApplyModifiedPropertiesWithoutUndo();

            var renames = new Dictionary<string, string>(StringComparer.Ordinal);
            var strips = new Dictionary<string, string>(StringComparer.Ordinal);
            var warnings = new List<string>();
            FaceTrackingDebugSetFiller.EnsureArrays(targetSet);
            foreach (var (namesPath, _) in Arrays) {
                var from = hookSet.FindPropertyRelative(namesPath);
                var to = targetSet.FindPropertyRelative(namesPath);
                if (from == null || to == null) {
                    continue;
                }

                int count = Math.Min(from.arraySize, to.arraySize);
                for (int index = 0; index < count; index++) {
                    string sourceShape = from.GetArrayElementAtIndex(index).stringValue;
                    var toName = to.GetArrayElementAtIndex(index);
                    string targetShape = toName.stringValue;
                    if (string.IsNullOrEmpty(sourceShape)) {
                        continue;
                    }

                    if (string.IsNullOrEmpty(targetShape)) {
                        if (StripFormat(format, sourceShape) is string plain && plain != sourceShape) {
                            strips[sourceShape] = plain;
                        }

                        continue;
                    }
                    if (sourceShape == targetShape) {
                        continue;
                    }

                    if (renames.TryGetValue(sourceShape, out var existing)) {
                        if (existing != targetShape) {
                            warnings.Add($"{sourceShape} is mapped to more than one key; kept {existing}, not {targetShape}");
                        }

                        continue;
                    }
                    renames[sourceShape] = targetShape;
                }
            }

            foreach (var sourceShape in strips.Keys.Where(renames.ContainsKey).ToList()) {
                strips.Remove(sourceShape);
            }

            int stripCount = strips.Count;
            var all = new Dictionary<string, string>(renames, StringComparer.Ordinal);
            foreach (var entry in strips) {
                all[entry.Key] = entry.Value;
            }

            var hooked = new HashSet<string>(renames.Keys, StringComparer.Ordinal);

            int renamed = 0;
            var used = new List<SkinnedMeshRenderer>();
            foreach (var skinnedMeshRenderer in meshes) {
                bool hasHooked = hooked.Count > 0 && HasAny(skinnedMeshRenderer.sharedMesh, hooked);
                renamed += Rename(skinnedMeshRenderer, all, warnings, saveAsset);
                if (hasHooked) {
                    used.Add(skinnedMeshRenderer);
                }
            }
            AddFaceTrackingMeshes(descriptorObject, used, warnings);
            descriptorObject.ApplyModifiedPropertiesWithoutUndo();

            string message = $"{hook.name}: renamed {renamed} blendshapes ({renames.Count} to match \"{target}\", " +
                         $"{stripCount} with the format removed where \"{target}\" is empty).";
            if (warnings.Count > 0) {
                message += " " + string.Join("; ", warnings.Take(10)) + (warnings.Count > 10 ? "; ..." : "") + ".";
            }

            if (renamed == 0 || warnings.Count > 0) {
                Debug.LogWarning(Log + message, hook);
            } else {
                Debug.Log(Log + message, hook);
            }
        }

        internal static List<SkinnedMeshRenderer> HookMeshes(VAPBlendshapeSetHook hook) =>
            (hook.meshes ?? new SkinnedMeshRenderer[0]).Where(renderer => renderer != null && renderer.sharedMesh != null).Distinct().ToList();

        internal static string StripFormat(string format, string name) {
            if (string.IsNullOrEmpty(format) || !FaceTrackingDebugSetFiller.Matches(format, name)) {
                return null;
            }

            int star = format.IndexOf('*');
            string before = format.Substring(0, star), after = format.Substring(star + 1).Replace("*", "");
            if (name.Length <= before.Length + after.Length) {
                return null;
            }

            return name.Substring(before.Length, name.Length - before.Length - after.Length);
        }

        static bool HasAny(Mesh mesh, HashSet<string> names) => Blendshapes.Names(mesh).Any(names.Contains);

        static int Rename(SkinnedMeshRenderer skinnedMeshRenderer, Dictionary<string, string> renames, List<string> warnings, Action<Object> saveAsset) {
            var mesh = skinnedMeshRenderer.sharedMesh;
            var names = Blendshapes.Names(mesh);
            int shapeCount = names.Length;

            var groups = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            for (int index = 0; index < shapeCount; index++) {
                if (!renames.TryGetValue(names[index], out var targetShape)) {
                    continue;
                }

                if (!groups.TryGetValue(targetShape, out var list)) {
                    groups[targetShape] = list = new List<int>();
                }

                list.Add(index);
            }
            var kept = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < shapeCount; index++) {
                if (!renames.ContainsKey(names[index])) {
                    kept.Add(names[index]);
                }
            }

            foreach (var targetShape in groups.Keys.ToList()) {
                if (!kept.Contains(targetShape)) {
                    continue;
                }

                warnings.Add($"{skinnedMeshRenderer.name} already has a blendshape named {targetShape}, so " +
                             string.Join(", ", groups[targetShape].Select(index => names[index])) + " kept their names");
                groups.Remove(targetShape);
            }
            if (groups.Count == 0) {
                return 0;
            }

            var groupOf = new Dictionary<int, string>();
            foreach (var pair in groups) {
                foreach (int index in pair.Value) {
                    groupOf[index] = pair.Key;
                }
            }

            var copy = Object.Instantiate(mesh);
            copy.name = mesh.name + " (Hooked)";
            copy.ClearBlendShapes();
            int vertexCount = mesh.vertexCount;
            var deltaVertices = new Vector3[vertexCount];
            var deltaNormals = new Vector3[vertexCount];
            var deltaTangents = new Vector3[vertexCount];
            var oldWeights = new float[shapeCount];
            for (int index = 0; index < shapeCount; index++) {
                oldWeights[index] = skinnedMeshRenderer.GetBlendShapeWeight(index);
            }

            var newWeights = new List<float>();
            int count = 0;
            for (int index = 0; index < shapeCount; index++) {
                if (!groupOf.TryGetValue(index, out var targetShape)) {
                    CopyFrames(mesh, index, copy, names[index], deltaVertices, deltaNormals, deltaTangents);
                    newWeights.Add(oldWeights[index]);
                    continue;
                }
                var members = groups[targetShape];
                if (members[0] != index) {
                    continue;
                }

                if (members.Count == 1) {
                    CopyFrames(mesh, index, copy, targetShape, deltaVertices, deltaNormals, deltaTangents);
                } else {
                    MergeFrames(mesh, members, copy, targetShape);
                }

                newWeights.Add(members.Max(middle => oldWeights[middle]));
                count += members.Count;
            }
            saveAsset?.Invoke(copy);
            skinnedMeshRenderer.sharedMesh = copy;
            for (int index = 0; index < newWeights.Count; index++) {
                skinnedMeshRenderer.SetBlendShapeWeight(index, newWeights[index]);
            }

            return count;
        }

        static void CopyFrames(Mesh mesh, int shape, Mesh copy, string name, Vector3[] deltaVertices, Vector3[] deltaNormals, Vector3[] deltaTangents) {
            int frames = mesh.GetBlendShapeFrameCount(shape);
            for (int frame = 0; frame < frames; frame++) {
                mesh.GetBlendShapeFrameVertices(shape, frame, deltaVertices, deltaNormals, deltaTangents);
                copy.AddBlendShapeFrame(name, mesh.GetBlendShapeFrameWeight(shape, frame), deltaVertices, deltaNormals, deltaTangents);
            }
        }

        static void MergeFrames(Mesh mesh, List<int> shapes, Mesh copy, string name) {
            int count = mesh.vertexCount;
            var deltaVertices = new Vector3[count];
            var deltaNormals = new Vector3[count];
            var deltaTangents = new Vector3[count];
            int frames = mesh.GetBlendShapeFrameCount(shapes[0]);
            bool sameFrames = shapes.All(step => mesh.GetBlendShapeFrameCount(step) == frames) &&
                              Enumerable.Range(0, frames).All(frame => shapes.All(step =>
                                  Mathf.Approximately(mesh.GetBlendShapeFrameWeight(step, frame), mesh.GetBlendShapeFrameWeight(shapes[0], frame))));
            int outFrames = sameFrames ? frames : 1;
            for (int frameIndex = 0; frameIndex < outFrames; frameIndex++) {
                var summedVertices = new Vector3[count];
                var summedNormals = new Vector3[count];
                var summedTangents = new Vector3[count];
                foreach (int step in shapes) {
                    int frame = sameFrames ? frameIndex : mesh.GetBlendShapeFrameCount(step) - 1;
                    mesh.GetBlendShapeFrameVertices(step, frame, deltaVertices, deltaNormals, deltaTangents);
                    for (int value = 0; value < count; value++) {
                        summedVertices[value] += deltaVertices[value];
                        summedNormals[value] += deltaNormals[value];
                        summedTangents[value] += deltaTangents[value];
                    }
                }
                float weight = sameFrames ? mesh.GetBlendShapeFrameWeight(shapes[0], frameIndex) : 100f;
                copy.AddBlendShapeFrame(name, weight, summedVertices, summedNormals, summedTangents);
            }
        }

        static void AddFaceTrackingMeshes(SerializedObject descriptorObject, List<SkinnedMeshRenderer> add, List<string> warnings) {
            var list = descriptorObject.FindProperty("faceTrackingMeshes");
            if (list == null) {
                return;
            }

            var present = new HashSet<Object>();
            for (int index = 0; index < list.arraySize; index++) {
                present.Add(list.GetArrayElementAtIndex(index).objectReferenceValue);
            }

            foreach (var skinnedMeshRenderer in add) {
                if (present.Contains(skinnedMeshRenderer)) {
                    continue;
                }

                if (list.arraySize >= MaxFaceTrackingMeshes) {
                    warnings.Add($"Face Tracking Meshes is full ({MaxFaceTrackingMeshes}); {skinnedMeshRenderer.name} was not added");
                    continue;
                }
                int at = list.arraySize++;
                list.GetArrayElementAtIndex(at).objectReferenceValue = skinnedMeshRenderer;
                present.Add(skinnedMeshRenderer);
            }
        }
    }

#if VAP_NDMF
    public class BlendshapeSetHookPlugin : Plugin<BlendshapeSetHookPlugin> {
        public override string QualifiedName => "tech.azuki.vrc-prefabs.blendshape-set-hook";
        public override string DisplayName => "VAP Face Tracking BlendShape Set Hook";

        protected override void Configure() {
            InPhase(BuildPhase.Transforming)
                .AfterPlugin("tech.azuki.vrc-prefabs.face-tracking-debug")
                .Run("Hook blendshapes onto Blendshapes Sets",
                    context => BlendshapeSetHookBuild.Process(context.AvatarRootObject, context.AssetSaver.SaveAsset));
        }
    }
#endif
}
#endif
