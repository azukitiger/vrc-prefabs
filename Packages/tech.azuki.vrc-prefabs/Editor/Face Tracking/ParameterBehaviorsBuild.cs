#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
#if VAP_NDMF
using nadena.dev.ndmf;
#endif

#if VAP_NDMF
[assembly: ExportsPlugin(typeof(VAP.Editor.ParameterBehaviorsPlugin))]
#endif

namespace VAP.Editor {
    internal static class ParameterBehaviorsBuild {
        const int MaxParameterBehaviors = 128;
        const string Log = "[VAP Parameter Behaviors] ";

        internal static void Process(GameObject avatarRoot) {
            var components = avatarRoot.GetComponentsInChildren<VAPParameterBehaviors>(true);
            if (components.Length == 0) {
                return;
            }

            var descriptor = avatarRoot.GetComponent<VRCAvatarDescriptor>();
            if (descriptor == null) {
                Debug.LogWarning(Log + "No VRC Avatar Descriptor on the avatar root; skipped.", avatarRoot);
            } else {
                if (descriptor.faceTrackingParameterBehaviors == null) {
                    descriptor.faceTrackingParameterBehaviors = new List<VRCAvatarDescriptor.FaceTrackingParameterBehavior>();
                }

                var target = descriptor.faceTrackingParameterBehaviors;
                var sets = ReadSets(descriptor);

                var faceTrackingShapes = FaceTrackingBlendshapes(descriptor);
                int added = 0, dropped = 0, fromCorrectives = 0;
                void Add(VRCAvatarDescriptor.FaceTrackingParameterBehavior behavior) {
                    if (target.Count >= MaxParameterBehaviors) {
                        dropped++;
                        return;
                    }
                    target.Add(behavior);
                    added++;
                }

                var own = new List<(VAPParameterBehaviors component, List<VRCAvatarDescriptor.FaceTrackingParameterBehavior> behaviors)>();
                foreach (var component in components) {
                    var behaviors = Behaviors(component, sets, true);
                    own.Add((component, behaviors));
                    foreach (var behavior in behaviors) {
                        Add(behavior);
                    }
                }

                var applied = AppliedBlendshapes(target);
                foreach (var (component, behaviors) in own.Where(owner => owner.component.generateCorrectives)) {
                    foreach (var behavior in Correctives(component, sets, faceTrackingShapes, applied, Limits(behaviors))) {
                        Add(behavior);
                        fromCorrectives++;
                    }
                }

                Debug.Log(Log + $"Added {added} Parameter Behaviors to {avatarRoot.name} ({fromCorrectives} correctives, {target.Count} total).", avatarRoot);
                if (dropped > 0) {
                    Debug.LogWarning(Log + $"The descriptor is limited to {MaxParameterBehaviors} Parameter Behaviors; {dropped} were not added.", avatarRoot);
                }

                if (!descriptor.enableFaceTracking) {
                    Debug.LogWarning(Log + "Face Tracking is off on the avatar descriptor, so these behaviors have no effect.", avatarRoot);
                }
            }

            foreach (var behaviors in components) {
                Object.DestroyImmediate(behaviors);
            }
        }

        [System.Serializable]
        class WeightPatch {
            public string weightBlendSetName;
        }

        [System.Serializable]
        class ModeProbe {
            public int targetMode;
        }

        internal static HashSet<string> FaceTrackingBlendshapes(VRCAvatarDescriptor descriptor) {
            HashSet<string> result = null;
            using (var serializedObject = new SerializedObject(descriptor)) {
                var meshes = serializedObject.FindProperty("faceTrackingMeshes");
                if (meshes == null) {
                    return null;
                }

                for (int index = 0; index < meshes.arraySize; index++) {
                    var mesh = (meshes.GetArrayElementAtIndex(index).objectReferenceValue as SkinnedMeshRenderer)?.sharedMesh;
                    if (mesh == null) {
                        continue;
                    }

                    result ??= new HashSet<string>();
                    result.UnionWith(Blendshapes.Names(mesh));
                }
            }
            return result;
        }

