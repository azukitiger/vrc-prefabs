#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
#if VAP_NDMF
using nadena.dev.ndmf;
#endif
using Object = UnityEngine.Object;

#if VAP_NDMF
[assembly: ExportsPlugin(typeof(VAP.Editor.ContactSmoothingPlugin))]
#endif

namespace VAP.Editor {
    internal static class ContactSmoothingBuild {
        const string Log = "[VAP Smoothing] ";
        internal const string Prefix = "VAP/Smooth/";
        const string StepSize = Prefix + "StepSizeOne";
        internal const string ReceiverType = "VRCContactReceiver";
        internal const string PhysBoneType = "VRCPhysBone";
        static readonly string[] PhysBoneSuffixes = { "_IsGrabbed", "_IsPosed", "_Angle", "_Stretch", "_Squish" };
        const string FrameTimeGuid = "d98fd14472eed544694d47b4b61947df";
        const string FrameTimePrefabGuid = "2e48dbcd6b001364bb18b2e986ba24cd";
        const string FrameTime = "VAP/Time/FrameTime";
        const string TimeName = "Time";
        const string LastTimeName = "LastTime";
        const string Weight = ControllerCopy.DirectWeight;
        static readonly float[] SpeedSteps = { 0f, 0.2f, 0.364f, 0.663f, 1.207f, 2.197f, 4f };
        static readonly float[] SpeedValues = { 0f, 0.19f, 0.292f, 0.502f, 0.716f, 0.901f, 0.998f };

        internal struct Contact {
            internal string input, source, output, pass, delta, timer, axis, smoothed;
        }

        internal static string Parameter(Component receiver) {
            using var so = new SerializedObject(receiver);
            string value = so.FindProperty("parameter")?.stringValue;
            return string.IsNullOrEmpty(value) ? null : value;
        }

        internal static string SourceName(VAPSmoothing c) => c is VAPPhysBoneSmoothing ? "VRC PhysBone" : "VRC Contact Receiver";

        internal static List<string> Parameters(VAPSmoothing c) {
            bool physBone = c is VAPPhysBoneSmoothing;
            string type = physBone ? PhysBoneType : ReceiverType;
            return c.GetComponents<Component>()
                .Where(x => x != null && x.GetType().Name == type)
                .SelectMany(SourceParameters)
                .Distinct()
                .ToList();
        }

        internal static IEnumerable<string> SourceParameters(Component source) {
            string p = Parameter(source);
            if (p == null) {
                return Enumerable.Empty<string>();
            }
            return source.GetType().Name == PhysBoneType ? PhysBoneSuffixes.Select(s => p + s) : new[] { p }.Concat(AdvancedSuffixes(source).Select(s => p + s));
        }

        static readonly (string flag, string[] fields, string[] fallback)[] Advanced = {
            ("SenderType", new[] { "PARAM_SENDER_TYPE" }, new[] { "_SenderType" }),
            ("SenderLocalPosition", new[] { "PARAM_SENDER_LOCAL_POSITION_X", "PARAM_SENDER_LOCAL_POSITION_Y", "PARAM_SENDER_LOCAL_POSITION_Z" },
                new[] { "_SenderLocalPositionX", "_SenderLocalPositionY", "_SenderLocalPositionZ" }),
            ("SenderLossyScale", new[] { "PARAM_SENDER_LOSSY_SCALE_X", "PARAM_SENDER_LOSSY_SCALE_Y", "PARAM_SENDER_LOSSY_SCALE_Z" },
                new[] { "_SenderLossyScaleX", "_SenderLossyScaleY", "_SenderLossyScaleZ" }),
            ("SenderVelocity", new[] { "PARAM_SENDER_VELOCITY_X", "PARAM_SENDER_VELOCITY_Y", "PARAM_SENDER_VELOCITY_Z", "PARAM_SENDER_VELOCITY_MAGNITUDE" },
                new[] { "_SenderVelocityX", "_SenderVelocityY", "_SenderVelocityZ", "_SenderVelocityMagnitude" }),
            ("PointSeparation", new[] { "PARAM_POINT_SEPARATION" }, new[] { "_PointSeparation" }),
            ("ProximitySpeed", new[] { "PARAM_PROXIMITY_SPEED" }, new[] { "_ProximitySpeed" }),
        };

        const BindingFlags AnyMember = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy;

        static string Constant(Type type, string field, string fallback) =>
            type.GetField(field, AnyMember)?.GetValue(null) as string ?? fallback;

