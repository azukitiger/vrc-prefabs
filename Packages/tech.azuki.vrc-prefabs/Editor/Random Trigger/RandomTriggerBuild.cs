using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDKBase;
#if VAP_NDMF
using nadena.dev.ndmf;
#endif
using Object = UnityEngine.Object;

#if VAP_NDMF
[assembly: ExportsPlugin(typeof(VAP.Editor.RandomTriggerPlugin))]
#endif

namespace VAP.Editor {
    internal static class RandomTriggerBuild {
        const string Log = "[VAP Random Trigger] ";
        const string IsLocal = "IsLocal";
        const float MinimumTime = 0.01f;

        internal static List<VAPRandomTrigger.Output> Outputs(VAPRandomTrigger trigger) =>
            trigger.outputs.Where(output => output != null && !string.IsNullOrWhiteSpace(output.parameter)).ToList();

        internal static string Synced(string output) => output + "/Sync";

        static string Seen(string output) => output + "/Seen";

        internal static string Helper(VAPRandomTrigger trigger, string name) {
            var outputs = Outputs(trigger);
            return outputs.Count == 0 ? null : outputs[0].parameter + "/" + name;
        }

        internal static string Wait(VAPRandomTrigger trigger) => Helper(trigger, "Wait");

        internal static string Pick(VAPRandomTrigger trigger) => Helper(trigger, "Pick");

        internal static string Repeat(VAPRandomTrigger trigger) => Helper(trigger, "Repeat");

        internal static IEnumerable<(AnimatorConditionMode mode, float threshold, string parameter)[]> RepeatConditions(string parameter, float chance, int maxRepeats) {
            float odds = 1f;
            for (int repeat = 0; repeat < maxRepeats; repeat++) {
                odds *= Mathf.Clamp01(chance);
                var below = (AnimatorConditionMode.Less, repeat + odds, parameter);
                if (repeat == 0) {
                    yield return new[] { below };
                } else {
                    yield return new[] { (AnimatorConditionMode.Greater, repeat - 0.0001f, parameter), below };
                }
            }
        }

        internal static AnimationCurve PhaseCurve(bool linear, float duration, float upShare, float stayShare) {
            float upEnd = Mathf.Clamp01(Mathf.Min(upShare, stayShare)) * duration;
            float stayEnd = Mathf.Clamp01(Mathf.Max(upShare, stayShare)) * duration;
            float down = duration - stayEnd;
            float upSlope = upEnd > 0f ? (linear ? 1f : 3f) / upEnd : 0f;
            float downSlope = down > 0f ? (linear ? -1f : -3f) / down : 0f;
            var keys = new List<Keyframe>();
            if (upEnd > 0f) {
                keys.Add(new Keyframe(0f, 0f, 0f, linear ? upSlope : 0f));
                keys.Add(new Keyframe(upEnd, 1f, upSlope, 0f));
            } else {
                keys.Add(new Keyframe(0f, 1f, 0f, 0f));
            }
            if (stayEnd > upEnd) {
                keys.Add(new Keyframe(stayEnd, 1f, 0f, downSlope));
            } else {
                var peak = keys[keys.Count - 1];
                peak.outTangent = downSlope;
                keys[keys.Count - 1] = peak;
            }
            if (down > 0f) {
                keys.Add(new Keyframe(duration, 0f, linear ? downSlope : 0f, 0f));
            } else if (keys[keys.Count - 1].time < duration) {
                keys.Add(new Keyframe(duration, 1f));
            }
            return new AnimationCurve(keys.ToArray());
        }

        internal static string Curve(VAPRandomTrigger trigger) => Helper(trigger, "Curve");

        internal static string Speed(VAPRandomTrigger trigger) => Helper(trigger, "Speed");

        static bool Repeating(VAPRandomTrigger trigger) => trigger.repeatChance > 0f && trigger.maxRepeats > 0;

        internal static IEnumerable<string> SyncedParameters(VAPRandomTrigger trigger) =>
            trigger.remoteSyncedTriggers ? Outputs(trigger).Select(output => Synced(output.parameter)).Distinct() : Enumerable.Empty<string>();

        internal static IEnumerable<string> Names(VAPRandomTrigger trigger) {
            foreach (var output in Outputs(trigger)) {
                yield return output.parameter;
            }
            foreach (string synced in SyncedParameters(trigger)) {
                yield return synced;
            }
            if (!string.IsNullOrWhiteSpace(trigger.activeParameter)) {
                yield return trigger.activeParameter;
            }
        }

