using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace VAP.Editor {
    internal static class VAPEditorGUI {
        internal static SerializedProperty Fresh(SerializedObject serializedObject, string path) {
            serializedObject.Update();
            return serializedObject.FindProperty(path);
        }

        internal static void Store(SerializedObject serializedObject, string path, Action<SerializedProperty> write) {
            write(Fresh(serializedObject, path));
            serializedObject.ApplyModifiedProperties();
        }

        internal static bool WriteElement(SerializedObject serializedObject, string path, int index, Action<SerializedProperty> write) {
            var array = Fresh(serializedObject, path);
            if (index < 0 || index >= array.arraySize) {
                return false;
            }
            write(array.GetArrayElementAtIndex(index));
            serializedObject.ApplyModifiedProperties();
            return true;
        }

        internal static string MenuName(string name) => name.Replace("/", "\u2215");

        internal static bool InAvatar(Component component) => component != null && VAPAvatar.Descriptor(component) != null;

        internal const string NotInAvatar = "This VAP component is not inside an avatar, so it won't do anything.";

        static GUIContent warnIcon, foundIcon;

        internal static float Line => EditorGUIUtility.singleLineHeight;

        internal static float BoxHeaderHeight => Line + EditorStyles.helpBox.padding.vertical;

        internal static string OnlyOne(string what, Component other) =>
            $"This {what} does nothing because \"{other.name}\" game object already has one.";

        internal static List<(string label, Action apply)> ApplyItems(IList<SerializedProperty> properties) {
            var items = new List<(string, Action)>();
            var changed = properties.Where(property => property != null && property.prefabOverride).ToList();
            var first = properties.FirstOrDefault(property => property != null);
            if (first == null || changed.Count == 0) {
                return items;
            }
            var target = first.serializedObject.targetObject;
            var paths = new List<string>();
            for (var source = PrefabUtility.GetCorrespondingObjectFromSource(target); source != null; source = PrefabUtility.GetCorrespondingObjectFromSource(source)) {
                string path = AssetDatabase.GetAssetPath(source);
                if (!string.IsNullOrEmpty(path) && !paths.Contains(path) && !PrefabUtility.IsPartOfImmutablePrefab(source)) {
                    paths.Add(path);
                }
            }
            for (int index = 0; index < paths.Count; index++) {
                string path = paths[index];
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                items.Add(((index == paths.Count - 1 ? "Apply to Prefab '" : "Apply as Override in Prefab '") + name + "'", () => {
                    foreach (var property in changed) {
                        var current = Fresh(property.serializedObject, property.propertyPath);
                        if (current != null && current.prefabOverride) {
                            GrowSourceArrays(current, path);
                            PrefabUtility.ApplyPropertyOverride(current, path, InteractionMode.UserAction);
                        }
                    }
                }
                ));
            }
            return items;
        }

        static void GrowSourceArrays(SerializedProperty property, string assetPath) {
            var source = PrefabUtility.GetCorrespondingObjectFromSourceAtPath(property.serializedObject.targetObject, assetPath);
            if (source == null) {
                return;
            }
            using var sourceObject = new SerializedObject(source);
            const string Marker = ".Array.data[";
            string path = property.propertyPath;
            bool grown = false;
            for (int at = path.IndexOf(Marker, StringComparison.Ordinal); at >= 0; at = path.IndexOf(Marker, at + Marker.Length, StringComparison.Ordinal)) {
                int start = at + Marker.Length;
                int end = path.IndexOf(']', start);
                var array = sourceObject.FindProperty(path.Substring(0, at));
                if (end < 0 || array == null || !array.isArray || !int.TryParse(path.Substring(start, end - start), out int index)) {
                    break;
                }
                if (array.arraySize <= index) {
                    int size = array.arraySize;
                    array.arraySize = index + 1;
                    for (int added = size; added <= index; added++) {
                        ClearValue(array.GetArrayElementAtIndex(added));
                    }
                    grown = true;
                }
            }
            if (grown) {
                sourceObject.ApplyModifiedProperties();
            }
        }

        static void ClearValue(SerializedProperty element) {
            switch (element.propertyType) {
                case SerializedPropertyType.Float:
                    element.floatValue = 0f;
                    break;
                case SerializedPropertyType.Integer:
                    element.intValue = 0;
                    break;
                case SerializedPropertyType.Boolean:
                    element.boolValue = false;
                    break;
                case SerializedPropertyType.String:
                    element.stringValue = "";
                    break;
                case SerializedPropertyType.ObjectReference:
                    element.objectReferenceValue = null;
                    break;
            }
        }

        internal static void ApplyProperties(SerializedObject serializedObject, bool recordUndo) {
            if (recordUndo) {
                serializedObject.ApplyModifiedProperties();
            } else {
                serializedObject.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        internal static int SourceArraySize(SerializedProperty array) {
            var source = PrefabUtility.GetCorrespondingObjectFromSource(array.serializedObject.targetObject);
            if (source == null) {
                return int.MaxValue;
            }
            using var serializedObject = new SerializedObject(source);
            return serializedObject.FindProperty(array.propertyPath)?.arraySize ?? 0;
        }

        internal static Action<string> Setter(SerializedProperty property) {
            var serializedObject = property.serializedObject;
            string path = property.propertyPath;
            return value => {
                Store(serializedObject, path, property => property.stringValue = value);
            };
        }

        internal static void StringField(Rect rect, SerializedProperty property, GUIContent label = null) {
            EditorGUI.BeginChangeCheck();
            string value = label == null ? EditorGUI.TextField(rect, property.stringValue) : EditorGUI.TextField(rect, label, property.stringValue);
            if (EditorGUI.EndChangeCheck() && value != property.stringValue) {
                property.stringValue = value;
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
                using (var serializedObject = new SerializedObject(debug)) {
                    var set = serializedObject.FindProperty("blendshapesSet");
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
