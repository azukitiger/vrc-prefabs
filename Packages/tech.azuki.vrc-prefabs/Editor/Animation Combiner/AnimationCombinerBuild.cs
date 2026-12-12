#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
#if VAP_NDMF
using nadena.dev.ndmf;
#endif
using Object = UnityEngine.Object;

#if VAP_NDMF
[assembly: ExportsPlugin(typeof(VAP.Editor.AnimationCombinerPlugin))]
#endif

namespace VAP.Editor {
    internal static class AnimationCombinerBuild {
        const string Log = "[VAP Animation Combiner] ";

        internal static void Process(GameObject avatarRoot, Action<Object> saveAsset) {
            var combiners = avatarRoot.GetComponentsInChildren<VAPAnimationCombiner>(true);
            if (combiners.Length == 0) {
                return;
            }

            var pairs = new Dictionary<AnimationClip, List<(AnimationClip clip, VAPAnimationCombiner.Mode mode)>>();
            var paths = new PathFixer(avatarRoot.transform);
            var rebased = new Dictionary<(AnimationClip, Transform), AnimationClip>();
            foreach (var combiner in combiners) {
                foreach (var entry in combiner.entries) {
                    if (entry == null || entry.animation == null || entry.combine == null) {
                        Debug.LogWarning(Log + $"{combiner.name}: an entry is missing an animation; skipped.", combiner);
                        continue;
                    }
                    if (entry.animation == entry.combine) {
                        continue;
                    }

                    string problem = AnimationProblem(entry.animation) ?? CombineProblem(entry.combine);
                    if (problem != null) {
                        Debug.LogWarning(Log + $"{combiner.name}: {problem} Skipped.", combiner);
                        continue;
                    }
                    if (!pairs.TryGetValue(entry.animation, out var list)) {
                        pairs[entry.animation] = list = new List<(AnimationClip, VAPAnimationCombiner.Mode)>();
                    }

                    var start = combiner.startingPoint != null && combiner.startingPoint.IsChildOf(avatarRoot.transform) ? combiner.startingPoint : avatarRoot.transform;
                    if (!rebased.TryGetValue((entry.combine, start), out var with)) {
                        rebased[(entry.combine, start)] = with = Rebase(entry.combine, paths, start, out var missing);
                        foreach (string path in missing) {
                            Debug.LogWarning(Log + $"{combiner.name}: \"{path}\" in {entry.combine.name} wasn't found on the avatar; left as it is.", combiner);
                        }
                    }
                    list.Add((with, entry.mode));
                }
            }

            foreach (var combiner in combiners) {
                Object.DestroyImmediate(combiner);
            }

            if (pairs.Count == 0) {
                return;
            }

            var made = new Dictionary<AnimationClip, AnimationClip>();
            AnimationClip Combined(AnimationClip clip) {
                if (clip == null || !pairs.TryGetValue(clip, out var adds)) {
                    return null;
                }

                if (!made.TryGetValue(clip, out var result)) {
                    made[clip] = result = Combine(clip, adds);
                    saveAsset?.Invoke(result);
                }
                return result;
            }

            var copies = new Dictionary<AnimatorController, AnimatorController>();
            AnimatorController Swap(AnimatorController controller) {
                if (!copies.TryGetValue(controller, out var copy)) {
                    copies[controller] = copy = Replace(controller, Combined, saveAsset);
                }

                return copy;
            }

            foreach (var component in avatarRoot.GetComponentsInChildren<Component>(true)) {
                if (component != null && !(component is Transform) && !IsToggle(component)) {
                    SwapControllers(component, Swap);
                }
            }

            foreach (var pair in pairs) {
                string with = string.Join(", ", pair.Value.Select(entry => $"{(entry.mode == VAPAnimationCombiner.Mode.Replace ? "replaced by" : "combined with")} \"{entry.clip.name}\""));
                if (made.ContainsKey(pair.Key)) {
                    Debug.Log(Log + $"\"{pair.Key.name}\" {with}.", avatarRoot);
                }
            }
        }

        internal static bool IsToggle(Component component) {
            if (component.GetType().FullName != VRCFuryWrap.VRCFuryType) {
                return false;
            }

            using var serializedObject = new SerializedObject(component);
            return VRCFuryWrap.Content(serializedObject)?.managedReferenceFullTypename?.EndsWith(".Toggle") == true;
        }

