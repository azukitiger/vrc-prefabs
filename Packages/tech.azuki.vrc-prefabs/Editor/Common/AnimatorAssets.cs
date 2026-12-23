using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;

namespace VAP.Editor {
    internal static class AnimatorAssets {
        internal static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        internal static AnimationClip Clip(string name, IEnumerable<(string path, Type type, string property, float value)> curves) {
            var clip = new AnimationClip { name = name };
            foreach (var (path, type, property, value) in curves) {
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, type, property), new AnimationCurve(new Keyframe(0f, value)));
            }
            return clip;
        }

        internal static AnimationClip ParameterClip(string name, IEnumerable<(string parameter, float value)> values) =>
            Clip(name, values.Select(pair => ("", typeof(Animator), pair.parameter, pair.value)));

        internal static ChildMotion Child(Motion motion, string weight, float threshold = 0f) =>
            new ChildMotion { motion = motion, directBlendParameter = weight, threshold = threshold, timeScale = 1f };

        internal static AnimatorState State(AnimatorStateMachine machine, string name, Motion motion, Vector3 position, List<UnityEngine.Object> made) {
            var state = machine.AddState(name, position);
            state.motion = motion;
            state.writeDefaultValues = true;
            made.Add(state);
            return state;
        }

        internal static AnimatorStateTransition Transition(AnimatorState from, AnimatorState to, float? exitTime, (AnimatorConditionMode mode, float threshold, string parameter)[] conditions, List<UnityEngine.Object> made) {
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

        internal static void Parameter(AnimatorController controller, string name, AnimatorControllerParameterType type, float defaultFloat, int defaultInt = 0, bool defaultBool = false) {
            if (controller.parameters.Any(parameter => parameter.name == name)) {
                return;
            }
            controller.AddParameter(new AnimatorControllerParameter { name = name, type = type, defaultFloat = defaultFloat, defaultInt = defaultInt, defaultBool = defaultBool });
        }

        internal static VRCAvatarParameterDriver Driver(AnimatorState state, List<VRC_AvatarParameterDriver.Parameter> parameters, List<UnityEngine.Object> made) {
            var driver = ScriptableObject.CreateInstance<VRCAvatarParameterDriver>();
            driver.hideFlags = HideFlags.HideInHierarchy;
            driver.parameters = parameters;
            state.behaviours = new StateMachineBehaviour[] { driver };
            made.Add(driver);
            return driver;
        }

        internal static BlendTree Tree(string name, BlendTreeType type, string parameter, IEnumerable<ChildMotion> children) {
            var tree = new BlendTree { name = name, blendType = type, useAutomaticThresholds = false };
            if (parameter != null) {
                tree.blendParameter = parameter;
            }
            tree.children = children.ToArray();
            return tree;
        }
    }
}
