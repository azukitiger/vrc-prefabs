#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    internal class MultiPick : EditorWindow {
        List<(string group, string[] names)> groups;
        HashSet<string> existing;
        Action<List<string>> add;
        readonly HashSet<string> picked = new HashSet<string>();
        readonly List<(Label header, List<Toggle> rows)> sections = new List<(Label, List<Toggle>)>();
        Button confirm;
        ScrollView scroll;
        bool? painting;
        Toggle last;
        Vector2 pointer;

        internal static int Side(string name) {
            if (Regex.IsMatch(name, @"(left|[\s._\-]l)$", RegexOptions.IgnoreCase)) {
                return 0;
            } else if (Regex.IsMatch(name, @"(right|[\s._\-]r)$", RegexOptions.IgnoreCase)) {
                return 1;
            } else {
                return 2;
            }
        }

        internal static void Show(VisualElement anchor, string title, string empty, List<(string group, string[] names)> groups, IEnumerable<string> existing, Action<List<string>> add) {
            var window = CreateInstance<MultiPick>();
            window.groups = groups;
            window.existing = new HashSet<string>(existing.Where(text => !string.IsNullOrEmpty(text)));
            window.add = add;
            window.Build(title, empty);
            var rect = GUIUtility.GUIToScreenRect(anchor.worldBound);
            window.ShowAsDropDown(rect, new Vector2(Mathf.Max(320f, rect.width), 400f));
        }

        void Build(string title, string empty) {
            var root = rootVisualElement;
            root.style.borderLeftWidth = root.style.borderRightWidth = root.style.borderTopWidth = root.style.borderBottomWidth = 1f;
            root.style.borderLeftColor = root.style.borderRightColor = root.style.borderTopColor = root.style.borderBottomColor = VAPUI.Separator;
            var heading = VAPUI.Text(title, true);
            heading.style.unityTextAlign = TextAnchor.MiddleCenter;
            heading.style.paddingTop = heading.style.paddingBottom = 3f;
            root.Add(heading);
            var search = new ToolbarSearchField();
            search.style.width = StyleKeyword.Auto;
            search.style.marginLeft = search.style.marginRight = 4f;
            search.RegisterValueChangedCallback(change => Filter(change.newValue));
            root.Add(search);
            scroll = new ScrollView(ScrollViewMode.Vertical) { touchScrollBehavior = ScrollView.TouchScrollBehavior.Clamped, horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.style.flexGrow = 1f;
            scroll.style.marginTop = 2f;
            root.Add(scroll);
            if (groups.Count == 0) {
                var none = VAPUI.Text(empty);
                none.style.paddingLeft = 6f;
                scroll.Add(none);
            }
            foreach (var (group, names) in groups) {
                Label header = null;
                if (groups.Count > 1) {
                    header = VAPUI.Text(group, true);
                    header.style.paddingLeft = 6f;
                    header.style.paddingTop = 4f;
                    scroll.Add(header);
                }
                var rows = new List<Toggle>();
                foreach (string name in names.Distinct()) {
                    var row = new Toggle { text = name };
                    row.style.marginLeft = 6f;
                    if (existing.Contains(name)) {
                        row.SetValueWithoutNotify(true);
                        row.SetEnabled(false);
                    }
                    row.RegisterValueChangedCallback(change => {
                        if (change.newValue) {
                            picked.Add(name);
                        } else {
                            picked.Remove(name);
                        }
                        UpdateConfirm();
                    });
                    scroll.Add(row);
                    rows.Add(row);
                }
                sections.Add((header, rows));
            }
            confirm = new Button(Confirm);
            confirm.style.marginTop = confirm.style.marginBottom = 4f;
            confirm.style.marginLeft = confirm.style.marginRight = 4f;
            root.Add(confirm);
            UpdateConfirm();
            root.RegisterCallback<KeyDownEvent>(keyDown => {
                if (keyDown.keyCode == KeyCode.Return || keyDown.keyCode == KeyCode.KeypadEnter) {
                    Confirm();
                    keyDown.StopPropagation();
                } else if (keyDown.keyCode == KeyCode.Escape) {
                    Close();
                    keyDown.StopPropagation();
                }
            }, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerDownEvent>(pointerDown => {
                var row = RowAt(pointerDown.position);
                if (pointerDown.button != 0 || row == null) {
                    return;
                }
                painting = !row.value;
                row.value = painting.Value;
                last = row;
                pointer = pointerDown.position;
                root.CapturePointer(pointerDown.pointerId);
                pointerDown.StopImmediatePropagation();
                pointerDown.PreventDefault();
            }, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerMoveEvent>(pointerMove => {
                if (painting == null) {
                    return;
                }
                pointer = pointerMove.position;
                Paint();
                pointerMove.StopPropagation();
            });
            root.RegisterCallback<PointerUpEvent>(pointerUp => {
                if (painting == null) {
                    return;
                }
                painting = null;
                last = null;
                root.ReleasePointer(pointerUp.pointerId);
                pointerUp.StopPropagation();
            });
            root.RegisterCallback<PointerCaptureOutEvent>(captureOut => painting = null);
            root.schedule.Execute(() => search.Q<TextField>()?.Focus());
        }

        List<Toggle> Visible() => sections.SelectMany(item => item.rows).Where(toggle => toggle.resolvedStyle.display != DisplayStyle.None && toggle.style.display != DisplayStyle.None).ToList();

        void Paint() {
            var bounds = scroll.contentViewport.worldBound;
            var at = new Vector2(Mathf.Clamp(pointer.x, bounds.xMin + 1f, bounds.xMax - 1f), Mathf.Clamp(pointer.y, bounds.yMin + 1f, bounds.yMax - 1f));
            var row = RowAt(at, true);
            if (row == null) {
                return;
            }
            var rows = Visible();
            int from = last != null ? rows.IndexOf(last) : -1;
            int to = rows.IndexOf(row);
            if (to < 0) {
                return;
            }
            if (from < 0) {
                from = to;
            }
            for (int index = Mathf.Min(from, to); index <= Mathf.Max(from, to); index++) {
                if (rows[index].enabledInHierarchy && rows[index].value != painting.Value) {
                    rows[index].value = painting.Value;
                }
            }
            last = row;
        }

        Toggle RowAt(Vector2 position, bool any = false) {
            if (!scroll.contentViewport.worldBound.Contains(position)) {
                return null;
            }
            for (var element = rootVisualElement.panel?.Pick(position); element != null && element != scroll; element = element.parent) {
                if (element is Toggle row) {
                    return (any || row.enabledInHierarchy) && sections.Any(item => item.rows.Contains(row)) ? row : null;
                }
            }
            return null;
        }

        void Filter(string text) {
            foreach (var (header, rows) in sections) {
                bool any = false;
                foreach (var row in rows) {
                    bool shown = string.IsNullOrEmpty(text) || row.text.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0;
                    row.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                    any |= shown;
                }
                if (header != null) {
                    header.style.display = any ? DisplayStyle.Flex : DisplayStyle.None;
                }
            }
            scroll.scrollOffset = Vector2.zero;
        }

        void UpdateConfirm() {
            confirm.text = picked.Count == 0 ? "Add Empty" : "Add " + picked.Count;
        }

        void Confirm() {
            var names = picked.Count == 0 ? new List<string> { "" } : groups.SelectMany(group => group.names).Distinct().Where(picked.Contains).ToList();
            Close();
            add(names);
        }
    }
}
#endif
