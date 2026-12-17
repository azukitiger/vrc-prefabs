using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using Object = UnityEngine.Object;

namespace VAP.Editor {
    internal static class ControllerCopy {
        internal const string DirectWeight = "VAP/DirectWeight";

        internal static Vector3 Grid(int column, int row) => new Vector3(column * 250f, row * 80f, 0f);

        internal static GameObject LastChild(GameObject avatarRoot, string name) {
            var owner = new GameObject(name);
            owner.transform.SetParent(avatarRoot.transform, false);
            owner.transform.SetAsLastSibling();
            return owner;
        }

        internal static Component AddFullController(GameObject owner, Type vrcFuryType, Type feature, IEnumerable<string> globals,
            params (RuntimeAnimatorController controller, VRCAvatarDescriptor.AnimLayerType type)[] controllers) {
            var list = controllers.Where(item => item.controller != null).ToList();
            var names = globals.ToList();
            var vrcFury = owner.AddComponent(vrcFuryType);
            using var serializedObject = new SerializedObject(vrcFury);
            var content = VRCFuryWrap.AssignNewFeature(serializedObject, feature);
            VRCFuryWrap.WriteControllers(content, list);
            var globalParams = content.FindPropertyRelative("globalParams");
            globalParams.arraySize = names.Count;
            for (int index = 0; index < names.Count; index++) {
                globalParams.GetArrayElementAtIndex(index).stringValue = names[index];
            }
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
            return vrcFury;
        }