        static IEnumerable<string> AdvancedSuffixes(Component receiver) {
            var type = receiver.GetType();
            var field = type.GetField("advancedParameters", AnyMember);
            if (field == null || !field.FieldType.IsEnum) {
                yield break;
            }
            long flags = Convert.ToInt64(field.GetValue(receiver));
            bool Has(string flag) =>
                Enum.GetNames(field.FieldType).Contains(flag) && (flags & Convert.ToInt64(Enum.Parse(field.FieldType, flag))) != 0;
            foreach (var (flag, fields, fallback) in Advanced) {
                if (!Has(flag) || flag == "ProximitySpeed" && ReceiverKind(receiver) != "Proximity") {
                    continue;
                }
                for (int i = 0; i < fields.Length; i++) {
                    yield return Constant(type, fields[i], fallback[i]);
                }
            }
            if (Has("CollisionTags") && type.GetField("collisionTags", AnyMember)?.GetValue(receiver) is IEnumerable<string> tags) {
                string prefix = Constant(type, "PARAM_COLLISION_TAG_PREFIX", "_CollisionTag_");
                foreach (string tag in tags.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct()) {
                    yield return prefix + tag;
                }
            }
        }

        static string ReceiverKind(Component receiver) {
            var type = receiver.GetType();
            object kind = type.GetProperty("EffectiveReceiverType", AnyMember)?.GetValue(receiver) ?? type.GetField("receiverType", AnyMember)?.GetValue(receiver);
            return kind?.ToString();
        }

        internal static string Input(VAPSmoothing c) =>
            !string.IsNullOrEmpty(c.InputParameter) ? c.InputParameter : Parameters(c).FirstOrDefault();

        internal static string Output(VAPSmoothing c, string input) =>
            !string.IsNullOrEmpty(c.outputParameter) ? c.outputParameter : input == null ? null : input + "_Smooth";

        internal static string TimerFor(VAPSmoothing c, string output) =>
            !c.timer ? null : !string.IsNullOrEmpty(c.timerParameter) ? c.timerParameter : output == null ? null : Input(c) is string input ? input + "_Timer" : null;

        internal static string Axis(VAPSmoothing c, string input) =>
            !c.transformOutput ? null : !string.IsNullOrEmpty(c.transformParameter) ? c.transformParameter : Parameters(c).FirstOrDefault(p => p != input);

        internal static Contact Resolve(VAPSmoothing c) {
            string input = Input(c);
            string output = Output(c, input);
            string axis = Axis(c, input);
            bool before = axis != null && input != null && c.transformBeforeSmoothing;
            return new Contact {
                input = input,
                source = before ? input + "/Transformed" : input,
                output = output,
                pass = c.passes == VAPSmoothing.PassMode.Double && input != null ? input + "/Pass" : null,
                delta = c.splitSmoothing && input != null ? input + "/Delta" : null,
                timer = TimerFor(c, output),
                axis = axis,
                smoothed = axis != null && !before && input != null && output != null ? input + "/Smoothed" : output,
            };
        }

        internal static bool IsCustom(string smoothing) => string.IsNullOrEmpty(smoothing);

        static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        static string DefaultFor(VAPFrameTime.Kind kind, float value) =>
            Defaults().FirstOrDefault(d => d.kind == kind && Number(d.value) == Number(value))?.parameter;

        internal static string CustomParameter(float speed) =>
            DefaultFor(VAPFrameTime.Kind.Smoothing, speed) ?? Prefix + "Speed" + Number(speed);

        internal static string ValueName(VAPFrameTime.Factor f) =>
            f.kind == VAPFrameTime.Kind.Linear ? DefaultFor(f.kind, f.value) ?? Prefix + "Linear" + Number(f.value) : CustomParameter(f.value);

        internal static string SpeedParameter(string smoothing, float customSpeed) =>
            smoothing == VAPSmoothing.None ? null
            : IsCustom(smoothing) ? CustomParameter(customSpeed)
            : SmoothingSpeeds.Find(smoothing)?.parameter;

        internal static IEnumerable<(string smoothing, float customSpeed)> Sides(VAPSmoothing c) {
            yield return (c.smoothing, c.customSpeed);
            if (c.splitSmoothing) {
                yield return (c.decreaseSmoothing, c.decreaseCustomSpeed);
            }
        }

        static string SideProblem(string smoothing, float customSpeed, bool split) {
            if (smoothing == VAPSmoothing.None) {
                return split ? null : "Smoothing can only be None when Split is on.";
            }

            if (IsCustom(smoothing)) {
                return customSpeed > 0f ? null : "The custom speed must be above 0.";
            }

            return SmoothingSpeeds.Find(smoothing) == null ? $"There is no smoothing named \"{smoothing}\"." : null;
        }

