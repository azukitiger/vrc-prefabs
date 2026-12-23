using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;
using Key = VRC.SDK3.Avatars.Components.VRCAvatarDescriptor.FaceTrackingKey;

namespace VAP.Editor {
    [InitializeOnLoad]
    internal static class TrackingSimulation {
        internal const int PadKeyCount = (int)Key.EyeClosedLeft + 1;
        internal const int EyeKeyCount = (int)Key.BrowOuterUpLeft + 1;
        internal static readonly int KeyCount = (int)Key.Max;
        const int MaxMeshes = 16;
        const string Prefix = "VAP.TrackingSimulation.";
        static readonly string[] EyeFlags = { "UserEyeTracking" };
        static readonly string[] FaceFlags = { "UserFaceTracking" };

        static readonly float[] keys = new float[KeyCount];
        static float[] faceValues;
        static Type controller;
        static bool searched;
        static bool running;
        static int appliedFrame = -1;
        static readonly Dictionary<(SkinnedMeshRenderer mesh, string name), int> shapeIndices = new Dictionary<(SkinnedMeshRenderer, string), int>();

        static readonly Dictionary<GameObject, Dictionary<string, (float target, float speed)>> stateSets = new Dictionary<GameObject, Dictionary<string, (float, float)>>();
        static readonly Dictionary<GameObject, Dictionary<string, float>> stateWeights = new Dictionary<GameObject, Dictionary<string, float>>();
        static double lastWeightTime;

        internal static event Action Changed;

        static TrackingSimulation() {
            EditorApplication.update += Update;
            Camera.onPreCull += PreCull;
            VRC_AnimatorFaceTrackingBlendshapesSet.OnApplySettings += EnterSetState;
            EditorPrefs.DeleteKey(Prefix + "Eye");
            EditorPrefs.DeleteKey(Prefix + "Face");
            EditorApplication.playModeStateChanged += state => {
                if (state == PlayModeStateChange.EnteredPlayMode) {
                    Reset();
                }
                if (state == PlayModeStateChange.ExitingPlayMode) {
                    Reset();
                    shapeIndices.Clear();
                    stateSets.Clear();
                    stateWeights.Clear();
                    running = false;
                }
            };
        }

        static bool eyeTracking;
        static bool faceTracking;
        static bool linked = true;
        static readonly Vector2[] looks = new Vector2[2];
        static readonly HashSet<string> unlinked = new HashSet<string>();

        static void Reset() {
            eyeTracking = false;
            faceTracking = false;
            linked = true;
            Array.Clear(looks, 0, looks.Length);
            Array.Clear(FaceValues, 0, FaceValues.Length);
            unlinked.Clear();
            Changed?.Invoke();
        }

        internal static bool EyeTracking {
            get => eyeTracking;
            set {
                eyeTracking = value;
                Changed?.Invoke();
            }
        }

        internal static bool FaceTracking {
            get => faceTracking;
            set {
                faceTracking = value;
                Changed?.Invoke();
            }
        }

        internal static bool Linked {
            get => linked;
            set => linked = value;
        }

        internal static bool PairLinked(string name) => !unlinked.Contains(name);

        internal static void SetPairLinked(string name, bool value) {
            if (value) {
                unlinked.Remove(name);
            } else {
                unlinked.Add(name);
            }
        }

        internal static Vector2 Look(bool left) => looks[left ? 0 : 1];

        internal static void SetLook(bool left, Vector2 point) => looks[left ? 0 : 1] = point;

        static float[] FaceValues => faceValues ??= new float[KeyCount];

        internal static float Face(int index) => FaceValues[index];

        internal static void SetFace(int index, float value) => FaceValues[index] = Mathf.Clamp01(value);

        internal static IDictionary Avatars() {
            if (!searched) {
                searched = true;
                foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies()) {
                    controller = assembly.GetType("BlackStartX.GestureManager.GestureManager");
                    if (controller != null) {
                        break;
                    }
                }
            }
            return controller?.GetField("ControlledAvatars", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as IDictionary;
        }