        internal static string Problem(VAPRandomTrigger trigger) {
            var outputs = Outputs(trigger);
            if (outputs.Count == 0) {
                return "Add at least one output.";
            }
            var repeated = outputs.GroupBy(output => output.parameter).FirstOrDefault(group => group.Count() > 1);
            if (repeated != null) {
                return $"\"{repeated.Key}\" is listed more than once.";
            }
            if (trigger.intervalMin < 0f || trigger.intervalMax < 0f || trigger.repeatIntervalMin < 0f || trigger.repeatIntervalMax < 0f) {
                return "The interval can't be below 0 seconds.";
            }
            if (trigger.duration < 0f || trigger.durationMax < 0f) {
                return "The duration can't be below 0 seconds.";
            }
            if (outputs.Any(output => output.parameter == trigger.activeParameter)) {
                return "The active parameter cannot also be an output.";
            }
            return null;
        }

        internal static List<(string name, List<VAPRandomTrigger> by)> Repeats(IEnumerable<VAPRandomTrigger> all) =>
            all.Where(trigger => trigger != null)
                .SelectMany(trigger => Outputs(trigger).Select(output => (output.parameter, trigger)))
                .GroupBy(item => item.parameter)
                .Select(group => (name: group.Key, by: group.Select(item => item.trigger).Distinct().ToList()))
                .Where(row => row.by.Count > 1)
                .ToList();

        internal static List<(string name, List<VAPRandomTrigger> by)> Repeats(VAPRandomTrigger trigger) {
            var descriptor = VAPAvatar.Descriptor(trigger);
            if (descriptor == null) {
                return new List<(string, List<VAPRandomTrigger>)>();
            }
            return Repeats(descriptor.GetComponentsInChildren<VAPRandomTrigger>(true)).Where(row => row.by.Contains(trigger)).ToList();
        }

        internal static string RepeatMessage(string name, IEnumerable<VAPRandomTrigger> by) =>
            $"\"{name}\" is an output of more than one Random Trigger: " + string.Join(", ", by.Select(item => ContactSmoothingBuild.PathOf(item))) + ".";

        internal static void Process(GameObject avatarRoot, Action<Object> saveAsset) {
            var all = avatarRoot.GetComponentsInChildren<VAPRandomTrigger>(true);
            if (all.Length == 0) {
                return;
            }
            var repeats = Repeats(all);
            if (repeats.Count > 0) {
                throw new InvalidOperationException(Log + string.Join("\n", repeats.Select(row => RepeatMessage(row.name, row.by))));
            }
            var vrcFuryType = VRCFuryWrap.FindType(VRCFuryWrap.VRCFuryType);
            var feature = VRCFuryWrap.FindType(FullControllerSource.FeatureType);
            if (vrcFuryType == null || feature == null) {
                Debug.LogWarning(Log + "VRCFury is not installed; skipped.", avatarRoot);
            } else {
                foreach (var trigger in VAPAvatar.RootFirst(all)) {
                    if (Problem(trigger) is string problem) {
                        Debug.LogWarning(Log + $"{trigger.name}: {problem} Skipped.", trigger);
                        continue;
                    }
                    Add(avatarRoot, trigger, vrcFuryType, feature, saveAsset);
                }
            }
            foreach (var trigger in all) {
                Object.DestroyImmediate(trigger);
            }
        }

