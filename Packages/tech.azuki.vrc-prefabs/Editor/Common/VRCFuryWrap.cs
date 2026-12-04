#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace VAP.Editor {
    internal static class VRCFuryWrap {
        internal const string VRCFuryType = "VF.Model.VRCFury";

        internal static Type FindType(string fullName) =>
            AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType(fullName, false)).FirstOrDefault(type => type != null);

        internal static bool HasFeature(Component component, string featureType) {
            if (component == null || component.GetType().FullName != VRCFuryType) {
                return false;
            }

            using var so = new SerializedObject(component);
            var content = so.FindProperty("content");
            return content != null && content.propertyType == SerializedPropertyType.ManagedReference &&
                   content.managedReferenceFullTypename.EndsWith(featureType);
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

            var vfType = FindType(VRCFuryType);
            var feature = FindType(featureType);
            if (vfType == null || feature == null) {
                return null;
            }

            var created = Undo.AddComponent(owner.gameObject, vfType);
            if (current != null && HasFeature(current, featureType)) {
                EditorUtility.CopySerialized(current, created);
            } else {
                using var so = new SerializedObject(created);
                so.FindProperty("content").managedReferenceValue = Activator.CreateInstance(feature, true);
                so.ApplyModifiedPropertiesWithoutUndo();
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

        internal static bool Changed(SerializedProperty prop) => prop != null && prop.prefabOverride;

        internal static bool ContentChanged(Component wrapped) {
            if (wrapped == null || !PrefabUtility.IsPartOfPrefabInstance(wrapped)) {
                return false;
            }

            using var so = new SerializedObject(wrapped);
            return Changed(so.FindProperty("content"));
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

        internal VisualElement Build(UnityEditor.Editor editor, VisualElement top, Func<(string left, string right, bool changed)> info, VisualElement extra = null, bool sectionFirst = false, string description = null) {
            var root = new VisualElement();
            if (editor.targets.Length > 1) {
                root.Add(new HelpBox("Editing several of these at once isn't supported.", HelpBoxMessageType.Info));
            } else if (Wrapped == null) {
                root.Add(VRCFuryWrap.MissingMessage(title));
            } else {
                section = new WrappedSection(Wrapped, key, info, description);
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

        internal WrappedSection(Component wrapped, string key, Func<(string left, string right, bool changed)> info, string description) {
            this.wrapped = wrapped;
            var (left, _, _) = info();
            box = new VAPBox(key + wrapped.GetInstanceID(), left, false) { Description = description };
            box.Body.style.marginLeft = 0f;
            box.Body.style.paddingLeft = 0f;
            void Refresh() {
                if (this.wrapped == null) {
                    return;
                }
                var (leftText, rightText, changed) = info();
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