        internal static string Problem(VAPSmoothing c, Contact x) {
            if (x.input == null) {
                return $"No {SourceName(c)} with a parameter on this object.";
            }

            if (!Parameters(c).Contains(x.input)) {
                return $"No {SourceName(c)} on this object gives \"{x.input}\".";
            }

            foreach (var (smoothing, speed) in Sides(c)) {
                if (SideProblem(smoothing, speed, c.splitSmoothing) is string problem) {
                    return problem;
                }
            }

            if (c.splitSmoothing && c.smoothing == VAPSmoothing.None && c.decreaseSmoothing == VAPSmoothing.None) {
                return "Both directions are None, so nothing is smoothed.";
            }

            if (c.transformOutput && x.axis == null) {
                return $"Transform Output needs another {SourceName(c)} parameter on this object.";
            }

            if (x.axis != null && !Parameters(c).Contains(x.axis)) {
                return $"No {SourceName(c)} on this object gives \"{x.axis}\".";
            }

            if (x.axis != null && (x.axis == x.output || x.axis == x.timer)) {
                return "The Y parameter can't be the output or timer parameter.";
            }

            if (x.axis != null && (c.transformPoints == null || c.transformPoints.Count == 0)) {
                return "Transform Output needs at least one point.";
            }

            if (x.axis != null && c.transformPoints.GroupBy(p => p.position).Any(g => g.Count() > 1)) {
                return "Two Transform Output points are at the same position.";
            }

            var reserved = new[] { Weight, x.pass, x.delta, x.smoothed != x.output ? x.smoothed : null, x.source != x.input ? x.source : null }.Where(p => p != null).ToArray();
            if (new[] { x.input, x.output, x.timer, x.axis }.Any(p => p != null && reserved.Contains(p))) {
                return string.Join(", ", reserved.Select(p => $"\"{p}\"")) + " are used inside the smoothing and can't be parameter names here.";
            }

            if (x.output == x.input) {
                return "The output parameter can't be the input parameter.";
            }

            if (x.timer != null && (x.timer == x.input || x.timer == x.output)) {
                return "The timer parameter must be different from the input and output parameters.";
            }

            if (x.timer != null && c.splitTimer && c.timerReset > c.timerStart) {
                return "The timer reset value can't be above its start value.";
            }

            return null;
        }

        static bool Builds(VAPSmoothing c) => Problem(c, Resolve(c)) == null && SmoothedBy(c) == null;

        internal static List<(string name, List<VAPSmoothing> by)> Repeats(IEnumerable<VAPSmoothing> all) =>
            all.Where(Builds)
                .SelectMany(c => new[] { Resolve(c).output, Resolve(c).timer }.Where(p => p != null).Distinct().Select(p => (p, c)))
                .GroupBy(x => x.p)
                .Where(g => g.Count() > 1)
                .Select(g => (g.Key, g.Select(x => x.c).ToList()))
                .ToList();

        internal static List<(string name, List<VAPSmoothing> by)> Repeats(VAPSmoothing c) {
            var root = VAPAvatar.Descriptor(c);
            return root == null ? new List<(string, List<VAPSmoothing>)>()
                : Repeats(root.GetComponentsInChildren<VAPSmoothing>(true)).Where(r => r.by.Contains(c)).ToList();
        }

        internal static string PathOf(Component c) => AnimationUtility.CalculateTransformPath(c.transform, c.transform.root) is string path && path != "" ? path : c.name;

        internal static string RepeatMessage(string name, IEnumerable<VAPSmoothing> by) =>
            $"\"{name}\" is written by more than one smoothing: {string.Join(", ", by.Select(PathOf))}. The repeats must be removed.";

