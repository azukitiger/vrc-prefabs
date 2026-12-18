using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace VAP.Editor {
    internal static class ClipPatch {
        const string Weight = ControllerCopy.DirectWeight;

        internal static (int clips, int layers) Apply(GameObject avatarRoot, string[] targets, Dictionary<string, float[]> amounts, Func<AnimatorController, bool> skip, Action<Object> saveAsset, string label) {
            int count = 0;
            var patched = new Dictionary<(AnimationClip, string), AnimationClip>();
            var copies = new Dictionary<AnimatorController, AnimatorController>();
            var added = new Dictionary<AnimatorController, List<string>>();

            bool Matches(AnimationClip clip, int step) {
                var bindings = AnimationUtility.GetCurveBindings(clip);
                return !bindings.Any(binding => binding.type == typeof(Animator) && binding.propertyName == targets[step])
                    && bindings.Any(binding => binding.type == typeof(SkinnedMeshRenderer) && amounts.TryGetValue(binding.propertyName, out var values) && values[step] > 0f
                        && AnimationUtility.GetEditorCurve(clip, binding) is AnimationCurve curve && curve.keys.Any(key => key.value > 0f));
            }

            AnimationCurve FadeCurve(AnimationClip clip, int step) {
                var curves = AnimationUtility.GetCurveBindings(clip)
                    .Where(binding => binding.type == typeof(SkinnedMeshRenderer) && amounts.TryGetValue(binding.propertyName, out var values) && values[step] > 0f)
                    .Select(binding => (curve: AnimationUtility.GetEditorCurve(clip, binding), amount: amounts[binding.propertyName][step]))
                    .Where(item => item.curve != null)
                    .ToList();
                var times = curves.SelectMany(item => item.curve.keys.Select(keyframe => keyframe.time)).Distinct().OrderBy(time => time).ToList();
                var curve = new AnimationCurve(times.Select(time => new Keyframe(time, Mathf.Clamp01(curves.Max(item => item.curve.Evaluate(time) / 100f * item.amount)))).ToArray());
                for (int index = 0; index < curve.length; index++) {
                    AnimationUtility.SetKeyLeftTangentMode(curve, index, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyRightTangentMode(curve, index, AnimationUtility.TangentMode.Linear);
                }
                return curve;
            }

            AnimationClip Patch(AnimationClip clip, bool[] active) {
                if (clip == null) {
                    return null;
                }
                var doing = Enumerable.Range(0, targets.Length).Where(step => active[step] && Matches(clip, step)).ToArray();
                if (doing.Length == 0) {
                    return clip;
                }
                var key = (clip, string.Join(",", doing));
                if (!patched.TryGetValue(key, out var copy)) {
                    copy = ControllerCopy.CopyKeepingName(clip);
                    foreach (int step in doing) {
                        AnimationUtility.SetEditorCurve(copy, EditorCurveBinding.FloatCurve("", typeof(Animator), targets[step]), FadeCurve(clip, step));
                    }
                    saveAsset?.Invoke(copy);
                    patched[key] = copy;
                }
                return copy;
            }

            Motion SwapMotion(Motion motion, bool[] active, HashSet<Object> seen, HashSet<string> written, HashSet<AnimationClip> writers) {
                if (motion is AnimationClip clip) {
                    var result = Patch(clip, active);
                    if (result != clip) {
                        var bindings = AnimationUtility.GetCurveBindings(result);
                        for (int step = 0; step < targets.Length; step++) {
                            if (active[step] && bindings.Any(binding => binding.type == typeof(Animator) && binding.propertyName == targets[step])) {
                                written.Add(targets[step]);
                                writers.Add(result);
                            }
                        }
                    }
                    return result;
                }
                if (motion is BlendTree tree && seen.Add(tree)) {
                    tree.children = tree.children.Select(character => {
                        character.motion = SwapMotion(character.motion, active, seen, written, writers);
                        return character;
                    }).ToArray();
                }
                return motion;
            }

            int Writers(Motion motion, HashSet<AnimationClip> writers, HashSet<Object> seen) {
                if (motion is AnimationClip clip) {
                    return writers.Contains(clip) ? 1 : 0;
                }
                if (motion is BlendTree tree && seen.Add(tree)) {
                    return tree.children.Sum(child => Writers(child.motion, writers, seen));
                }
                return 0;
            }

            Motion PlaceReset(Motion motion, HashSet<string> written, HashSet<AnimationClip> writers) {
                if (!(motion is BlendTree tree)) {
                    return WithReset(motion, written);
                }
                int total = Writers(tree, writers, new HashSet<Object>());
                var children = tree.children;
                int holder = total == 0 ? -1 : Array.FindIndex(children, child => child.motion is BlendTree && Writers(child.motion, writers, new HashSet<Object>()) == total);
                if (holder < 0) {
                    return WithReset(tree, written);
                }
                children[holder].motion = PlaceReset(children[holder].motion, written, writers);
                tree.children = children;
                return tree;
            }

            Motion WithReset(Motion motion, HashSet<string> written) {
                if (motion == null || written.Count == 0) {
                    return motion;
                }
                var reset = new AnimationClip { name = "VAP Reset " + (written.Count == 1 ? written.First() : label), hideFlags = HideFlags.HideInHierarchy };
                foreach (string parameter in written.OrderBy(name => name)) {
                    AnimationUtility.SetEditorCurve(reset, EditorCurveBinding.FloatCurve("", typeof(Animator), parameter), new AnimationCurve(new Keyframe(0f, 0f)));
                }
                saveAsset?.Invoke(reset);
                var resetChild = new ChildMotion { motion = reset, timeScale = 1f, directBlendParameter = Weight };
                if (motion is BlendTree tree && tree.blendType == BlendTreeType.Direct) {
                    tree.children = new[] { resetChild }.Concat(tree.children).ToArray();
                    return tree;
                }
                var wrap = new BlendTree { name = motion.name, blendType = BlendTreeType.Direct, hideFlags = HideFlags.HideInHierarchy };
                wrap.children = new[] { resetChild, new ChildMotion { motion = motion, timeScale = 1f, directBlendParameter = Weight } };
                saveAsset?.Invoke(wrap);
                return wrap;
            }

            void SwapMachine(AnimatorStateMachine machine, bool[] active, HashSet<Object> seen) {
                if (machine == null || !seen.Add(machine)) {
                    return;
                }
                foreach (var child in machine.states) {
                    if (child.state != null) {
                        var written = new HashSet<string>();
                        var writers = new HashSet<AnimationClip>();
                        var motion = SwapMotion(child.state.motion, active, seen, written, writers);
                        child.state.motion = written.Count == 0 ? motion : PlaceReset(motion, written, writers);
                    }
                }
                foreach (var child in machine.stateMachines) {
                    SwapMachine(child.stateMachine, active, seen);
                }
            }

            AnimatorController Swap(AnimatorController controller) {
                if (copies.TryGetValue(controller, out var done)) {
                    return done;
                }
                if (skip(controller)) {
                    copies[controller] = null;
                    return null;
                }
                var layers = controller.layers;
                var sides = layers.Select(layer => {
                    var clips = layer.syncedLayerIndex >= 0 ? new HashSet<AnimationClip>() : ControllerCopy.Clips(layer.stateMachine);
                    return Enumerable.Range(0, targets.Length).Select(step => clips.Any(candidate => Matches(candidate, step))).ToArray();
                }).ToArray();
                if (!sides.Any(flags => flags.Any(flag => flag))) {
                    copies[controller] = null;
                    return null;
                }
                var map = new Dictionary<Object, Object>();
                var copy = ControllerCopy.Clone(controller, map);
                var names = new List<string>();
                var copyLayers = copy.layers;
                for (int index = 0; index < copyLayers.Length; index++) {
                    if (!sides[index].Any(flag => flag)) {
                        continue;
                    }
                    count++;
                    SwapMachine(copyLayers[index].stateMachine, sides[index], new HashSet<Object>());
                    for (int step = 0; step < targets.Length; step++) {
                        if (!sides[index][step]) {
                            continue;
                        }
                        if (copy.parameters.All(parameter => parameter.name != targets[step])) {
                            copy.AddParameter(targets[step], AnimatorControllerParameterType.Float);
                        }
                        if (!names.Contains(targets[step])) {
                            names.Add(targets[step]);
                        }
                    }
                }
                if (copy.parameters.All(parameter => parameter.name != Weight)) {
                    copy.AddParameter(new AnimatorControllerParameter { name = Weight, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
                }
                names.Add(Weight);
                foreach (var asset in map.Values) {
                    saveAsset?.Invoke(asset);
                }
                copies[controller] = copy;
                added[copy] = names;
                return copy;
            }

            var vrcFuryType = VRCFuryWrap.FindType(VRCFuryWrap.VRCFuryType);
            foreach (var component in avatarRoot.GetComponentsInChildren<Component>(true)) {
                if (component == null || component is Transform || AnimationCombinerBuild.IsToggle(component)) {
                    continue;
                }
                AnimationCombinerBuild.SwapControllers(component, Swap);
                if (vrcFuryType != null && vrcFuryType.IsInstanceOfType(component)) {
                    var globals = ControllerCopy.FullControllers(component).Where(added.ContainsKey).SelectMany(controller => added[controller]).ToList();
                    if (globals.Count > 0) {
                        ControllerCopy.AddGlobals(component, globals);
                    }
                }
            }
            return (patched.Count, count);
        }
    }
}