        internal static List<(string shape, string expression)> FindCorrectives(string[] setNames, HashSet<string> shapes,
            Dictionary<string, List<(bool max, string expression)>> limits = null) {
            var result = new List<(string, string)>();
            if (setNames == null || shapes == null) {
                return result;
            }

            var keysOf = new Dictionary<string, List<int>>();
            var order = new List<string>();
            for (int index = 0; index < setNames.Length && index < TrackingKeyGroups.Keys.Length; index++) {
                string name = setNames[index];
                if (string.IsNullOrEmpty(name)) {
                    continue;
                }

                if (!keysOf.TryGetValue(name, out var keys)) {
                    keysOf[name] = keys = new List<int>();
                    order.Add(name);
                }
                keys.Add(index);
            }
            var found = new HashSet<string>();
            foreach (string first in order) {
                foreach (string second in order) {
                    if (first == second) {
                        continue;
                    }

                    string corrective = CorrectiveNames(first, second).FirstOrDefault(shapes.Contains);
                    if (corrective == null || !found.Add(corrective)) {
                        continue;
                    }

                    var products = new List<string>();
                    foreach (int firstKey in keysOf[first]) {
                        foreach (int secondKey in keysOf[second]) {
                            products.Add($"{Limited(TrackingKeyGroups.Keys[firstKey], first, limits)} * {Limited(TrackingKeyGroups.Keys[secondKey], second, limits)}");
                        }
                    }

                    result.Add((corrective, MaxOf(products)));
                }
            }

            return result;
        }

        static IEnumerable<string> CorrectiveNames(string first, string second) {
            yield return first + second + "Corrective";
            yield return first + second + "Morph";
            int count = 0;
            while (count < first.Length && count < second.Length && first[count] == second[count]) {
                count++;
            }

            while (count > 0 && !(count < second.Length && char.IsUpper(second[count]))) {
                count--;
            }

            if (count > 0) {
                yield return first + second.Substring(count) + "Morph";
            }
        }

        static string Limited(string key, string shape, Dictionary<string, List<(bool max, string expression)>> limits) {
            if (limits == null || !limits.TryGetValue(shape, out var list)) {
                return key;
            }

            foreach (var (max, expression) in list) {
                key = $"{(max ? "min" : "max")}({key}, {expression})";
            }

            return key;
        }

        internal static Dictionary<string, List<(bool max, string expression)>> Limits(
            IEnumerable<VRCAvatarDescriptor.FaceTrackingParameterBehavior> behaviors) {
            var result = new Dictionary<string, List<(bool, string)>>();
            foreach (var behavior in behaviors) {
                if (behavior == null) {
                    continue;
                }

                var probe = JsonUtility.FromJson<TargetProbe>(JsonUtility.ToJson(behavior));
                bool max = probe.targetMode == (int)VRCAvatarDescriptor.ParameterBehaviorTargetMode.LimitBlendshapeMax;
                if (!max && probe.targetMode != (int)VRCAvatarDescriptor.ParameterBehaviorTargetMode.LimitBlendshapeMin) {
                    continue;
                }

                string expression = InputExpression(probe);
                if (string.IsNullOrEmpty(probe.targetBlendshapeName) || string.IsNullOrWhiteSpace(expression)) {
                    continue;
                }

                if (!result.TryGetValue(probe.targetBlendshapeName, out var list)) {
                    result[probe.targetBlendshapeName] = list = new List<(bool, string)>();
                }

                list.Add((max, expression.Trim()));
            }
            return result;
        }

        internal static List<VRCAvatarDescriptor.FaceTrackingParameterBehavior> Behaviors(
            VAPParameterBehaviors behaviors, Dictionary<string, string[]> sets, bool log) {
            var result = new List<VRCAvatarDescriptor.FaceTrackingParameterBehavior>();
            if (behaviors.parameterBehaviors != null) {
                foreach (var behavior in behaviors.parameterBehaviors) {
                    if (behavior != null) {
                        result.Add(WithSharedSet(Copy(behavior), behaviors));
                    }
                }
            }

            if (behaviors.trackingKeyBehaviors != null) {
                foreach (var entry in behaviors.trackingKeyBehaviors) {
                    result.AddRange(Expand(entry, sets, behaviors, log));
                }
            }

            return result;
        }