        static void Add(GameObject avatarRoot, VAPRandomTrigger trigger, Type vrcFuryType, Type feature, Action<Object> saveAsset) {
            var made = new List<Object>();
            var controller = new Builder(trigger, made).Controller();
            foreach (var asset in made) {
                saveAsset?.Invoke(asset);
            }
            var globals = Names(trigger).Append(ControllerCopy.DirectWeight).ToList();
            if (trigger.remoteSyncedTriggers) {
                globals.Add(IsLocal);
            }
            var vrcFury = ControllerCopy.AddFullController(ControllerCopy.LastChild(avatarRoot, controller.name), vrcFuryType, feature, globals.Distinct(),
                (controller, VRCAvatarDescriptor.AnimLayerType.FX));
            if (trigger.remoteSyncedTriggers) {
                var parameters = ScriptableObject.CreateInstance<VRCExpressionParameters>();
                parameters.name = "VAP Random Trigger Parameters";
                parameters.parameters = SyncedParameters(trigger).Select(name => new VRCExpressionParameters.Parameter {
                    name = name,
                    valueType = VRCExpressionParameters.ValueType.Bool,
                    defaultValue = 0f,
                    saved = false,
                    networkSynced = true,
                }).ToArray();
                saveAsset?.Invoke(parameters);
                using var serializedObject = new SerializedObject(vrcFury);
                var parameterEntries = serializedObject.FindProperty("content.prms");
                parameterEntries.arraySize++;
                parameterEntries.GetArrayElementAtIndex(parameterEntries.arraySize - 1).FindPropertyRelative("parameters.objRef").objectReferenceValue = parameters;
                serializedObject.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        internal static VRC_AvatarParameterDriver.Parameter Random(string name, float min, float max) =>
            new VRC_AvatarParameterDriver.Parameter { type = VRC_AvatarParameterDriver.ChangeType.Random, name = name, valueMin = min, valueMax = max };

        internal static VRC_AvatarParameterDriver.Parameter Add(string name, float value) =>
            new VRC_AvatarParameterDriver.Parameter { type = VRC_AvatarParameterDriver.ChangeType.Add, name = name, value = value };

        static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        class Builder {
            readonly VAPRandomTrigger trigger;
            readonly List<Object> made;
            readonly List<VAPRandomTrigger.Output> outputs;
            readonly bool synced;
            readonly string active;
            AnimatorStateMachine machine;

            internal Builder(VAPRandomTrigger trigger, List<Object> made) {
                this.trigger = trigger;
                this.made = made;
                outputs = Outputs(trigger);
                synced = trigger.remoteSyncedTriggers;
                active = string.IsNullOrWhiteSpace(trigger.activeParameter) ? null : trigger.activeParameter;
            }

            internal AnimatorController Controller() {
                var controller = new AnimatorController { name = "VAP Random Trigger " + outputs[0].parameter };
                made.Add(controller);
                foreach (var output in outputs) {
                    Parameter(controller, output.parameter, AnimatorControllerParameterType.Float, 0f);
                }
                Parameter(controller, Wait(trigger), AnimatorControllerParameterType.Float, 2f / (Shortest + Longest));
                Parameter(controller, Pick(trigger), AnimatorControllerParameterType.Float, 0f);
                Parameter(controller, ControllerCopy.DirectWeight, AnimatorControllerParameterType.Float, 1f);
                if (Repeating(trigger)) {
                    Parameter(controller, Repeat(trigger), AnimatorControllerParameterType.Float, 0f);
                }
                Parameter(controller, Curve(trigger), AnimatorControllerParameterType.Float, 0f);
                if (RandomDuration) {
                    Parameter(controller, Speed(trigger), AnimatorControllerParameterType.Float, 2f / (ShortestDuration + LongestDuration));
                }
                if (active != null) {
                    Parameter(controller, active, AnimatorControllerParameterType.Bool, 1f);
                }
                if (synced) {
                    Parameter(controller, IsLocal, AnimatorControllerParameterType.Bool, 0f);
                    foreach (string name in SyncedParameters(trigger)) {
                        Parameter(controller, name, AnimatorControllerParameterType.Bool, 0f);
                    }
                    foreach (var output in outputs) {
                        Parameter(controller, Seen(output.parameter), AnimatorControllerParameterType.Bool, 0f);
                    }
                }

                machine = new AnimatorStateMachine { name = "VAP Random Trigger", hideFlags = HideFlags.HideInHierarchy };
                int remoteRow = outputs.Count + 1;
                int column = synced ? 2 : 1;
                machine.entryPosition = ControllerCopy.Grid(0, 0);
                machine.anyStatePosition = ControllerCopy.Grid(0, -1);
                machine.exitPosition = ControllerCopy.Grid(0, synced ? remoteRow + outputs.Count : outputs.Count);
                made.Add(machine);
                var rest = Clip("Rest", 1f, null);
                var wait = State("Wait", rest, ControllerCopy.Grid(column, 0));
                wait.speedParameter = Wait(trigger);
                wait.speedParameterActive = true;
                var drives = new List<VRC_AvatarParameterDriver.Parameter> { Random(Pick(trigger), 0f, outputs.Count) };
                if (Repeating(trigger)) {
                    drives.Add(Random(Repeat(trigger), 0f, 1f));
                }
                if (RandomDuration) {
                    drives.Add(SpeedRoll());
                }
                Driver(wait, drives);

                AnimatorState start = wait;
                if (synced) {
                    start = State("Start", rest, ControllerCopy.Grid(1, 0));
                    Transition(start, wait, null, (AnimatorConditionMode.If, 0f, IsLocal));
                    var remote = State("Remote", rest, ControllerCopy.Grid(2, remoteRow));
                    if (RandomDuration) {
                        Driver(remote, new List<VRC_AvatarParameterDriver.Parameter> { SpeedRoll() }, false);
                    }
                    Transition(start, remote, null, (AnimatorConditionMode.IfNot, 0f, IsLocal));
                    for (int index = 0; index < outputs.Count; index++) {
                        string name = Synced(outputs[index].parameter);
                        string seen = Seen(outputs[index].parameter);
                        var play = State("Remote " + outputs[index].parameter, TriggerMotion(index), ControllerCopy.Grid(3, remoteRow + index));
                        if (RandomDuration) {
                            UseSpeed(play);
                        }
                        Driver(play, new List<VRC_AvatarParameterDriver.Parameter> { Copy(name, seen, false) }, false);
                        Transition(remote, play, null, (AnimatorConditionMode.If, 0f, name), (AnimatorConditionMode.IfNot, 0f, seen));
                        Transition(remote, play, null, (AnimatorConditionMode.IfNot, 0f, name), (AnimatorConditionMode.If, 0f, seen));
                        Transition(play, remote, 1f);
                    }
                }
                machine.defaultState = start;

                if (active != null) {
                    var off = State("Off", rest, ControllerCopy.Grid(column, -1));
                    Transition(wait, off, null, (AnimatorConditionMode.IfNot, 0f, active));
                    Transition(off, wait, null, (AnimatorConditionMode.If, 0f, active));
                }

                for (int index = 0; index < outputs.Count; index++) {
                    var play = State("Trigger " + outputs[index].parameter, TriggerMotion(index), ControllerCopy.Grid(column + 1, index));
                    if (RandomDuration) {
                        UseSpeed(play);
                    }
                    var conditions = new List<(AnimatorConditionMode, float, string)>();
                    if (index > 0) {
                        conditions.Add((AnimatorConditionMode.Greater, index, Pick(trigger)));
                    }
                    if (index < outputs.Count - 1) {
                        conditions.Add((AnimatorConditionMode.Less, index + 1, Pick(trigger)));
                    }
                    Transition(wait, play, 1f, conditions.ToArray());
                    var fire = new List<VRC_AvatarParameterDriver.Parameter> { Random(Wait(trigger), 1f / Longest, 1f / Shortest) };
                    if (Repeating(trigger)) {
                        fire.Add(Random(Pick(trigger), 1f / RepeatLongest, 1f / RepeatShortest));
                    }
                    if (synced) {
                        fire.Add(Copy(Synced(outputs[index].parameter), Synced(outputs[index].parameter), true));
                    }
                    Driver(play, fire);
                    if (Repeating(trigger)) {
                        var gap = State("Gap " + outputs[index].parameter, rest, ControllerCopy.Grid(column + 2, index));
                        gap.speedParameter = Pick(trigger);
                        gap.speedParameterActive = true;
                        Driver(gap, new List<VRC_AvatarParameterDriver.Parameter> { Add(Repeat(trigger), 1f) });
                        foreach (var repeatConditions in RepeatConditions(Repeat(trigger), trigger.repeatChance, trigger.maxRepeats)) {
                            Transition(play, gap, 1f, repeatConditions);
                        }
                        Transition(gap, play, 1f);
                    }
                    Transition(play, wait, 1f);
                }

                controller.layers = new[] { new AnimatorControllerLayer { name = controller.name, defaultWeight = 1f, stateMachine = machine } };
                return controller;
            }

            float ShortestDuration => Mathf.Max(MinimumTime, Mathf.Min(trigger.duration, DurationMax));

            float LongestDuration => Mathf.Max(MinimumTime, Mathf.Max(trigger.duration, DurationMax));

            bool RandomDuration => LongestDuration - ShortestDuration > 0.0001f;

            float Duration => RandomDuration ? 1f : ShortestDuration;

            VRC_AvatarParameterDriver.Parameter SpeedRoll() => Random(Speed(trigger), 1f / LongestDuration, 1f / ShortestDuration);

            void UseSpeed(AnimatorState state) {
                state.speedParameter = Speed(trigger);
                state.speedParameterActive = true;
            }

            float Shortest => Mathf.Max(MinimumTime, Mathf.Min(trigger.intervalMin, IntervalMax));

            float Longest => Mathf.Max(MinimumTime, Mathf.Max(trigger.intervalMin, IntervalMax));

            float IntervalMax => trigger.splitInterval ? trigger.intervalMax : trigger.intervalMin;

            float DurationMax => trigger.splitDuration ? trigger.durationMax : trigger.duration;

            float RepeatShortest => Mathf.Max(MinimumTime, Mathf.Min(trigger.repeatIntervalMin, trigger.repeatIntervalMax));

            float RepeatLongest => Mathf.Max(MinimumTime, Mathf.Max(trigger.repeatIntervalMin, trigger.repeatIntervalMax));

            Motion TriggerMotion(int index) {
                var on = outputs[index];
                string name = "Trigger " + on.parameter + " " + Number(on.value);
                var curve = new AnimationClip { name = name + " Curve" };
                AnimationUtility.SetEditorCurve(curve, EditorCurveBinding.FloatCurve("", typeof(Animator), Curve(trigger)), PhaseCurve(trigger.phaseTransition == VAPRandomTrigger.PhaseTransition.Linear, Duration, trigger.phaseUpEnd, trigger.phaseStayEnd));
                made.Add(curve);
                var line = Tree(name + " Value", BlendTreeType.Simple1D, Curve(trigger),
                    new ChildMotion { threshold = 0f, motion = Clip(name + " Off", null, null), timeScale = 1f },
                    new ChildMotion { threshold = 1f, motion = Clip(name + " On", null, on), timeScale = 1f });
                return Tree(name, BlendTreeType.Direct, null,
                    new ChildMotion { motion = curve, timeScale = 1f, directBlendParameter = ControllerCopy.DirectWeight },
                    new ChildMotion { motion = line, timeScale = 1f, directBlendParameter = ControllerCopy.DirectWeight });
            }

            BlendTree Tree(string name, BlendTreeType type, string parameter, params ChildMotion[] children) {
                var tree = new BlendTree { name = name, blendType = type, blendParameter = parameter ?? "", useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy, children = children };
                made.Add(tree);
                return tree;
            }

            AnimationClip Clip(string name, float? length, VAPRandomTrigger.Output on) {
                var clip = new AnimationClip { name = name };
                foreach (var output in outputs) {
                    float value = output == on ? output.value : 0f;
                    var curve = length.HasValue ? new AnimationCurve(new Keyframe(0f, value), new Keyframe(Mathf.Max(MinimumTime, length.Value), value)) : new AnimationCurve(new Keyframe(0f, value));
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), output.parameter), curve);
                }
                made.Add(clip);
                return clip;
            }

