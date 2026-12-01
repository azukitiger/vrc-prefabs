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

        static readonly GUIContent PickContent = new GUIContent("", "Pick a Blendshapes Set from this avatar.");
        static GUIContent warnIcon, errorIcon, foundIcon;

        internal static float Line => EditorGUIUtility.singleLineHeight;

        static GUIStyle rightMini;
        internal static GUIStyle RightMini => rightMini ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleRight };

        static Color BoxFill => EditorGUIUtility.isProSkin ? new Color(0.17f, 0.17f, 0.17f) : new Color(0.72f, 0.72f, 0.72f);
        static Color BoxBorder => EditorGUIUtility.isProSkin ? new Color(0.1f, 0.1f, 0.1f) : new Color(0.55f, 0.55f, 0.55f);
        static GUIStyle menuBox;

        internal static void BeginMenuBox() {
            var box = EditorGUILayout.BeginVertical(menuBox ??= new GUIStyle { padding = new RectOffset(8, 8, 6, 4) });
            if (Event.current.type != EventType.Repaint) {
                return;
            }

            EditorGUI.DrawRect(box, BoxBorder);
            EditorGUI.DrawRect(new Rect(box.x + 1f, box.y + 1f, box.width - 2f, box.height - 2f), BoxFill);
        }

        internal static void EndMenuBox() => EditorGUILayout.EndVertical();

        static GUIStyle placeholder;

        internal static void MenuPathField(SerializedProperty prop, string defaultPath, bool allowRoot = false) {
            bool locked = !allowRoot && string.IsNullOrEmpty(defaultPath);
            if (string.IsNullOrEmpty(defaultPath)) {
                defaultPath = allowRoot ? "Main Menu" : "";
            }

            var content = new GUIContent("Menu Path", locked
                ? "The menus have no folder in common, so their path can't be changed."
                : $"Replaces \"{defaultPath}\" in the menu path when the avatar is built. Leave empty to keep it. Can be changed on prefab instances too.");
            var rect = EditorGUILayout.GetControlRect();
            EditorGUI.BeginProperty(rect, content, prop);
            using (new EditorGUI.DisabledScope(locked)) {
                var field = EditorGUI.PrefixLabel(rect, content);
                EditorGUI.BeginChangeCheck();
                string value = EditorGUI.TextField(field, locked ? "" : prop.stringValue);
                if (EditorGUI.EndChangeCheck()) {
                    prop.stringValue = MenuPaths.ValidChars(value);
                }

                if ((locked || string.IsNullOrEmpty(prop.stringValue)) && Event.current.type == EventType.Repaint) {
                    placeholder ??= new GUIStyle(EditorStyles.label) {
                        padding = EditorStyles.textField.padding,
                        normal = { textColor = new Color(0.5f, 0.5f, 0.5f) },
                    };
                    placeholder.Draw(field, locked ? "No common folder" : defaultPath, false, false, false, false);
                }
            }
            EditorGUI.EndProperty();
        }

        static GUIStyle searchText, searchCancel;
        static GUIContent searchIcon;

        internal static string SearchBar(string controlName, string text) {
            var rect = EditorGUILayout.GetControlRect(false, Line + 2f);
            searchText ??= new GUIStyle(EditorStyles.textField) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset(20, 20, 0, 0), fixedHeight = 0f };
            searchCancel ??= GUI.skin.FindStyle("SearchCancelButton") ?? GUI.skin.FindStyle("ToolbarSearchCancelButton") ?? GUIStyle.none;
            searchIcon ??= EditorGUIUtility.IconContent("Search Icon");
            bool hasText = !string.IsNullOrEmpty(text);
            float size = searchCancel.fixedWidth > 0f ? searchCancel.fixedWidth : 14f;
            var clear = new Rect(rect.xMax - size - 4f, rect.y + (rect.height - size) * 0.5f, size, size);
            var e = Event.current;
            if (hasText && e.type == EventType.MouseDown && e.button == 0 && clear.Contains(e.mousePosition)) {
                GUI.FocusControl(null);
                GUI.changed = true;
                e.Use();
                return "";
            }
            if (hasText) {
                EditorGUIUtility.AddCursorRect(clear, MouseCursor.Arrow);
            }

            GUI.SetNextControlName(controlName);
            text = EditorGUI.TextField(rect, text, searchText);
            if (e.type == EventType.Repaint) {
                if (searchIcon?.image != null) {
                    GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + (rect.height - 14f) * 0.5f, 14f, 14f), searchIcon.image, ScaleMode.ScaleToFit);
                }

                if (hasText) {
                    searchCancel.Draw(clear, false, false, false, false);
                }
            }
            return text ?? "";
        }

        internal static void EnabledBar(Rect bar, string title, SerializedProperty enabled, bool locked, bool changed) {
            var box = new Rect(bar.xMax - 16f, bar.y + (bar.height - Line) * 0.5f, 16f, Line);
            float width = RightMini.CalcSize(new GUIContent("Disabled")).x + 22f;
            using (new EditorGUI.DisabledScope(locked)) {
                string tip = locked ? "Use Edit in Prefab to change it." : "";
                GUI.Label(new Rect(bar.xMax - width, bar.y, width - 20f, bar.height), new GUIContent(enabled.boolValue ? "Enabled" : "Disabled", tip), RightMini);
                var color = GUI.color;
                if (locked) {
                    GUI.color = new Color(color.r, color.g, color.b, color.a * 0.5f);
                }

                enabled.boolValue = EditorGUI.Toggle(box, new GUIContent("", tip), enabled.boolValue);
                GUI.color = color;
            }
            VRCFuryWrap.BarLabels(new Rect(bar.x, bar.y, bar.width - width - 8f, bar.height), bar.x, title, null, 0.6f, changed);
        }
        internal static float BoxHeaderHeight => Line + EditorStyles.helpBox.padding.vertical;

        internal static string OnlyOne(string what, Component other) =>
            $"This {what} does nothing because \"{other.name}\" game object already has one.";

        internal static void AddApplyItems(GenericMenu menu, SerializedProperty prop, bool enabled, Action after) =>
            AddApplyItems(menu, new[] { prop }, enabled, after);

        internal static void AddApplyItems(GenericMenu menu, IList<SerializedProperty> props, bool enabled, Action after) {
            var changed = props.Where(p => p != null && p.prefabOverride).ToList();
            var first = props.FirstOrDefault(p => p != null);
            if (first == null || !enabled || changed.Count == 0) {
                return;
            }
            var target = first.serializedObject.targetObject;
            var paths = new List<string>();
            for (var source = PrefabUtility.GetCorrespondingObjectFromSource(target); source != null; source = PrefabUtility.GetCorrespondingObjectFromSource(source)) {
                string path = AssetDatabase.GetAssetPath(source);
                if (!string.IsNullOrEmpty(path) && !paths.Contains(path)) {
                    paths.Add(path);
                }
            }
            for (int i = paths.Count - 1; i >= 0; i--) {
                string path = paths[i];
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                var label = new GUIContent((i == paths.Count - 1 ? "Apply to Prefab '" : "Apply as Override in Prefab '") + name + "'");
                menu.AddItem(label, false, () => {
                    foreach (var p in changed) {
                        p.serializedObject.Update();
                        var current = p.serializedObject.FindProperty(p.propertyPath);
                        if (current != null && current.prefabOverride) {
                            PrefabUtility.ApplyPropertyOverride(current, path, InteractionMode.UserAction);
                        }
                    }
                    after?.Invoke();
                });
            }
        }

        internal static bool PlainRow;

        internal static int SourceArraySize(SerializedProperty array) {
            var source = PrefabUtility.GetCorrespondingObjectFromSource(array.serializedObject.targetObject);
            if (source == null) {
                return int.MaxValue;
            }
            using var so = new SerializedObject(source);
            return so.FindProperty(array.propertyPath)?.arraySize ?? 0;
        }

        internal static void BeginRow(Rect rect, bool added) {
            PlainRow = added;
            if (added && Event.current.type == EventType.Repaint) {
                EditorGUI.DrawRect(new Rect(rect.x - 24f, rect.y, 2f, rect.height), VRCFuryWrap.OverrideColor);
            }
        }

        internal static void BeginField(Rect rect, SerializedProperty prop) {
            if (!PlainRow) {
                EditorGUI.BeginProperty(rect, GUIContent.none, prop);
            }
        }

        internal static void EndField() {
            if (!PlainRow) {
                EditorGUI.EndProperty();
            }
        }

        internal static bool RightClick(Rect rect) {
            var e = Event.current;
            if (!rect.Contains(e.mousePosition)) {
                return false;
            }
            if (e.type == EventType.MouseDown && e.button == 1) {
                e.Use();
                return true;
            }
            if (e.type == EventType.ContextClick || e.button == 1 && (e.type == EventType.MouseUp || e.type == EventType.MouseDrag)) {
                e.Use();
            }
            return false;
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

        internal static void StringField(SerializedProperty prop, GUIContent label) =>
            StringField(EditorGUILayout.GetControlRect(), prop, label);

        internal static void SetFieldWithPicker(SerializedProperty prop, GUIContent label, Func<IEnumerable<string>> names) {
            const float pickWidth = 20f;
            var rect = EditorGUILayout.GetControlRect();
            EditorGUI.PropertyField(new Rect(rect.x, rect.y, rect.width - pickWidth - 2f, rect.height), prop, label);
            PickerButton(new Rect(rect.xMax - pickWidth, rect.y, pickWidth, rect.height), PickContent, prop, names, "No Blendshapes Sets on this avatar");
        }

        internal static void PickerButton(Rect pick, GUIContent content, SerializedProperty prop, Func<IEnumerable<string>> names, string empty) {
            if (!EditorGUI.DropdownButton(pick, content, FocusType.Passive)) {
                return;
            }

            var menu = new GenericMenu();
            var list = names().OrderBy(n => n).ToList();
            if (list.Count == 0) {
                menu.AddDisabledItem(new GUIContent(empty));
            }

            var set = Setter(prop);
            foreach (var n in list) {
                string name = n;
                menu.AddItem(new GUIContent(MenuName(name)), prop.stringValue == name, () => set(name));
            }
            menu.DropDown(pick);
        }

        static void FieldIcon(Rect field, GUIContent icon) =>
            GUI.Label(new Rect(field.xMax - 18f, field.y + (field.height - 16f) / 2f, 16f, 16f), icon, GUIStyle.none);

        internal static void WarningIcon(Rect field, string tooltip) {
            warnIcon ??= new GUIContent(EditorGUIUtility.IconContent("console.warnicon.sml").image);
            warnIcon.tooltip = tooltip;
            FieldIcon(field, warnIcon);
        }

        internal static void ErrorIcon(Rect field, string tooltip) {
            errorIcon ??= new GUIContent(EditorGUIUtility.IconContent("console.erroricon.sml").image);
            errorIcon.tooltip = tooltip;
            FieldIcon(field, errorIcon);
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
            foreach (var c in descriptor.GetComponentsInChildren<VAPFaceTrackingDebug>(true)) {
                using (var so = new SerializedObject(c)) {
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
            for (int i = 0; i < names.Length; i++) {
                names[i] = mesh.GetBlendShapeName(i);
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