        static void Update() {
            if (!EditorApplication.isPlaying) {
                return;
            }
            running = true;
            var avatars = Avatars();
            if (avatars == null || avatars.Count == 0) {
                return;
            }
            double now = EditorApplication.timeSinceStartup;
            foreach (DictionaryEntry entry in avatars) {
                if (!(entry.Key is GameObject avatar) || !(avatar.GetComponent<VRCAvatarDescriptor>() is VRCAvatarDescriptor descriptor)) {
                    continue;
                }
                Fill(avatar, now);
                var parameters = Parameters(entry.Value);
                if (parameters == null) {
                    continue;
                }
                foreach (string flag in EyeFlags) {
                    Set(entry.Value, parameters, flag, EyeTracking ? 1f : 0f);
                }
                foreach (string flag in FaceFlags) {
                    Set(entry.Value, parameters, flag, FaceTracking ? 1f : 0f);
                }
                foreach (var behavior in descriptor.faceTrackingParameterBehaviors ?? new List<VRCAvatarDescriptor.FaceTrackingParameterBehavior>()) {
                    if (behavior != null && behavior.targetMode == VRCAvatarDescriptor.ParameterBehaviorTargetMode.ForwardToAnimator && !string.IsNullOrEmpty(behavior.outputParameterName)) {
                        Set(entry.Value, parameters, behavior.outputParameterName, Value(behavior));
                    }
                }
            }
        }

        static void Fill(GameObject avatar, double now) {
            Array.Clear(keys, PadKeyCount, KeyCount - PadKeyCount);
            if (EyeTracking) {
                Array.Copy(FaceValues, PadKeyCount, keys, PadKeyCount, EyeKeyCount - PadKeyCount);
            }
            if (FaceTracking) {
                Array.Copy(FaceValues, EyeKeyCount, keys, EyeKeyCount, KeyCount - EyeKeyCount);
            }
            var left = Look(true);
            var right = Look(false);
            keys[(int)Key.EyeLookInLeft] = Mathf.Max(0f, left.x);
            keys[(int)Key.EyeLookOutLeft] = Mathf.Max(0f, -left.x);
            keys[(int)Key.EyeLookUpLeft] = Mathf.Max(0f, left.y);
            keys[(int)Key.EyeLookDownLeft] = Mathf.Max(0f, -left.y);
            keys[(int)Key.EyeLookInRight] = Mathf.Max(0f, -right.x);
            keys[(int)Key.EyeLookOutRight] = Mathf.Max(0f, right.x);
            keys[(int)Key.EyeLookUpRight] = Mathf.Max(0f, right.y);
            keys[(int)Key.EyeLookDownRight] = Mathf.Max(0f, -right.y);
            if (EyeTracking) {
                keys[(int)Key.EyeClosedLeft] = FaceValues[(int)Key.EyeClosedLeft];
                keys[(int)Key.EyeClosedRight] = FaceValues[(int)Key.EyeClosedRight];
            } else {
                float blink = SimulatedBlink.Enabled ? SimulatedBlink.Closed(avatar, now) : 0f;
                keys[(int)Key.EyeClosedLeft] = blink;
                keys[(int)Key.EyeClosedRight] = blink;
            }
        }

        static float Value(VRCAvatarDescriptor.FaceTrackingParameterBehavior behavior) {
            if (behavior.combineMode == VRCAvatarDescriptor.ParameterBehaviorCombineMode.Custom) {
                return TrackingExpression.Evaluate(behavior.customExpression, keys);
            }
            var inputs = behavior.inputTrackingKeys ?? new int[0];
            if (inputs.Length == 0) {
                return 0f;
            }
            float result = 0f;
            for (int index = 0; index < inputs.Length; index++) {
                float value = inputs[index] >= 0 && inputs[index] < KeyCount ? keys[inputs[index]] : 0f;
                if (behavior.inputInverted != null && index < behavior.inputInverted.Length && behavior.inputInverted[index]) {
                    value = 1f - value;
                }
                if (index == 0) {
                    result = value;
                } else if (behavior.combineMode == VRCAvatarDescriptor.ParameterBehaviorCombineMode.Max) {
                    result = Mathf.Max(result, value);
                } else if (behavior.combineMode == VRCAvatarDescriptor.ParameterBehaviorCombineMode.Min) {
                    result = Mathf.Min(result, value);
                } else if (behavior.combineMode == VRCAvatarDescriptor.ParameterBehaviorCombineMode.Add) {
                    result += value;
                } else {
                    result *= value;
                }
            }
            return Mathf.Clamp(result, -1f, 1f);
        }