            AnimatorState State(string name, Motion motion, Vector3 position) {
                var state = machine.AddState(name, position);
                state.motion = motion;
                state.writeDefaultValues = true;
                made.Add(state);
                return state;
            }

            AnimatorStateTransition Transition(AnimatorState from, AnimatorState to, float? exitTime, params (AnimatorConditionMode mode, float threshold, string parameter)[] conditions) {
                var transition = from.AddTransition(to);
                transition.duration = 0f;
                transition.hasFixedDuration = true;
                transition.hasExitTime = exitTime.HasValue;
                transition.exitTime = exitTime ?? 0f;
                foreach (var (mode, threshold, parameter) in conditions) {
                    transition.AddCondition(mode, threshold, parameter);
                }
                made.Add(transition);
                return transition;
            }

            static VRC_AvatarParameterDriver.Parameter Copy(string source, string name, bool flip) =>
                new VRC_AvatarParameterDriver.Parameter { type = VRC_AvatarParameterDriver.ChangeType.Copy, source = source, name = name, convertRange = flip, sourceMin = 0f, sourceMax = 1f, destMin = flip ? 1f : 0f, destMax = flip ? 0f : 1f };

            void Driver(AnimatorState state, List<VRC_AvatarParameterDriver.Parameter> parameters, bool localOnly = true) {
                var driver = ScriptableObject.CreateInstance<VRCAvatarParameterDriver>();
                driver.hideFlags = HideFlags.HideInHierarchy;
                driver.localOnly = synced && localOnly;
                driver.parameters = parameters;
                state.behaviours = new StateMachineBehaviour[] { driver };
                made.Add(driver);
            }

            static void Parameter(AnimatorController controller, string name, AnimatorControllerParameterType type, float value) {
                if (controller.parameters.Any(parameter => parameter.name == name)) {
                    return;
                }
                controller.AddParameter(new AnimatorControllerParameter {
                    name = name,
                    type = type,
                    defaultFloat = value,
                    defaultBool = value > 0.5f,
                });
            }
        }
    }

#if VAP_NDMF
    public class RandomTriggerPlugin : Plugin<RandomTriggerPlugin> {
        public override string QualifiedName => "tech.azuki.vrc-prefabs.random-trigger";
        public override string DisplayName => "VAP Random Trigger";

        protected override void Configure() {
            InPhase(BuildPhase.Transforming)
                .AfterPlugin("tech.azuki.vrc-prefabs.play-audio-clips")
                .BeforePlugin("tech.azuki.vrc-prefabs.expressions")
                .Run("Add random triggers", context =>
                    RandomTriggerBuild.Process(context.AvatarRootObject, context.AssetSaver.SaveAsset));
        }
    }
#endif
}
