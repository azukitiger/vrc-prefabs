#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VAP.Editor {
    [InitializeOnLoad]
    internal static class WrappedToggles {
        internal static readonly HashSet<Component> Released = new HashSet<Component>();

        static WrappedToggles() {
            EditorSceneManager.sceneSaving += (scene, path) => SetAll(scene, false);
            EditorSceneManager.sceneSaved += scene => SetAll(scene, true);
            EditorSceneManager.sceneOpened += (scene, mode) => SetAll(scene, true);
            PrefabStage.prefabSaving += root => SetAll(root, false);
            PrefabStage.prefabSaved += root => SetAll(root, true);
            PrefabStage.prefabStageOpened += stage => SetAll(stage.prefabContentsRoot, true);
            PrefabUtility.prefabInstanceUpdated += root => SetAll(root, true);
            PrefabUtility.prefabInstanceReverting += Remember;
            PrefabUtility.prefabInstanceReverted += RestorePending;
            PrefabUtility.prefabInstanceApplying += Remember;
            PrefabUtility.prefabInstanceApplied += RestorePending;
            Selection.selectionChanged += () => {
                rebuilt.Clear();
                HideSelected();
            };
            EditorApplication.update += Check;
            EditorApplication.hierarchyChanged += HideSelected;
            Undo.undoRedoPerformed += HideSelected;
            EditorApplication.delayCall += () => {
                for (int index = 0; index < SceneManager.sceneCount; index++) {
                    SetAll(SceneManager.GetSceneAt(index), true);
                }

                var stage = PrefabStageUtility.GetCurrentPrefabStage();
                if (stage != null) {
                    SetAll(stage.prefabContentsRoot, true);
                }
            };
        }

        static void HideSelected() {
            foreach (var root in SelectedRoots()) {
                SetAll(root, true);
            }

            HideShownEditors();
        }

        static IEnumerable<GameObject> SelectedRoots() =>
            AnimationMode.InAnimationMode()
                ? Selection.gameObjects
                : Selection.gameObjects.Where(gameObject => gameObject != null && gameObject.scene.IsValid())
                    .Select(gameObject => PrefabUtility.GetOutermostPrefabInstanceRoot(gameObject) ?? gameObject)
                    .Distinct();

        static readonly Dictionary<int, int> rebuilt = new Dictionary<int, int>();
        const int MaxRebuilds = 3;
        static double nextCheck;
        static bool animating;

        static void Check() {
            if (EditorApplication.timeSinceStartup < nextCheck) {
                return;
            }

            nextCheck = EditorApplication.timeSinceStartup + 0.25;
            if (animating != AnimationMode.InAnimationMode()) {
                animating = !animating;
                foreach (var gameObject in Selection.gameObjects) {
                    SetAll(gameObject, true);
                }
            } else if (!animating) {
                foreach (var root in SelectedRoots()) {
                    SetAll(root, true);
                }
            }
            HideShownEditors();
        }

        internal static void HideShownEditors() {
            var tracker = ActiveEditorTracker.sharedTracker;
            foreach (var editor in tracker.activeEditors) {
                if (editor == null || !(editor.target is Component component) || component == null || Released.Contains(component) || !IsWrapped(component)) {
                    continue;
                }

                Set(component, true);
                int id = component.GetInstanceID();
                rebuilt.TryGetValue(id, out int count);
                if (count >= MaxRebuilds) {
                    continue;
                }

                rebuilt[id] = count + 1;
                EditorApplication.delayCall += tracker.ForceRebuild;
                return;
            }
        }

        static void SetAll(Scene scene, bool hidden) {
            if (!scene.IsValid() || !scene.isLoaded) {
                return;
            }

            foreach (var root in scene.GetRootGameObjects()) {
                SetAll(root, hidden);
            }
        }

        internal static void Hide(GameObject root) => SetAll(root, true);

        internal static void KeepHidden(IEnumerable<SerializedProperty> properties, System.Action action) {
            var roots = properties.Where(property => property != null)
                .Select(property => property.serializedObject.targetObject as Component)
                .Where(component => component != null)
                .Select(component => PrefabUtility.GetOutermostPrefabInstanceRoot(component) ?? component.gameObject)
                .Distinct()
                .ToList();
            var hidden = roots.SelectMany(HiddenWrapped).ToList();
            action();
            Restore(hidden);
        }

        static List<Component> pendingHidden = new List<Component>();

        static void Remember(GameObject root) => pendingHidden = root != null ? HiddenWrapped(root).ToList() : new List<Component>();

        static void RestorePending(GameObject root) {
            Restore(pendingHidden);
            pendingHidden = new List<Component>();
        }

        static IEnumerable<Component> HiddenWrapped(GameObject root) =>
            root.GetComponentsInChildren<MonoBehaviour>(true).OfType<IVRCFuryWrapper>()
                .Select(wrapper => wrapper.Wrapped)
                .Where(component => component != null && (component.hideFlags & HideFlags.HideInInspector) != 0);

        static void Restore(IEnumerable<Component> hidden) {
            foreach (var component in hidden) {
                if (component != null) {
                    component.hideFlags |= HideFlags.HideInInspector;
                }
            }
        }

        internal static void Rehide(Component owner) {
            if (owner == null) {
                return;
            }
            var top = PrefabUtility.GetOutermostPrefabInstanceRoot(owner);
            var root = top != null ? top : owner.gameObject;
            Hide(root);
            EditorApplication.delayCall += () => Hide(root);
        }

        static void SetAll(GameObject root, bool hidden) {
            if (root == null) {
                return;
            }

            if (hidden) {
                MergeDuplicates(root);
            }

            bool changed = false;
            foreach (var wrapper in root.GetComponentsInChildren<MonoBehaviour>(true).OfType<IVRCFuryWrapper>()) {
                changed |= Set(wrapper.Wrapped, hidden);
            }

            if (changed) {
                ActiveEditorTracker.sharedTracker.ForceRebuild();
            }
        }

        static void MergeDuplicates(GameObject root) {
            var extras = new List<(MonoBehaviour from, MonoBehaviour to)>();
            var groups = root.GetComponentsInChildren<MonoBehaviour>(true)
                .Where(behaviour => behaviour is IVRCFuryWrapper wrapper && wrapper.Wrapped != null)
                .GroupBy(behaviour => ((IVRCFuryWrapper)behaviour).Wrapped);
            foreach (var group in groups) {
                var list = group.ToList();
                if (list.Count < 2) {
                    continue;
                }

                var kept = list.FirstOrDefault(behaviour => !PrefabUtility.IsAddedComponentOverride(behaviour));
                if (kept == null) {
                    continue;
                }

                foreach (var behaviour in list) {
                    if (behaviour != kept && behaviour.GetType() == kept.GetType() && PrefabUtility.IsAddedComponentOverride(behaviour)) {
                        extras.Add((behaviour, kept));
                    }
                }
            }
            if (extras.Count == 0) {
                return;
            }

            EditorApplication.delayCall += () => {
                foreach (var (from, to) in extras) {
                    if (from != null && to != null) {
                        Merge(from, to);
                    }
                }
            };
        }

        static void Merge(MonoBehaviour from, MonoBehaviour to) {
            var source = new SerializedObject(from);
            var target = new SerializedObject(to);
            var property = source.GetIterator();
            for (bool enter = true; property.Next(enter); enter = false) {
                if (!property.name.StartsWith("m_") || property.name == "m_Enabled") {
                    target.CopyFromSerializedProperty(property);
                }
            }

            target.ApplyModifiedProperties();
            Undo.DestroyObjectImmediate(from);
            Debug.Log($"[VAP VRCFury Wrapper] Moved the overrides of the wrapper added on {to.name} into the one from its prefab.", to);
        }

        static bool IsWrapped(Component component) => component.GetComponents<MonoBehaviour>().OfType<IVRCFuryWrapper>().Any(wrapper => wrapper.Wrapped == component);

        internal static bool Set(Component component, bool hidden) {
            if (component == null) {
                return false;
            }

            if (hidden && component is Renderer && AnimationMode.InAnimationMode()) {
                if ((component.hideFlags & HideFlags.HideInInspector) == 0) {
                    return false;
                }

                component.hideFlags &= ~HideFlags.HideInInspector;
                InternalEditorUtility.SetIsInspectorExpanded(component, false);
                return true;
            }
            var flags = hidden ? component.hideFlags | HideFlags.HideInInspector : component.hideFlags & ~HideFlags.HideInInspector;
            if (flags == component.hideFlags) {
                return false;
            }

            component.hideFlags = flags;
            return true;
        }

        static System.Type WrapperFor(Component component) {
            if (VAPToggleEditor.IsWrappable(component)) {
                return typeof(VAPToggle);
            } else if (VRCFuryWrap.HasFeature(component, FullControllerSource.FeatureType)) {
                return typeof(VAPFullController);
            } else {
                return null;
            }
        }

        [MenuItem("CONTEXT/VRCFury/Wrap with VAP", true)]
        static bool ValidateWrap(MenuCommand command) =>
            command.context is Component component && WrapperFor(component) != null && !IsWrapped(component);

        [MenuItem("CONTEXT/VRCFury/Wrap with VAP")]
        static void Wrap(MenuCommand command) {
            var vrcFury = (Component)command.context;
            Undo.SetCurrentGroupName("Wrap with VAP");
            int group = Undo.GetCurrentGroup();
            var component = Undo.AddComponent(vrcFury.gameObject, WrapperFor(vrcFury));
            ((IVRCFuryWrapper)component).Wrapped = vrcFury;
            var components = vrcFury.GetComponents<Component>();
            int target = System.Array.IndexOf(components, vrcFury);
            for (int index = components.Length - 1; index > target; index--) {
                if (!ComponentUtility.MoveComponentUp(component)) {
                    break;
                }
            }

            EditorUtility.SetDirty(component);
            Set(vrcFury, true);
            Undo.CollapseUndoOperations(group);
            ActiveEditorTracker.sharedTracker.ForceRebuild();
        }

        internal static bool CanUnwrap(Object asset) =>
            asset is MonoBehaviour behaviour && behaviour is IVRCFuryWrapper wrapper && wrapper.Wrapped != null &&
            (!PrefabUtility.IsPartOfPrefabInstance(behaviour) || PrefabUtility.IsAddedComponentOverride(behaviour));

        [MenuItem("CONTEXT/VAPToggle/Unwrap", true)]
        static bool ValidateUnwrapToggle(MenuCommand command) => CanUnwrap(command.context);

        [MenuItem("CONTEXT/VAPToggle/Unwrap")]
        static void UnwrapToggle(MenuCommand command) {
            var toggle = (VAPToggle)command.context;
            Undo.SetCurrentGroupName("Unwrap VRCFury Toggle");
            int group = Undo.GetCurrentGroup();
            if (toggle.overrideDefault) {
                Undo.RecordObject(toggle.toggle, "Unwrap VRCFury Toggle");
                VRCFuryToggleDefaults.SetDefault(toggle.toggle, toggle.defaultOn, toggle.defaultValue, true);
            }
            VRCFuryToggleDefaults.WriteMenuPath(toggle, true);
            Release(toggle, toggle.toggle);
            Undo.CollapseUndoOperations(group);
        }

        [MenuItem("CONTEXT/VAPFullController/Unwrap", true)]
        static bool ValidateUnwrapFullController(MenuCommand command) => CanUnwrap(command.context);

        [MenuItem("CONTEXT/VAPFullController/Unwrap")]
        static void UnwrapFullController(MenuCommand command) {
            var fullController = (VAPFullController)command.context;
            bool hasChanges = fullController.defaultOverrides.Count > 0 || fullController.controlOverrides.Exists(controlOverride => controlOverride != null && !controlOverride.IsEmpty);
            if (hasChanges && !EditorUtility.DisplayDialog("Unwrap VRCFury Full Controller",
                    "The start values and removed menu items set on this component can't be kept, because they would have to change the menu and parameter files. Unwrap anyway?",
                    "Unwrap", "Cancel")) {
                return;
            }

            Undo.SetCurrentGroupName("Unwrap VRCFury Full Controller");
            int group = Undo.GetCurrentGroup();
            if (fullController.wrapped != null) {
                Undo.RecordObject(fullController.wrapped, "Unwrap VRCFury Full Controller");
            }

            FullControllerSource.WriteMenuPath(fullController, true);
            Release(fullController, fullController.wrapped);
            Undo.CollapseUndoOperations(group);
        }

        internal static void Release(MonoBehaviour wrapper, Component vrcFury) {
            Released.Add(vrcFury);
            Set(vrcFury, false);
            Undo.DestroyObjectImmediate(wrapper);
            ActiveEditorTracker.sharedTracker.ForceRebuild();
        }
    }
}
#endif
