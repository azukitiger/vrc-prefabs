#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
#if VAP_NDMF
using nadena.dev.ndmf;
#endif
using Object = UnityEngine.Object;

#if VAP_NDMF
[assembly: ExportsPlugin(typeof(VAP.Editor.PupilDilationPlugin))]
#endif

namespace VAP.Editor {
    internal static class PupilDilationBuild {
        const string Log = "[VAP VRC Eye Look Pupil Dilation] ";
        const string FxName = "VAP Pupil Dilation";
        const string Weight = ControllerCopy.DirectWeight;
        internal const float BlinkDilation = 0.3f;
        internal const float BlinkAbove = 0.9f;
        const float Step = 0.00005f;
        internal const float Neutral = 0.5f;
        internal const string Smoothing = "Touch";
        internal const int Left = 0;
        internal const int Right = 1;

        internal static readonly (string key, string name, string group, string type, string range)[] Fields = {
            ("pupilSetL", "EyeLook/LeftDilation", "Expression Parameters Inputs", "Float", "0 to 1"),
            ("pupilSetR", "EyeLook/RightDilation", "Expression Parameters Inputs", "Float", "0 to 1"),
            ("pupilInputL", "VAP/Pupil/LeftDilationInput", "Animator Parameters Inputs", "Float", "0 to 1"),
            ("pupilInputR", "VAP/Pupil/RightDilationInput", "Animator Parameters Inputs", "Float", "0 to 1"),
            ("pupilOutL", "VAP/Pupil/LeftDilation", "Animator Parameter Outputs", "Float", "0 to 1"),
            ("pupilOutR", "VAP/Pupil/RightDilation", "Animator Parameter Outputs", "Float", "0 to 1"),
        };

        internal static readonly Dictionary<string, string> Labels = new Dictionary<string, string> {
            { "pupilSetL", "Left Pupil Dilation" }, { "pupilSetR", "Right Pupil Dilation" },
            { "pupilInputL", "Left Pupil Dilation Input" }, { "pupilInputR", "Right Pupil Dilation Input" },
            { "pupilOutL", "Left Dilation" }, { "pupilOutR", "Right Dilation" },
        };

        static readonly string[] Blinks = { "VAP/Pupil/LeftBlink", "VAP/Pupil/RightBlink" };

        internal static List<(string key, string name, string group, string type, string range, bool renamed)> Shown() =>
            Fields.Select(field => (field.key, field.name, field.group, field.type, field.range, false)).ToList();

        static readonly string[] Pairs = { "pupilSet", "pupilInput" };

        internal static bool Shared(string first, string second) => first == second || first.Length == second.Length && Pairs.Any(parameter => first.StartsWith(parameter) && second.StartsWith(parameter) && first.Length == parameter.Length + 1);

        internal static bool IsKey(string key) => Fields.Any(field => field.key == key);

        internal static string NameProblem(VAPExpressions expressions, string key) {
            var entry = expressions.eyeLookNames.FirstOrDefault(nameEntry => nameEntry != null && nameEntry.key == key);
            string name = entry?.name;
            if (string.IsNullOrEmpty(name)) {
                return null;
            }
            if (name.Any(char.IsControl)) {
                return "Has a character that can't be used.";
            }
            if (Fields.Any(field => !Shared(field.key, key) && field.name == name)) {
                return $"\"{name}\" is already a pupil dilation parameter.";
            }
            if (expressions.eyeLookNames.Count(nameEntry => nameEntry != null && nameEntry.name == name && Fields.Any(field => field.key == nameEntry.key) && !Shared(nameEntry.key, key)) > 0) {
                return $"\"{name}\" is listed more than once.";
            }
            if (expressions.eyeLookNames.Any(nameEntry => nameEntry != null && nameEntry.name == name && !IsKey(nameEntry.key))) {
                return $"\"{name}\" is already an Eye Look parameter.";
            }
            return null;
        }

        internal static string SpeedParameter() => SmoothingSpeeds.Find(Smoothing)?.parameter;

        static VAPEyeLook Component(GameObject avatarRoot) =>
            avatarRoot == null ? null : VAPAvatar.RootFirst(avatarRoot.GetComponentsInChildren<VAPEyeLook>(true)).FirstOrDefault();

        internal static List<AnimatorController> AvatarControllers(GameObject avatarRoot) {
            var list = new List<AnimatorController>();
            if (avatarRoot == null) {
                return list;
            }
            foreach (var component in avatarRoot.GetComponentsInChildren<Component>(true)) {
                if (component == null || component is Transform) {
                    continue;
                }
                AnimationCombinerBuild.SwapControllers(component, controller => {
                    if (!list.Contains(controller)) {
                        list.Add(controller);
                    }
                    return null;
                });
            }
            return list;
        }

