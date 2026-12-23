using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    internal static class VAPMenuUI {
        internal const float RowHeight = 26f, IconSize = 24f, IconPad = 4f, DefaultWidth = 200f, CheckWidth = 16f, Indent = 20f, Pad = 6f;
        static readonly Color SlashColor = new Color(0.6f, 0.6f, 0.6f);
        internal static readonly Color RemovedBar = new Color(0.9f, 0.3f, 0.25f);

        internal static VisualElement Steps(List<string> steps) {
            var row = VAPUI.Row();
            row.style.overflow = Overflow.Hidden;
            row.style.paddingLeft = VAPUI.Indent;
            row.style.flexShrink = 1f;
            row.style.minWidth = 0f;
            for (int index = 0; index < steps.Count; index++) {
                if (index > 0) {
                    row.Add(new Label("/") { style = { color = SlashColor, width = 10f, unityTextAlign = TextAnchor.MiddleCenter, marginLeft = 4f, marginRight = 4f, paddingLeft = 0f, paddingRight = 0f } });
                }
                var label = new Label(steps[index]) { style = { paddingLeft = 0f, paddingRight = 0f, flexShrink = 0f, unityFontStyleAndWeight = FontStyle.Bold } };
                row.Add(label);
            }
            return row;
        }

        internal static Foldout MenuFoldout(VisualElement box, List<string> steps, string openKey, bool openByDefault, bool enabled) {
            var foldout = new Foldout { value = SessionState.GetBool(openKey, openByDefault) };
            var toggle = foldout.Q<Toggle>();
            VAPBox.Style(box, foldout);
            FillTitle(box, toggle);
            VAPUI.Padding(foldout.contentContainer.style, 0f);
            var path = Steps(steps);
            path.SetEnabled(enabled);
            path.style.justifyContent = Justify.FlexStart;
            path.style.marginLeft = -VAPUI.Indent;
            var input = VAPBox.GrowInput(toggle);
            input.Add(path);
            var icon = SubMenuIcon();
            icon.style.marginRight = Pad;
            icon.style.alignSelf = Align.Center;
            icon.style.marginLeft = StyleKeyword.Auto;
            icon.style.flexShrink = 0f;
            input.Add(icon);
            foldout.RegisterValueChangedCallback(change => {
                if (change.target == foldout) {
                    SessionState.SetBool(openKey, change.newValue);
                }
            });
            box.Add(foldout);
            return foldout;
        }

        internal static void FillTitle(VisualElement box, Toggle toggle) {
            box.style.overflow = Overflow.Hidden;
            toggle.style.backgroundColor = VAPUI.Separator;
        }

        internal static VisualElement PathField(Func<SerializedObject> serializedObject, string path, Func<string> defaultPath, bool allowRoot) {
            var field = new TextField("Menu Path");
            field.style.marginLeft = field.style.marginRight = 0f;
            field.labelElement.style.minWidth = 0f;
            field.labelElement.style.width = StyleKeyword.Auto;
            field.labelElement.style.marginRight = 4f;
            string folder = "";
            string defaultValue = "";
            bool locked = false;
            string Unset(string value) => defaultValue.Length > 0 && MenuPaths.Clean(value) == MenuPaths.Clean(defaultValue) ? "" : value;
            var update = VAPUI.Placeholder(field, () => locked ? "No common folder" : folder);
            field.RegisterValueChangedCallback(change => {
                if (locked) {
                    return;
                }
                var serialized = serializedObject();
                var property = serialized != null && serialized.targetObject != null ? serialized.FindProperty(path) : null;
                if (property == null) {
                    return;
                }
                serialized.Update();
                property.stringValue = Unset(MenuPaths.ValidChars(change.newValue));
                serialized.ApplyModifiedProperties();
            });
            VAPUI.ContextMenu(field, menu => {
                var serialized = serializedObject();
                if (serialized == null || serialized.targetObject == null) {
                    return;
                }
                serialized.Update();
                VAPUI.ApplyRevertItems(menu, new[] { serialized.FindProperty(path) }, null);
            });
            VAPUI.Every(field, 250, () => {
                var serialized = serializedObject();
                if (serialized == null || serialized.targetObject == null) {
                    return;
                }
                var property = VAPEditorGUI.Fresh(serialized, path);
                if (property == null) {
                    return;
                }
                string value = defaultPath();
                defaultValue = value ?? "";
                locked = !allowRoot && string.IsNullOrEmpty(value);
                if (!string.IsNullOrEmpty(value)) {
                    folder = value;
                } else if (allowRoot) {
                    folder = "Main Menu";
                } else {
                    folder = "";
                }
                field.tooltip = locked ? "The menus have no folder in common, so their path can't be changed."
                    : $"Replaces \"{folder}\" in the menu path when the avatar is built. Leave empty to keep it. Can be changed on prefab instances too.";
                field.SetEnabled(!locked);
                string text = locked ? "" : Unset(property.stringValue);
                if (!VAPUI.Focused(field) && field.value != text) {
                    field.SetValueWithoutNotify(text);
                }
                VAPUI.MarkOverride(field, property.prefabOverride && Unset(property.stringValue) != Unset(SourceValue(property)));
                update();
            });
            return field;
        }

        static string SourceValue(SerializedProperty property) {
            var source = PrefabUtility.GetCorrespondingObjectFromSource(property.serializedObject.targetObject);
            if (source == null) {
                return "";
            }
            using var sourceObject = new SerializedObject(source);
            return sourceObject.FindProperty(property.propertyPath)?.stringValue ?? "";
        }

        internal static VisualElement List() => new VisualElement { style = { overflow = Overflow.Hidden } };

        internal static VisualElement Row(bool divider) => new VisualElement {
            style = { paddingLeft = Pad, paddingRight = Pad, paddingTop = 2f, paddingBottom = 2f, borderBottomWidth = divider ? 1f : 0f, borderBottomColor = VAPUI.Separator },
        };

        internal static void SetEdge(VisualElement row, bool on, Color color, bool right) {
            var bar = VAPUI.ToggleOverrideBar(row, right ? "vap-right-edge" : "vap-left-edge", on, 0f);
            if (bar == null) {
                return;
            }
            if (right) {
                bar.style.left = StyleKeyword.Auto;
                bar.style.right = 0f;
            }
            bar.style.backgroundColor = color;
        }

        internal static VisualElement Name(Texture2D icon, string text, string tooltip) {
            var row = VAPUI.Row();
            row.style.height = RowHeight;
            row.tooltip = tooltip;
            if (icon != null) {
                row.Add(new Image { image = icon, scaleMode = ScaleMode.ScaleToFit, style = { width = IconSize, height = IconSize, marginLeft = IconPad, marginRight = IconPad, flexShrink = 0f } });
            }
            var label = new Label(text) { style = { overflow = Overflow.Hidden, paddingLeft = 0f, flexShrink = 1f } };
            row.Add(label);
            VAPUI.Grow(row);
            return row;
        }

        internal static VisualElement SubMenuIcon() {
            var icon = new VisualElement { style = { width = CheckWidth, height = VAPUI.Line, alignItems = Align.Center, justifyContent = Justify.Center, flexShrink = 0f } };
            var lines = new VisualElement { style = { width = 12f, height = 10f } };
            var color = VAPUI.SkinColor(new Color(0.77f, 0.77f, 0.77f, 0.6f), new Color(0.04f, 0.04f, 0.04f, 0.6f));
            for (int index = 0; index < 3; index++) {
                var line = VAPUI.Row();
                line.style.position = Position.Absolute;
                line.style.top = index * 4f;
                line.Add(new VisualElement { style = { width = 2f, height = 2f, backgroundColor = color } });
                line.Add(new VisualElement { style = { width = 8f, height = 2f, marginLeft = 2f, backgroundColor = color } });
                lines.Add(line);
            }
            icon.Add(lines);
            return icon;
        }
    }
}