        static string InputExpression(TargetProbe probe) {
            var mode = (VRCAvatarDescriptor.ParameterBehaviorCombineMode)probe.combineMode;
            if (mode == VRCAvatarDescriptor.ParameterBehaviorCombineMode.Custom) {
                return probe.customExpression;
            }

            var inputs = new List<string>();
            if (probe.inputTrackingKeyNames != null) {
                for (int index = 0; index < probe.inputTrackingKeyNames.Length; index++) {
                    string key = probe.inputTrackingKeyNames[index];
                    if (string.IsNullOrEmpty(key)) {
                        continue;
                    }

                    bool inverted = probe.inputInverted != null && index < probe.inputInverted.Length && probe.inputInverted[index];
                    inputs.Add(inverted ? $"(1 - {key})" : key);
                }
            }

            if (inputs.Count == 0) {
                return null;
            }

            switch (mode) {
                case VRCAvatarDescriptor.ParameterBehaviorCombineMode.Add:
                    return string.Join(" + ", inputs);
                case VRCAvatarDescriptor.ParameterBehaviorCombineMode.Multiply:
                    return string.Join(" * ", inputs);
                default:
                    string function = mode == VRCAvatarDescriptor.ParameterBehaviorCombineMode.Min ? "min" : "max";
                    string expression = inputs[0];
                    for (int index = 1; index < inputs.Count; index++) {
                        expression = $"{function}({expression}, {inputs[index]})";
                    }

                    return expression;
            }
        }

        static string MaxOf(List<string> terms) {
            string expression = terms[0];
            for (int index = 1; index < terms.Count; index++) {
                expression = $"max({expression}, {terms[index]})";
            }

            return expression;
        }

        internal static HashSet<string> AppliedOnAvatar(VRCAvatarDescriptor descriptor) {
            var result = AppliedBlendshapes(descriptor.faceTrackingParameterBehaviors);
            foreach (var behaviors in descriptor.GetComponentsInChildren<VAPParameterBehaviors>(true)) {
                result.UnionWith(AppliedBlendshapes(behaviors.parameterBehaviors));
            }

            return result;
        }

        internal static HashSet<string> AppliedBlendshapes(IEnumerable<VRCAvatarDescriptor.FaceTrackingParameterBehavior> behaviors) {
            var result = new HashSet<string>();
            if (behaviors != null) {
                foreach (var behavior in behaviors) {
                    if (behavior == null) {
                        continue;
                    }

                    var probe = JsonUtility.FromJson<TargetProbe>(JsonUtility.ToJson(behavior));
                    if (probe.targetMode == 2 && !string.IsNullOrEmpty(probe.targetBlendshapeName)) {
                        result.Add(probe.targetBlendshapeName);
                    }
                }
            }

            return result;
        }

        [System.Serializable]
        class TargetProbe {
            public int targetMode;
            public string targetBlendshapeName;
            public int combineMode;
            public string customExpression;
            public string[] inputTrackingKeyNames;
            public bool[] inputInverted;
        }

        [System.Serializable]
        class CorrectivePatch {
            public int targetMode = 2;   // Apply to Blendshape
            public string targetBlendshapeName;
            public string weightBlendSetName;
            public int combineMode = 4;   // Custom
            public string customExpression;
        }

