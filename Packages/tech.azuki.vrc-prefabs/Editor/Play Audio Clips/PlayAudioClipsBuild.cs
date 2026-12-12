#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
#if VAP_NDMF
using nadena.dev.ndmf;
#endif
using Object = UnityEngine.Object;

#if VAP_NDMF
[assembly: ExportsPlugin(typeof(VAP.Editor.PlayAudioClipsPlugin))]
#endif

namespace VAP.Editor {
    internal static class PlayAudioClipsBuild {
        const string Log = "[VAP VRC Animator Play Audio Clips] ";
        const string TypeName = "VRCAnimatorPlayAudio";
        const string DriverTypeName = "VRCAvatarParameterDriver";

        internal struct Found {
            internal string key;
            internal string path;
            internal StateMachineBehaviour behaviour;
            internal StateMachineBehaviour[] siblings;
            internal int max;
        }

        internal static List<Found> Find(AnimatorController controller) {
            var result = new List<Found>();
            if (controller == null) {
                return result;
            }

            var layers = controller.layers;
            var seen = new HashSet<AnimatorStateMachine>();
            for (int length = 0; length < layers.Length; length++) {
                Walk(layers[length].stateMachine, length + "|", layers[length].name, result, seen);
            }

            return result;
        }

        static void Walk(AnimatorStateMachine machine, string prefix, string path, List<Found> result, HashSet<AnimatorStateMachine> seen) {
            if (machine == null || !seen.Add(machine)) {
                return;
            }

            Add(machine.behaviours, prefix, path, result);
            foreach (var child in machine.states) {
                if (child.state != null) {
                    Add(child.state.behaviours, prefix, path + "/" + child.state.name, result);
                }
            }

            foreach (var child in machine.stateMachines) {
                if (child.stateMachine != null) {
                    Walk(child.stateMachine, prefix, path + "/" + child.stateMachine.name, result, seen);
                }
            }
        }

        static void Add(StateMachineBehaviour[] behaviours, string prefix, string path, List<Found> result) {
            int count = 0;
            foreach (var behaviour in behaviours) {
                if (behaviour != null && behaviour.GetType().Name == TypeName) {
                    var found = new Found { key = prefix + path + "#" + count++, path = path, behaviour = behaviour, siblings = behaviours };
                    found.max = MaxClips(found);
                    result.Add(found);
                }
            }
        }

        internal static List<AudioClip> Clips(StateMachineBehaviour behaviour) {
            var list = new List<AudioClip>();
            using var serializedObject = new SerializedObject(behaviour);
            var clips = serializedObject.FindProperty("Clips");
            if (clips != null && clips.isArray) {
                for (int index = 0; index < clips.arraySize; index++) {
                    list.Add(clips.GetArrayElementAtIndex(index).objectReferenceValue as AudioClip);
                }
            }

            return list;
        }

        internal static string SourceName(StateMachineBehaviour behaviour) {
            using var serializedObject = new SerializedObject(behaviour);
            var source = serializedObject.FindProperty("Source")?.objectReferenceValue;
            if (source != null) {
                return source.name;
            }

            string path = serializedObject.FindProperty("SourcePath")?.stringValue;
            if (string.IsNullOrEmpty(path)) {
                return "No Audio Source";
            }

            int slash = path.LastIndexOf('/');
            return slash < 0 ? path : path.Substring(slash + 1);
        }

        static string ParameterName(StateMachineBehaviour behaviour) {
            using var serializedObject = new SerializedObject(behaviour);
            return serializedObject.FindProperty("ParameterName")?.stringValue;
        }

        static int MaxClips(Found found) {
            string parameter = ParameterName(found.behaviour);
            int max = int.MaxValue;
            if (string.IsNullOrEmpty(parameter)) {
                return max;
            }

            foreach (var sibling in found.siblings) {
                if (sibling == null || sibling.GetType().Name != DriverTypeName) {
                    continue;
                }

                using var serializedObject = new SerializedObject(sibling);
                var parameters = serializedObject.FindProperty("parameters");
                if (parameters == null || !parameters.isArray) {
                    continue;
                }

                for (int index = 0; index < parameters.arraySize; index++) {
                    var property = parameters.GetArrayElementAtIndex(index);
                    if (IsRangeCopy(property, parameter)) {
                        max = Math.Min(max, Math.Max(1, Mathf.RoundToInt(property.FindPropertyRelative("sourceMax").floatValue - property.FindPropertyRelative("sourceMin").floatValue)));
                    }
                }
            }
            return max;
        }

        static bool IsRangeCopy(SerializedProperty property, string parameter) =>
            property.FindPropertyRelative("type").intValue == 3   // Copy
            && property.FindPropertyRelative("name").stringValue == parameter
            && property.FindPropertyRelative("convertRange").boolValue;