        static HashSet<string> ParameterNames(IEnumerable<AnimatorController> controllers) =>
            new HashSet<string>(controllers.Where(controller => controller != null).SelectMany(controller => controller.parameters).Select(controller => controller.name));

        internal static bool Active(GameObject avatarRoot) {
            if (Component(avatarRoot) == null) {
                return false;
            }
            var map = Names(avatarRoot, null, new HashSet<string>(), false);
            var read = ParameterNames(AvatarControllers(avatarRoot));
            return read.Contains(map["pupilOutL"]) || read.Contains(map["pupilOutR"]);
        }

        static Dictionary<string, string> Names(GameObject avatarRoot, List<(Component vf, string name)> globals, HashSet<string> done, bool log = true) {
            var names = Fields.ToDictionary(field => field.key, field => field.name);
            var owners = avatarRoot.GetComponentsInChildren<VAPExpressions>(true).Where(expressions => expressions.eyeLookParameters && !(expressions is VAPDescriptorExpressions de && de.Other() != null));
            foreach (var expressions in VAPAvatar.RootFirst(owners)) {
                foreach (var field in Fields) {
                    var entry = expressions.eyeLookNames.FirstOrDefault(nameEntry => nameEntry != null && nameEntry.key == field.key);
                    if (entry == null || string.IsNullOrEmpty(entry.name) || entry.name == field.name) {
                        continue;
                    }
                    if (NameProblem(expressions, field.key) is string problem) {
                        if (log) {
                            Debug.LogWarning(Log + $"{expressions.name}: {problem} Skipped.", expressions);
                        }
                        continue;
                    }
                    if (!done.Add(field.key)) {
                        if (log) {
                            Debug.LogWarning(Log + $"{expressions.name}: \"{Labels[field.key]}\" is already set on another component; skipped.", expressions);
                        }
                        continue;
                    }
                    names[field.key] = entry.name;
                    if (globals != null && expressions is VAPFullController full && full.wrapped != null) {
                        globals.Add((full.wrapped, entry.name));
                    }
                }
            }
            return names;
        }

        static HashSet<string> ExpressionParameterNames(GameObject avatarRoot, Type vfType) {
            var names = new HashSet<string>();
            void Add(VRCExpressionParameters asset) {
                if (asset != null && asset.parameters != null) {
                    names.UnionWith(asset.parameters.Where(parameter => parameter != null && !string.IsNullOrEmpty(parameter.name)).Select(parameter => parameter.name));
                }
            }
            var descriptor = avatarRoot.GetComponent<VRCAvatarDescriptor>();
            if (descriptor != null) {
                Add(descriptor.expressionParameters);
            }
            foreach (var expressions in avatarRoot.GetComponentsInChildren<VAPExpressions>(true)) {
                foreach (var asset in expressions.ParameterAssets()) {
                    Add(asset);
                }
            }
            foreach (var vf in avatarRoot.GetComponentsInChildren(vfType, true)) {
                using var so = new SerializedObject(vf);
                var prms = so.FindProperty("content.prms");
                for (int index = 0; prms != null && prms.isArray && index < prms.arraySize; index++) {
                    Add(prms.GetArrayElementAtIndex(index).FindPropertyRelative("parameters.objRef")?.objectReferenceValue as VRCExpressionParameters);
                }
            }
            return names;
        }

