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
            internal string input, output, pass, delta, timer, speed;
            internal (string name, float value)[] reads;
            internal Func<List<Object>, Motion> target;
        }

        internal static string Parameter(Component receiver) {
            using var serializedObject = new SerializedObject(receiver);
            string value = serializedObject.FindProperty("parameter")?.stringValue;
            return string.IsNullOrEmpty(value) ? null : value;
        }

        internal static string SourceName(VAPSmoothing smoothing) => smoothing is VAPPhysBoneSmoothing ? "VRC PhysBone" : "VRC Contact Receiver";

        internal static List<string> Parameters(VAPSmoothing smoothing) {
            bool physBone = smoothing is VAPPhysBoneSmoothing;
            string type = physBone ? PhysBoneType : ReceiverType;
            return smoothing.GetComponents<Component>()
                .Where(component => component != null && component.GetType().Name == type)
                .SelectMany(SourceParameters)
                .Distinct()
                .ToList();
        }

        internal static IEnumerable<string> SourceParameters(Component source) {
            string parameter = Parameter(source);
            if (parameter == null) {
                return Enumerable.Empty<string>();
            }
            return source.GetType().Name == PhysBoneType ? PhysBoneSuffixes.Select(text => parameter + text) : new[] { parameter }.Concat(AdvancedSuffixes(source).Select(text => parameter + text));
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
                for (int index = 0; index < fields.Length; index++) {
                    yield return Constant(type, fields[index], fallback[index]);
                }
            }
            if (Has("CollisionTags") && type.GetField("collisionTags", AnyMember)?.GetValue(receiver) is IEnumerable<string> tags) {
                string prefix = Constant(type, "PARAM_COLLISION_TAG_PREFIX", "_CollisionTag_");
                foreach (string tag in tags.Where(text => !string.IsNullOrWhiteSpace(text)).Distinct()) {
                    yield return prefix + tag;
                }
            }
        }

        static string ReceiverKind(Component receiver) {
            var type = receiver.GetType();
            object kind = type.GetProperty("EffectiveReceiverType", AnyMember)?.GetValue(receiver) ?? type.GetField("receiverType", AnyMember)?.GetValue(receiver);
            return kind?.ToString();
        }

        internal static string Input(VAPSmoothing smoothing) =>
            !string.IsNullOrEmpty(smoothing.InputParameter) ? smoothing.InputParameter : Parameters(smoothing).FirstOrDefault();

        internal static string Output(VAPSmoothing smoothing, string input) {
            if (!string.IsNullOrEmpty(smoothing.outputParameter)) {
                return smoothing.outputParameter;
            } else if (input == null) {
                return null;
            } else {
                return input + "_Smooth";
            }
        }

        internal static string TimerFor(VAPSmoothing smoothing, string output) {
            if (!smoothing.timer) {
                return null;
            } else if (!string.IsNullOrEmpty(smoothing.timerParameter)) {
                return smoothing.timerParameter;
            } else if (output == null) {
                return null;
            } else if (Input(smoothing) is string input) {
                return input + "_Timer";
            } else {
                return null;
            }
        }

        internal static Contact Resolve(VAPSmoothing smoothing) {
            string input = Input(smoothing);
            string output = Output(smoothing, input);
            return new Contact {
                input = input,
                output = output,
                pass = smoothing.passes == VAPSmoothing.PassMode.Double && input != null ? input + "/Pass" : null,
                delta = smoothing.splitSmoothing && input != null ? input + "/Delta" : null,
                timer = TimerFor(smoothing, output),
            };
        }

        internal static bool IsCustom(string smoothing) => string.IsNullOrEmpty(smoothing);

        static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        static string DefaultFor(VAPFrameTime.Kind kind, float value) =>
            Defaults().FirstOrDefault(factor => factor.kind == kind && Number(factor.value) == Number(value))?.parameter;

        internal static string CustomParameter(float speed) =>
            DefaultFor(VAPFrameTime.Kind.Smoothing, speed) ?? Prefix + "Speed" + Number(speed);

        internal static string ValueName(VAPFrameTime.Factor factor) =>
            factor.kind == VAPFrameTime.Kind.Linear ? DefaultFor(factor.kind, factor.value) ?? Prefix + "Linear" + Number(factor.value) : CustomParameter(factor.value);

        internal static string SpeedParameter(string smoothing, float customSpeed) {
            if (smoothing == VAPSmoothing.None) {
                return null;
            } else if (IsCustom(smoothing)) {
                return CustomParameter(customSpeed);
            } else {
                return SmoothingSpeeds.Find(smoothing)?.parameter;
            }
        }

        internal static IEnumerable<(string smoothing, float customSpeed)> Sides(VAPSmoothing smoothing) {
            yield return (smoothing.smoothing, smoothing.customSpeed);
            if (smoothing.splitSmoothing) {
                yield return (smoothing.decreaseSmoothing, smoothing.decreaseCustomSpeed);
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

        internal static string Problem(VAPSmoothing component, Contact contact) {
            if (contact.input == null) {
                return $"No {SourceName(component)} with a parameter on this object.";
            }

            if (!Parameters(component).Contains(contact.input)) {
                return $"No {SourceName(component)} on this object gives \"{contact.input}\".";
            }

            foreach (var (smoothing, speed) in Sides(component)) {
                if (SideProblem(smoothing, speed, component.splitSmoothing) is string problem) {
                    return problem;
                }
            }

            if (component.splitSmoothing && component.smoothing == VAPSmoothing.None && component.decreaseSmoothing == VAPSmoothing.None) {
                return "Both directions are None, so nothing is smoothed.";
            }

            var reserved = new[] { Weight, contact.pass, contact.delta }.Where(parameter => parameter != null).ToArray();
            if (new[] { contact.input, contact.output, contact.timer }.Any(parameter => parameter != null && reserved.Contains(parameter))) {
                return string.Join(", ", reserved.Select(parameter => $"\"{parameter}\"")) + " are used inside the smoothing and can't be parameter names here.";
            }

            if (contact.output == contact.input) {
                return "The output parameter can't be the input parameter.";
            }

            if (contact.timer != null && (contact.timer == contact.input || contact.timer == contact.output)) {
                return "The timer parameter must be different from the input and output parameters.";
            }

            if (contact.timer != null && component.splitTimer && component.timerReset > component.timerStart) {
                return "The timer reset value can't be above its start value.";
            }

            return null;
        }

        static bool Builds(VAPSmoothing smoothing) => Problem(smoothing, Resolve(smoothing)) == null && SmoothedBy(smoothing) == null;

        internal static List<(string name, List<VAPSmoothing> by)> Repeats(IEnumerable<VAPSmoothing> all) =>
            all.Where(Builds)
                .SelectMany(smoothing => new[] { Resolve(smoothing).output, Resolve(smoothing).timer }.Where(parameter => parameter != null).Distinct().Select(parameter => (parameter, smoothing)))
                .GroupBy(item => item.parameter)
                .Where(group => group.Count() > 1)
                .Select(group => (group.Key, group.Select(item => item.smoothing).ToList()))
                .ToList();

        internal static List<(string name, List<VAPSmoothing> by)> Repeats(VAPSmoothing smoothing) {
            var root = VAPAvatar.Descriptor(smoothing);
            return root == null ? new List<(string, List<VAPSmoothing>)>()
                : Repeats(root.GetComponentsInChildren<VAPSmoothing>(true)).Where(row => row.by.Contains(smoothing)).ToList();
        }

        internal static string PathOf(Component component) => AnimationUtility.CalculateTransformPath(component.transform, component.transform.root) is string path && path != "" ? path : component.name;

        internal static string RepeatMessage(string name, IEnumerable<VAPSmoothing> by) =>
            $"\"{name}\" is written by more than one smoothing: {string.Join(", ", by.Select(PathOf))}. The repeats must be removed.";

        internal static void Process(GameObject avatarRoot, Action<Object> saveAsset) {
            var all = avatarRoot.GetComponentsInChildren<VAPSmoothing>(true);
            var fullControllers = avatarRoot.GetComponentsInChildren<VAPFullController>(true).Where(fullController => fullController.frameTime).ToArray();
            var vrcFuryType = VRCFuryWrap.FindType(VRCFuryWrap.VRCFuryType);
            var feature = VRCFuryWrap.FindType(FullControllerSource.FeatureType);
            var descriptors = avatarRoot.GetComponentsInChildren<VAPDescriptorExpressions>(true).Where(expressions => expressions.frameTime && expressions.Other() == null).ToArray();
            bool needed = fullControllers.Length > 0 || descriptors.Length > 0 || PupilDilationBuild.SpeedParameter() != null && PupilDilationBuild.Active(avatarRoot);
            if (all.Length == 0 && !needed) {
                return;
            }

            var repeats = Repeats(all);
            if (repeats.Count > 0) {
                throw new InvalidOperationException(Log + string.Join("\n", repeats.Select(row => RepeatMessage(row.name, row.by))));
            }

            if (vrcFuryType == null || feature == null) {
                Debug.LogWarning(Log + "VRCFury is not installed; smoothing skipped.", avatarRoot);
            } else {
                ScopeInputs(avatarRoot, all, vrcFuryType, feature, saveAsset);
                var inputs = new Dictionary<string, VAPSmoothing>();
                var speeds = new Dictionary<string, float>();
                var contacts = new List<(VAPSmoothing smoothing, Contact contact)>();
                bool any = false;
                foreach (var component in VAPAvatar.RootFirst(all)) {
                    var contact = Resolve(component);
                    if (Problem(component, contact) is string problem) {
                        Debug.LogWarning(Log + $"{component.name}: {problem} Skipped.", component);
                        continue;
                    }
                    if (inputs.TryGetValue(contact.input, out var owner)) {
                        Debug.LogError(Log + $"{component.name}: \"{contact.input}\" is already smoothed on {owner.name}, so this does nothing.", component);
                        continue;
                    }
                    inputs[contact.input] = component;
                    contacts.Add((component, contact));
                    any = true;
                    foreach (var (smoothing, speed) in Sides(component)) {
                        if (IsCustom(smoothing)) {
                            speeds[CustomParameter(speed)] = speed;
                        }
                    }
                }
                foreach (var entry in PupilDilationBuild.SmoothingEntries(avatarRoot)) {
                    contacts.Add((null, entry));
                    any = true;
                }
                var linear = new Dictionary<string, float>();
                var renames = new Dictionary<Component, Dictionary<string, string>>();
                var ordered = VAPAvatar.RootFirst(fullControllers.Cast<VAPExpressions>().Concat(descriptors)).ToList();
                foreach (var expressions in ordered) {
                    var own = new HashSet<string>();
                    foreach (var factor in FactorsOf(expressions)) {
                        if (FactorProblem(factor) is string problem) {
                            Debug.LogWarning(Log + $"{expressions.name}: {problem} Skipped.", expressions);
                            continue;
                        }
                        if (!own.Add(factor.parameter)) {
                            Debug.LogWarning(Log + $"{expressions.name}: \"{factor.parameter}\" is listed more than once; only the first one is used.", expressions);
                            continue;
                        }
                        string name = ValueName(factor);
                        if (name != factor.parameter) {
                            if (!renames.TryGetValue(expressions, out var names)) {
                                renames[expressions] = names = new Dictionary<string, string>();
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

                    var globals = AddFrameTime(avatarRoot, vrcFuryType, feature, speeds, linear, contacts, saveAsset);
                    ExposeFrameTime(avatarRoot, vrcFuryType, globals);
                }
            }
            foreach (var smoothing in all) {
                Object.DestroyImmediate(smoothing);
            }
        }

        static void ScopeInputs(GameObject avatarRoot, IEnumerable<VAPSmoothing> all, Type vrcFuryType, Type feature, Action<Object> saveAsset) {
            var done = new HashSet<Component>();
            foreach (var smoothing in all) {
                string type = smoothing is VAPPhysBoneSmoothing ? PhysBoneType : ReceiverType;
                foreach (var source in smoothing.GetComponents<Component>().Where(component => component != null && component.GetType().Name == type)) {
                    string root = Parameter(source);
                    if (root == null || !done.Add(source)) {
                        continue;
                    }
                    var names = new HashSet<string>(SourceParameters(source)) { root };
                    Component host = null;
                    for (var transform = source.transform; transform != null; transform = transform.parent) {
                        var found = transform.GetComponents(vrcFuryType).FirstOrDefault(vrcFury => IsFullController(vrcFury, feature) && !IsGlobal(vrcFury, root) &&
                            ControllerCopy.FullControllers(vrcFury).SelectMany(controller => controller.parameters).Any(parameter => names.Contains(parameter.name)));
                        if (found != null) {
                            host = found;
                        }
                        if (transform == avatarRoot.transform) {
                            break;
                        }
                    }
                    if (host == null) {
                        continue;
                    }
                    var hosts = new[] { host };
                    string scoped = "VAP_" + Hash(AnimationUtility.CalculateTransformPath(source.transform, avatarRoot.transform)) + "_" + root;
                    var map = names.ToDictionary(name => name, name => scoped + name.Substring(root.Length));
                    var outputs = new Dictionary<string, string>();
                    var users = source.GetComponents<VAPSmoothing>();
                    foreach (var user in users) {
                        string input = Input(user);
                        string output = Output(user, input);
                        if (user.timer && string.IsNullOrEmpty(user.timerParameter) && TimerFor(user, output) is string timer) {
                            user.timerParameter = timer;
                        }
                        if (string.IsNullOrEmpty(user.outputParameter) && output != null && input != null && map.TryGetValue(input, out string scopedInput)) {
                            user.outputParameter = scopedInput + "_Smooth";
                            outputs[output] = user.outputParameter;
                        }
                    }
                    using (var serializedObject = new SerializedObject(source)) {
                        serializedObject.FindProperty("parameter").stringValue = scoped;
                        serializedObject.ApplyModifiedPropertiesWithoutUndo();
                    }
                    foreach (var user in users) {
                        using var userObject = new SerializedObject(user);
                        foreach (var field in new[] { "contactParameter", "physBoneParameter" }) {
                            var property = userObject.FindProperty(field);
                            if (property != null && map.TryGetValue(property.stringValue, out string to)) {
                                property.stringValue = to;
                            }
                        }
                        userObject.ApplyModifiedPropertiesWithoutUndo();
                    }
                    foreach (var pair in outputs) {
                        map[pair.Key] = pair.Value;
                    }
                    foreach (var vrcFury in hosts) {
                        ControllerCopy.SwapFullController(vrcFury, controller => ControllerCopy.Rename(controller, map, saveAsset));
                        var wrapper = vrcFury.GetComponents<VAPFullController>().FirstOrDefault(fullController => fullController.wrapped == vrcFury);
                        if (wrapper != null) {
                            EyeLookBuild.AddPendingNames(wrapper, map);
                        } else {
                            ControllerCopy.RenameFullControllerAssets(vrcFury, map, saveAsset);
                        }
                        ControllerCopy.AddGlobals(vrcFury, map.Values);
                    }
                    Debug.Log(Log + $"{source.name}: \"{root}\" is used by the VRCFury Full Controller on {string.Join(", ", hosts.Select(component => component.name))}, so it was renamed to \"{scoped}\" and made global there.", source);
                }
            }
        }

        static bool IsFullController(Component vrcFury, Type feature) {
            using var serializedObject = new SerializedObject(vrcFury);
            return VRCFuryWrap.Content(serializedObject)?.managedReferenceValue?.GetType() == feature;
        }

        static bool IsGlobal(Component vrcFury, string name) {
            using var serializedObject = new SerializedObject(vrcFury);
            var globals = serializedObject.FindProperty("content.globalParams");
            bool global = false;
            for (int index = 0; globals != null && index < globals.arraySize; index++) {
                string group = globals.GetArrayElementAtIndex(index).stringValue ?? "";
                bool negative = group.StartsWith("!");
                if (negative) {
                    group = group.Substring(1);
                }
                bool wildcard = group.EndsWith("*");
                if (wildcard) {
                    group = group.Substring(0, group.Length - 1);
                }
                if (name == group || wildcard && name.StartsWith(group)) {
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
            foreach (byte value in System.Text.Encoding.UTF8.GetBytes(key ?? "")) {
                hash = unchecked((hash ^ value) * 1099511628211UL);
            }
            var chars = new char[8];
            for (int index = chars.Length - 1; index >= 0; index--) {
                chars[index] = alphabet[(int)(hash % 62)];
                hash /= 62;
            }
            return new string(chars);
        }

        static IEnumerable<string> Globals(VAPSmoothing component, Contact contact) {
            if (component == null) {
                yield return contact.output;
                if (contact.speed != null) {
                    yield return contact.speed;
                }
                foreach (var (name, _) in contact.reads ?? Array.Empty<(string, float)>()) {
                    yield return name;
                }
                yield break;
            }
            yield return contact.input;
            yield return contact.output;
            foreach (var (smoothing, speed) in Sides(component)) {
                if (SpeedParameter(smoothing, speed) is string parameter) {
                    yield return parameter;
                }
            }

            if (contact.timer != null) {
                yield return contact.timer;
                yield return StepSize;
            }

            string type = component is VAPPhysBoneSmoothing ? PhysBoneType : ReceiverType;
            foreach (var source in component.GetComponents<Component>().Where(item => item != null && item.GetType().Name == type)) {
                string root = Parameter(source);
                var names = SourceParameters(source).ToList();
                if (root != null && contact.input != null && contact.input != root && names.Contains(contact.input)) {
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

        static IEnumerable<VAPFrameTime.Factor> FactorsOf(VAPExpressions expressions) => expressions.frameTimeFactors;

        static void Rename(Component owner, Dictionary<string, string> names, Action<Object> saveAsset) {
            AnimatorController Renamed(AnimatorController controller) => ControllerCopy.Rename(controller, names, saveAsset);
            if (owner is VAPFullController fullController) {
                ControllerCopy.SwapFullController(fullController.wrapped, Renamed);
            } else if (owner is VAPDescriptorExpressions expressions) {
                ControllerCopy.SwapDescriptor(expressions.Descriptor, Renamed);
            }
        }

        static void ExposeFrameTime(GameObject avatarRoot, Type vrcFuryType, IEnumerable<string> parameters) {
            var names = new HashSet<string>(parameters);
            foreach (var vrcFury in avatarRoot.GetComponentsInChildren(vrcFuryType, true)) {
                var used = ControllerCopy.FullControllers(vrcFury).SelectMany(controller => controller.parameters).Select(parameter => parameter.name).Where(names.Contains).Distinct().ToList();
                if (used.Count == 0) {
                    continue;
                }

                ControllerCopy.AddGlobals(vrcFury, used);
            }
        }

        internal static VAPSmoothing SmoothedBy(VAPSmoothing smoothing) {
            var root = VAPAvatar.Descriptor(smoothing);
            string input = Input(smoothing);
            if (root == null || input == null) {
                return null;
            }

            foreach (var other in VAPAvatar.RootFirst(root.GetComponentsInChildren<VAPSmoothing>(true))) {
                if (other == smoothing) {
                    return null;
                }

                if (Input(other) == input && Problem(other, Resolve(other)) == null) {
                    return other;
                }
            }
            return null;
        }



        internal static string FactorProblem(VAPFrameTime.Factor factor) {
            if (string.IsNullOrEmpty(factor.parameter)) {
                return "A factor has no parameter name.";
            }

            if (Defaults().Any(candidate => candidate.parameter == factor.parameter)) {
                return $"\"{factor.parameter}\" is already added by default.";
            }

            if (factor.kind == VAPFrameTime.Kind.Smoothing && factor.value <= 0f) {
                return $"\"{factor.parameter}\" needs a speed above 0.";
            }

            return null;
        }

        static List<string> AddFrameTime(GameObject avatarRoot, Type vrcFuryType, Type feature, Dictionary<string, float> customSpeeds,
            Dictionary<string, float> customLinear, List<(VAPSmoothing smoothing, Contact contact)> contacts, Action<Object> saveAsset) {
            RemoveFrameTime(avatarRoot, vrcFuryType);
            var speeds = new Dictionary<string, float>();
            var linear = new Dictionary<string, float>();
            foreach (var factor in Defaults()) {
                (factor.kind == VAPFrameTime.Kind.Linear ? linear : speeds)[factor.parameter] = factor.value;
            }

            foreach (var pair in customSpeeds) {
                speeds[pair.Key] = pair.Value;
            }

            foreach (var pair in customLinear) {
                linear[pair.Key] = pair.Value;
            }

            var made = new List<Object>();
            var controller = FrameTimeController(speeds, linear, contacts, made);
            foreach (var asset in made) {
                saveAsset?.Invoke(asset);
            }

            var globals = speeds.Keys.Concat(linear.Keys).Append(FrameTime).Concat(contacts.SelectMany(item => Globals(item.smoothing, item.contact))).Distinct().ToList();
            ControllerCopy.AddFullController(ControllerCopy.LastChild(avatarRoot, "VAP Smoothing"), vrcFuryType, feature, globals.Append(Weight).Distinct(), (controller, VRCAvatarDescriptor.AnimLayerType.FX));
            return globals;
        }

        static void RemoveFrameTime(GameObject avatarRoot, Type vrcFuryType) {
            var objects = new HashSet<GameObject>();
            foreach (var transform in avatarRoot.GetComponentsInChildren<Transform>(true)) {
                if (transform != avatarRoot.transform && IsFrameTimePrefab(transform.gameObject)) {
                    objects.Add(transform.gameObject);
                }
            }

            foreach (var vrcFury in avatarRoot.GetComponentsInChildren(vrcFuryType, true)) {
                using var serializedObject = new SerializedObject(vrcFury);
                var controllers = serializedObject.FindProperty("content.controllers");
                if (controllers == null || !controllers.isArray) {
                    continue;
                }

                bool removed = false;
                for (int index = controllers.arraySize - 1; index >= 0; index--) {
                    var wrapper = controllers.GetArrayElementAtIndex(index).FindPropertyRelative("controller");
                    string id = wrapper?.FindPropertyRelative("id")?.stringValue ?? "";
                    var referenced = wrapper?.FindPropertyRelative("objRef")?.objectReferenceValue;
                    if (id.StartsWith(FrameTimeGuid) ||
                        (referenced != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(referenced, out string guid, out long _) && guid == FrameTimeGuid)) {
                        controllers.DeleteArrayElementAtIndex(index);
                        removed = true;
                    }
                }
                if (!removed) {
                    continue;
                }

                serializedObject.ApplyModifiedPropertiesWithoutUndo();
                if (controllers.arraySize > 0) {
                    continue;
                }

                var gameObject = vrcFury.gameObject;
                Object.DestroyImmediate(vrcFury);
                if (gameObject != avatarRoot && gameObject.transform.childCount == 0 && gameObject.GetComponents<Component>().Length == 1) {
                    objects.Add(gameObject);
                }
            }
            foreach (var gameObject in objects) {
                if (gameObject != null) {
                    Object.DestroyImmediate(gameObject);
                }
            }
        }

        static bool IsFrameTimePrefab(GameObject gameObject) {
            var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(gameObject);
            return source != null && source.transform.parent == null
                && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out string guid, out long _) && guid == FrameTimePrefabGuid;
        }

        static AnimatorController FrameTimeController(Dictionary<string, float> speeds, Dictionary<string, float> linear,
            List<(VAPSmoothing smoothing, Contact contact)> contacts, List<Object> made) {
            var controller = new AnimatorController { name = "VAP Frame Time Controller" };
            made.Add(controller);
            AddFloat(controller, Weight, 1f);
            AddFloat(controller, TimeName, 0f);
            AddFloat(controller, LastTimeName, 0f);
            AddFloat(controller, FrameTime, 0f);
            foreach (var parameter in linear.Keys) {
                AddFloat(controller, parameter, 0f);
            }

            var groups = speeds.GroupBy(pair => pair.Value, pair => pair.Key).Select(group => (speed: group.Key, parameters: group.ToArray())).ToList();
            var rates = groups.ToDictionary(group => group.parameters[0], group => group.parameters[0] + "K");
            foreach (var parameter in speeds.Keys) {
                AddFloat(controller, parameter, 0f);
            }

            foreach (var root in rates.Values) {
                AddFloat(controller, root, 0f);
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
                Child(Clip("Smoothing Values", groups.Select(group => (rates[group.parameters[0]], group.speed)).Concat(linear.Select(pair => (pair.Key, pair.Value))), made), FrameTime),
            };
            foreach (var (_, parameters) in groups) {
                string parameter = parameters[0];
                var steps = new ChildMotion[SpeedSteps.Length];
                for (int index = 0; index < steps.Length; index++) {
                    steps[index] = Child(Clip(parameter + " " + SpeedValues[index].ToString("0.###", CultureInfo.InvariantCulture),
                        parameters, SpeedValues[index], made), Weight, SpeedSteps[index]);
                }

                children.Add(Child(Tree(string.Join(", ", parameters), BlendTreeType.Simple1D, rates[parameter], made, steps), Weight));
            }
            var single = SingleFrame(made);
            foreach (var (smoothing, contact) in contacts) {
                children.AddRange(ContactTree(smoothing, contact, controller, reset, single, made));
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

        static IEnumerable<ChildMotion> ContactTree(VAPSmoothing smoothing, Contact contact, AnimatorController controller, List<string> reset, AnimationClip single, List<Object> made) {
            bool split = smoothing != null && smoothing.splitSmoothing;
            string increase = smoothing == null ? contact.speed : SpeedParameter(smoothing.smoothing, smoothing.customSpeed);
            string decrease = split ? SpeedParameter(smoothing.decreaseSmoothing, smoothing.decreaseCustomSpeed) : null;
            foreach (string parameter in new[] { contact.input, contact.output, contact.pass, contact.delta, increase, decrease }.Where(parameterName => parameterName != null).Distinct()) {
                AddFloat(controller, parameter, 0f);
            }
            foreach (var (name, value) in contact.reads ?? Array.Empty<(string, float)>()) {
                AddFloat(controller, name, value);
            }

            if (contact.timer != null) {
                AddFloat(controller, contact.timer, 0f);
                AddFloat(controller, StepSize, 0f);
            }

            reset.AddRange(new[] { contact.output, contact.pass, contact.delta, contact.timer }.Where(parameter => parameter != null));
            string N(string label) => contact.output + " " + label;
            var outClip = Clip(contact.output, new[] { contact.output }, 1f, made);
            var passClip = contact.pass == null ? null : Clip(contact.pass, new[] { contact.pass }, 1f, made);
            ChildMotion[] Write(string pass, string output) => passClip == null
                ? new[] { Child(outClip, output) }
                : new[] { Child(passClip, pass), Child(outClip, output) };
            BlendTree keep = null, step = null, snap = null;
            Motion Follow(string speed, string label) {
                if (speed == null) {
                    return snap ??= Tree(N("Direct"), BlendTreeType.Direct, null, made, Write(contact.input, contact.input));
                }

                keep ??= Tree(N("Output"), BlendTreeType.Direct, null, made, Write(contact.pass, contact.output));
                step ??= contact.target != null
                    ? Tree(N("Input"), BlendTreeType.Direct, null, made, Child(contact.target(made), Weight), Child(outClip, contact.pass))
                    : Tree(N("Input"), BlendTreeType.Direct, null, made, Write(contact.input, contact.pass ?? contact.input));
                return Tree(N(label), BlendTreeType.Simple1D, speed, made, Child(keep, Weight, 0f), Child(step, Weight, 1f));
            }

            var children = new List<ChildMotion>();
            if (!split) {
                children.Add(Child(Follow(increase, "Smooth Setup"), Weight));
            } else {
                children.Add(Child(Clip(N("Delta 1"), new[] { contact.delta }, 1f, made), contact.input));
                children.Add(Child(Clip(N("Delta -1"), new[] { contact.delta }, -1f, made), contact.output));
                children.Add(Child(Tree(N("Direction"), BlendTreeType.Simple1D, contact.delta, made,
                    Child(Follow(decrease, "Drop"), Weight, 0.00001f),
                    Child(Follow(increase, "Rise"), Weight, 0.00002f)), Weight));
            }
            if (contact.timer != null) {
                var timerClip = Clip(contact.timer, new[] { contact.timer }, 1f, made);
                var count = Tree(N("Timer Count"), BlendTreeType.Direct, null, made, Child(timerClip, contact.timer), Child(timerClip, StepSize));
                float start = smoothing.timerStart;
                var steps = !smoothing.splitTimer || smoothing.timerReset + 0.00001f >= start
                    ? new[] { Child(single, Weight, start), Child(count, Weight, start + 0.00001f) }
                    : TimerSplit(smoothing, start, single, Tree(N("Timer Continue"), BlendTreeType.Simple1D, contact.timer, made,
                        Child(single, Weight, 0f), Child(count, Weight, 0.00001f)), count);
                children.Add(Child(Tree(N("Timer"), BlendTreeType.Simple1D, contact.input, made, steps), Weight));
            }
            return children;
        }

        static ChildMotion[] TimerSplit(VAPSmoothing smoothing, float start, Motion reset, Motion between, Motion count) => new[]
        {
            Child(reset, Weight, smoothing.timerReset),
            Child(between, Weight, smoothing.timerReset + 0.00001f),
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

        static void AddFloat(AnimatorController controller, string name, float value) {
            if (controller.parameters.Any(parameter => parameter.name == name)) {
                return;
            }

            controller.AddParameter(new AnimatorControllerParameter {
                name = name,
                type = AnimatorControllerParameterType.Float,
                defaultFloat = value,
            });
        }

        static AnimationClip Clip(string name, IEnumerable<string> parameters, float value, List<Object> made) =>
            Clip(name, parameters.Select(parameter => (parameter, value)), made);

        static AnimationClip Clip(string name, IEnumerable<(string parameter, float value)> values, List<Object> made) {
            var clip = new AnimationClip { name = name };
            foreach (var (parameter, value) in values) {
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), parameter),
                    new AnimationCurve(new Keyframe(0f, value)));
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
                .Run("Add contact smoothing", context =>
                    ContactSmoothingBuild.Process(context.AvatarRootObject, context.AssetSaver.SaveAsset));
        }
    }
#endif
}
#endif