        internal static void Process(GameObject avatarRoot, Action<Object> saveAsset) {
            var all = avatarRoot.GetComponentsInChildren<VAPSmoothing>(true);
            var fullControllers = avatarRoot.GetComponentsInChildren<VAPFullController>(true).Where(f => f.frameTime).ToArray();
            var vfType = VRCFuryWrap.FindType(VRCFuryWrap.VRCFuryType);
            var feature = VRCFuryWrap.FindType(FullControllerSource.FeatureType);
            var descriptors = avatarRoot.GetComponentsInChildren<VAPDescriptorExpressions>(true).Where(d => d.frameTime && d.Other() == null).ToArray();
            bool needed = fullControllers.Length > 0 || descriptors.Length > 0;
            if (all.Length == 0 && !needed) {
                return;
            }

            var repeats = Repeats(all);
            if (repeats.Count > 0) {
                throw new InvalidOperationException(Log + string.Join("\n", repeats.Select(r => RepeatMessage(r.name, r.by))));
            }

            if (vfType == null || feature == null) {
                Debug.LogWarning(Log + "VRCFury is not installed; smoothing skipped.", avatarRoot);
            } else {
                ScopeInputs(avatarRoot, all, vfType, feature, saveAsset);
                var inputs = new Dictionary<string, VAPSmoothing>();
                var speeds = new Dictionary<string, float>();
                var contacts = new List<(VAPSmoothing c, Contact x)>();
                bool any = false;
                foreach (var c in VAPAvatar.RootFirst(all)) {
                    var contact = Resolve(c);
                    if (Problem(c, contact) is string problem) {
                        Debug.LogWarning(Log + $"{c.name}: {problem} Skipped.", c);
                        continue;
                    }
                    if (inputs.TryGetValue(contact.input, out var owner)) {
                        Debug.LogError(Log + $"{c.name}: \"{contact.input}\" is already smoothed on {owner.name}, so this does nothing.", c);
                        continue;
                    }
                    inputs[contact.input] = c;
                    contacts.Add((c, contact));
                    any = true;
                    foreach (var (smoothing, speed) in Sides(c)) {
                        if (IsCustom(smoothing)) {
                            speeds[CustomParameter(speed)] = speed;
                        }
                    }
                }
                var linear = new Dictionary<string, float>();
                var renames = new Dictionary<Component, Dictionary<string, string>>();
                var ordered = VAPAvatar.RootFirst(fullControllers.Cast<VAPExpressions>().Concat(descriptors)).ToList();
                foreach (var f in ordered) {
                    var own = new HashSet<string>();
                    foreach (var factor in FactorsOf(f)) {
                        if (FactorProblem(factor) is string problem) {
                            Debug.LogWarning(Log + $"{f.name}: {problem} Skipped.", f);
                            continue;
                        }
                        if (!own.Add(factor.parameter)) {
                            Debug.LogWarning(Log + $"{f.name}: \"{factor.parameter}\" is listed more than once; only the first one is used.", f);
                            continue;
                        }
                        string name = ValueName(factor);
                        if (name != factor.parameter) {
                            if (!renames.TryGetValue(f, out var names)) {
                                renames[f] = names = new Dictionary<string, string>();
                            }

                            names[factor.parameter] = name;
                        }
                        if (factor.kind == VAPFrameTime.Kind.Linear) {
                            linear[name] = factor.value;
                        } else {
                            speeds[name] = factor.value;
                        }
                    }
                }
                if (any || needed) {
                    foreach (var pair in renames) {
                        Rename(pair.Key, pair.Value, saveAsset);
                    }

                    var globals = AddFrameTime(avatarRoot, vfType, feature, speeds, linear, contacts, saveAsset);
                    ExposeFrameTime(avatarRoot, vfType, globals);
                }
            }
            foreach (var c in all) {
                Object.DestroyImmediate(c);
            }
        }

