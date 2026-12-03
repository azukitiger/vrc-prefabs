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
        const string FxName = "VAP Pupil Dilation FX";
        const string Weight = ControllerCopy.DirectWeight;
        internal const float BlinkDilation = 0.3f;
        internal const float BlinkAbove = 0.9f;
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
            Fields.Select(f => (f.key, f.name, f.group, f.type, f.range, false)).ToList();

        static readonly string[] Pairs = { "pupilSet", "pupilInput" };

        internal static bool Shared(string a, string b) => a == b || a.Length == b.Length && Pairs.Any(p => a.StartsWith(p) && b.StartsWith(p) && a.Length == p.Length + 1);

        internal static bool IsKey(string key) => Fields.Any(f => f.key == key);

        internal static string NameProblem(VAPExpressions d, string key) {
            var entry = d.eyeLookNames.FirstOrDefault(e => e != null && e.key == key);
            string name = entry?.name;
            if (string.IsNullOrEmpty(name)) {
                return null;
            }
            if (name.Any(char.IsControl)) {
                return "Has a character that can't be used.";
            }
            if (Fields.Any(f => !Shared(f.key, key) && f.name == name)) {
                return $"\"{name}\" is already a pupil dilation parameter.";
            }
            if (d.eyeLookNames.Count(e => e != null && e.name == name && Fields.Any(f => f.key == e.key) && !Shared(e.key, key)) > 0) {
                return $"\"{name}\" is listed more than once.";
            }
            if (d.eyeLookNames.Any(e => e != null && e.name == name && !IsKey(e.key))) {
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
            new HashSet<string>(controllers.Where(x => x != null).SelectMany(x => x.parameters).Select(x => x.name));

        internal static bool Active(GameObject avatarRoot) {
            if (Component(avatarRoot) == null) {
                return false;
            }
            var n = Names(avatarRoot, null, new HashSet<string>(), false);
            var read = ParameterNames(AvatarControllers(avatarRoot));
            return read.Contains(n["pupilOutL"]) || read.Contains(n["pupilOutR"]);
        }

        static Dictionary<string, string> Names(GameObject avatarRoot, List<(Component vf, string name)> globals, HashSet<string> done, bool log = true) {
            var names = Fields.ToDictionary(f => f.key, f => f.name);
            var owners = avatarRoot.GetComponentsInChildren<VAPExpressions>(true).Where(d => d.eyeLookParameters && !(d is VAPDescriptorExpressions de && de.Other() != null));
            foreach (var d in VAPAvatar.RootFirst(owners)) {
                foreach (var f in Fields) {
                    var entry = d.eyeLookNames.FirstOrDefault(e => e != null && e.key == f.key);
                    if (entry == null || string.IsNullOrEmpty(entry.name) || entry.name == f.name) {
                        continue;
                    }
                    if (NameProblem(d, f.key) is string problem) {
                        if (log) {
                            Debug.LogWarning(Log + $"{d.name}: {problem} Skipped.", d);
                        }
                        continue;
                    }
                    if (!done.Add(f.key)) {
                        if (log) {
                            Debug.LogWarning(Log + $"{d.name}: \"{Labels[f.key]}\" is already set on another component; skipped.", d);
                        }
                        continue;
                    }
                    names[f.key] = entry.name;
                    if (globals != null && d is VAPFullController full && full.wrapped != null) {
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
                    names.UnionWith(asset.parameters.Where(p => p != null && !string.IsNullOrEmpty(p.name)).Select(p => p.name));
                }
            }
            var descriptor = avatarRoot.GetComponent<VRCAvatarDescriptor>();
            if (descriptor != null) {
                Add(descriptor.expressionParameters);
            }
            foreach (var d in avatarRoot.GetComponentsInChildren<VAPExpressions>(true)) {
                foreach (var asset in d.ParameterAssets()) {
                    Add(asset);
                }
            }
            foreach (var vf in avatarRoot.GetComponentsInChildren(vfType, true)) {
                using var so = new SerializedObject(vf);
                var prms = so.FindProperty("content.prms");
                for (int i = 0; prms != null && prms.isArray && i < prms.arraySize; i++) {
                    Add(prms.GetArrayElementAtIndex(i).FindPropertyRelative("parameters.objRef")?.objectReferenceValue as VRCExpressionParameters);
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

        internal static IEnumerable<VAPEyeLook.PupilBehavior> Behaviors(VAPEyeLook c) =>
            (c.pupilBehaviors ?? new List<VAPEyeLook.PupilBehavior>()).Where(b => b != null && !string.IsNullOrEmpty(b.parameter) && (b.useLeft || b.useRight)
                && b.thresholds != null && b.thresholds.Any(t => t != null));

        internal static void Process(GameObject avatarRoot, Action<Object> saveAsset) {
            var c = Component(avatarRoot);
            if (c == null) {
                return;
            }
            var vfType = VRCFuryWrap.FindType(VRCFuryWrap.VRCFuryType);
            var feature = VRCFuryWrap.FindType(FullControllerSource.FeatureType);
            var mapped = new List<(Component vf, string name)>();
            var done = new HashSet<string>();
            var n = Names(avatarRoot, mapped, done);
            var animated = ParameterNames(AvatarControllers(avatarRoot));
            if (!animated.Contains(n["pupilOutL"]) && !animated.Contains(n["pupilOutR"])) {
                return;
            }
            if (vfType == null || feature == null) {
                Debug.LogWarning(Log + "VRCFury is not installed; skipped.", c);
                return;
            }
            foreach (var group in mapped.GroupBy(m => m.vf)) {
                ControllerCopy.AddGlobals(group.Key, group.Select(m => m.name));
            }
            var blinks = PatchBlinks(avatarRoot, c, saveAsset);

            var existing = ExpressionParameterNames(avatarRoot, vfType);
            foreach (string pair in Pairs) {
                string right = pair + "R";
                bool input = Fields.First(f => f.key == right).group == "Animator Parameters Inputs";
                if (!done.Contains(right) && !(input ? animated : existing).Contains(n[right])) {
                    n[right] = n[pair + "L"];
                }
            }
            var inputs = new[] { animated.Contains(n["pupilInputL"]), animated.Contains(n["pupilInputR"]) };
            var added = new List<VRCExpressionParameters.Parameter>();
            foreach (string p in new[] { n["pupilSetL"], n["pupilSetR"] }.Distinct().Where(p => !existing.Contains(p))) {
                added.Add(new VRCExpressionParameters.Parameter { name = p, valueType = VRCExpressionParameters.ValueType.Float, defaultValue = Neutral, saved = true, networkSynced = true });
            }
            VRCExpressionParameters parameters = null;
            if (added.Count > 0) {
                parameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
                parameters.name = "VAP Pupil Dilation Parameters";
                parameters.parameters = added.ToArray();
                saveAsset?.Invoke(parameters);
            }

            var made = new List<Object>();
            var builder = new Builder(c, n, inputs, blinks, made);
            var fx = builder.Fx();
            foreach (var o in made) {
                saveAsset?.Invoke(o);
            }
            var vf = ControllerCopy.AddFullController(c.gameObject, vfType, feature, builder.Globals.Distinct(), (fx, VRCAvatarDescriptor.AnimLayerType.FX));
            if (parameters != null) {
                AddParameters(vf, parameters);
                Debug.Log(Log + "Added the expression parameters " + string.Join(" and ", added.Select(p => $"\"{p.name}\"")) + ".", c);
            }
            Debug.Log(Log + "Built pupil dilation.", c);
        }

        static bool[] PatchBlinks(GameObject avatarRoot, VAPEyeLook c, Action<Object> saveAsset) {
            var amounts = new Dictionary<string, float[]>();
            foreach (var e in c.pupilBlinks ?? new List<VAPEyeLook.EyeShape>()) {
                if (e == null || string.IsNullOrEmpty(e.blendshape) || !e.useLeft && !e.useRight) {
                    continue;
                }
                string key = "blendShape." + e.blendshape;
                if (!amounts.TryGetValue(key, out var a)) {
                    amounts[key] = a = new float[Blinks.Length];
                }
                if (e.useLeft) {
                    a[Left] = 1f;
                }
                if (e.useRight) {
                    a[Right] = 1f;
                }
            }
            var used = new[] { amounts.Values.Any(a => a[Left] > 0f), amounts.Values.Any(a => a[Right] > 0f) };
            if (amounts.Count == 0) {
                return used;
            }
            var (clips, layers) = ClipPatch.Apply(avatarRoot, Blinks, amounts, controller => controller.name.StartsWith("VAP Pupil"), saveAsset, "Pupils");
            if (layers > 0) {
                Debug.Log(Log + $"Added blink curves to {clips} animations in {layers} layers.", c);
            }
            return used;
        }

        internal static List<(int side, BlendTree tree)> PreviewTrees(GameObject avatarRoot) {
            var trees = new List<(int, BlendTree)>();
            if (Component(avatarRoot) == null) {
                return trees;
            }
            var n = Names(avatarRoot, null, new HashSet<string>(), false);
            var outputs = new[] { n["pupilOutL"], n["pupilOutR"] };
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
            var children = tree.children.Where(x => x.motion != null).OrderBy(x => x.threshold).ToList();
            if (children.Count == 0) {
                yield break;
            }
            if (value <= children[0].threshold) {
                yield return (children[0].motion, 1f);
                yield break;
            }
            for (int i = 1; i < children.Count; i++) {
                if (value <= children[i].threshold) {
                    float t = Mathf.InverseLerp(children[i - 1].threshold, children[i].threshold, value);
                    yield return (children[i - 1].motion, 1f - t);
                    yield return (children[i].motion, t);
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
                        foreach (var b in AnimationUtility.GetCurveBindings(clip).Where(b => b.type == typeof(SkinnedMeshRenderer) && b.propertyName.StartsWith("blendShape."))) {
                            string shape = b.propertyName.Substring("blendShape.".Length);
                            sums.TryGetValue(shape, out float sum);
                            sums[shape] = sum + weight * AnimationUtility.GetEditorCurve(clip, b).Evaluate(0f);
                        }
                    } else if (motion is BlendTree inner && inner.blendType == BlendTreeType.Simple1D && inner.blendParameter == tree.blendParameter) {
                        foreach (var (m, w) in LineWeights(inner, side == Left ? left : right)) {
                            Add(m, weight * w);
                        }
                    }
                }
                foreach (var (m, w) in LineWeights(tree, side == Left ? left : right)) {
                    Add(m, w);
                }
                foreach (var pair in sums) {
                    weights[pair.Key] = pair.Value;
                }
            }
            return weights;
        }

        internal static float Settled(float target, float amount, float range) {
            if (amount < 0f) {
                return target >= range - amount ? target + amount : target / (1f - amount / range);
            }
            float open = 1f - target;
            return 1f - (open >= range + amount ? open - amount : open / (1f + amount / range));
        }

        static (float min, float max) Range(VAPEyeLook c, float set) {
            var rows = new[] { c.pupilRangeLow, c.pupilRangeNeutral, c.pupilRangeHigh }.Select(r => r ?? new VAPEyeLook.DilationRange()).ToArray();
            float t = Mathf.Clamp01(set) / Neutral;
            int i = Mathf.Min(1, (int)t);
            float f = t - i;
            return (Mathf.Lerp(Mathf.Clamp01(rows[i].min), Mathf.Clamp01(rows[i + 1].min), f), Mathf.Lerp(Mathf.Clamp01(rows[i].max), Mathf.Clamp01(rows[i + 1].max), f));
        }

        internal static float Map(VAPEyeLook c, float dilation, float set) {
            if (c == null) {
                return dilation;
            }
            var (min, max) = Range(c, set);
            float mid = Mathf.Clamp(set, Mathf.Min(min, max), Mathf.Max(min, max));
            dilation = Mathf.Clamp01(dilation);
            return dilation <= Neutral ? Mathf.Lerp(min, mid, dilation / Neutral) : Mathf.Lerp(mid, max, (dilation - Neutral) / (1f - Neutral));
        }

        static float[] SetKnots(VAPEyeLook c) {
            var knots = new List<float> { 0f, Neutral, 1f };
            var gaps = new Func<float, float>[] { x => x - Range(c, x).min, x => x - Range(c, x).max, x => Range(c, x).min - Range(c, x).max };
            for (int i = 0; i < 2; i++) {
                float a = i * Neutral, b = a + Neutral;
                foreach (var gap in gaps) {
                    float ga = gap(a), gb = gap(b);
                    if (ga * gb < 0f) {
                        knots.Add(a + (b - a) * ga / (ga - gb));
                    }
                }
            }
            return knots.Select(k => Mathf.Round(Mathf.Clamp01(k) * 10000f) / 10000f).Distinct().OrderBy(k => k).ToArray();
        }

        static float Reaching(float value, float amount, float range) {
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 30; i++) {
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
            new[] { 0f, amount < 0f ? range - amount : 1f - range - amount, 1f }.Select(k => Mathf.Round(Mathf.Clamp01(k) * 10000f) / 10000f).Distinct().OrderBy(k => k).ToArray();

        class Builder {
            static readonly string[] SideNames = { "Left", "Right" };
            readonly VAPEyeLook c;
            readonly Dictionary<string, string> n;
            readonly bool[] inputs;
            readonly bool[] blinks;
            readonly List<Object> made;
            readonly string speed;
            readonly List<(string name, AnimatorControllerParameterType type, float value)> parameters = new List<(string, AnimatorControllerParameterType, float)>();
            internal readonly List<string> Globals = new List<string> { Weight };

            internal Builder(VAPEyeLook c, Dictionary<string, string> n, bool[] inputs, bool[] blinks, List<Object> made) {
                this.c = c;
                this.n = n;
                this.inputs = inputs;
                this.blinks = blinks;
                this.made = made;
                speed = SpeedParameter();
            }

            static readonly int[] Both = { Left, Right };
            string Set(int s) => n[s == Left ? "pupilSetL" : "pupilSetR"];
            string Input(int s) => n[s == Left ? "pupilInputL" : "pupilInputR"];
            string Output(int s) => n[s == Left ? "pupilOutL" : "pupilOutR"];
            static string Target(int s) => "VAP/Pupil/" + SideNames[s] + "Target";
            static string Label(ICollection<int> sides) => sides.Count == 2 ? "Pupils" : SideNames[sides.First()] + " Pupil";

            T Made<T>(T o) where T : Object {
                o.hideFlags = HideFlags.HideInHierarchy;
                made.Add(o);
                return o;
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
                Tree(name, BlendTreeType.Simple1D, parameter, children.Select(x => Child(x.motion, Weight, x.threshold)));

            void Parameter(string name, float value, bool global = true) {
                if (parameters.All(p => p.name != name)) {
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
                    trees.Add(Child(Aap("VAP " + Label(list) + " " + what, list.Select(s => (Target(s), amount))), group.Key));
                }
            }

            Motion Blink(int s, string into) {
                string side = SideNames[s] + " Pupil";
                var bonus = Aap("VAP " + side + " Blink", into, BlinkDilation);
                Motion open = null;
                if (c.pupilEyelidTracking) {
                    string lid = EyeLookBuild.Eyelids()[s];
                    Parameter(lid, EyeLookBuild.Open);
                    open = Line("VAP " + side + " Eyelid", lid, new[] { (0f, (Motion)bonus), ((1f - BlinkAbove) * EyeLookBuild.Open, Aap("VAP " + side + " Open", into, 0f)) });
                }
                if (!blinks[s]) {
                    return open;
                }
                Parameter(Blinks[s], 0f);
                open = open ?? Aap("VAP " + side + " Open", into, 0f);
                return Line("VAP " + side + " Blink", Blinks[s], new[] { (BlinkAbove, open), (1f, (Motion)bonus) });
            }

            readonly List<Motion>[] eased = { new List<Motion>(), new List<Motion>() };

            Motion Curve(string name, int s, Func<float, float> value) {
                var points = SetKnots(c).Select(k => (k, v: value(k))).ToList();
                for (int i = points.Count - 2; i >= 1; i--) {
                    var (a, va) = points[i - 1];
                    var (b, vb) = points[i + 1];
                    if (Mathf.Abs(Mathf.Lerp(va, vb, (points[i].k - a) / (b - a)) - points[i].v) < 0.0001f) {
                        points.RemoveAt(i);
                    }
                }
                if (points.All(p => Mathf.Abs(p.v - points[0].v) < 0.0001f)) {
                    return Aap(name, Output(s), points[0].v);
                }
                return Line(name, Set(s), points.Select(p => (p.k, (Motion)Aap(name + " " + p.k, Output(s), p.v))));
            }

            Motion Clamp(int s) {
                string side = SideNames[s] + " Pupil";
                var constricted = Curve("VAP " + side + " Constricted", s, set => Map(c, 0f, set));
                var neutral = Curve("VAP " + side + " Set", s, set => Map(c, Neutral, set));
                var dilated = Curve("VAP " + side + " Dilated", s, set => Map(c, 1f, set));
                var line = Line("VAP " + side + " Clamp", Target(s), new[] { (0f, constricted), (Neutral, neutral), (1f, dilated) });
                return eased[s].Count == 0 ? line : Direct("VAP " + side + " Eased", new[] { Child(line) }.Concat(eased[s].Select(m => Child(m))).ToArray());
            }

            static string Smoothed(int s) => "VAP/Pupil/" + SideNames[s] + "BlinkSmoothed";

            internal AnimatorController Fx() {
                Parameter(Weight, 1f);
                var trees = new List<ChildMotion>();
                var reset = new List<(string, float)>();
                foreach (int s in Both) {
                    Parameter(Target(s), Neutral, false);
                    Parameter(Output(s), Neutral);
                    reset.Add((Target(s), inputs[s] ? 0f : Neutral));
                    reset.Add((Output(s), 0f));
                }
                trees.Add(Child(Aap("VAP Reset Pupils", reset)));
                foreach (string set in Both.Select(Set).Distinct()) {
                    Parameter(set, Neutral);
                }
                Drive(trees, Input, Both.Where(s => inputs[s]), "Dilation Input", 0.5f, 1f);
                foreach (var b in Behaviors(c)) {
                    var sides = Both.Where(s => s == Left ? b.useLeft : b.useRight).ToList();
                    Parameter(b.parameter, 0f);
                    var thresholds = b.thresholds.Where(t => t != null).GroupBy(t => t.value).Select(g => g.First()).OrderBy(t => t.value).ToList();
                    if (b.mode != VAPEyeLook.PupilBehaviorMode.EasedAdditive) {
                        string name = "VAP " + Label(sides) + " " + b.parameter;
                        trees.Add(Child(Line(name, b.parameter, thresholds.Select(t => (t.value, (Motion)Aap(name + " " + t.value, sides.Select(s => (Target(s), Mathf.Clamp(t.dilation, -1f, 1f)))))))));
                        continue;
                    }
                    float constrict = Mathf.Max(0.01f, thresholds.Select(t => -Mathf.Clamp(t.dilation, -1f, 0f)).DefaultIfEmpty(0f).Max());
                    float dilate = Mathf.Max(0.01f, thresholds.Select(t => Mathf.Clamp(t.dilation, 0f, 1f)).DefaultIfEmpty(0f).Max());
                    foreach (int s in sides) {
                        string name = "VAP " + SideNames[s] + " Pupil Eased " + b.parameter;
                        Motion At(float amount) {
                            float range = amount < 0f ? constrict : dilate;
                            if (amount == 0f) {
                                return Aap(name + " None", Output(s), 0f);
                            }
                            var knots = Knots(amount, range).Concat(new[] { Neutral, Reaching(Neutral, amount, range) }).Select(k => Mathf.Round(Mathf.Clamp01(k) * 10000f) / 10000f).Distinct().OrderBy(k => k);
                            Motion Shift(float k) => Curve(name + " " + amount + " " + k, s, set => Map(c, Settled(k, amount, range), set) - Map(c, k, set));
                            return Line(name + " " + amount, Target(s), knots.Select(k => (k, Shift(k))));
                        }
                        eased[s].Add(Line(name, b.parameter, thresholds.Select(t => (t.value, At(Mathf.Clamp(t.dilation, -1f, 1f))))));
                    }
                }
                foreach (int s in Both) {
                    if (speed == null) {
                        if (Blink(s, Target(s)) is Motion raw) {
                            trees.Add(Child(raw));
                        }
                    } else if (Blink(s, Smoothed(s)) is Motion blink) {
                        string side = SideNames[s] + " Pupil";
                        Parameter(speed, 0f);
                        Parameter(Smoothed(s), 0f, false);
                        var keep = Direct("VAP " + side + " Blink Keep", Child(Aap("VAP " + side + " Blink Keep", Smoothed(s), 1f), Smoothed(s)));
                        trees.Add(Child(Line("VAP " + side + " Blink Smoothing", speed, new[] { (0f, (Motion)keep), (1f, blink) })));
                        trees.Add(Child(Aap("VAP " + side + " Blink Smoothed", Target(s), 1f), Smoothed(s)));
                    }
                    trees.Add(Child(Clamp(s)));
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
                    PupilDilationBuild.Process(ctx.AvatarRootObject, o => ctx.AssetSaver.SaveAsset(o)));
        }
    }
#endif
}
#endif
