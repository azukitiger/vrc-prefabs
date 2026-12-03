#if UNITY_EDITOR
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

            bool Matches(AnimationClip clip, int t) {
                var bindings = AnimationUtility.GetCurveBindings(clip);
                return !bindings.Any(b => b.type == typeof(Animator) && b.propertyName == targets[t])
                    && bindings.Any(b => b.type == typeof(SkinnedMeshRenderer) && amounts.TryGetValue(b.propertyName, out var a) && a[t] > 0f);
            }

            AnimationCurve FadeCurve(AnimationClip clip, int t) {
                var curves = AnimationUtility.GetCurveBindings(clip)
                    .Where(b => b.type == typeof(SkinnedMeshRenderer) && amounts.TryGetValue(b.propertyName, out var a) && a[t] > 0f)
                    .Select(b => (curve: AnimationUtility.GetEditorCurve(clip, b), amount: amounts[b.propertyName][t]))
                    .Where(x => x.curve != null)
                    .ToList();
                var times = curves.SelectMany(x => x.curve.keys.Select(k => k.time)).Distinct().OrderBy(time => time).ToList();
                var curve = new AnimationCurve(times.Select(time => new Keyframe(time, Mathf.Clamp01(curves.Max(x => x.curve.Evaluate(time) / 100f * x.amount)))).ToArray());
                for (int i = 0; i < curve.length; i++) {
                    AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                }
                return curve;
            }

            AnimationClip Patch(AnimationClip clip, bool[] active) {
                if (clip == null) {
                    return null;
                }
                var doing = Enumerable.Range(0, targets.Length).Where(t => active[t] && Matches(clip, t)).ToArray();
                if (doing.Length == 0) {
                    return clip;
                }
                var key = (clip, string.Join(",", doing));
                if (!patched.TryGetValue(key, out var copy)) {
                    copy = Object.Instantiate(clip);
                    copy.name = clip.name;
                    foreach (int t in doing) {
                        AnimationUtility.SetEditorCurve(copy, EditorCurveBinding.FloatCurve("", typeof(Animator), targets[t]), FadeCurve(clip, t));
                    }
                    saveAsset?.Invoke(copy);
                    patched[key] = copy;
                }
                return copy;
            }

            Motion SwapMotion(Motion motion, bool[] active, HashSet<Object> seen, HashSet<string> written) {
                if (motion is AnimationClip clip) {
                    var result = Patch(clip, active);
                    if (result != clip) {
                        var bindings = AnimationUtility.GetCurveBindings(result);
                        for (int t = 0; t < targets.Length; t++) {
                            if (active[t] && bindings.Any(b => b.type == typeof(Animator) && b.propertyName == targets[t])) {
                                written.Add(targets[t]);
                            }
                        }
                    }
                    return result;
                }
                if (motion is BlendTree tree && seen.Add(tree)) {
                    tree.children = tree.children.Select(ch => {
                        ch.motion = SwapMotion(ch.motion, active, seen, written);
                        return ch;
                    }).ToArray();
                }
                return motion;
            }

            Motion WithReset(Motion motion, HashSet<string> written) {
                if (!(motion is BlendTree tree) || written.Count == 0) {
                    return motion;
                }
                var reset = new AnimationClip { name = "VAP Reset " + (written.Count == 1 ? written.First() : label), hideFlags = HideFlags.HideInHierarchy };
                foreach (string p in written.OrderBy(p => p)) {
                    AnimationUtility.SetEditorCurve(reset, EditorCurveBinding.FloatCurve("", typeof(Animator), p), new AnimationCurve(new Keyframe(0f, 0f)));
                }
                saveAsset?.Invoke(reset);
                var resetChild = new ChildMotion { motion = reset, timeScale = 1f, directBlendParameter = Weight };
                if (tree.blendType == BlendTreeType.Direct) {
                    tree.children = new[] { resetChild }.Concat(tree.children).ToArray();
                    return tree;
                }
                var wrap = new BlendTree { name = tree.name, blendType = BlendTreeType.Direct, hideFlags = HideFlags.HideInHierarchy };
                wrap.children = new[] { resetChild, new ChildMotion { motion = tree, timeScale = 1f, directBlendParameter = Weight } };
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
                        var motion = SwapMotion(child.state.motion, active, seen, written);
                        child.state.motion = WithReset(motion, written);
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
                    return Enumerable.Range(0, targets.Length).Select(t => clips.Any(cl => Matches(cl, t))).ToArray();
                }).ToArray();
                if (!sides.Any(s => s.Any(x => x))) {
                    copies[controller] = null;
                    return null;
                }
                var map = new Dictionary<Object, Object>();
                var copy = ControllerCopy.Clone(controller, map);
                var names = new List<string>();
                var copyLayers = copy.layers;
                for (int i = 0; i < copyLayers.Length; i++) {
                    if (!sides[i].Any(x => x)) {
                        continue;
                    }
                    count++;
                    SwapMachine(copyLayers[i].stateMachine, sides[i], new HashSet<Object>());
                    for (int t = 0; t < targets.Length; t++) {
                        if (!sides[i][t]) {
                            continue;
                        }
                        if (copy.parameters.All(x => x.name != targets[t])) {
                            copy.AddParameter(targets[t], AnimatorControllerParameterType.Float);
                        }
                        if (!names.Contains(targets[t])) {
                            names.Add(targets[t]);
                        }
                    }
                }
                if (copy.parameters.All(x => x.name != Weight)) {
                    copy.AddParameter(new AnimatorControllerParameter { name = Weight, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
                }
                names.Add(Weight);
                foreach (var o in map.Values) {
                    saveAsset?.Invoke(o);
                }
                copies[controller] = copy;
                added[copy] = names;
                return copy;
            }

            var vfType = VRCFuryWrap.FindType(VRCFuryWrap.VRCFuryType);
            foreach (var component in avatarRoot.GetComponentsInChildren<Component>(true)) {
                if (component == null || component is Transform || AnimationCombinerBuild.IsToggle(component)) {
                    continue;
                }
                AnimationCombinerBuild.SwapControllers(component, Swap);
                if (vfType != null && vfType.IsInstanceOfType(component)) {
                    var globals = ControllerCopy.FullControllers(component).Where(added.ContainsKey).SelectMany(x => added[x]).ToList();
                    if (globals.Count > 0) {
                        ControllerCopy.AddGlobals(component, globals);
                    }
                }
            }
            return (patched.Count, count);
        }
    }
}
#endif
