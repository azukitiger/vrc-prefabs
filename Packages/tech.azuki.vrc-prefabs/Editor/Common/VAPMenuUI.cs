#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    internal static class VAPMenuUI {
        internal const float RowHeight = 26f, IconSize = 24f, IconPad = 4f, DefaultWidth = 200f, CheckWidth = 16f, Indent = 20f, Pad = 6f;
        static readonly Color RowTint = new Color(1f, 1f, 1f, 0.035f);
        static readonly Color Divider = new Color(0f, 0f, 0f, 0.45f);
        static readonly Color LightRowFill = new Color(0.6f, 0.6f, 0.6f);
        static readonly Color LightRowTint = new Color(0f, 0f, 0f, 0.05f);
        static readonly Color SlashColor = new Color(0.6f, 0.6f, 0.6f);
        internal static readonly Color RemovedBar = new Color(0.9f, 0.3f, 0.25f);
        internal static Color BoxFill => VAPUI.SkinColor(new Color(0.17f, 0.17f, 0.17f), new Color(0.72f, 0.72f, 0.72f));
        static Color BoxBorder => VAPUI.SkinColor(new Color(0.1f, 0.1f, 0.1f), new Color(0.55f, 0.55f, 0.55f));

        internal static VisualElement Box() {
            var box = new VisualElement();
            var style = box.style;
            style.marginTop = 6f;
            style.paddingLeft = style.paddingRight = 8f;
            style.paddingTop = 6f;
            style.paddingBottom = 4f;
            style.backgroundColor = BoxFill;
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = 1f;
            style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = BoxBorder;
            return box;
        }

        internal static VisualElement Steps(List<string> steps, bool bold) {
            var row = VAPUI.Row();
            row.style.overflow = Overflow.Hidden;
            row.style.paddingLeft = VAPUI.Indent;
            for (int index = 0; index < steps.Count; index++) {
                if (index > 0) {
                    row.Add(new Label("/") { style = { color = SlashColor, width = 10f, unityTextAlign = TextAnchor.MiddleCenter, marginLeft = 4f, marginRight = 4f, paddingLeft = 0f, paddingRight = 0f } });
                }
                var label = new Label(steps[index]) { style = { paddingLeft = 0f, paddingRight = 0f, flexShrink = 0f } };
                if (bold) {
                    label.style.unityFontStyleAndWeight = FontStyle.Bold;
                }
                row.Add(label);
            }
            return row;
        }

        internal static VisualElement Header(List<string> steps, string title, string bits) {
            var left = steps != null ? Steps(steps, true) : VAPUI.Text(title, true);
            VAPUI.Grow(left);
            var row = VAPUI.Row(left);
            row.style.height = VAPUI.Line;
            if (bits != null) {
                row.Add(new Label(bits) { style = { fontSize = 10f, unityTextAlign = TextAnchor.MiddleRight, flexShrink = 0f } });
            }
            return row;
        }

        internal static VisualElement Hint(string text) => new Label(text) { style = { fontSize = 10f, unityTextAlign = TextAnchor.MiddleRight } };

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
                serialized.Update();
                var property = serialized.FindProperty(path);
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

        internal static VisualElement List() {
            var box = new VisualElement();
            box.style.borderTopWidth = box.style.borderBottomWidth = box.style.borderLeftWidth = box.style.borderRightWidth = 1f;
            var border = VAPUI.SkinColor(new Color(0.1f, 0.1f, 0.1f), new Color(0.5f, 0.5f, 0.5f));
            box.style.borderTopColor = box.style.borderBottomColor = box.style.borderLeftColor = box.style.borderRightColor = border;
            box.style.borderTopLeftRadius = box.style.borderTopRightRadius = box.style.borderBottomLeftRadius = box.style.borderBottomRightRadius = 3f;
            box.style.backgroundColor = VAPUI.SkinColor(new Color(0.25f, 0.25f, 0.25f), new Color(0.8f, 0.8f, 0.8f));
            box.style.overflow = Overflow.Hidden;
            return box;
        }

        internal static VisualElement Row(int index, bool divider) {
            var row = new VisualElement { style = { paddingLeft = Pad, paddingRight = Pad, paddingTop = 2f, paddingBottom = 2f } };
            if (!EditorGUIUtility.isProSkin) {
                row.style.backgroundColor = LightRowFill;
            }
            if (index % 2 == 1) {
                row.style.backgroundColor = VAPUI.SkinColor(RowTint, LightRowTint);
            }
            if (divider) {
                row.style.borderBottomWidth = 1f;
                row.style.borderBottomColor = Divider;
            }
            return row;
        }

        internal static void SetEdge(VisualElement row, bool on, Color color, bool right) {
            string name = right ? "vap-right-edge" : "vap-left-edge";
            VisualElement bar = null;
            foreach (var child in row.hierarchy.Children()) {
                if (child.name == name) {
                    bar = child;
                }
            }
            if (bar == null) {
                if (!on) {
                    return;
                }
                bar = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
                bar.style.position = Position.Absolute;
                bar.style.top = bar.style.bottom = 0f;
                bar.style.width = 2f;
                if (right) {
                    bar.style.right = 0f;
                } else {
                    bar.style.left = 0f;
                }
                row.hierarchy.Add(bar);
            }
            bar.style.backgroundColor = color;
            VAPUI.SetVisible(bar, on);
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
            var color = EditorStyles.label.normal.textColor;
            color.a = 0.6f;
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
#endif
