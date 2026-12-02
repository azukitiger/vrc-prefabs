#if UNITY_EDITOR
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

        internal static Component AddFullController(GameObject owner, Type vfType, Type feature, IEnumerable<string> globals,
            params (RuntimeAnimatorController controller, VRCAvatarDescriptor.AnimLayerType type)[] controllers) {
            var list = controllers.Where(x => x.controller != null).ToList();
            var names = globals.ToList();
            var vf = owner.AddComponent(vfType);
            using var so = new SerializedObject(vf);
            so.FindProperty("content").managedReferenceValue = Activator.CreateInstance(feature, true);
            so.ApplyModifiedPropertiesWithoutUndo();
            so.Update();
            var content = so.FindProperty("content");
            var array = content.FindPropertyRelative("controllers");
            array.arraySize = list.Count;
            for (int i = 0; i < list.Count; i++) {
                var entry = array.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("controller.objRef").objectReferenceValue = list[i].controller;
                entry.FindPropertyRelative("type").intValue = (int)list[i].type;
            }
            var globalParams = content.FindPropertyRelative("globalParams");
            globalParams.arraySize = names.Count;
            for (int i = 0; i < names.Count; i++) {
                globalParams.GetArrayElementAtIndex(i).stringValue = names[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return vf;
        }

        internal static void RenameFullControllerAssets(Component vf, IReadOnlyDictionary<string, string> names, Action<Object> saveAsset) {
            using var so = new SerializedObject(vf);
            var content = so.FindProperty("content");
            if (content == null) {
                return;
            }
            bool changed = false;
            var prms = content.FindPropertyRelative("prms");
            for (int i = 0; prms != null && i < prms.arraySize; i++) {
                var objRef = prms.GetArrayElementAtIndex(i).FindPropertyRelative("parameters.objRef");
                if (!(objRef?.objectReferenceValue is VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionParameters asset) || asset.parameters == null ||
                    !asset.parameters.Any(p => p != null && names.ContainsKey(p.name))) {
                    continue;
                }
                var copy = Object.Instantiate(asset);
                copy.name = asset.name;
                foreach (var p in copy.parameters.Where(p => p != null && names.ContainsKey(p.name))) {
                    p.name = names[p.name];
                }
                saveAsset?.Invoke(copy);
                objRef.objectReferenceValue = copy;
                ClearId(prms.GetArrayElementAtIndex(i).FindPropertyRelative("parameters.id"));
                changed = true;
            }
            var menus = content.FindPropertyRelative("menus");
            var done = new Dictionary<VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu, VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu>();
            for (int i = 0; menus != null && i < menus.arraySize; i++) {
                var objRef = menus.GetArrayElementAtIndex(i).FindPropertyRelative("menu.objRef");
                if (!(objRef?.objectReferenceValue is VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu menu) || !Uses(menu, names, new HashSet<Object>())) {
                    continue;
                }
                objRef.objectReferenceValue = RenameMenu(menu, names, done, saveAsset);
                ClearId(menus.GetArrayElementAtIndex(i).FindPropertyRelative("menu.id"));
                changed = true;
            }
            if (changed) {
                so.ApplyModifiedPropertiesWithoutUndo();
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
            return menu.controls.Any(c => c != null && (names.ContainsKey(c.parameter?.name ?? "") ||
                (c.subParameters ?? Array.Empty<VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control.Parameter>()).Any(p => names.ContainsKey(p?.name ?? "")) ||
                Uses(c.subMenu, names, seen)));
        }

        static VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu RenameMenu(VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu menu, IReadOnlyDictionary<string, string> names,
            Dictionary<VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu, VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu> done, Action<Object> saveAsset) {
            if (menu == null) {
                return null;
            }
            if (done.TryGetValue(menu, out var existing)) {
                return existing;
            }
            var copy = Object.Instantiate(menu);
            copy.name = menu.name;
            done[menu] = copy;
            foreach (var c in copy.controls.Where(c => c != null)) {
                if (c.parameter != null && names.TryGetValue(c.parameter.name ?? "", out string to)) {
                    c.parameter = new VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control.Parameter { name = to };
                }
                if (c.subParameters != null) {
                    c.subParameters = c.subParameters.Select(p => p != null && names.TryGetValue(p.name ?? "", out string sub)
                        ? new VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control.Parameter { name = sub } : p).ToArray();
                }
                c.subMenu = RenameMenu(c.subMenu, names, done, saveAsset);
            }
            saveAsset?.Invoke(copy);
            return copy;
        }

        internal static void AddGlobals(Component vf, IEnumerable<string> names) {
            using var so = new SerializedObject(vf);
            var globals = so.FindProperty("content.globalParams");
            if (globals == null || !globals.isArray) {
                return;
            }

            var existing = new HashSet<string>();
            for (int i = 0; i < globals.arraySize; i++) {
                existing.Add(globals.GetArrayElementAtIndex(i).stringValue);
            }

            if (existing.Contains("*")) {
                return;
            }

            foreach (string name in names.Where(existing.Add)) {
                globals.GetArrayElementAtIndex(globals.arraySize++).stringValue = name;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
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

        internal static void SwapMotions(Object o, Func<Motion, Motion> swap) {
            if (o is AnimatorState state) {
                state.motion = swap(state.motion);
            } else if (o is BlendTree tree) {
                tree.children = tree.children.Select(c => {
                    c.motion = swap(c.motion);
                    return c;
                }).ToArray();
            }
        }
        internal static IEnumerable<AnimatorController> FullControllers(Component vf) {
            if (vf == null) {
                yield break;
            }

            using var so = new SerializedObject(vf);
            var controllers = so.FindProperty("content.controllers");
            for (int i = 0; i < (controllers?.arraySize ?? 0); i++) {
                if (controllers.GetArrayElementAtIndex(i).FindPropertyRelative("controller.objRef")?.objectReferenceValue is AnimatorController c) {
                    yield return c;
                }
            }
        }

        internal static IEnumerable<AnimatorController> DescriptorControllers(VRCAvatarDescriptor descriptor) {
            if (descriptor == null) {
                return Enumerable.Empty<AnimatorController>();
            }

            return (descriptor.baseAnimationLayers ?? Array.Empty<VRCAvatarDescriptor.CustomAnimLayer>())
                .Concat(descriptor.specialAnimationLayers ?? Array.Empty<VRCAvatarDescriptor.CustomAnimLayer>())
                .Where(l => !l.isDefault)
                .Select(l => l.animatorController as AnimatorController)
                .Where(c => c != null)
                .Distinct();
        }

        internal static void SwapFullController(Component vf, Func<AnimatorController, AnimatorController> swap) {
            if (vf == null) {
                return;
            }

            using var so = new SerializedObject(vf);
            var controllers = so.FindProperty("content.controllers");
            if (controllers == null || !controllers.isArray) {
                return;
            }

            bool changed = false;
            for (int i = 0; i < controllers.arraySize; i++) {
                var wrapper = controllers.GetArrayElementAtIndex(i).FindPropertyRelative("controller");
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
                so.ApplyModifiedPropertiesWithoutUndo();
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

                for (int i = 0; i < layers.Length; i++) {
                    if (layers[i].isDefault || !(layers[i].animatorController is AnimatorController controller)) {
                        continue;
                    }

                    if (!copies.TryGetValue(controller, out var copy)) {
                        copies[controller] = copy = swap(controller);
                    }

                    if (copy != null) {
                        layers[i].animatorController = copy;
                    }
                }
                return layers;
            }
            descriptor.baseAnimationLayers = Patch(descriptor.baseAnimationLayers);
            descriptor.specialAnimationLayers = Patch(descriptor.specialAnimationLayers);
        }

        internal static AnimatorController Rename(AnimatorController source, IReadOnlyDictionary<string, string> names, Action<Object> saveAsset) {
            if (source == null || names.Count == 0 || !source.parameters.Any(p => names.ContainsKey(p.name))) {
                return null;
            }

            var map = new Dictionary<Object, Object>();
            var copy = Clone(source, map);
            var parameters = copy.parameters;
            foreach (var p in parameters) {
                if (names.TryGetValue(p.name, out string to)) {
                    p.name = to;
                }
            }

            copy.parameters = parameters.GroupBy(p => p.name).Select(g => g.First()).ToArray();
            foreach (var o in map.Values.ToList()) {
                if (o is AnimatorController) {
                    continue;
                }

                RenameStrings(o, names);
                SwapMotions(o, m => RenameClip(m, names, map));
            }
            foreach (var o in map.Values) {
                saveAsset?.Invoke(o);
            }

            return copy;
        }

        static readonly HashSet<string> KeepStrings = new HashSet<string> { "m_Name", "m_Tag" };

        static void RenameStrings(Object o, IReadOnlyDictionary<string, string> names) {
            using var so = new SerializedObject(o);
            var it = so.GetIterator();
            bool changed = false;
            bool enter = true;
            while (it.Next(enter)) {
                enter = it.propertyType != SerializedPropertyType.String;
                if (!enter && !KeepStrings.Contains(it.name) && names.TryGetValue(it.stringValue, out string to)) {
                    it.stringValue = to;
                    changed = true;
                }
            }
            if (changed) {
                so.ApplyModifiedPropertiesWithoutUndo();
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
                .Where(b => b.type == typeof(Animator) && b.path == "" && names.ContainsKey(b.propertyName)).ToList();
            if (bindings.Count == 0) {
                return clip;
            }

            var copy = Object.Instantiate(clip);
            copy.name = clip.name;
            foreach (var b in bindings) {
                var curve = AnimationUtility.GetEditorCurve(copy, b);
                AnimationUtility.SetEditorCurve(copy, b, null);
                AnimationUtility.SetEditorCurve(copy, EditorCurveBinding.FloatCurve("", typeof(Animator), names[b.propertyName]), curve);
            }
            map[clip] = copy;
            return copy;
        }

        internal static AnimatorController Clone(AnimatorController source, Dictionary<Object, Object> map) {
            var copy = Object.Instantiate(source);
            copy.name = source.name;
            map[source] = copy;
            var layers = copy.layers;
            foreach (var layer in layers) {
                layer.stateMachine = CloneMachine(layer.stateMachine, map);
            }

            copy.layers = layers;

            foreach (var pair in map.ToList()) {
                if (pair.Value is AnimatorState state) {
                    state.transitions = ((AnimatorState)pair.Key).transitions.Select(t => CloneTransition(t, map)).ToArray();
                } else if (pair.Value is AnimatorStateMachine machine) {
                    var original = (AnimatorStateMachine)pair.Key;
                    machine.defaultState = Mapped(original.defaultState, map);
                    machine.entryTransitions = original.entryTransitions.Select(t => CloneTransition(t, map)).ToArray();
                    machine.anyStateTransitions = original.anyStateTransitions.Select(t => CloneTransition(t, map)).ToArray();
                    foreach (var child in original.stateMachines) {
                        if (child.stateMachine != null) {
                            machine.SetStateMachineTransitions(Mapped(child.stateMachine, map),
                                original.GetStateMachineTransitions(child.stateMachine).Select(t => CloneTransition(t, map)).ToArray());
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

            var copy = Object.Instantiate(source);
            copy.name = source.name;
            map[source] = copy;
            copy.states = source.states.Select(s => new ChildAnimatorState { position = s.position, state = CloneState(s.state, map) }).ToArray();
            copy.stateMachines = source.stateMachines.Select(s => new ChildAnimatorStateMachine { position = s.position, stateMachine = CloneMachine(s.stateMachine, map) }).ToArray();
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

            var copy = Object.Instantiate(source);
            copy.name = source.name;
            map[source] = copy;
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

            var copy = Object.Instantiate(source);
            copy.name = source.name;
            map[source] = copy;
            copy.children = source.children.Select(c => {
                c.motion = CloneTree(c.motion, map);
                return c;
            }).ToArray();
            return copy;
        }

        static StateMachineBehaviour[] CloneBehaviours(StateMachineBehaviour[] source, Dictionary<Object, Object> map) {
            return source.Where(b => b != null).Select(b => {
                var copy = Object.Instantiate(b);
                copy.name = b.name;
                map[b] = copy;
                return copy;
            }).ToArray();
        }

        static T CloneTransition<T>(T source, Dictionary<Object, Object> map) where T : AnimatorTransitionBase {
            var copy = Object.Instantiate(source);
            copy.name = source.name;
            map[source] = copy;
            if (source.destinationState != null) {
                copy.destinationState = Mapped(source.destinationState, map);
            }

            if (source.destinationStateMachine != null) {
                copy.destinationStateMachine = Mapped(source.destinationStateMachine, map);
            }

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
#endif