        static IEnumerable<VRCAvatarDescriptor.FaceTrackingParameterBehavior> Correctives(
            VAPParameterBehaviors behaviors, Dictionary<string, string[]> sets, HashSet<string> shapes, HashSet<string> applied,
            Dictionary<string, List<(bool max, string expression)>> limits) {
            string set = behaviors.CorrectivesSet;
            if (string.IsNullOrEmpty(set)) {
                yield break;
            }
            if (!sets.TryGetValue(set, out var setNames)) {
                Debug.LogWarning(Log + $"{behaviors.name}: Auto Correctives: the avatar has no Blendshapes Set named \"{set}\"; skipped.", behaviors);
                yield break;
            }
            foreach (var (shape, expression) in FindCorrectives(setNames, shapes, limits)) {
                if (applied.Contains(shape)) {
                    continue;
                }

                if (behaviors.disabledCorrectives != null && behaviors.disabledCorrectives.Contains(shape)) {
                    continue;
                }

                applied.Add(shape);
                var behavior = new VRCAvatarDescriptor.FaceTrackingParameterBehavior();
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new CorrectivePatch {
                    targetBlendshapeName = shape,
                    weightBlendSetName = set,
                    customExpression = expression,
                }), behavior);
                yield return behavior;
            }
        }

        internal static VRCAvatarDescriptor.FaceTrackingParameterBehavior WithSharedSet(
            VRCAvatarDescriptor.FaceTrackingParameterBehavior behavior, VAPParameterBehaviors behaviors) {
            int mode = JsonUtility.FromJson<ModeProbe>(JsonUtility.ToJson(behavior)).targetMode;
            bool blendshapeMode = mode >= 2 && mode <= 4;
            if (blendshapeMode && !behaviors.perBehaviorSet && !string.IsNullOrEmpty(behaviors.blendshapesSet)) {
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new WeightPatch { weightBlendSetName = behaviors.blendshapesSet }), behavior);
            }

            return behavior;
        }

        internal static VRCAvatarDescriptor.FaceTrackingParameterBehavior Copy(VRCAvatarDescriptor.FaceTrackingParameterBehavior behavior) =>
            JsonUtility.FromJson<VRCAvatarDescriptor.FaceTrackingParameterBehavior>(JsonUtility.ToJson(behavior));

        internal static Dictionary<string, string[]> ReadSets(VRCAvatarDescriptor descriptor) {
            var result = new Dictionary<string, string[]>();
            using (var serializedObject = new SerializedObject(descriptor)) {
                var list = serializedObject.FindProperty("faceTrackingBlendshapesSetList");
                if (list != null) {
                    for (int index = 0; index < list.arraySize; index++) {
                        AddSet(result, list.GetArrayElementAtIndex(index));
                    }
                }
            }
            return result;
        }

        internal static void AddSet(Dictionary<string, string[]> sets, SerializedProperty set) {
            string name = set.FindPropertyRelative("setName")?.stringValue;
            var names = set.FindPropertyRelative("faceTrackingBlendshapeNames");
            if (string.IsNullOrEmpty(name) || names == null) {
                return;
            }

            var array = new string[names.arraySize];
            for (int index = 0; index < array.Length; index++) {
                array[index] = names.GetArrayElementAtIndex(index).stringValue;
            }

            sets[name] = array;
        }

        internal static List<string> BlendshapesFor(string[] setNames, int[] keys) {
            var result = new List<string>();
            foreach (int index in keys) {
                string shape = index < setNames.Length ? setNames[index] : null;
                if (!string.IsNullOrEmpty(shape) && !result.Contains(shape)) {
                    result.Add(shape);
                }
            }
            return result;
        }

        [System.Serializable]
        class TargetPatch {
            public int targetMode;
            public string outputParameterName = "";
            public string targetBlendSetName = "";
            public string targetBlendshapeName;
            public string weightBlendSetName;
        }

        static IEnumerable<VRCAvatarDescriptor.FaceTrackingParameterBehavior> Expand(
            VAPParameterBehaviors.TrackingKeyBehavior entry, Dictionary<string, string[]> sets, Object context, bool log = true) {
            if (entry == null || entry.behavior == null) {
                yield break;
            }

            string setName = context is VAPParameterBehaviors owner ? owner.SetFor(entry.blendshapesSet) : entry.blendshapesSet;
            var keys = TrackingKeyGroups.Resolve(entry.trackingKey);
            if (keys == null) {
                if (log) {
                    Debug.LogWarning(Log + $"Tracking Key behavior has an unknown tracking key \"{entry.trackingKey}\"; skipped.", context);
                }

                yield break;
            }
            if (!sets.TryGetValue(setName ?? "", out var setNames)) {
                if (log) {
                    Debug.LogWarning(Log + $"Tracking Key behavior {entry.trackingKey}: the avatar has no Blendshapes Set named \"{setName}\"; skipped.", context);
                }

                yield break;
            }
            var shapes = BlendshapesFor(setNames, keys);
            if (shapes.Count == 0 && log) {
                Debug.LogWarning(Log + $"Tracking Key behavior {entry.trackingKey}: \"{setName}\" has no blendshapes for these keys; skipped.", context);
            }

            var mode = entry.mode == VRCAvatarDescriptor.ParameterBehaviorTargetMode.LimitBlendshapeMin
                ? VRCAvatarDescriptor.ParameterBehaviorTargetMode.LimitBlendshapeMin
                : VRCAvatarDescriptor.ParameterBehaviorTargetMode.LimitBlendshapeMax;
            foreach (string shape in shapes) {
                var behavior = Copy(entry.behavior);
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new TargetPatch {
                    targetMode = (int)mode,
                    targetBlendshapeName = shape,
                    weightBlendSetName = setName,
                }), behavior);
                yield return behavior;
            }
        }
    }

#if VAP_NDMF
    public class ParameterBehaviorsPlugin : Plugin<ParameterBehaviorsPlugin> {
        public override string QualifiedName => "tech.azuki.vrc-prefabs.parameter-behaviors";
        public override string DisplayName => "VAP Parameter Behaviors";

        protected override void Configure() {
            InPhase(BuildPhase.Transforming)
                .AfterPlugin("tech.azuki.vrc-prefabs.face-tracking-debug")
                .AfterPlugin("tech.azuki.vrc-prefabs.blendshape-set-hook")
                .Run("Add face tracking parameter behaviors", context => ParameterBehaviorsBuild.Process(context.AvatarRootObject));
        }
    }
#endif
}
#endif