        static void ScopeInputs(GameObject avatarRoot, IEnumerable<VAPSmoothing> all, Type vfType, Type feature, Action<Object> saveAsset) {
            var done = new HashSet<Component>();
            foreach (var c in all) {
                string type = c is VAPPhysBoneSmoothing ? PhysBoneType : ReceiverType;
                foreach (var source in c.GetComponents<Component>().Where(x => x != null && x.GetType().Name == type)) {
                    string root = Parameter(source);
                    if (root == null || !done.Add(source)) {
                        continue;
                    }
                    var names = new HashSet<string>(SourceParameters(source)) { root };
                    Component host = null;
                    for (var t = source.transform; t != null; t = t.parent) {
                        var found = t.GetComponents(vfType).FirstOrDefault(vf => IsFullController(vf, feature) && !IsGlobal(vf, root) &&
                            ControllerCopy.FullControllers(vf).SelectMany(a => a.parameters).Any(p => names.Contains(p.name)));
                        if (found != null) {
                            host = found;
                        }
                        if (t == avatarRoot.transform) {
                            break;
                        }
                    }
                    if (host == null) {
                        continue;
                    }
                    var hosts = new[] { host };
                    string scoped = "VAP_" + Hash(AnimationUtility.CalculateTransformPath(source.transform, avatarRoot.transform)) + "_" + root;
                    var map = names.ToDictionary(n => n, n => scoped + n.Substring(root.Length));
                    var outputs = new Dictionary<string, string>();
                    var users = source.GetComponents<VAPSmoothing>();
                    foreach (var u in users) {
                        string input = Input(u);
                        string output = Output(u, input);
                        if (u.timer && string.IsNullOrEmpty(u.timerParameter) && TimerFor(u, output) is string timer) {
                            u.timerParameter = timer;
                        }
                        if (string.IsNullOrEmpty(u.outputParameter) && output != null && input != null && map.TryGetValue(input, out string scopedInput)) {
                            u.outputParameter = scopedInput + "_Smooth";
                            outputs[output] = u.outputParameter;
                        }
                    }
                    using (var so = new SerializedObject(source)) {
                        so.FindProperty("parameter").stringValue = scoped;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                    foreach (var u in users) {
                        using var uso = new SerializedObject(u);
                        foreach (var field in new[] { "contactParameter", "physBoneParameter", "transformParameter" }) {
                            var prop = uso.FindProperty(field);
                            if (prop != null && map.TryGetValue(prop.stringValue, out string to)) {
                                prop.stringValue = to;
                            }
                        }
                        uso.ApplyModifiedPropertiesWithoutUndo();
                    }
                    foreach (var pair in outputs) {
                        map[pair.Key] = pair.Value;
                    }
                    foreach (var vf in hosts) {
                        ControllerCopy.SwapFullController(vf, controller => ControllerCopy.Rename(controller, map, saveAsset));
                        var wrapper = vf.GetComponents<VAPFullController>().FirstOrDefault(f => f.wrapped == vf);
                        if (wrapper != null) {
                            EyeLookBuild.AddPendingNames(wrapper, map);
                        } else {
                            ControllerCopy.RenameFullControllerAssets(vf, map, saveAsset);
                        }
                        ControllerCopy.AddGlobals(vf, map.Values);
                    }
                    Debug.Log(Log + $"{source.name}: \"{root}\" is used by the VRCFury Full Controller on {string.Join(", ", hosts.Select(h => h.name))}, so it was renamed to \"{scoped}\" and made global there.", source);
                }
            }
        }

        static bool IsFullController(Component vf, Type feature) {
            using var so = new SerializedObject(vf);
            return so.FindProperty("content")?.managedReferenceValue?.GetType() == feature;
        }

        static bool IsGlobal(Component vf, string name) {
            using var so = new SerializedObject(vf);
            var globals = so.FindProperty("content.globalParams");
            bool global = false;
            for (int i = 0; globals != null && i < globals.arraySize; i++) {
                string g = globals.GetArrayElementAtIndex(i).stringValue ?? "";
                bool negative = g.StartsWith("!");
                if (negative) {
                    g = g.Substring(1);
                }
                bool wildcard = g.EndsWith("*");
                if (wildcard) {
                    g = g.Substring(0, g.Length - 1);
                }
                if (name == g || wildcard && name.StartsWith(g)) {
                    if (negative) {
                        return false;
                    }
                    global = true;
                }
            }
            return global;
        }

        static string Hash(string key) {
            const string alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
            ulong hash = 14695981039346656037UL;
            foreach (byte b in System.Text.Encoding.UTF8.GetBytes(key ?? "")) {
                hash = unchecked((hash ^ b) * 1099511628211UL);
            }
            var chars = new char[8];
            for (int i = chars.Length - 1; i >= 0; i--) {
                chars[i] = alphabet[(int)(hash % 62)];
                hash /= 62;
            }
            return new string(chars);
        }

        static IEnumerable<string> Globals(VAPSmoothing c, Contact x) {
            yield return x.input;
            yield return x.output;
            foreach (var (smoothing, speed) in Sides(c)) {
                if (SpeedParameter(smoothing, speed) is string p) {
                    yield return p;
                }
            }

            if (x.timer != null) {
                yield return x.timer;
                yield return StepSize;
            }
            if (x.axis != null) {
                yield return x.axis;
            }

            string type = c is VAPPhysBoneSmoothing ? PhysBoneType : ReceiverType;
            foreach (var source in c.GetComponents<Component>().Where(s => s != null && s.GetType().Name == type)) {
                string root = Parameter(source);
                var names = SourceParameters(source).ToList();
                if (root != null && new[] { x.input, x.axis }.Any(p => p != null && p != root && names.Contains(p))) {
                    yield return root;
                }
            }
        }

        internal static IEnumerable<VAPFrameTime.Factor> Defaults() {
            foreach (var entry in SmoothingSpeeds.Entries) {
                yield return new VAPFrameTime.Factor { parameter = entry.parameter, kind = VAPFrameTime.Kind.Smoothing, value = entry.speed };
            }

            yield return new VAPFrameTime.Factor { parameter = StepSize, kind = VAPFrameTime.Kind.Linear, value = 1f };
        }

        static IEnumerable<VAPFrameTime.Factor> FactorsOf(VAPExpressions c) => c.frameTimeFactors;

        static void Rename(Component owner, Dictionary<string, string> names, Action<Object> saveAsset) {
            AnimatorController Renamed(AnimatorController controller) => ControllerCopy.Rename(controller, names, saveAsset);
            if (owner is VAPFullController f) {
                ControllerCopy.SwapFullController(f.wrapped, Renamed);
            } else if (owner is VAPDescriptorExpressions d) {
                ControllerCopy.SwapDescriptor(d.Descriptor, Renamed);
            }
        }

        static void ExposeFrameTime(GameObject avatarRoot, Type vfType, IEnumerable<string> parameters) {
            var names = new HashSet<string>(parameters);
            foreach (var vf in avatarRoot.GetComponentsInChildren(vfType, true)) {
                var used = ControllerCopy.FullControllers(vf).SelectMany(c => c.parameters).Select(p => p.name).Where(names.Contains).Distinct().ToList();
                if (used.Count == 0) {
                    continue;
                }

                ControllerCopy.AddGlobals(vf, used);
            }
        }

        internal static VAPSmoothing SmoothedBy(VAPSmoothing c) {
            var root = VAPAvatar.Descriptor(c);
            string input = Input(c);
            if (root == null || input == null) {
                return null;
            }

            foreach (var other in VAPAvatar.RootFirst(root.GetComponentsInChildren<VAPSmoothing>(true))) {
                if (other == c) {
                    return null;
                }

                if (Input(other) == input && Problem(other, Resolve(other)) == null) {
                    return other;
                }
            }
            return null;
        }



        internal static string FactorProblem(VAPFrameTime.Factor f) {
            if (string.IsNullOrEmpty(f.parameter)) {
                return "A factor has no parameter name.";
            }

            if (Defaults().Any(d => d.parameter == f.parameter)) {
                return $"\"{f.parameter}\" is already added by default.";
            }

            if (f.kind == VAPFrameTime.Kind.Smoothing && f.value <= 0f) {
                return $"\"{f.parameter}\" needs a speed above 0.";
            }

            return null;
        }

        static List<string> AddFrameTime(GameObject avatarRoot, Type vfType, Type feature, Dictionary<string, float> customSpeeds,
            Dictionary<string, float> customLinear, List<(VAPSmoothing c, Contact x)> contacts, Action<Object> saveAsset) {
            RemoveFrameTime(avatarRoot, vfType);
            var speeds = new Dictionary<string, float>();
            var linear = new Dictionary<string, float>();
            foreach (var f in Defaults()) {
                (f.kind == VAPFrameTime.Kind.Linear ? linear : speeds)[f.parameter] = f.value;
            }

            foreach (var pair in customSpeeds) {
                speeds[pair.Key] = pair.Value;
            }

            foreach (var pair in customLinear) {
                linear[pair.Key] = pair.Value;
            }

            var made = new List<Object>();
            var controller = FrameTimeController(speeds, linear, contacts, made);
            foreach (var o in made) {
                saveAsset?.Invoke(o);
            }

            var globals = speeds.Keys.Concat(linear.Keys).Append(FrameTime).Concat(contacts.SelectMany(x => Globals(x.c, x.x))).Distinct().ToList();
            ControllerCopy.AddFullController(avatarRoot, vfType, feature, globals.Append(Weight).Distinct(), (controller, VRCAvatarDescriptor.AnimLayerType.FX));
            return globals;
        }

        static void RemoveFrameTime(GameObject avatarRoot, Type vfType) {
            var objects = new HashSet<GameObject>();
            foreach (var t in avatarRoot.GetComponentsInChildren<Transform>(true)) {
                if (t != avatarRoot.transform && IsFrameTimePrefab(t.gameObject)) {
                    objects.Add(t.gameObject);
                }
            }

            foreach (var vf in avatarRoot.GetComponentsInChildren(vfType, true)) {
                using var so = new SerializedObject(vf);
                var controllers = so.FindProperty("content.controllers");
                if (controllers == null || !controllers.isArray) {
                    continue;
                }

                bool removed = false;
                for (int i = controllers.arraySize - 1; i >= 0; i--) {
                    var wrapper = controllers.GetArrayElementAtIndex(i).FindPropertyRelative("controller");
                    string id = wrapper?.FindPropertyRelative("id")?.stringValue ?? "";
                    var obj = wrapper?.FindPropertyRelative("objRef")?.objectReferenceValue;
                    if (id.StartsWith(FrameTimeGuid) ||
                        (obj != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj, out string guid, out long _) && guid == FrameTimeGuid)) {
                        controllers.DeleteArrayElementAtIndex(i);
                        removed = true;
                    }
                }
                if (!removed) {
                    continue;
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                if (controllers.arraySize > 0) {
                    continue;
                }

                var go = vf.gameObject;
                Object.DestroyImmediate(vf);
                if (go != avatarRoot && go.transform.childCount == 0 && go.GetComponents<Component>().Length == 1) {
                    objects.Add(go);
                }
            }
            foreach (var go in objects) {
                if (go != null) {
                    Object.DestroyImmediate(go);
                }
            }
        }

        static bool IsFrameTimePrefab(GameObject go) {
            var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
            return source != null && source.transform.parent == null
                && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out string guid, out long _) && guid == FrameTimePrefabGuid;
        }

