#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;
using Object = UnityEngine.Object;

namespace VAP.Editor {
    internal static class VRCFuryWrap {
        internal const string VRCFuryType = "VF.Model.VRCFury";

        internal static Type FindType(string fullName) =>
            AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType(fullName, false)).FirstOrDefault(type => type != null);

        internal static SerializedProperty Content(SerializedObject serializedObject) => serializedObject.FindProperty("content");

        internal static bool IsFeature(SerializedProperty content, string featureType) =>
            content != null && content.propertyType == SerializedPropertyType.ManagedReference && content.managedReferenceFullTypename.EndsWith(featureType);

        internal static bool HasFeature(Component component, string featureType) {
            if (component == null || component.GetType().FullName != VRCFuryType) {
                return false;
            }

            using var serializedObject = new SerializedObject(component);
            return IsFeature(Content(serializedObject), featureType);
        }

        internal static SerializedProperty AssignNewFeature(SerializedObject serializedObject, Type feature) {
            Content(serializedObject).managedReferenceValue = Activator.CreateInstance(feature, true);
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
            serializedObject.Update();
            return Content(serializedObject);
        }

        internal static void WriteControllers(SerializedProperty content, IList<(RuntimeAnimatorController controller, VRCAvatarDescriptor.AnimLayerType type)> controllers) {
            var array = content.FindPropertyRelative("controllers");
            array.arraySize = controllers.Count;
            for (int index = 0; index < controllers.Count; index++) {
                var entry = array.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("controller.objRef").objectReferenceValue = controllers[index].controller;
                entry.FindPropertyRelative("type").intValue = (int)controllers[index].type;
            }
        }

        internal static Component Ensure(MonoBehaviour owner, string featureType) {
            var wrapper = (IVRCFuryWrapper)owner;
            var current = wrapper.Wrapped;
            if (current != null && current.gameObject == owner.gameObject && HasFeature(current, featureType)) {
                Hide(current);
                return current;
            }
            if (PrefabUtility.IsPartOfPrefabInstance(owner) || EditorUtility.IsPersistent(owner)) {
                return null;
            }

            var vrcFuryType = FindType(VRCFuryType);
            var feature = FindType(featureType);
            if (vrcFuryType == null || feature == null) {
                return null;
            }

            var created = Undo.AddComponent(owner.gameObject, vrcFuryType);
            if (current != null && HasFeature(current, featureType)) {
                EditorUtility.CopySerialized(current, created);
            } else {
                using var serializedObject = new SerializedObject(created);
                AssignNewFeature(serializedObject, feature);
            }
            Hide(created);
            Undo.RecordObject(owner, "Add VRCFury Component");
            wrapper.Wrapped = created;
            EditorUtility.SetDirty(owner);
            return created;
        }

        static void Hide(Component component) {
            if (WrappedToggles.Set(component, true)) {
                EditorApplication.delayCall += () => ActiveEditorTracker.sharedTracker.ForceRebuild();
            }
        }

        internal static void ScheduleRemoval(Object owner, Component wrapped) {
            if (wrapped == null) {
                return;
            }

            int group = Undo.GetCurrentGroup();
            EditorApplication.delayCall += () => {
                if (owner != null || wrapped == null || EditorApplication.isPlayingOrWillChangePlaymode) {
                    return;
                }

                if (WrappedToggles.Released.Remove(wrapped) ||
                    (PrefabUtility.IsPartOfPrefabInstance(wrapped) && !PrefabUtility.IsAddedComponentOverride(wrapped))) {
                    WrappedToggles.Set(wrapped, false);
                    ActiveEditorTracker.sharedTracker.ForceRebuild();
                    return;
                }
                Undo.DestroyObjectImmediate(wrapped);
                Undo.CollapseUndoOperations(group);
            };
        }

        internal static VisualElement MissingMessage(string what) =>
            new HelpBox(FindType(VRCFuryType) == null ? "VRCFury is not installed." : $"The wrapped {what} is missing. Open the prefab to fix it.", HelpBoxMessageType.Error);

        internal static readonly Color OverrideColor = new Color(1f / 255f, 153f / 255f, 235f / 255f, 0.75f);

        internal static bool Changed(SerializedProperty property) => property != null && property.prefabOverride;

        internal static bool ContentChanged(Component wrapped) {
            if (wrapped == null || !PrefabUtility.IsPartOfPrefabInstance(wrapped)) {
                return false;
            }

            using var serializedObject = new SerializedObject(wrapped);
            return Changed(Content(serializedObject));
        }
    }

    internal class WrappedEditor {
        readonly string featureType, title, key;
        WrappedSection section;

        internal MonoBehaviour Owner { get; private set; }
        internal Component Wrapped { get; private set; }

        internal WrappedEditor(string featureType, string title, string key) {
            this.featureType = featureType;
            this.title = title;
            this.key = key;
        }

        internal void Enable(UnityEditor.Editor editor) {
            Owner = editor.target as MonoBehaviour;
            if (Owner == null || editor.targets.Length > 1) {
                return;
            }

            Wrapped = VRCFuryWrap.Ensure(Owner, featureType);
            WrappedToggles.HideShownEditors();
        }

        internal void Disable() {
            VRCFuryWrap.ScheduleRemoval(Owner, Wrapped);
        }

        internal VisualElement Build(UnityEditor.Editor editor, VisualElement top, Func<(string left, string right, bool changed)> summary, VisualElement extra = null, bool sectionFirst = false, string description = null) {
            var root = new VisualElement();
            if (editor.targets.Length > 1) {
                root.Add(new HelpBox("Editing several of these at once isn't supported.", HelpBoxMessageType.Info));
            } else if (Wrapped == null) {
                root.Add(VRCFuryWrap.MissingMessage(title));
            } else {
                section = new WrappedSection(Wrapped, key, summary, description);
                if (sectionFirst) {
                    root.Add(section.Root);
                    if (extra != null) {
                        root.Add(extra);
                    }

                    top.style.marginTop = 6f;
                    root.Add(top);
                } else {
                    root.Add(top);
                    root.Add(section.Root);
                    if (extra != null) {
                        root.Add(extra);
                    }
                }
            }
            VAPInspectorHeader.Attach(root, title, editor);
            return root;
        }
    }

    internal class WrappedSection {
        const float MaxBodyHeight = 440f;

        readonly Component wrapped;
        readonly VAPBox box;
        bool built;

        internal VisualElement Root => box.Root;

        internal WrappedSection(Component wrapped, string key, Func<(string left, string right, bool changed)> summary, string description) {
            this.wrapped = wrapped;
            var (left, _, _) = summary();
            box = new VAPBox(key + wrapped.GetInstanceID(), left, false) { Description = description };
            box.FlushBody();
            void Refresh() {
                if (this.wrapped == null) {
                    return;
                }
                var (leftText, rightText, changed) = summary();
                box.SetHeader(leftText, rightText, changed);
                if (box.Open && !built) {
                    built = true;
                    var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden, style = { maxHeight = MaxBodyHeight } };
                    scroll.Add(new InspectorElement(this.wrapped));
                    box.Body.Add(scroll);
                }
            }
            Refresh();
            VAPUI.Every(box.Root, 200, Refresh);
        }
    }
}
#endif