        internal static void SwapControllers(Component component, Func<AnimatorController, AnimatorController> swap) {
            using var serializedObject = new SerializedObject(component);
            var iterator = serializedObject.GetIterator();
            bool enter = true;
            var ids = new List<string>();
            while (iterator.Next(enter)) {
                enter = !(iterator.isArray && iterator.propertyType == SerializedPropertyType.Generic && ExpressionsBuild.PlainTypes.Contains(iterator.arrayElementType))
                        && iterator.propertyType != SerializedPropertyType.String;
                if (iterator.propertyType != SerializedPropertyType.ObjectReference || !(iterator.objectReferenceValue is AnimatorController controller)
                    || !(swap(controller) is AnimatorController copy)) {
                    continue;
                }

                iterator.objectReferenceValue = copy;
                if (iterator.name == "objRef") {
                    ids.Add(iterator.propertyPath.Substring(0, iterator.propertyPath.Length - "objRef".Length) + "id");
                }
            }
            if (serializedObject.hasModifiedProperties || ids.Count > 0) {
                foreach (string path in ids) {
                    var id = serializedObject.FindProperty(path);
                    if (id != null && id.propertyType == SerializedPropertyType.String) {
                        id.stringValue = "";
                    }
                }
                serializedObject.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        internal static AnimationClip Combine(AnimationClip animation, List<(AnimationClip clip, VAPAnimationCombiner.Mode mode)> adds) {
            var clip = ControllerCopy.CopyKeepingName(animation);
            float length = animation.length;
            foreach (var (add, mode) in adds) {
                if (mode == VAPAnimationCombiner.Mode.Replace) {
                    clip.ClearCurves();
                }

                bool single = length <= 0f && add.length > 0f;
                float scale = Compressed(animation, add) && !single ? length / add.length : 1f;
                var bindings = AnimationUtility.GetCurveBindings(add);
                AnimationUtility.SetEditorCurves(clip, bindings, bindings.Select(binding => {
                    var curve = AnimationUtility.GetEditorCurve(add, binding);
                    return single ? new AnimationCurve(new Keyframe(0f, curve.Evaluate(0f))) : Scaled(curve, scale);
                }).ToArray());
                foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(add)) {
                    var keys = AnimationUtility.GetObjectReferenceCurve(add, binding);
                    AnimationUtility.SetObjectReferenceCurve(clip, binding, single
                        ? keys.Take(1).Select(keyframe => new ObjectReferenceKeyframe { time = 0f, value = keyframe.value }).ToArray()
                        : keys.Select(keyframe => new ObjectReferenceKeyframe { time = keyframe.time * scale, value = keyframe.value }).ToArray());
                }
            }
            if (length > 0f && clip.length < length) {
                Hold(clip, length);
            }

            return clip;
        }

        internal static AnimationClip Rebase(AnimationClip clip, PathFixer paths, Transform start, out List<string> missing) {
            missing = new List<string>();
            var floats = AnimationUtility.GetCurveBindings(clip);
            var objects = AnimationUtility.GetObjectReferenceCurveBindings(clip);
            var fixedFloats = floats.Select(binding => paths.Fix(binding, start)).ToArray();
            var fixedObjects = objects.Select(binding => paths.Fix(binding, start)).ToArray();
            bool changed = false;
            for (int index = 0; index < floats.Length; index++) {
                changed |= Check(floats[index], fixedFloats[index], missing);
            }

            for (int index = 0; index < objects.Length; index++) {
                changed |= Check(objects[index], fixedObjects[index], missing);
            }

            if (!changed) {
                return clip;
            }

            var copy = ControllerCopy.CopyKeepingName(clip);
            copy.ClearCurves();
            AnimationUtility.SetEditorCurves(copy, floats.Select((binding, index) => Moved(binding, fixedFloats[index])).ToArray(),
                floats.Select(binding => AnimationUtility.GetEditorCurve(clip, binding)).ToArray());
            for (int index = 0; index < objects.Length; index++) {
                AnimationUtility.SetObjectReferenceCurve(copy, Moved(objects[index], fixedObjects[index]), AnimationUtility.GetObjectReferenceCurve(clip, objects[index]));
            }

            return copy;
        }

        internal static List<string> MissingPaths(AnimationClip clip, Transform root, Transform start) {
            var fixer = new PathFixer(root);
            return AnimationUtility.GetCurveBindings(clip).Concat(AnimationUtility.GetObjectReferenceCurveBindings(clip))
                .Where(binding => fixer.Fix(binding, start) == null)
                .Select(binding => binding.propertyName.StartsWith("blendShape.") ? $"{binding.path} ({binding.propertyName.Substring("blendShape.".Length)})" : binding.path)
                .Distinct().ToList();
        }

        static bool Check(EditorCurveBinding binding, string path, List<string> missing) {
            if (path == null) {
                if (!missing.Contains(binding.path)) {
                    missing.Add(binding.path);
                }

                return false;
            }
            return path != binding.path;
        }

        static EditorCurveBinding Moved(EditorCurveBinding binding, string path) {
            if (path != null) {
                binding.path = path;
            }

            return binding;
        }

        internal class PathFixer {
            readonly Transform root;

            internal PathFixer(Transform root) => this.root = root;

            internal string Fix(EditorCurveBinding binding, Transform start) {
                string prefix = AnimationUtility.CalculateTransformPath(start, root);
                if (binding.path.Length == 0) {
                    return Has(start, binding) ? prefix : null;
                }

                var parts = binding.path.Split('/');
                for (int index = 0; index < parts.Length; index++) {
                    string rest = string.Join("/", parts, index, parts.Length - index);
                    if (Has(Find(start, rest), binding)) {
                        return Join(prefix, rest);
                    }
                }
                return Has(Find(root, binding.path), binding) ? binding.path : null;
            }

            static Transform Find(Transform from, string path) => path.Length == 0 ? from : from.Find(path);

            static string Join(string prefix, string path) {
                if (prefix.Length == 0) {
                    return path;
                } else if (path.Length == 0) {
                    return prefix;
                } else {
                    return prefix + "/" + path;
                }
            }

            static bool Has(Transform transform, EditorCurveBinding binding) {
                if (transform == null) {
                    return false;
                }

                if (binding.type == typeof(GameObject) || binding.type == typeof(Transform)) {
                    return true;
                }

                if (binding.type == null || !typeof(Component).IsAssignableFrom(binding.type)) {
                    return false;
                }

                var component = transform.GetComponent(binding.type);
                if (component == null) {
                    return false;
                }

                if (component is SkinnedMeshRenderer skinnedMeshRenderer && binding.propertyName.StartsWith("blendShape.")) {
                    return skinnedMeshRenderer.sharedMesh != null && skinnedMeshRenderer.sharedMesh.GetBlendShapeIndex(binding.propertyName.Substring("blendShape.".Length)) >= 0;
                }

                return true;
            }
        }

        static void Hold(AnimationClip clip, float length) {
            foreach (var binding in AnimationUtility.GetCurveBindings(clip)) {
                var curve = AnimationUtility.GetEditorCurve(clip, binding);
                var keys = curve.keys;
                if (keys.Length == 0 || keys[keys.Length - 1].time >= length) {
                    continue;
                }

                var last = keys[keys.Length - 1];
                last.outTangent = 0f;
                keys[keys.Length - 1] = last;
                curve.keys = keys.Append(new Keyframe(length, last.value, 0f, 0f)).ToArray();
                AnimationUtility.SetEditorCurve(clip, binding, curve);
            }
            foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip)) {
                var keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
                if (keys.Length == 0 || keys[keys.Length - 1].time >= length) {
                    continue;
                }

                AnimationUtility.SetObjectReferenceCurve(clip, binding, keys.Append(new ObjectReferenceKeyframe { time = length, value = keys[keys.Length - 1].value }).ToArray());
            }
        }