        static void AddParameters(Component vf, VRCExpressionParameters asset) {
            using var so = new SerializedObject(vf);
            var prms = so.FindProperty("content.prms");
            prms.arraySize++;
            prms.GetArrayElementAtIndex(prms.arraySize - 1).FindPropertyRelative("parameters.objRef").objectReferenceValue = asset;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static IEnumerable<VAPEyeLook.PupilBehavior> Behaviors(VAPEyeLook eyeLook) =>
            (eyeLook.pupilBehaviors ?? new List<VAPEyeLook.PupilBehavior>()).Where(behavior => behavior != null && !string.IsNullOrEmpty(behavior.parameter) && (behavior.useLeft || behavior.useRight)
                && behavior.thresholds != null && behavior.thresholds.Any(threshold => threshold != null));

        internal static void Process(GameObject avatarRoot, Action<Object> saveAsset) {
            var eyeLook = Component(avatarRoot);
            if (eyeLook == null) {
                return;
            }
            var vfType = VRCFuryWrap.FindType(VRCFuryWrap.VRCFuryType);
            var feature = VRCFuryWrap.FindType(FullControllerSource.FeatureType);
            var mapped = new List<(Component vf, string name)>();
            var done = new HashSet<string>();
            var map = Names(avatarRoot, mapped, done);
            var animated = ParameterNames(AvatarControllers(avatarRoot));
            if (!animated.Contains(map["pupilOutL"]) && !animated.Contains(map["pupilOutR"])) {
                return;
            }
            if (vfType == null || feature == null) {
                Debug.LogWarning(Log + "VRCFury is not installed; skipped.", eyeLook);
                return;
            }
            foreach (var group in mapped.GroupBy(item => item.vf)) {
                ControllerCopy.AddGlobals(group.Key, group.Select(item => item.name));
            }
            var blinks = PatchBlinks(avatarRoot, eyeLook, saveAsset);

            var existing = ExpressionParameterNames(avatarRoot, vfType);
            foreach (string pair in Pairs) {
                string right = pair + "R";
                bool input = Fields.First(field => field.key == right).group == "Animator Parameters Inputs";
                if (!done.Contains(right) && !(input ? animated : existing).Contains(map[right])) {
                    map[right] = map[pair + "L"];
                }
            }
            var inputs = new[] { animated.Contains(map["pupilInputL"]), animated.Contains(map["pupilInputR"]) };
            var added = new List<VRCExpressionParameters.Parameter>();
            foreach (string parameter in new[] { map["pupilSetL"], map["pupilSetR"] }.Distinct().Where(parameterName => !existing.Contains(parameterName))) {
                added.Add(new VRCExpressionParameters.Parameter { name = parameter, valueType = VRCExpressionParameters.ValueType.Float, defaultValue = Neutral, saved = true, networkSynced = true });
            }
            VRCExpressionParameters parameters = null;
            if (added.Count > 0) {
                parameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
                parameters.name = "VAP Pupil Dilation Parameters";
                parameters.parameters = added.ToArray();
                saveAsset?.Invoke(parameters);
            }

            var made = new List<Object>();
            var builder = new Builder(eyeLook, map, inputs, blinks, made);
            var fx = builder.Fx();
            foreach (var asset in made) {
                saveAsset?.Invoke(asset);
            }
            var vf = ControllerCopy.AddFullController(eyeLook.gameObject, vfType, feature, builder.Globals.Distinct(), (fx, VRCAvatarDescriptor.AnimLayerType.FX));
            if (parameters != null) {
                AddParameters(vf, parameters);
                Debug.Log(Log + "Added the expression parameters " + string.Join(" and ", added.Select(parameter => $"\"{parameter.name}\"")) + ".", eyeLook);
            }
            Debug.Log(Log + "Built pupil dilation.", eyeLook);
        }

        static IEnumerable<VAPEyeLook.EyeShape> BlinkShapes(VAPEyeLook eyeLook) =>
            (eyeLook.pupilBlinks ?? new List<VAPEyeLook.EyeShape>()).Where(shape => shape != null && !string.IsNullOrEmpty(shape.blendshape) && (shape.useLeft || shape.useRight));

        static bool[] BlinkSides(VAPEyeLook eyeLook) => new[] { BlinkShapes(eyeLook).Any(shape => shape.useLeft), BlinkShapes(eyeLook).Any(shape => shape.useRight) };

        static string Smoothed(int side) => "VAP/Pupil/" + SideName(side) + "BlinkSmoothed";

        static string Pass(int side) => Blinks[side] + "/Pass";

        static string SideName(int side) => side == Left ? "Left" : "Right";

        internal static List<ContactSmoothingBuild.Contact> SmoothingEntries(GameObject avatarRoot) {
            var entries = new List<ContactSmoothingBuild.Contact>();
            var eyeLook = Component(avatarRoot);
            string speed = SpeedParameter();
            if (eyeLook == null || speed == null || !Active(avatarRoot)) {
                return entries;
            }
            var blinks = BlinkSides(eyeLook);
            foreach (int sideIndex in new[] { Left, Right }) {
                if (!blinks[sideIndex] && !eyeLook.pupilEyelidTracking) {
                    continue;
                }
                var reads = new List<(string, float)>();
                if (blinks[sideIndex]) {
                    reads.Add((Blinks[sideIndex], 0f));
                }
                if (eyeLook.pupilEyelidTracking) {
                    reads.Add((EyeLookBuild.Eyelids()[sideIndex], EyeLookBuild.Open));
                }
                int side = sideIndex;
                bool blink = blinks[sideIndex];
                entries.Add(new ContactSmoothingBuild.Contact {
                    output = Smoothed(sideIndex),
                    pass = Pass(sideIndex),
                    speed = speed,
                    reads = reads.ToArray(),
                    target = made => StepTree(eyeLook, side, blink, made),
                });
            }
            return entries;
        }

        static Motion StepTree(VAPEyeLook eyeLook, int sideIndex, bool blink, List<Object> made) {
            string side = SideName(sideIndex) + " Pupil";
            T Hidden<T>(T item) where T : Object {
                item.hideFlags = HideFlags.HideInHierarchy;
                made.Add(item);
                return item;
            }
            AnimationClip Clip(string name, float value) {
                var clip = Hidden(new AnimationClip { name = name });
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), Pass(sideIndex)), new AnimationCurve(new Keyframe(0f, value)));
                return clip;
            }
            Motion Line(string name, string parameter, params (float threshold, Motion motion)[] children) {
                var tree = Hidden(new BlendTree { name = name, blendType = BlendTreeType.Simple1D, blendParameter = parameter, useAutomaticThresholds = false });
                tree.children = children.Select(child => new ChildMotion { motion = child.motion, threshold = child.threshold, timeScale = 1f }).ToArray();
                return tree;
            }
            var shut = Clip("VAP " + side + " Blink", 1f);
            var open = Clip("VAP " + side + " Open", 0f);
            Motion rest = open;
            if (eyeLook.pupilEyelidTracking) {
                float at = (1f - BlinkAbove) * EyeLookBuild.Open;
                rest = Line("VAP " + side + " Eyelid", EyeLookBuild.Eyelids()[sideIndex], (at - Step, shut), (at, open));
            }
            return blink ? Line("VAP " + side + " Blink", Blinks[sideIndex], (BlinkAbove, rest), (BlinkAbove + Step, shut)) : rest;
        }

        static bool[] PatchBlinks(GameObject avatarRoot, VAPEyeLook eyeLook, Action<Object> saveAsset) {
            var amounts = new Dictionary<string, float[]>();
            foreach (var shape in eyeLook.pupilBlinks ?? new List<VAPEyeLook.EyeShape>()) {
                if (shape == null || string.IsNullOrEmpty(shape.blendshape) || !shape.useLeft && !shape.useRight) {
                    continue;
                }
                string key = "blendShape." + shape.blendshape;
                if (!amounts.TryGetValue(key, out var values)) {
                    amounts[key] = values = new float[Blinks.Length];
                }
                if (shape.useLeft) {
                    values[Left] = 1f;
                }
                if (shape.useRight) {
                    values[Right] = 1f;
                }
            }
            var used = new[] { amounts.Values.Any(values => values[Left] > 0f), amounts.Values.Any(values => values[Right] > 0f) };
            if (amounts.Count == 0) {
                return used;
            }
            var (clips, layers) = ClipPatch.Apply(avatarRoot, Blinks, amounts, controller => controller.name.StartsWith("VAP Pupil"), saveAsset, "Pupils");
            if (layers > 0) {
                Debug.Log(Log + $"Added blink curves to {clips} animations in {layers} layers.", eyeLook);
            }
            return used;
        }

        internal static List<(int side, BlendTree tree)> PreviewTrees(GameObject avatarRoot) {
            var trees = new List<(int, BlendTree)>();
            if (Component(avatarRoot) == null) {
                return trees;
            }
            var map = Names(avatarRoot, null, new HashSet<string>(), false);
            var outputs = new[] { map["pupilOutL"], map["pupilOutR"] };
            var seen = new HashSet<Object>();
            void Walk(Motion motion) {
                if (!(motion is BlendTree tree) || !seen.Add(tree)) {
                    return;
                }
                int side = Array.IndexOf(outputs, tree.blendParameter);
                if (tree.blendType == BlendTreeType.Simple1D && side >= 0) {
                    trees.Add((side, tree));
                    return;
                }
                foreach (var child in tree.children) {
                    Walk(child.motion);
                }
            }
            void Machine(AnimatorStateMachine machine) {
                if (machine == null || !seen.Add(machine)) {
                    return;
                }
                foreach (var child in machine.states) {
                    Walk(child.state != null ? child.state.motion : null);
                }
                foreach (var child in machine.stateMachines) {
                    Machine(child.stateMachine);
                }
            }
            foreach (var controller in AvatarControllers(avatarRoot)) {
                foreach (var layer in controller.layers) {
                    Machine(layer.stateMachine);
                }
            }
            return trees;
        }

        static IEnumerable<(Motion motion, float weight)> LineWeights(BlendTree tree, float value) {
            var children = tree.children.Where(child => child.motion != null).OrderBy(child => child.threshold).ToList();
            if (children.Count == 0) {
                yield break;
            }
            if (value <= children[0].threshold) {
                yield return (children[0].motion, 1f);
                yield break;
            }
            for (int index = 1; index < children.Count; index++) {
                if (value <= children[index].threshold) {
                    float fraction = Mathf.InverseLerp(children[index - 1].threshold, children[index].threshold, value);
                    yield return (children[index - 1].motion, 1f - fraction);
                    yield return (children[index].motion, fraction);
                    yield break;
                }
            }
            yield return (children[children.Count - 1].motion, 1f);
        }

        internal static Dictionary<string, float> PreviewWeights(List<(int side, BlendTree tree)> trees, float left, float right) {
            var weights = new Dictionary<string, float>();
            foreach (var (side, tree) in trees ?? new List<(int, BlendTree)>()) {
                var sums = new Dictionary<string, float>();
                void Add(Motion motion, float weight) {
                    if (motion is AnimationClip clip) {
                        foreach (var binding in AnimationUtility.GetCurveBindings(clip).Where(curveBinding => curveBinding.type == typeof(SkinnedMeshRenderer) && curveBinding.propertyName.StartsWith("blendShape."))) {
                            string shape = binding.propertyName.Substring("blendShape.".Length);
                            sums.TryGetValue(shape, out float sum);
                            sums[shape] = sum + weight * AnimationUtility.GetEditorCurve(clip, binding).Evaluate(0f);
                        }
                    } else if (motion is BlendTree inner && inner.blendType == BlendTreeType.Simple1D && inner.blendParameter == tree.blendParameter) {
                        foreach (var (childMotion, currentWeight) in LineWeights(inner, side == Left ? left : right)) {
                            Add(childMotion, weight * currentWeight);
                        }
                    }
                }
                foreach (var (currentMotion, otherWeight) in LineWeights(tree, side == Left ? left : right)) {
                    Add(currentMotion, otherWeight);
                }
                foreach (var pair in sums) {
                    weights[pair.Key] = pair.Value;
                }
            }
            return weights;
        }

        internal static float Settled(float target, float amount, float range) {
            if (amount < 0f) {
                if (target >= range) {
                    return target + amount;
                } else {
                    return target * (1f + amount / range);
                }
            }
            float open = 1f - target;
            if (open >= range) {
                return target + amount;
            } else {
                return 1f - open * (1f - amount / range);
            }
        }

        static (float min, float max) Range(VAPEyeLook eyeLook, float set) {
            var rows = new[] { eyeLook.pupilRangeLow, eyeLook.pupilRangeNeutral, eyeLook.pupilRangeHigh }.Select(range => range ?? new VAPEyeLook.DilationRange()).ToArray();
            float fraction = Mathf.Clamp01(set) / Neutral;
            int index = Mathf.Min(1, (int)fraction);
            float blend = fraction - index;
            return (Mathf.Lerp(Mathf.Clamp01(rows[index].min), Mathf.Clamp01(rows[index + 1].min), blend), Mathf.Lerp(Mathf.Clamp01(rows[index].max), Mathf.Clamp01(rows[index + 1].max), blend));
        }

        internal static float Map(VAPEyeLook eyeLook, float dilation, float set) {
            if (eyeLook == null) {
                return dilation;
            }
            var (min, max) = Range(eyeLook, set);
            float mid = Mathf.Clamp(set, Mathf.Min(min, max), Mathf.Max(min, max));
            dilation = Mathf.Clamp01(dilation);
            return dilation <= Neutral ? Mathf.Lerp(min, mid, dilation / Neutral) : Mathf.Lerp(mid, max, (dilation - Neutral) / (1f - Neutral));
        }

        static float[] SetKnots(VAPEyeLook eyeLook) {
            var knots = new List<float> { 0f, Neutral, 1f };
            var gaps = new Func<float, float>[] { set => set - Range(eyeLook, set).min, set => set - Range(eyeLook, set).max, set => Range(eyeLook, set).min - Range(eyeLook, set).max };
            for (int index = 0; index < 2; index++) {
                float start = index * Neutral, end = start + Neutral;
                foreach (var gap in gaps) {
                    float startGap = gap(start), endGap = gap(end);
                    if (startGap * endGap < 0f) {
                        knots.Add(start + (end - start) * startGap / (startGap - endGap));
                    }
                }
            }
            return knots.Select(knot => Mathf.Round(Mathf.Clamp01(knot) * 10000f) / 10000f).Distinct().OrderBy(knot => knot).ToArray();
        }

        static float Reaching(float value, float amount, float range) {
            float lo = 0f, hi = 1f;
            for (int index = 0; index < 30; index++) {
                float mid = (lo + hi) / 2f;
                if (Settled(mid, amount, range) < value) {
                    lo = mid;
                } else {
                    hi = mid;
                }
            }
            return (lo + hi) / 2f;
        }

        internal static float[] Knots(float amount, float range) =>
            new[] { 0f, amount < 0f ? range : 1f - range, 1f }.Select(knot => Mathf.Round(Mathf.Clamp01(knot) * 10000f) / 10000f).Distinct().OrderBy(knot => knot).ToArray();

        class Builder {
            static readonly string[] SideNames = { "Left", "Right" };
            readonly VAPEyeLook eyeLook;
            readonly Dictionary<string, string> names;
            readonly bool[] inputs;
            readonly bool[] blinks;
            readonly List<Object> made;
            readonly string speed;
            readonly List<(string name, AnimatorControllerParameterType type, float value)> parameters = new List<(string, AnimatorControllerParameterType, float)>();
            internal readonly List<string> Globals = new List<string> { Weight };

            internal Builder(VAPEyeLook eyeLook, Dictionary<string, string> names, bool[] inputs, bool[] blinks, List<Object> made) {
                this.eyeLook = eyeLook;
                this.names = names;
                this.inputs = inputs;
                this.blinks = blinks;
                this.made = made;
                speed = SpeedParameter();
            }

            static readonly int[] Both = { Left, Right };
            string Set(int side) => names[side == Left ? "pupilSetL" : "pupilSetR"];
            string Input(int side) => names[side == Left ? "pupilInputL" : "pupilInputR"];
            string Output(int side) => names[side == Left ? "pupilOutL" : "pupilOutR"];
            static string Target(int side) => "VAP/Pupil/" + SideNames[side] + "Target";
            readonly bool[] linear = new bool[2];
            string Source(int side) {
                if (linear[side]) {
                    return Target(side);
                } else if (inputs[side]) {
                    return Input(side);
                } else {
                    return null;
                }
            }
            static string Label(ICollection<int> sides) => sides.Count == 2 ? "Pupils" : SideNames[sides.First()] + " Pupil";

            T Made<T>(T item) where T : Object {
                item.hideFlags = HideFlags.HideInHierarchy;
                made.Add(item);
                return item;
            }

            AnimationClip Aap(string name, IEnumerable<(string parameter, float value)> values) {
                var clip = Made(new AnimationClip { name = name });
                foreach (var (parameter, value) in values) {
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), parameter), new AnimationCurve(new Keyframe(0f, value)));
                }
                return clip;
            }

            AnimationClip Aap(string name, string parameter, float value) => Aap(name, new[] { (parameter, value) });

            static ChildMotion Child(Motion motion, string weight = Weight, float threshold = 0f) =>
                new ChildMotion { motion = motion, directBlendParameter = weight, threshold = threshold, timeScale = 1f };

            BlendTree Tree(string name, BlendTreeType type, string parameter, IEnumerable<ChildMotion> children) {
                var tree = Made(new BlendTree { name = name, blendType = type, useAutomaticThresholds = false });
                if (parameter != null) {
                    tree.blendParameter = parameter;
                }
                tree.children = children.ToArray();
                return tree;
            }

            BlendTree Direct(string name, params ChildMotion[] children) => Tree(name, BlendTreeType.Direct, null, children);

            BlendTree Line(string name, string parameter, IEnumerable<(float threshold, Motion motion)> children) =>
                Tree(name, BlendTreeType.Simple1D, parameter, children.Select(child => Child(child.motion, Weight, child.threshold)));

            void Parameter(string name, float value, bool global = true) {
                if (parameters.All(parameter => parameter.name != name)) {
                    parameters.Add((name, AnimatorControllerParameterType.Float, value));
                }
                if (global) {
                    Globals.Add(name);
                }
            }

            void Drive(List<ChildMotion> trees, Func<int, string> parameter, IEnumerable<int> sides, string what, float value, float amount) {
                foreach (var group in sides.GroupBy(parameter)) {
                    var list = group.ToList();
                    Parameter(group.Key, value);
                    trees.Add(Child(Aap("VAP " + Label(list) + " " + what, list.Select(side => (Target(side), amount))), group.Key));
                }
            }

            Motion Blink(int sideIndex, Func<Motion> shut, Func<Motion> opened) {
                string side = SideNames[sideIndex] + " Pupil";
                Motion bonus = null, rest = null;
                Motion Bonus() => bonus = bonus ?? shut();
                Motion Rest() => rest = rest ?? opened();
                Motion open = null;
                if (eyeLook.pupilEyelidTracking) {
                    string lid = EyeLookBuild.Eyelids()[sideIndex];
                    Parameter(lid, EyeLookBuild.Open);
                    open = Line("VAP " + side + " Eyelid", lid, new[] { ((1f - BlinkAbove) * EyeLookBuild.Open - Step, Bonus()), ((1f - BlinkAbove) * EyeLookBuild.Open, Rest()) });
                }
                if (!blinks[sideIndex]) {
                    return open;
                }
                Parameter(Blinks[sideIndex], 0f);
                return Line("VAP " + side + " Blink", Blinks[sideIndex], new[] { (BlinkAbove, open ?? Rest()), (BlinkAbove + Step, Bonus()) });
            }

            Motion Points(string name, string parameter, int side, IEnumerable<float> knots, Func<float, float> value, Func<float, float, string> label) {
                if (parameter == null) {
                    knots = new[] { Neutral };
                }
                var points = knots.Select(knot => (knot, result: value(knot))).ToList();
                for (int index = points.Count - 2; index >= 1; index--) {
                    var (start, startResult) = points[index - 1];
                    var (end, endResult) = points[index + 1];
                    if (Mathf.Abs(Mathf.Lerp(startResult, endResult, (points[index].knot - start) / (end - start)) - points[index].result) < 0.0001f) {
                        points.RemoveAt(index);
                    }
                }
                while (points.Count > 1 && Mathf.Abs(points[0].result - points[1].result) < 0.0001f) {
                    points.RemoveAt(0);
                }
                while (points.Count > 1 && Mathf.Abs(points[points.Count - 1].result - points[points.Count - 2].result) < 0.0001f) {
                    points.RemoveAt(points.Count - 1);
                }
                if (points.Count == 1) {
                    return Aap(name, Output(side), points[0].result);
                }
                return Line(name, parameter, points.Select(point => (point.knot, (Motion)Aap(name + " " + label(point.knot, point.result), Output(side), point.result))));
            }

            Motion Eased(int side, string name, float set, float amount, float range) {
                if (amount == 0f) {
                    return Aap(name + " None", Output(side), 0f);
                }
                var knots = Knots(amount, range).Concat(new[] { Neutral, Reaching(Neutral, amount, range) }).Select(knot => Mathf.Round(Mathf.Clamp01(knot) * 10000f) / 10000f).Distinct().OrderBy(knot => knot);
                return Points(name + " " + amount, Source(side), side, knots, knot => Map(eyeLook, Settled(knot, amount, range), set) - Map(eyeLook, knot, set), (knot, value) => "at " + knot);
            }

            readonly List<Func<float, Motion>>[] eased = { new List<Func<float, Motion>>(), new List<Func<float, Motion>>() };

            Motion Clamp(int sideIndex) {
                string side = SideNames[sideIndex] + " Pupil";
                var knots = SetKnots(eyeLook).ToList();
                for (int index = knots.Count - 2; index >= 1; index--) {
                    float start = knots[index - 1], end = knots[index + 1], fraction = (knots[index] - start) / (end - start);
                    if (new[] { 0f, Neutral, 1f }.All(dilation => Mathf.Abs(Mathf.Lerp(Map(eyeLook, dilation, start), Map(eyeLook, dilation, end), fraction) - Map(eyeLook, dilation, knots[index])) < 0.0001f)) {
                        knots.RemoveAt(index);
                    }
                }
                bool Same(float first, float second) => new[] { 0f, Neutral, 1f }.All(dilation => Mathf.Abs(Map(eyeLook, dilation, first) - Map(eyeLook, dilation, second)) < 0.0001f);
                while (knots.Count > 1 && Same(knots[0], knots[1])) {
                    knots.RemoveAt(0);
                }
                while (knots.Count > 1 && Same(knots[knots.Count - 1], knots[knots.Count - 2])) {
                    knots.RemoveAt(knots.Count - 1);
                }
                Motion At(float set) {
                    string name = "VAP " + side + " " + SetLabel(set);
                    var line = Points("VAP " + side + " Range", Source(sideIndex), sideIndex, new[] { 0f, Neutral, 1f }, dilation => Map(eyeLook, dilation, set), (dilation, value) => RangeLabel(set, value));
                    return eased[sideIndex].Count == 0 ? line : Direct(name, new[] { Child(line) }.Concat(eased[sideIndex].Select(factory => Child(factory(set)))).ToArray());
                }
                string RangeLabel(float set, float value) {
                    if (Mathf.Abs(value - Map(eyeLook, 0f, set)) < 0.0001f) {
                        return "Min";
                    } else if (Mathf.Abs(value - Map(eyeLook, 1f, set)) < 0.0001f) {
                        return "Max";
                    } else {
                        return "Neutral";
                    }
                }
                string SetLabel(float set) {
                    if (Mathf.Abs(set) < 0.0001f) {
                        return "Set Constricted";
                    } else if (Mathf.Abs(set - Neutral) < 0.0001f) {
                        return "Set Neutral";
                    } else if (Mathf.Abs(set - 1f) < 0.0001f) {
                        return "Set Dilated";
                    } else {
                        return "Set " + set;
                    }
                }
                return knots.Count == 1 ? At(knots[0]) : Line("VAP " + side + " Clamp", Set(sideIndex), knots.Select(knot => (knot, At(knot))));
            }


            internal AnimatorController Fx() {
                Parameter(Weight, 1f);
                var trees = new List<ChildMotion>();
                var reset = new List<(string, float)>();
                foreach (int side in Both) {
                    linear[side] = Behaviors(eyeLook).Any(behavior => behavior.mode != VAPEyeLook.PupilBehaviorMode.EasedAdditive && (side == Left ? behavior.useLeft : behavior.useRight));
                    if (linear[side]) {
                        Parameter(Target(side), Neutral, false);
                        reset.Add((Target(side), inputs[side] ? 0f : Neutral));
                    }
                    if (inputs[side]) {
                        Parameter(Input(side), 0.5f);
                    }
                    Parameter(Output(side), Neutral);
                    reset.Add((Output(side), 0f));
                }
                trees.Add(Child(Aap("VAP Reset Pupils", reset)));
                foreach (string set in Both.Select(Set).Distinct()) {
                    Parameter(set, Neutral);
                }
                Drive(trees, Input, Both.Where(side => inputs[side] && linear[side]), "Dilation Input", 0.5f, 1f);
                foreach (var behavior in Behaviors(eyeLook)) {
                    var sides = Both.Where(side => side == Left ? behavior.useLeft : behavior.useRight).ToList();
                    Parameter(behavior.parameter, 0f);
                    var thresholds = behavior.thresholds.Where(threshold => threshold != null).GroupBy(threshold => threshold.value).Select(group => group.First()).OrderBy(threshold => threshold.value).ToList();
                    if (behavior.mode != VAPEyeLook.PupilBehaviorMode.EasedAdditive) {
                        string name = "VAP " + Label(sides) + " " + behavior.parameter;
                        trees.Add(Child(Line(name, behavior.parameter, thresholds.Select(threshold => (threshold.value, (Motion)Aap(name + " " + threshold.value, sides.Select(side => (Target(side), Mathf.Clamp(threshold.dilation, -1f, 1f)))))))));
                        continue;
                    }
                    float constrict = Mathf.Max(0.01f, thresholds.Select(threshold => -Mathf.Clamp(threshold.dilation, -1f, 0f)).DefaultIfEmpty(0f).Max());
                    float dilate = Mathf.Max(0.01f, thresholds.Select(threshold => Mathf.Clamp(threshold.dilation, 0f, 1f)).DefaultIfEmpty(0f).Max());
                    foreach (int side in sides) {
                        string name = "VAP " + SideNames[side] + " Pupil Eased " + behavior.parameter;
                        string parameter = behavior.parameter;
                        eased[side].Add(set => Line(name, parameter, thresholds.Select(threshold => (threshold.value, Eased(side, name, set, Mathf.Clamp(threshold.dilation, -1f, 1f), threshold.dilation < 0f ? constrict : dilate)))));
                    }
                }
                foreach (int sideIndex in Both) {
                    string side = SideNames[sideIndex] + " Pupil";
                    string name = "VAP " + side + " Eased Blink";
                    if (!blinks[sideIndex] && !eyeLook.pupilEyelidTracking) {
                        trees.Add(Child(Clamp(sideIndex)));
                        continue;
                    }
                    if (speed == null) {
                        eased[sideIndex].Add(set => Blink(sideIndex, () => Eased(sideIndex, name, set, BlinkDilation, BlinkDilation), () => Eased(sideIndex, name, set, 0f, BlinkDilation)));
                    } else {
                        Parameter(Smoothed(sideIndex), 0f);
                        eased[sideIndex].Add(set => Line(name, Smoothed(sideIndex), new[] { (0f, Eased(sideIndex, name, set, 0f, BlinkDilation)), (1f, Eased(sideIndex, name, set, BlinkDilation, BlinkDilation)) }));
                    }
                    trees.Add(Child(Clamp(sideIndex)));
                }

                var machine = Made(new AnimatorStateMachine { name = FxName });
                var state = machine.AddState(FxName, new Vector3(300f, 0f));
                state.motion = Direct(FxName, trees.ToArray());
                state.writeDefaultValues = true;
                made.Add(state);
                machine.defaultState = state;

                var controller = Made(new AnimatorController { name = FxName });
                foreach (var (name, type, value) in parameters) {
                    controller.AddParameter(new AnimatorControllerParameter { name = name, type = type, defaultFloat = value });
                }
                controller.layers = new[] { new AnimatorControllerLayer { name = FxName, defaultWeight = 1f, stateMachine = machine } };
                return controller;
            }
        }
    }

#if VAP_NDMF
    public class PupilDilationPlugin : Plugin<PupilDilationPlugin> {
        public override string QualifiedName => "tech.azuki.vrc-prefabs.pupil-dilation";
        public override string DisplayName => "VAP VRC Eye Look Pupil Dilation";

        protected override void Configure() {
            InPhase(BuildPhase.Transforming)
                .AfterPlugin("tech.azuki.vrc-prefabs.contact-smoothing")
                .AfterPlugin("tech.azuki.vrc-prefabs.animation-combiner")
                .AfterPlugin("tech.azuki.vrc-prefabs.eye-look")
                .BeforePlugin("tech.azuki.vrc-prefabs.eye-look-fade")
                .BeforePlugin("nadena.dev.modular-avatar")
                .BeforePlugin("tech.azuki.vrc-prefabs.expressions")
                .Run("Build pupil dilation", ctx =>
                    PupilDilationBuild.Process(ctx.AvatarRootObject, asset => ctx.AssetSaver.SaveAsset(asset)));
        }
    }
#endif
}
#endif
