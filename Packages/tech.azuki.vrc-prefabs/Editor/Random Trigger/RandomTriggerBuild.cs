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

        internal static string Helper(VAPRandomTrigger trigger, string name) {
            var outputs = Outputs(trigger);
            return outputs.Count == 0 ? null : outputs[0].parameter + "/" + name;
        }

        internal static string Wait(VAPRandomTrigger trigger) => Helper(trigger, "Wait");

        internal static string Pick(VAPRandomTrigger trigger) => Helper(trigger, "Pick");

        internal static string Repeat(VAPRandomTrigger trigger) => Helper(trigger, "Repeat");

        internal static string Count(VAPRandomTrigger trigger) => Helper(trigger, "Count");

        internal static int Times(VAPRandomTrigger trigger) => Mathf.Max(1, trigger.repeatCount);

        internal static bool IsSynced(VAPRandomTrigger trigger) => trigger.sync == VAPRandomTrigger.SyncMode.Synced;

        internal static IEnumerable<string> SyncedParameters(VAPRandomTrigger trigger) =>
            IsSynced(trigger) ? Outputs(trigger).Select(output => Synced(output.parameter)).Distinct() : Enumerable.Empty<string>();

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
            if (trigger.intervalMin <= 0f || trigger.intervalMax <= 0f) {
                return "The interval must be above 0 seconds.";
            }
            if (trigger.duration <= 0f) {
                return "The duration must be above 0 seconds.";
            }
            if (trigger.repeatChance > 0f && trigger.repeatDelay <= 0f) {
                return "The repeat delay must be above 0 seconds.";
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
            var globals = IsSynced(trigger) ? Names(trigger).Append(IsLocal).Distinct() : Names(trigger).Distinct();
            var vrcFury = ControllerCopy.AddFullController(ControllerCopy.LastChild(avatarRoot, "VAP Random Trigger " + Outputs(trigger)[0].parameter), vrcFuryType, feature, globals,
                (controller, VRCAvatarDescriptor.AnimLayerType.FX));
            if (IsSynced(trigger)) {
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
                synced = IsSynced(trigger);
                active = string.IsNullOrWhiteSpace(trigger.activeParameter) ? null : trigger.activeParameter;
            }

            internal AnimatorController Controller() {
                var controller = new AnimatorController { name = "VAP Random Trigger " + Outputs(trigger)[0].parameter };
                made.Add(controller);
                foreach (var output in outputs) {
                    Parameter(controller, output.parameter, AnimatorControllerParameterType.Float, 0f);
                }
                Parameter(controller, Wait(trigger), AnimatorControllerParameterType.Float, 1f / Longest);
                Parameter(controller, Pick(trigger), AnimatorControllerParameterType.Float, 0f);
                Parameter(controller, Repeat(trigger), AnimatorControllerParameterType.Bool, 0f);
                if (trigger.repeatChance > 0f) {
                    Parameter(controller, Count(trigger), AnimatorControllerParameterType.Int, 0f);
                }
                if (active != null) {
                    Parameter(controller, active, AnimatorControllerParameterType.Bool, 1f);
                }
                if (synced) {
                    Parameter(controller, IsLocal, AnimatorControllerParameterType.Bool, 0f);
                    foreach (string name in SyncedParameters(trigger)) {
                        Parameter(controller, name, AnimatorControllerParameterType.Bool, 0f);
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
                var drives = new List<VRC_AvatarParameterDriver.Parameter> {
                    Random(Wait(trigger), 1f / Longest, 1f / Shortest),
                    Random(Pick(trigger), 0f, 1f),
                    new VRC_AvatarParameterDriver.Parameter { type = VRC_AvatarParameterDriver.ChangeType.Random, name = Repeat(trigger), chance = Mathf.Clamp01(trigger.repeatChance) },
                };
                if (trigger.repeatChance > 0f) {
                    drives.Add(Set(Count(trigger), Times(trigger)));
                }
                drives.AddRange(SyncedParameters(trigger).Select(name => Set(name, 0f)));
                Driver(wait, drives);

                AnimatorState start = wait;
                if (synced) {
                    start = State("Start", rest, ControllerCopy.Grid(1, 0));
                    Transition(start, wait, null, (AnimatorConditionMode.If, 0f, IsLocal));
                    var remote = State("Remote", rest, ControllerCopy.Grid(2, remoteRow));
                    Transition(start, remote, null, (AnimatorConditionMode.IfNot, 0f, IsLocal));
                    for (int index = 0; index < outputs.Count; index++) {
                        string name = Synced(outputs[index].parameter);
                        var play = State("Remote " + outputs[index].parameter, TriggerClip(index), ControllerCopy.Grid(3, remoteRow + index));
                        var hold = State("Remote Hold " + outputs[index].parameter, rest, ControllerCopy.Grid(4, remoteRow + index));
                        Transition(remote, play, null, (AnimatorConditionMode.If, 0f, name));
                        Fade(play, hold, Duration);
                        Transition(hold, remote, null, (AnimatorConditionMode.IfNot, 0f, name));
                    }
                }
                machine.defaultState = start;

                if (active != null) {
                    var off = State("Off", rest, ControllerCopy.Grid(column, -1));
                    Transition(wait, off, null, (AnimatorConditionMode.IfNot, 0f, active));
                    Transition(off, wait, null, (AnimatorConditionMode.If, 0f, active));
                }

                for (int index = 0; index < outputs.Count; index++) {
                    var play = State("Trigger " + outputs[index].parameter, TriggerClip(index), ControllerCopy.Grid(column + 1, index));
                    var conditions = new List<(AnimatorConditionMode, float, string)>();
                    if (index > 0) {
                        conditions.Add((AnimatorConditionMode.Greater, (float)index / outputs.Count, Pick(trigger)));
                    }
                    if (index < outputs.Count - 1) {
                        conditions.Add((AnimatorConditionMode.Less, (float)(index + 1) / outputs.Count, Pick(trigger)));
                    }
                    Transition(wait, play, 1f, conditions.ToArray());
                    if (synced) {
                        Driver(play, new List<VRC_AvatarParameterDriver.Parameter> { Set(Synced(outputs[index].parameter), 1f) });
                    }
                    if (trigger.repeatChance > 0f) {
                        var gap = State("Gap " + outputs[index].parameter, Clip("Gap", null, null), ControllerCopy.Grid(column + 2, index));
                        var reset = new List<VRC_AvatarParameterDriver.Parameter> {
                            new VRC_AvatarParameterDriver.Parameter { type = VRC_AvatarParameterDriver.ChangeType.Add, name = Count(trigger), value = -1f },
                        };
                        if (synced) {
                            reset.Add(Set(Synced(outputs[index].parameter), 0f));
                        }
                        Driver(gap, reset);
                        Fade(play, gap, Duration, (AnimatorConditionMode.If, 0f, Repeat(trigger)), (AnimatorConditionMode.Greater, 0f, Count(trigger)));
                        Fade(gap, play, Mathf.Max(MinimumTime, trigger.repeatDelay));
                        Fade(play, wait, Duration, (AnimatorConditionMode.IfNot, 0f, Repeat(trigger)));
                        Fade(play, wait, Duration, (AnimatorConditionMode.Less, 1f, Count(trigger)));
                    } else {
                        Fade(play, wait, Duration);
                    }
                }

                controller.layers = new[] { new AnimatorControllerLayer { name = "VAP Random Trigger " + Outputs(trigger)[0].parameter, defaultWeight = 1f, stateMachine = machine } };
                return controller;
            }

            float Duration => Mathf.Max(MinimumTime, trigger.duration);

            float Shortest => Mathf.Max(MinimumTime, Mathf.Min(trigger.intervalMin, trigger.intervalMax));

            float Longest => Mathf.Max(MinimumTime, Mathf.Max(trigger.intervalMin, trigger.intervalMax));

            AnimationClip TriggerClip(int index) =>
                Clip("Trigger " + outputs[index].parameter + " " + Number(outputs[index].value), null, outputs[index]);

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

            void Fade(AnimatorState from, AnimatorState to, float duration, params (AnimatorConditionMode mode, float threshold, string parameter)[] conditions) =>
                Transition(from, to, conditions.Length == 0 ? 0f : (float?)null, conditions).duration = duration;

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

            void Driver(AnimatorState state, List<VRC_AvatarParameterDriver.Parameter> parameters) {
                var driver = ScriptableObject.CreateInstance<VRCAvatarParameterDriver>();
                driver.hideFlags = HideFlags.HideInHierarchy;
                driver.localOnly = synced;
                driver.parameters = parameters;
                state.behaviours = new StateMachineBehaviour[] { driver };
                made.Add(driver);
            }

            static VRC_AvatarParameterDriver.Parameter Set(string name, float value) =>
                new VRC_AvatarParameterDriver.Parameter { type = VRC_AvatarParameterDriver.ChangeType.Set, name = name, value = value };

            static VRC_AvatarParameterDriver.Parameter Random(string name, float min, float max) =>
                new VRC_AvatarParameterDriver.Parameter { type = VRC_AvatarParameterDriver.ChangeType.Random, name = name, valueMin = min, valueMax = max };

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
