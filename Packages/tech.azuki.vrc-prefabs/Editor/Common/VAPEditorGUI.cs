#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace VAP.Editor {
    internal static class VAPEditorGUI {
        internal static string MenuName(string name) => name.Replace("/", "\u2215");

        internal const string NotInAvatar = "This VAP component is not inside an avatar, so it won't do anything.";

        static GUIContent warnIcon, foundIcon;

        internal static float Line => EditorGUIUtility.singleLineHeight;

        internal static float BoxHeaderHeight => Line + EditorStyles.helpBox.padding.vertical;

        internal static string OnlyOne(string what, Component other) =>
            $"This {what} does nothing because \"{other.name}\" game object already has one.";

        internal static List<(string label, Action apply)> ApplyItems(IList<SerializedProperty> props) {
            var items = new List<(string, Action)>();
            var changed = props.Where(property => property != null && property.prefabOverride).ToList();
            var first = props.FirstOrDefault(property => property != null);
            if (first == null || changed.Count == 0) {
                return items;
            }
            var target = first.serializedObject.targetObject;
            var paths = new List<string>();
            for (var source = PrefabUtility.GetCorrespondingObjectFromSource(target); source != null; source = PrefabUtility.GetCorrespondingObjectFromSource(source)) {
                string path = AssetDatabase.GetAssetPath(source);
                if (!string.IsNullOrEmpty(path) && !paths.Contains(path)) {
                    paths.Add(path);
                }
            }
            for (int index = 0; index < paths.Count; index++) {
                string path = paths[index];
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                items.Add(((index == paths.Count - 1 ? "Apply to Prefab '" : "Apply as Override in Prefab '") + name + "'", () => {
                    foreach (var property in changed) {
                        property.serializedObject.Update();
                        var current = property.serializedObject.FindProperty(property.propertyPath);
                        if (current != null && current.prefabOverride) {
                            PrefabUtility.ApplyPropertyOverride(current, path, InteractionMode.UserAction);
                        }
                    }
                }
                ));
            }
            return items;
        }

        internal static int SourceArraySize(SerializedProperty array) {
            var source = PrefabUtility.GetCorrespondingObjectFromSource(array.serializedObject.targetObject);
            if (source == null) {
                return int.MaxValue;
            }
            using var so = new SerializedObject(source);
            return so.FindProperty(array.propertyPath)?.arraySize ?? 0;
        }

        internal static Action<string> Setter(SerializedProperty prop) {
            var so = prop.serializedObject;
            string path = prop.propertyPath;
            return value => {
                so.Update();
                so.FindProperty(path).stringValue = value;
                so.ApplyModifiedProperties();
            };
        }

        internal static void StringField(Rect rect, SerializedProperty prop, GUIContent label = null) {
            EditorGUI.BeginChangeCheck();
            string value = label == null ? EditorGUI.TextField(rect, prop.stringValue) : EditorGUI.TextField(rect, label, prop.stringValue);
            if (EditorGUI.EndChangeCheck() && value != prop.stringValue) {
                prop.stringValue = value;
            }
        }

        static void FieldIcon(Rect field, GUIContent icon) =>
            GUI.Label(new Rect(field.xMax - 18f, field.y + (field.height - 16f) / 2f, 16f, 16f), icon, GUIStyle.none);

        internal static void WarningIcon(Rect field, string tooltip) {
            warnIcon ??= new GUIContent(EditorGUIUtility.IconContent("console.warnicon.sml").image);
            warnIcon.tooltip = tooltip;
            FieldIcon(field, warnIcon);
        }

        internal static void FoundIcon(Rect field, string tooltip) {
            foundIcon ??= new GUIContent(EditorGUIUtility.IconContent("TestPassed").image);
            foundIcon.tooltip = tooltip;
            FieldIcon(field, foundIcon);
        }

        internal static Dictionary<string, string[]> AvatarSets(VRCAvatarDescriptor descriptor) {
            if (descriptor == null) {
                return new Dictionary<string, string[]>();
            }

            var sets = ParameterBehaviorsBuild.ReadSets(descriptor);
            foreach (var debug in descriptor.GetComponentsInChildren<VAPFaceTrackingDebug>(true)) {
                using (var so = new SerializedObject(debug)) {
                    var set = so.FindProperty("blendshapesSet");
                    if (set != null) {
                        ParameterBehaviorsBuild.AddSet(sets, set);
                    }
                }
            }

            return sets;
        }
    }

    internal static class Blendshapes {
        internal static string[] Names(Mesh mesh) {
            if (mesh == null) {
                return Array.Empty<string>();
            }

            var names = new string[mesh.blendShapeCount];
            for (int index = 0; index < names.Length; index++) {
                names[index] = mesh.GetBlendShapeName(index);
            }

            return names;
        }
    }

    internal class Cached<T> {
        readonly double interval;
        readonly Func<T> make;
        double time = -10;
        T value;

        internal Cached(double interval, Func<T> make) {
            this.interval = interval;
            this.make = make;
        }

        internal T Value {
            get {
                if (EditorApplication.timeSinceStartup - time >= interval) {
                    time = EditorApplication.timeSinceStartup;
                    value = make();
                }
                return value;
            }
        }
    }
}
#endif