        static void PreCull(Camera camera) {
            if (!EditorApplication.isPlaying || !running || appliedFrame == Time.frameCount) {
                return;
            }
            appliedFrame = Time.frameCount;
            var avatars = Avatars();
            if (avatars == null) {
                return;
            }
            double now = EditorApplication.timeSinceStartup;
            foreach (DictionaryEntry entry in avatars) {
                if (entry.Key is GameObject avatar && avatar.GetComponent<VRCAvatarDescriptor>() is VRCAvatarDescriptor descriptor) {
                    Fill(avatar, now);
                    ApplyShapes(descriptor, avatar);
                }
            }
        }

        static void EnterSetState(VRC_AnimatorFaceTrackingBlendshapesSet behaviour, Animator animator) {
            if (!EditorApplication.isPlaying || behaviour == null || animator == null || behaviour.blendSets == null) {
                return;
            }
            var avatar = animator.gameObject;
            if (!stateSets.TryGetValue(avatar, out var sets)) {
                stateSets[avatar] = sets = new Dictionary<string, (float, float)>();
            }
            var avatars = Avatars();
            object module = avatars != null && avatars.Contains(avatar) ? avatars[avatar] : null;
            foreach (var blendSet in behaviour.blendSets) {
                if (blendSet != null && !string.IsNullOrEmpty(blendSet.blendshapesSetName)) {
                    sets[blendSet.blendshapesSetName] = (Target(blendSet, module), blendSet.lerpSpeed);
                }
            }
        }

        static float Target(VRC_AnimatorFaceTrackingBlendshapesSet.BlendSet blendSet, object module) {
            if (blendSet.type == VRC_AnimatorFaceTrackingBlendshapesSet.SourceType.Value) {
                return blendSet.weight;
            }
            float value = Read(module, blendSet.sourceParameter);
            if (blendSet.convertRange) {
                float range = blendSet.sourceMax - blendSet.sourceMin;
                float amount = Mathf.Approximately(range, 0f) ? 0f : (value - blendSet.sourceMin) / range;
                value = Mathf.Lerp(blendSet.destMin, blendSet.destMax, amount);
            }
            return value;
        }

        static void StateWeights(GameObject avatar, Dictionary<string, float> weights) {
            if (!stateSets.TryGetValue(avatar, out var sets)) {
                return;
            }
            if (!stateWeights.TryGetValue(avatar, out var current)) {
                stateWeights[avatar] = current = new Dictionary<string, float>();
            }
            double now = EditorApplication.timeSinceStartup;
            float elapsed = Mathf.Clamp((float)(now - lastWeightTime), 0f, 0.1f);
            lastWeightTime = now;
            foreach (var pair in sets) {
                var (target, speed) = pair.Value;
                float start = target;
                if (current.TryGetValue(pair.Key, out float existing)) {
                    start = existing;
                } else if (weights.TryGetValue(pair.Key, out float initial)) {
                    start = initial;
                }
                float next = speed > 0f ? Mathf.MoveTowards(start, target, speed * elapsed) : target;
                current[pair.Key] = next;
                weights[pair.Key] = next;
            }
        }

        static float Read(object module, string name) {
            var parameters = Parameters(module);
            var parameter = parameters != null && !string.IsNullOrEmpty(name) && parameters.Contains(name) ? parameters[name] : null;
            return parameter?.GetType().GetMethod("FloatValue", Type.EmptyTypes)?.Invoke(parameter, null) is float value ? value : 0f;
        }

        static bool Simulated(int key) {
            if (key <= (int)Key.EyeLookDownLeft) {
                return true;
            }
            return key < EyeKeyCount ? EyeTracking : FaceTracking;
        }