        static void SetRange(StateMachineBehaviour driver, string parameter, int count) {
            using var serializedObject = new SerializedObject(driver);
            var parameters = serializedObject.FindProperty("parameters");
            if (parameters == null || !parameters.isArray) {
                return;
            }

            for (int index = 0; index < parameters.arraySize; index++) {
                var property = parameters.GetArrayElementAtIndex(index);
                if (!IsRangeCopy(property, parameter)) {
                    continue;
                }

                property.FindPropertyRelative("destMax").floatValue = property.FindPropertyRelative("destMin").floatValue + count;
            }
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetClips(StateMachineBehaviour behaviour, List<AudioClip> list) {
            using var serializedObject = new SerializedObject(behaviour);
            var clips = serializedObject.FindProperty("Clips");
            if (clips == null || !clips.isArray) {
                return;
            }

            clips.arraySize = list.Count;
            for (int index = 0; index < list.Count; index++) {
                clips.GetArrayElementAtIndex(index).objectReferenceValue = list[index];
            }

            serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void Process(GameObject avatarRoot, Action<Object> saveAsset) {
            var all = avatarRoot.GetComponentsInChildren<VAPPlayAudioClips>(true);
            foreach (var player in all) {
                if (player.controller == null) {
                    Debug.LogWarning(Log + $"{player.name}: no animator controller selected; skipped.", player);
                    continue;
                }
                if (!(player.controller is AnimatorController controller)) {
                    Debug.LogWarning(Log + $"{player.name}: \"{player.controller.name}\" isn't an Animator Controller; skipped.", player);
                    continue;
                }
                var copy = Apply(controller, player.entries, "", player, saveAsset);
                if (ExpressionsBuild.Replace(avatarRoot, controller, copy, player) == 0) {
                    Debug.LogWarning(Log + $"{player.name}: nothing on the avatar uses \"{controller.name}\", so its clips weren't changed.", player);
                }
            }
            foreach (var player in all) {
                Object.DestroyImmediate(player);
            }

            foreach (var fullController in avatarRoot.GetComponentsInChildren<VAPFullController>(true)) {
                ApplyFullController(fullController, saveAsset);
            }

            foreach (var expressions in avatarRoot.GetComponentsInChildren<VAPDescriptorExpressions>(true)) {
                if (expressions.Other() == null) {
                    ApplyDescriptor(expressions, saveAsset);
                }
            }
        }

        static void ApplyDescriptor(VAPDescriptorExpressions expressions, Action<Object> saveAsset) {
            if (expressions.audioClips.Count > 0) {
                ControllerCopy.SwapDescriptor(expressions.Descriptor, controller => Patched(controller, expressions.audioClips, expressions, saveAsset));
            }
        }

        static AnimatorController Patched(AnimatorController controller, List<VAPPlayAudioClips.Entry> entries, Component component, Action<Object> saveAsset) {
            string prefix = Prefix(controller);
            return entries.Any(entry => entry.key.StartsWith(prefix)) && Find(controller).Count > 0 ? Apply(controller, entries, prefix, component, saveAsset) : null;
        }

        internal static string Prefix(AnimatorController controller) {
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(controller, out string guid, out long _);
            return guid + "|";
        }

        static void ApplyFullController(VAPFullController fullController, Action<Object> saveAsset) {
            if (fullController.audioClips.Count > 0) {
                ControllerCopy.SwapFullController(fullController.wrapped, controller => Patched(controller, fullController.audioClips, fullController, saveAsset));
            }
        }

        static AnimatorController Apply(AnimatorController controller, List<VAPPlayAudioClips.Entry> entries, string prefix, Component component, Action<Object> saveAsset) {
            var map = new Dictionary<Object, Object>();
            var copy = ControllerCopy.Clone(controller, map);
            foreach (var found in Find(controller)) {
                var entry = entries.FirstOrDefault(candidate => candidate.key == prefix + found.key);
                if (entry == null || !map.TryGetValue(found.behaviour, out var target)) {
                    continue;
                }

                var clips = entry.clips.Take(found.max).ToList();
                if (clips.Count < entry.clips.Count) {
                    Debug.LogWarning(Log + $"{component.name}: {found.path} only has room for {clips.Count} clips; the rest were left out.", component);
                }

                SetClips((StateMachineBehaviour)target, clips);
                string parameter = ParameterName(found.behaviour);
                if (string.IsNullOrEmpty(parameter)) {
                    continue;
                }

                foreach (var sibling in found.siblings) {
                    if (sibling != null && sibling.GetType().Name == DriverTypeName && map.TryGetValue(sibling, out var driver)) {
                        SetRange((StateMachineBehaviour)driver, parameter, clips.Count);
                    }
                }
            }
            foreach (var asset in map.Values) {
                saveAsset?.Invoke(asset);
            }

            return copy;
        }
    }

#if VAP_NDMF
    public class PlayAudioClipsPlugin : Plugin<PlayAudioClipsPlugin> {
        public override string QualifiedName => "tech.azuki.vrc-prefabs.play-audio-clips";
        public override string DisplayName => "VAP VRC Animator Play Audio Clips";

        protected override void Configure() {
            InPhase(BuildPhase.Transforming)
                .BeforePlugin("nadena.dev.modular-avatar")
                .BeforePlugin("tech.azuki.vrc-prefabs.expressions")
                .Run("Apply Play Audio clips", context =>
                    PlayAudioClipsBuild.Process(context.AvatarRootObject, context.AssetSaver.SaveAsset));
        }
    }
#endif
}
#endif