        static AnimatorController FrameTimeController(Dictionary<string, float> speeds, Dictionary<string, float> linear,
            List<(VAPSmoothing c, Contact x)> contacts, List<Object> made) {
            var controller = new AnimatorController { name = "VAP Frame Time Controller" };
            made.Add(controller);
            AddFloat(controller, Weight, 1f);
            AddFloat(controller, TimeName, 0f);
            AddFloat(controller, LastTimeName, 0f);
            AddFloat(controller, FrameTime, 0f);
            foreach (var p in linear.Keys) {
                AddFloat(controller, p, 0f);
            }

            var groups = speeds.GroupBy(s => s.Value, s => s.Key).Select(g => (speed: g.Key, parameters: g.ToArray())).ToList();
            var rates = groups.ToDictionary(g => g.parameters[0], g => g.parameters[0] + "K");
            foreach (var p in speeds.Keys) {
                AddFloat(controller, p, 0f);
            }

            foreach (var r in rates.Values) {
                AddFloat(controller, r, 0f);
            }

            var time = new AnimationClip { name = "Time" };
            AnimationUtility.SetEditorCurve(time, EditorCurveBinding.FloatCurve("", typeof(Animator), TimeName),
                AnimationCurve.Linear(0f, 0f, 10000000f, 10000000f));
            made.Add(time);

            var reset = new List<string> { TimeName, LastTimeName, FrameTime };
            reset.AddRange(speeds.Keys.Concat(rates.Values).Concat(linear.Keys));
            var children = new List<ChildMotion>
            {
                Child(time, Weight),
                Child(Clip("Frame Time & Last Time", new[] { FrameTime, LastTimeName }, 1f, made), TimeName),
                Child(Clip("Frame Time -1", new[] { FrameTime }, -1f, made), LastTimeName),
                Child(Clip("Smoothing Values", groups.Select(g => (rates[g.parameters[0]], g.speed)).Concat(linear.Select(l => (l.Key, l.Value))), made), FrameTime),
            };
            foreach (var (_, parameters) in groups) {
                string p = parameters[0];
                var steps = new ChildMotion[SpeedSteps.Length];
                for (int i = 0; i < steps.Length; i++) {
                    steps[i] = Child(Clip(p + " " + SpeedValues[i].ToString("0.###", CultureInfo.InvariantCulture),
                        parameters, SpeedValues[i], made), Weight, SpeedSteps[i]);
                }

                children.Add(Child(Tree(string.Join(", ", parameters), BlendTreeType.Simple1D, rates[p], made, steps), Weight));
            }
            var single = SingleFrame(made);
            foreach (var (c, x) in contacts) {
                children.AddRange(ContactTree(c, x, controller, reset, single, made));
            }

            children.Insert(0, Child(Clip("Reset AAP", reset.Distinct(), 0f, made), Weight));
            Layer(controller, "VAP Smoothing", Tree("VAP Smoothing", BlendTreeType.Direct, null, made, children.ToArray()), made);
            return controller;
        }