        static void ApplyShapes(VRCAvatarDescriptor descriptor, GameObject avatar) {
            var meshes = descriptor.faceTrackingMeshes;
            if (meshes == null || meshes.Count == 0) {
                return;
            }
            var behaviors = descriptor.faceTrackingParameterBehaviors ?? new List<VRCAvatarDescriptor.FaceTrackingParameterBehavior>();
            var weights = new Dictionary<string, float>();
            foreach (var set in descriptor.faceTrackingBlendshapesSetList ?? new List<VRCAvatarDescriptor.FaceTrackingBlendshapesSet>()) {
                if (set != null && !string.IsNullOrEmpty(set.setName)) {
                    weights[set.setName] = set.setWeight;
                }
            }
            StateWeights(avatar, weights);
            foreach (var behavior in behaviors) {
                if (behavior != null && FaceTracking && behavior.targetMode == VRCAvatarDescriptor.ParameterBehaviorTargetMode.ApplyBlendSetWeight && !string.IsNullOrEmpty(behavior.targetBlendSetName)) {
                    weights[behavior.targetBlendSetName] = Value(behavior);
                }
            }
            var shapes = new Dictionary<string, float>();
            foreach (var set in descriptor.faceTrackingBlendshapesSetList ?? new List<VRCAvatarDescriptor.FaceTrackingBlendshapesSet>()) {
                if (set == null || set.faceTrackingBlendshapeNames == null) {
                    continue;
                }
                float weight = Weight(weights, set.setName);
                for (int index = 0; index < Mathf.Min(KeyCount, set.faceTrackingBlendshapeNames.Length); index++) {
                    string name = set.faceTrackingBlendshapeNames[index];
                    if (string.IsNullOrEmpty(name) || !Simulated(index)) {
                        continue;
                    }
                    float multiplier = set.faceTrackingBlendshapeMultipliers != null && index < set.faceTrackingBlendshapeMultipliers.Length ? set.faceTrackingBlendshapeMultipliers[index] : 1f;
                    float value = keys[index] * multiplier * weight;
                    shapes[name] = shapes.TryGetValue(name, out float existing) ? Mathf.Max(existing, value) : value;
                }
            }
            if (FaceTracking) {
                foreach (bool limits in Passes) {
                    foreach (var behavior in behaviors) {
                        if (behavior != null && IsLimit(behavior) == limits && !string.IsNullOrEmpty(behavior.targetBlendshapeName)) {
                            Apply(shapes, behavior, Weight(weights, behavior.weightBlendSetName));
                        }
                    }
                }
            }
            foreach (var pair in shapes) {
                Write(meshes, pair.Key, Mathf.Clamp01(pair.Value) * 100f);
            }
        }

        static readonly bool[] Passes = { false, true };

        static bool IsLimit(VRCAvatarDescriptor.FaceTrackingParameterBehavior behavior) {
            return behavior.targetMode == VRCAvatarDescriptor.ParameterBehaviorTargetMode.LimitBlendshapeMax || behavior.targetMode == VRCAvatarDescriptor.ParameterBehaviorTargetMode.LimitBlendshapeMin;
        }

        static void Apply(Dictionary<string, float> shapes, VRCAvatarDescriptor.FaceTrackingParameterBehavior behavior, float strength) {
            string name = behavior.targetBlendshapeName;
            float value = Mathf.Clamp01(Value(behavior));
            bool driven = shapes.TryGetValue(name, out float before);
            float after;
            if (behavior.targetMode == VRCAvatarDescriptor.ParameterBehaviorTargetMode.ApplyToBlendshape) {
                after = value;
            } else if (behavior.targetMode == VRCAvatarDescriptor.ParameterBehaviorTargetMode.LimitBlendshapeMax && driven) {
                after = Mathf.Min(before, value);
            } else if (behavior.targetMode == VRCAvatarDescriptor.ParameterBehaviorTargetMode.LimitBlendshapeMin && driven) {
                after = Mathf.Max(before, value);
            } else {
                return;
            }
            shapes[name] = Mathf.Clamp01(Mathf.Lerp(before, after, Mathf.Clamp01(strength)));
        }

        static float Weight(Dictionary<string, float> weights, string setName) {
            if (string.IsNullOrEmpty(setName)) {
                return 1f;
            }
            return weights.TryGetValue(setName, out float weight) ? weight : 0f;
        }

        static void Write(List<SkinnedMeshRenderer> meshes, string name, float weight) {
            for (int index = 0; index < Mathf.Min(meshes.Count, MaxMeshes); index++) {
                var mesh = meshes[index];
                if (mesh == null || mesh.sharedMesh == null) {
                    continue;
                }
                if (!shapeIndices.TryGetValue((mesh, name), out int shape)) {
                    shape = mesh.sharedMesh.GetBlendShapeIndex(name);
                    shapeIndices[(mesh, name)] = shape;
                }
                if (shape < 0) {
                    continue;
                }
                mesh.SetBlendShapeWeight(shape, weight);
            }
        }

        static IDictionary Parameters(object module) => module?.GetType().GetField("Params", BindingFlags.Public | BindingFlags.Instance)?.GetValue(module) as IDictionary;

        internal static void Set(object module, IDictionary parameters, string name, float value) {
            var parameter = parameters.Contains(name) ? parameters[name] : null;
            var set = parameter?.GetType().GetMethod("Set", new[] { module.GetType(), typeof(float), typeof(object) });
            set?.Invoke(parameter, new[] { module, value, null });
        }
    }
}