        internal static void RenameFullControllerAssets(Component vrcFury, IReadOnlyDictionary<string, string> names, Action<Object> saveAsset) {
            using var serializedObject = new SerializedObject(vrcFury);
            var content = VRCFuryWrap.Content(serializedObject);
            if (content == null) {
                return;
            }
            bool changed = false;
            var parameterEntries = content.FindPropertyRelative("prms");
            for (int index = 0; parameterEntries != null && index < parameterEntries.arraySize; index++) {
                var objRef = parameterEntries.GetArrayElementAtIndex(index).FindPropertyRelative("parameters.objRef");
                if (!(objRef?.objectReferenceValue is VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionParameters asset) || asset.parameters == null ||
                    !asset.parameters.Any(parameter => parameter != null && names.ContainsKey(parameter.name))) {
                    continue;
                }
                var copy = CopyKeepingName(asset);
                foreach (var parameter in copy.parameters.Where(expressionParameter => expressionParameter != null && names.ContainsKey(expressionParameter.name))) {
                    parameter.name = names[parameter.name];
                }
                saveAsset?.Invoke(copy);
                objRef.objectReferenceValue = copy;
                ClearId(parameterEntries.GetArrayElementAtIndex(index).FindPropertyRelative("parameters.id"));
                changed = true;
            }
            var menus = content.FindPropertyRelative("menus");
            var done = new Dictionary<VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu, VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu>();
            for (int index = 0; menus != null && index < menus.arraySize; index++) {
                var objRef = menus.GetArrayElementAtIndex(index).FindPropertyRelative("menu.objRef");
                if (!(objRef?.objectReferenceValue is VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu menu) || !Uses(menu, names, new HashSet<Object>())) {
                    continue;
                }
                objRef.objectReferenceValue = RenameMenu(menu, names, done, saveAsset);
                ClearId(menus.GetArrayElementAtIndex(index).FindPropertyRelative("menu.id"));
                changed = true;
            }
            if (changed) {
                serializedObject.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static void ClearId(SerializedProperty id) {
            if (id != null) {
                id.stringValue = "";
            }
        }

        static bool Uses(VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu menu, IReadOnlyDictionary<string, string> names, HashSet<Object> seen) {
            if (menu == null || !seen.Add(menu) || menu.controls == null) {
                return false;
            }
            return menu.controls.Any(control => control != null && (names.ContainsKey(control.parameter?.name ?? "") ||
                (control.subParameters ?? Array.Empty<VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control.Parameter>()).Any(parameter => names.ContainsKey(parameter?.name ?? "")) ||
                Uses(control.subMenu, names, seen)));
        }

        static VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu RenameMenu(VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu menu, IReadOnlyDictionary<string, string> names,
            Dictionary<VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu, VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu> done, Action<Object> saveAsset) {
            if (menu == null) {
                return null;
            }
            if (done.TryGetValue(menu, out var existing)) {
                return existing;
            }
            var copy = CopyKeepingName(menu);
            done[menu] = copy;
            foreach (var control in copy.controls.Where(menuControl => menuControl != null)) {
                if (control.parameter != null && names.TryGetValue(control.parameter.name ?? "", out string to)) {
                    control.parameter = new VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control.Parameter { name = to };
                }
                if (control.subParameters != null) {
                    control.subParameters = control.subParameters.Select(parameter => parameter != null && names.TryGetValue(parameter.name ?? "", out string sub)
                        ? new VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control.Parameter { name = sub } : parameter).ToArray();
                }
                control.subMenu = RenameMenu(control.subMenu, names, done, saveAsset);
            }
            saveAsset?.Invoke(copy);
            return copy;
        }

        internal static void AddGlobals(Component vrcFury, IEnumerable<string> names) {
            using var serializedObject = new SerializedObject(vrcFury);
            var globals = serializedObject.FindProperty("content.globalParams");
            if (globals == null || !globals.isArray) {
                return;
            }

            var existing = new HashSet<string>();
            for (int index = 0; index < globals.arraySize; index++) {
                existing.Add(globals.GetArrayElementAtIndex(index).stringValue);
            }

            if (existing.Contains("*")) {
                return;
            }

            foreach (string name in names.Where(existing.Add)) {
                globals.GetArrayElementAtIndex(globals.arraySize++).stringValue = name;
            }

            serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static HashSet<AnimationClip> Clips(AnimatorController controller) {
            var clips = new HashSet<AnimationClip>();
            var seen = new HashSet<Object>();
            if (controller != null) {
                foreach (var layer in controller.layers) {
                    Walk(layer.stateMachine, clips, seen);
                }
            }

            return clips;
        }

        internal static HashSet<AnimationClip> Clips(AnimatorStateMachine machine) {
            var clips = new HashSet<AnimationClip>();
            Walk(machine, clips, new HashSet<Object>());
            return clips;
        }

        static void Walk(AnimatorStateMachine machine, HashSet<AnimationClip> clips, HashSet<Object> seen) {
            if (machine == null || !seen.Add(machine)) {
                return;
            }

            foreach (var child in machine.states) {
                if (child.state != null) {
                    Walk(child.state.motion, clips, seen);
                }
            }

            foreach (var child in machine.stateMachines) {
                Walk(child.stateMachine, clips, seen);
            }
        }

        static void Walk(Motion motion, HashSet<AnimationClip> clips, HashSet<Object> seen) {
            if (motion is AnimationClip clip) {
                clips.Add(clip);
            } else if (motion is BlendTree tree && seen.Add(tree)) {
                foreach (var child in tree.children) {
                    Walk(child.motion, clips, seen);
                }
            }
        }

        internal static void SwapMotions(Object asset, Func<Motion, Motion> swap) {
            if (asset is AnimatorState state) {
                state.motion = swap(state.motion);
            } else if (asset is BlendTree tree) {
                tree.children = tree.children.Select(child => {
                    child.motion = swap(child.motion);
                    return child;
                }).ToArray();
            }
        }
        internal static IEnumerable<AnimatorController> FullControllers(Component vrcFury) => FullControllerReferences(vrcFury).OfType<AnimatorController>();

        internal static IEnumerable<Object> FullControllerReferences(Component vrcFury) {
            if (vrcFury == null) {
                yield break;
            }

            using var serializedObject = new SerializedObject(vrcFury);
            var controllers = serializedObject.FindProperty("content.controllers");
            for (int index = 0; index < (controllers?.arraySize ?? 0); index++) {
                yield return controllers.GetArrayElementAtIndex(index).FindPropertyRelative("controller.objRef")?.objectReferenceValue;
            }
        }

        internal static IEnumerable<AnimatorController> DescriptorControllers(VRCAvatarDescriptor descriptor) {
            if (descriptor == null) {
                return Enumerable.Empty<AnimatorController>();
            }

            return (descriptor.baseAnimationLayers ?? Array.Empty<VRCAvatarDescriptor.CustomAnimLayer>())
                .Concat(descriptor.specialAnimationLayers ?? Array.Empty<VRCAvatarDescriptor.CustomAnimLayer>())
                .Where(layer => !layer.isDefault)
                .Select(layer => layer.animatorController as AnimatorController)
                .Where(controller => controller != null)
                .Distinct();
        }

        internal static void SwapFullController(Component vrcFury, Func<AnimatorController, AnimatorController> swap) {
            if (vrcFury == null) {
                return;
            }

            using var serializedObject = new SerializedObject(vrcFury);
            var controllers = serializedObject.FindProperty("content.controllers");
            if (controllers == null || !controllers.isArray) {
                return;
            }

            bool changed = false;
            for (int index = 0; index < controllers.arraySize; index++) {
                var wrapper = controllers.GetArrayElementAtIndex(index).FindPropertyRelative("controller");
                var objRef = wrapper?.FindPropertyRelative("objRef");
                if (!(objRef?.objectReferenceValue is AnimatorController controller) || !(swap(controller) is AnimatorController copy)) {
                    continue;
                }

                objRef.objectReferenceValue = copy;
                var id = wrapper.FindPropertyRelative("id");
                if (id != null) {
                    id.stringValue = "";
                }

                changed = true;
            }
            if (changed) {
                serializedObject.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        internal static void SwapDescriptor(VRCAvatarDescriptor descriptor, Func<AnimatorController, AnimatorController> swap) {
            if (descriptor == null) {
                return;
            }

            var copies = new Dictionary<AnimatorController, AnimatorController>();
            VRCAvatarDescriptor.CustomAnimLayer[] Patch(VRCAvatarDescriptor.CustomAnimLayer[] layers) {
                if (layers == null) {
                    return null;
                }

                for (int index = 0; index < layers.Length; index++) {
                    if (layers[index].isDefault || !(layers[index].animatorController is AnimatorController controller)) {
                        continue;
                    }

                    if (!copies.TryGetValue(controller, out var copy)) {
                        copies[controller] = copy = swap(controller);
                    }

                    if (copy != null) {
                        layers[index].animatorController = copy;
                    }
                }
                return layers;
            }
            descriptor.baseAnimationLayers = Patch(descriptor.baseAnimationLayers);
            descriptor.specialAnimationLayers = Patch(descriptor.specialAnimationLayers);
        }

        internal static AnimatorController Rename(AnimatorController source, IReadOnlyDictionary<string, string> names, Action<Object> saveAsset) {
            if (source == null || names.Count == 0 || !source.parameters.Any(parameter => names.ContainsKey(parameter.name))) {
                return null;
            }

            var map = new Dictionary<Object, Object>();
            var copy = Clone(source, map);
            var parameters = copy.parameters;
            foreach (var parameter in parameters) {
                if (names.TryGetValue(parameter.name, out string to)) {
                    parameter.name = to;
                }
            }

            copy.parameters = parameters.GroupBy(parameter => parameter.name).Select(group => group.First()).ToArray();
            foreach (var asset in map.Values.ToList()) {
                if (asset is AnimatorController) {
                    continue;
                }

                RenameStrings(asset, names);
                SwapMotions(asset, motion => RenameClip(motion, names, map));
            }
            foreach (var asset in map.Values) {
                saveAsset?.Invoke(asset);
            }

            return copy;
        }

        static readonly HashSet<string> KeepStrings = new HashSet<string> { "m_Name", "m_Tag" };

        static void RenameStrings(Object asset, IReadOnlyDictionary<string, string> names) {
            using var serializedObject = new SerializedObject(asset);
            var iterator = serializedObject.GetIterator();
            bool changed = false;
            bool enter = true;
            while (iterator.Next(enter)) {
                enter = iterator.propertyType != SerializedPropertyType.String;
                if (!enter && !KeepStrings.Contains(iterator.name) && names.TryGetValue(iterator.stringValue, out string to)) {
                    iterator.stringValue = to;
                    changed = true;
                }
            }
            if (changed) {
                serializedObject.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static Motion RenameClip(Motion motion, IReadOnlyDictionary<string, string> names, Dictionary<Object, Object> map) {
            if (!(motion is AnimationClip clip)) {
                return motion;
            }

            if (map.TryGetValue(clip, out var done)) {
                return (Motion)done;
            }

            var bindings = AnimationUtility.GetCurveBindings(clip)
                .Where(binding => binding.type == typeof(Animator) && binding.path == "" && names.ContainsKey(binding.propertyName)).ToList();
            if (bindings.Count == 0) {
                return clip;
            }

            var copy = CopyKeepingName(clip);
            foreach (var binding in bindings) {
                var curve = AnimationUtility.GetEditorCurve(copy, binding);
                AnimationUtility.SetEditorCurve(copy, binding, null);
                AnimationUtility.SetEditorCurve(copy, EditorCurveBinding.FloatCurve("", typeof(Animator), names[binding.propertyName]), curve);
            }
            map[clip] = copy;
            return copy;
        }

        internal static AnimatorController Clone(AnimatorController source, Dictionary<Object, Object> map) {
            var copy = CopyInto(source, map);
            var layers = copy.layers;
            foreach (var layer in layers) {
                layer.stateMachine = CloneMachine(layer.stateMachine, map);
            }

            copy.layers = layers;

            foreach (var pair in map.ToList()) {
                if (pair.Value is AnimatorState state) {
                    state.transitions = ((AnimatorState)pair.Key).transitions.Select(transition => CloneTransition(transition, map)).ToArray();
                } else if (pair.Value is AnimatorStateMachine machine) {
                    var original = (AnimatorStateMachine)pair.Key;
                    machine.defaultState = Mapped(original.defaultState, map);
                    machine.entryTransitions = original.entryTransitions.Select(transition => CloneTransition(transition, map)).ToArray();
                    machine.anyStateTransitions = original.anyStateTransitions.Select(transition => CloneTransition(transition, map)).ToArray();
                    foreach (var child in original.stateMachines) {
                        if (child.stateMachine != null) {
                            machine.SetStateMachineTransitions(Mapped(child.stateMachine, map),
                                original.GetStateMachineTransitions(child.stateMachine).Select(transition => CloneTransition(transition, map)).ToArray());
                        }
                    }
                }
            }
            return copy;
        }

        static AnimatorStateMachine CloneMachine(AnimatorStateMachine source, Dictionary<Object, Object> map) {
            if (source == null) {
                return null;
            }

            if (map.TryGetValue(source, out var done)) {
                return (AnimatorStateMachine)done;
            }

            var copy = CopyInto(source, map);
            copy.states = source.states.Select(child => new ChildAnimatorState { position = child.position, state = CloneState(child.state, map) }).ToArray();
            copy.stateMachines = source.stateMachines.Select(child => new ChildAnimatorStateMachine { position = child.position, stateMachine = CloneMachine(child.stateMachine, map) }).ToArray();
            copy.behaviours = CloneBehaviours(source.behaviours, map);
            return copy;
        }

        static AnimatorState CloneState(AnimatorState source, Dictionary<Object, Object> map) {
            if (source == null) {
                return null;
            }

            if (map.TryGetValue(source, out var done)) {
                return (AnimatorState)done;
            }

            var copy = CopyInto(source, map);
            copy.motion = CloneTree(source.motion, map);
            copy.behaviours = CloneBehaviours(source.behaviours, map);
            return copy;
        }

        static Motion CloneTree(Motion motion, Dictionary<Object, Object> map) {
            if (!(motion is BlendTree source)) {
                return motion;
            }

            if (map.TryGetValue(source, out var done)) {
                return (Motion)done;
            }

            var copy = CopyInto(source, map);
            copy.children = source.children.Select(child => {
                child.motion = CloneTree(child.motion, map);
                return child;
            }).ToArray();
            return copy;
        }

        static StateMachineBehaviour[] CloneBehaviours(StateMachineBehaviour[] source, Dictionary<Object, Object> map) {
            return source.Where(behaviour => behaviour != null).Select(behaviour => CopyInto(behaviour, map)).ToArray();
        }

        static T CloneTransition<T>(T source, Dictionary<Object, Object> map) where T : AnimatorTransitionBase {
            var copy = CopyInto(source, map);
            if (source.destinationState != null) {
                copy.destinationState = Mapped(source.destinationState, map);
            }

            if (source.destinationStateMachine != null) {
                copy.destinationStateMachine = Mapped(source.destinationStateMachine, map);
            }

            return copy;
        }

        internal static T AddHidden<T>(List<Object> made, T item) where T : Object {
            item.hideFlags = HideFlags.HideInHierarchy;
            made.Add(item);
            return item;
        }

        internal static T CopyKeepingName<T>(T source) where T : Object {
            var copy = Object.Instantiate(source);
            copy.name = source.name;
            return copy;
        }

        static T CopyInto<T>(T source, Dictionary<Object, Object> map) where T : Object {
            var copy = source is AnimatorStateMachine || source is AnimatorState || source is BlendTree ? CopySerialized(source) : CopyKeepingName(source);
            map[source] = copy;
            return copy;
        }

        static T CopySerialized<T>(T source) where T : Object {
            var copy = (T)Activator.CreateInstance(source.GetType());
            EditorUtility.CopySerialized(source, copy);
            copy.name = source.name;
            return copy;
        }

        static T Mapped<T>(T source, Dictionary<Object, Object> map) where T : Object {
            if (source == null) {
                return null;
            }

            return map.TryGetValue(source, out var copy) ? (T)copy : source;
        }
    }
}