        static void Layer(AnimatorController controller, string name, Motion motion, List<Object> made) {
            var machine = new AnimatorStateMachine { name = name, hideFlags = HideFlags.HideInHierarchy };
            var state = machine.AddState(name);
            state.motion = motion;
            state.writeDefaultValues = true;
            machine.defaultState = state;
            made.Add(machine);
            made.Add(state);
            controller.layers = new[] { new AnimatorControllerLayer { name = name, defaultWeight = 1f, stateMachine = machine } };
        }

        static IEnumerable<ChildMotion> ContactTree(VAPSmoothing c, Contact x, AnimatorController controller, List<string> reset, AnimationClip single, List<Object> made) {
            string increase = SpeedParameter(c.smoothing, c.customSpeed);
            string decrease = c.splitSmoothing ? SpeedParameter(c.decreaseSmoothing, c.decreaseCustomSpeed) : null;
            foreach (string p in new[] { x.input, x.source, x.output, x.pass, x.delta, increase, decrease, x.axis, x.smoothed }.Where(p => p != null).Distinct()) {
                AddFloat(controller, p, 0f);
            }

            if (x.timer != null) {
                AddFloat(controller, x.timer, 0f);
                AddFloat(controller, StepSize, 0f);
            }

            reset.AddRange(new[] { x.output, x.smoothed, x.pass, x.delta, x.timer, x.source != x.input ? x.source : null }.Where(p => p != null));
            string N(string label) => x.output + " " + label;
            var outClip = Clip(x.smoothed, new[] { x.smoothed }, 1f, made);
            var passClip = x.pass == null ? null : Clip(x.pass, new[] { x.pass }, 1f, made);
            ChildMotion[] Write(string pass, string output) => passClip == null
                ? new[] { Child(outClip, output) }
                : new[] { Child(passClip, pass), Child(outClip, output) };
            BlendTree keep = null, step = null, snap = null;
            Motion Follow(string speed, string label) {
                if (speed == null) {
                    return snap ??= Tree(N("Direct"), BlendTreeType.Direct, null, made, Write(x.source, x.source));
                }

                keep ??= Tree(N("Output"), BlendTreeType.Direct, null, made, Write(x.pass, x.smoothed));
                step ??= Tree(N("Input"), BlendTreeType.Direct, null, made, Write(x.source, x.pass ?? x.source));
                return Tree(N(label), BlendTreeType.Simple1D, speed, made, Child(keep, Weight, 0f), Child(step, Weight, 1f));
            }

            var children = new List<ChildMotion>();
            if (!c.splitSmoothing) {
                children.Add(Child(Follow(increase, "Smooth Setup"), Weight));
            } else {
                children.Add(Child(Clip(N("Delta 1"), new[] { x.delta }, 1f, made), x.source));
                children.Add(Child(Clip(N("Delta -1"), new[] { x.delta }, -1f, made), x.smoothed));
                children.Add(Child(Tree(N("Direction"), BlendTreeType.Simple1D, x.delta, made,
                    Child(Follow(decrease, "Drop"), Weight, 0.00001f),
                    Child(Follow(increase, "Rise"), Weight, 0.00002f)), Weight));
            }
            if (x.timer != null) {
                var timerClip = Clip(x.timer, new[] { x.timer }, 1f, made);
                var count = Tree(N("Timer Count"), BlendTreeType.Direct, null, made, Child(timerClip, x.timer), Child(timerClip, StepSize));
                float start = c.timerStart;
                var steps = !c.splitTimer || c.timerReset + 0.00001f >= start
                    ? new[] { Child(single, Weight, start), Child(count, Weight, start + 0.00001f) }
                    : TimerSplit(c, start, single, Tree(N("Timer Continue"), BlendTreeType.Simple1D, x.timer, made,
                        Child(single, Weight, 0f), Child(count, Weight, 0.00001f)), count);
                children.Add(Child(Tree(N("Timer"), BlendTreeType.Simple1D, x.input, made, steps), Weight));
            }
            if (x.axis != null) {
                bool before = x.source != x.input;
                string target = before ? x.source : x.output;
                var clips = new Dictionary<float, Motion>();
                Motion ValueClip(float value) => clips.TryGetValue(value, out var m) ? m : clips[value] = value == 0f
                    ? single
                    : Clip(N(value.ToString("0.###", CultureInfo.InvariantCulture)), new[] { target }, value, made);
                var tree = Tree(N(before ? "Transform Input" : "Transform Output"), BlendTreeType.FreeformCartesian2D, before ? x.input : x.smoothed, made);
                tree.blendParameterY = x.axis;
                tree.children = c.transformPoints.Select(p => Child2D(ValueClip(p.value), p.position.x, p.position.y)).ToArray();
                children.Add(Child(tree, Weight));
            }
            return children;
        }