        internal static string AnimationProblem(AnimationClip clip) {
            if (clip == null) {
                return null;
            }

            var bindings = AnimationUtility.GetCurveBindings(clip).Concat(AnimationUtility.GetObjectReferenceCurveBindings(clip)).ToList();
            if (bindings.Count > 0 && bindings.All(IsParameter)) {
                return $"{clip.name} only animates animator parameters and can't be combined into.";
            }

            if (bindings.Count == 1 && bindings[0].path.StartsWith("_")) {
                return $"{clip.name} is a placeholder clip and can't be combined into.";
            }

            return null;
        }

        internal static string CombineProblem(AnimationClip clip) =>
            clip != null && HasParameters(clip) ? $"{clip.name} animates animator parameters and can't be combined." : null;

        static bool HasParameters(AnimationClip clip) => AnimationUtility.GetCurveBindings(clip).Any(IsParameter);

        static bool IsParameter(EditorCurveBinding binding) =>
            !binding.isPPtrCurve && binding.type == typeof(Animator) && binding.path == "" && !HumanCurves.Contains(binding.propertyName) && !binding.propertyName.Contains("TDOF.");

        static HashSet<string> humanCurves;

        static HashSet<string> HumanCurves {
            get {
                if (humanCurves != null) {
                    return humanCurves;
                }

                humanCurves = new HashSet<string>();
                string[] fingers = { "Thumb", "Index", "Middle", "Ring", "Little" };
                foreach (string muscle in HumanTrait.MuscleName) {
                    humanCurves.Add(muscle);
                    foreach (string side in new[] { "Left", "Right" }) {
                        foreach (string finger in fingers) {
                            if (muscle.StartsWith(side + " " + finger + " ")) {
                                string rest = muscle.Substring(side.Length + finger.Length + 2);
                                int space = rest.IndexOf(' ');
                                humanCurves.Add(space > 0 && char.IsDigit(rest[0])
                                    ? $"{side}Hand.{finger}.{rest.Substring(0, space)} {rest.Substring(space + 1)}"
                                    : $"{side}Hand.{finger}.{rest}");
                            }
                        }
                    }
                }
                foreach (string goal in new[] { "Root", "Motion", "LeftFoot", "RightFoot", "LeftHand", "RightHand" }) {
                    foreach (string axis in new[] { "x", "y", "z" }) {
                        humanCurves.Add($"{goal}T.{axis}");
                    }

                    foreach (string axis in new[] { "x", "y", "z", "w" }) {
                        humanCurves.Add($"{goal}Q.{axis}");
                    }
                }
                return humanCurves;
            }
        }