        static ChildMotion[] TimerSplit(VAPSmoothing c, float start, Motion reset, Motion between, Motion count) => new[]
        {
            Child(reset, Weight, c.timerReset),
            Child(between, Weight, c.timerReset + 0.00001f),
            Child(between, Weight, start),
            Child(count, Weight, start + 0.00001f),
        };

        static AnimationClip SingleFrame(List<Object> made) {
            var clip = new AnimationClip { name = "Ignore" };
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("_ignored", typeof(GameObject), "m_IsActive"),
                new AnimationCurve(new Keyframe(0f, 0f)));
            made.Add(clip);
            return clip;
        }

        static ChildMotion Child2D(Motion motion, float x, float y) =>
            new ChildMotion { motion = motion, position = new Vector2(x, y), timeScale = 1f };

        static void AddFloat(AnimatorController controller, string name, float value) {
            if (controller.parameters.Any(p => p.name == name)) {
                return;
            }

            controller.AddParameter(new AnimatorControllerParameter {
                name = name,
                type = AnimatorControllerParameterType.Float,
                defaultFloat = value,
            });
        }

        static AnimationClip Clip(string name, IEnumerable<string> parameters, float value, List<Object> made) =>
            Clip(name, parameters.Select(p => (p, value)), made);

        static AnimationClip Clip(string name, IEnumerable<(string parameter, float value)> values, List<Object> made) {
            var clip = new AnimationClip { name = name };
            foreach (var (p, v) in values) {
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), p),
                    new AnimationCurve(new Keyframe(0f, v)));
            }

            made.Add(clip);
            return clip;
        }

        static BlendTree Tree(string name, BlendTreeType type, string parameter, List<Object> made, params ChildMotion[] children) {
            var tree = new BlendTree {
                name = name,
                blendType = type,
                useAutomaticThresholds = false,
                hideFlags = HideFlags.HideInHierarchy,
            };
            if (parameter != null) {
                tree.blendParameter = parameter;
            }

            tree.children = children;
            made.Add(tree);
            return tree;
        }

        static ChildMotion Child(Motion motion, string weight, float threshold = 0f) =>
            new ChildMotion { motion = motion, directBlendParameter = weight, threshold = threshold, timeScale = 1f };
    }

#if VAP_NDMF
    public class ContactSmoothingPlugin : Plugin<ContactSmoothingPlugin> {
        public override string QualifiedName => "tech.azuki.vrc-prefabs.contact-smoothing";
        public override string DisplayName => "VAP Contact Smoothing";

        protected override void Configure() {
            InPhase(BuildPhase.Transforming)
                .AfterPlugin("tech.azuki.vrc-prefabs.play-audio-clips")
                .BeforePlugin("tech.azuki.vrc-prefabs.expressions")
                .Run("Add contact smoothing", ctx =>
                    ContactSmoothingBuild.Process(ctx.AvatarRootObject, o => ctx.AssetSaver.SaveAsset(o)));
        }
    }
#endif
}
#endif