        internal static bool Compressed(AnimationClip animation, AnimationClip add) =>
            animation != null && add != null && add.length > animation.length;

        static AnimationCurve Scaled(AnimationCurve curve, float scale) {
            if (curve == null || scale == 1f) {
                return curve;
            }

            curve.keys = curve.keys.Select(keyframe => {
                keyframe.time *= scale;
                keyframe.inTangent /= scale;
                keyframe.outTangent /= scale;
                return keyframe;
            }).ToArray();
            return curve;
        }

        static AnimatorController Replace(AnimatorController controller, Func<AnimationClip, AnimationClip> combined, Action<Object> saveAsset) {
            var used = ControllerCopy.Clips(controller);
            if (!used.Any(clip => combined(clip) != null)) {
                return null;
            }

            var map = new Dictionary<Object, Object>();
            var copy = ControllerCopy.Clone(controller, map);
            foreach (var asset in map.Values) {
                ControllerCopy.SwapMotions(asset, motion => Swap(motion, combined));
            }
            foreach (var asset in map.Values) {
                saveAsset?.Invoke(asset);
            }

            return copy;
        }

        static Motion Swap(Motion motion, Func<AnimationClip, AnimationClip> combined) =>
            motion is AnimationClip clip && combined(clip) is AnimationClip result ? result : motion;
    }

#if VAP_NDMF
    public class AnimationCombinerPlugin : Plugin<AnimationCombinerPlugin> {
        public override string QualifiedName => "tech.azuki.vrc-prefabs.animation-combiner";
        public override string DisplayName => "VAP Animation Combiner";

        protected override void Configure() {
            InPhase(BuildPhase.Transforming)
                .BeforePlugin("nadena.dev.modular-avatar")
                .AfterPlugin("tech.azuki.vrc-prefabs.contact-smoothing")
                .BeforePlugin("tech.azuki.vrc-prefabs.expressions")
                .Run("Combine animations", context =>
                    AnimationCombinerBuild.Process(context.AvatarRootObject, context.AssetSaver.SaveAsset));
        }
    }
#endif
}
#endif
