using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    internal static class VAPUI {
        internal const float Line = 18f;
        internal const float Indent = 3f;

        static bool Pro => EditorGUIUtility.isProSkin;

        internal static Color SkinColor(Color dark, Color light) => Pro ? dark : light;

        internal static string Count(int count, string one, string many) => count + " " + (count == 1 ? one : many);

        internal static void SetVisible(VisualElement element, bool visible) {
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        internal static void BorderWidth(IStyle style, float width) => style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = width;

        internal static void BorderColor(IStyle style, Color color) => style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = color;

        internal static void Radius(IStyle style, float radius) => style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = radius;

        internal static void Padding(IStyle style, float padding) => style.paddingLeft = style.paddingRight = style.paddingTop = style.paddingBottom = padding;

        internal static void Margin(IStyle style, float margin) => style.marginLeft = style.marginRight = style.marginTop = style.marginBottom = margin;

        internal static void Frame(IStyle style, float width, Color color, float radius = 0f) {
            BorderWidth(style, width);
            BorderColor(style, color);
            Radius(style, radius);
        }

        internal static VisualElement ToggleOverrideBar(VisualElement owner, string name, bool on, float left = -2f) {
            var bar = owner.hierarchy.Children().FirstOrDefault(element => element.name == name);
            if (bar == null) {
                if (!on) {
                    return null;
                }
                bar = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
                bar.style.position = Position.Absolute;
                bar.style.left = left;
                bar.style.top = 0f;
                bar.style.bottom = 0f;
                bar.style.width = 2f;
                bar.style.backgroundColor = VRCFuryWrap.OverrideColor;
                owner.hierarchy.Add(bar);
            }
            SetVisible(bar, on);
            return bar;
        }

        internal static Color Separator => SkinColor(new Color(1f, 1f, 1f, 0.12f), new Color(0f, 0f, 0f, 0.15f));
        internal static Color DisabledText => SkinColor(new Color(0.6f, 0.6f, 0.6f), new Color(1f, 1f, 1f, 0.45f));
        internal static Color Shade => SkinColor(new Color(1f, 1f, 1f, 0.04f), new Color(0f, 0f, 0f, 0.05f));
        internal static Color Selected => SkinColor(new Color(0.27f, 0.38f, 0.49f), new Color(0.55f, 0.7f, 0.86f));
        internal static Texture EyeIcon => EditorGUIUtility.IconContent(Pro ? "d_scenevis_visible_hover" : "scenevis_visible_hover").image;
        internal static Color Stripe => SkinColor(new Color(1f, 1f, 1f, 0.04f), new Color(0f, 0f, 0f, 0.04f));

        internal static VisualElement Row(params VisualElement[] children) {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            foreach (var child in children) {
                row.Add(child);
            }
            return row;
        }

        internal static VisualElement Grow(VisualElement element, float grow = 1f) {
            element.style.flexGrow = grow;
            element.style.flexShrink = 1f;
            element.style.flexBasis = 0f;
            element.style.minWidth = 0f;
            return element;
        }

        internal static Label Text(string text, bool bold = false) {
            var label = new Label(text) { style = { unityTextAlign = TextAnchor.MiddleLeft, marginRight = 4f, paddingLeft = 0f } };
            if (bold) {
                label.style.unityFontStyleAndWeight = FontStyle.Bold;
            }
            return label;
        }

        internal static T Inline<T>(T field) where T : VisualElement {
            field.style.marginTop = field.style.marginBottom = 0f;
            field.style.height = Line;
            return field;
        }

        internal static VisualElement Section(VisualElement root, string text, string tooltip = null) {
            root.Add(new Label(text) { tooltip = tooltip, style = { unityFontStyleAndWeight = FontStyle.Bold, marginTop = root.childCount > 0 ? 8f : 0f } });
            var body = new VisualElement();
            root.Add(body);
            return body;
        }

        internal static VisualElement DividedSection(VisualElement root, string text) {
            root.Add(new Label(text) { style = { unityFontStyleAndWeight = FontStyle.Bold, marginTop = root.childCount > 0 ? 12f : 0f } });
            root.Add(new VisualElement { style = { height = 1f, flexShrink = 0f, backgroundColor = Separator, marginTop = 2f, marginBottom = 4f } });
            var body = new VisualElement();
            root.Add(body);
            return body;
        }

        internal static readonly Color ErrorBorder = new Color32(200, 40, 40, 255);

        internal static VisualElement ErrorBox(string text) {
            var box = new VisualElement();
            var style = box.style;
            style.paddingLeft = style.paddingRight = 6f;
            style.paddingTop = style.paddingBottom = 4f;
            Frame(style, 2f, ErrorBorder, 4f);
            var label = new Label(text);
            label.style.whiteSpace = WhiteSpace.Normal;
            box.Add(label);
            return box;
        }

        internal static VisualElement Space(float height = 8f) => new VisualElement { style = { height = height, flexShrink = 0f } };

        internal static T Box<T>(T box, float padding = 2f) where T : VisualElement {
            box.AddToClassList("unity-help-box");
            box.style.flexDirection = FlexDirection.Column;
            box.style.alignItems = Align.Stretch;
            box.style.paddingLeft = box.style.paddingRight = padding;
            box.style.paddingTop = box.style.paddingBottom = padding;
            return box;
        }

        internal static VisualElement Box() => Box(new VisualElement());

        internal static VisualElement Header(string title, VisualElement right = null) {
            var row = Row(Grow(Text(title, true)));
            row.style.height = Line + 2f;
            row.style.marginTop = 2f;
            if (right != null) {
                row.Add(right);
            }
            return row;
        }

        internal static VisualElement TableRow(string[] cells, float[] widths, bool header, bool shaded) {
            var row = Row();
            row.style.height = Line;
            row.style.paddingLeft = row.style.paddingRight = 2f;
            if (shaded) {
                row.style.backgroundColor = Shade;
            }
            for (int index = 0; index < cells.Length; index++) {
                var cell = Grow(Row(), widths[index]);
                cell.style.marginRight = 4f;
                cell.style.overflow = Overflow.Hidden;
                var label = Text(cells[index], header);
                if (header) {
                    label.style.fontSize = 10f;
                }
                cell.Add(label);
                row.Add(cell);
            }
            return row;
        }

        internal static Button MiniButton(string text, Action click, float width = 20f) {
            var button = new Button(click) { text = text };
            button.style.width = width;
            button.style.height = Line;
            button.style.marginLeft = button.style.marginRight = 0f;
            button.style.paddingLeft = button.style.paddingRight = 0f;
            button.style.flexShrink = 0f;
            return button;
        }

        internal static readonly Color IconRed = new Color32(205, 65, 48, 255);

        internal static Label FooterHint() => new Label("Right-click for more options") {
            pickingMode = PickingMode.Ignore,
            style = { fontSize = 10f, opacity = 0.7f, marginLeft = 2f, height = Line, unityTextAlign = TextAnchor.MiddleLeft },
        };

        internal static Texture2D PackageIcon(string name) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>("Packages/tech.azuki.vrc-prefabs/Editor/Icons/" + (Pro ? "d_" : "") + name + ".png");

        internal static Color LinkColor => SkinColor(new Color(0.3f, 0.7f, 1f), new Color(0.1f, 0.45f, 0.9f));

        internal static Button LinkButton(Action click) {
            var button = FlatButton(click);
            var icon = new VisualElement { name = "link-icon", pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, left = 0f, top = 0f, right = 0f, bottom = 0f } };
            icon.generateVisualContent += DrawLink;
            button.Add(icon);
            return button;
        }

        internal static Button LockButton(Action click) {
            var button = FlatButton(click);
            button.style.alignItems = Align.Center;
            button.style.justifyContent = Justify.Center;
            button.Add(new Image { name = "lock-icon", pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit, style = { width = 14f, height = 14f, flexShrink = 0f } });
            return button;
        }

        internal static void SetLock(Button button, bool locked, string tooltip = null) {
            var icon = button.Q<Image>("lock-icon");
            icon.image = EditorGUIUtility.FindTexture(locked ? "LockIcon-On" : "LockIcon");
            icon.tintColor = locked ? IconRed : Color.white;
            button.tooltip = tooltip;
        }

        static Button FlatButton(Action click) {
            var button = new Button(click);
            button.style.width = 18f;
            button.style.height = Line;
            button.style.backgroundColor = Color.clear;
            BorderWidth(button.style, 0f);
            Padding(button.style, 0f);
            Margin(button.style, 0f);
            button.RegisterCallback<PointerDownEvent>(pointerDown => pointerDown.StopPropagation());
            button.RegisterCallback<MouseDownEvent>(mouseDown => mouseDown.StopPropagation());
            return button;
        }

        internal static (MinMaxSlider slider, Label values, VisualElement row) MinMaxRow(SerializedObject serializedObject, string label, string shortestPath, string longestPath, float lowest, float highest, float valuesWidth, Action changed) {
            var slider = new MinMaxSlider(label, lowest, highest, lowest, highest);
            slider.AddToClassList(BaseField<float>.alignedFieldUssClassName);
            Grow(slider);
            var values = new Label { style = { minWidth = valuesWidth, flexShrink = 0f, paddingLeft = 6f, unityTextAlign = TextAnchor.MiddleRight } };
            float Round(float value) => Mathf.Round(Mathf.Clamp(value, lowest, highest) * 100f) / 100f;
            slider.RegisterValueChangedCallback(change => {
                serializedObject.Update();
                serializedObject.FindProperty(shortestPath).floatValue = Round(change.newValue.x);
                serializedObject.FindProperty(longestPath).floatValue = Round(change.newValue.y);
                serializedObject.ApplyModifiedProperties();
                changed();
            });
            return (slider, values, Row(slider, values));
        }

        internal static string PhasesText(float upEnd, float stayEnd, string up = "Rise", string down = "Fall") {
            float first = Mathf.Clamp01(Mathf.Min(upEnd, stayEnd));
            float second = Mathf.Clamp01(Mathf.Max(upEnd, stayEnd));
            string Percent(float value) => Mathf.RoundToInt(value * 100f) + "%";
            return up + " " + Percent(first) + " / Hold " + Percent(second - first) + " / " + down + " " + Percent(1f - second);
        }

        internal static Button LabelLinkButton(VisualElement label, Action click) => AtLabel(label, LinkButton(click));

        internal static Button LabelLockButton(VisualElement label, Action click) => AtLabel(label, LockButton(click));

        static Button AtLabel(VisualElement label, Button button) {
            button.style.position = Position.Absolute;
            label.RegisterCallback<GeometryChangedEvent>(_ => {
                button.style.left = Mathf.Round(label.layout.xMax - 20f);
                button.style.top = Mathf.Round(label.layout.center.y - Line / 2f);
            });
            label.parent.Add(button);
            return button;
        }

        static void DrawLink(MeshGenerationContext context) {
            var icon = context.visualElement;
            bool linked = !(icon.userData is bool value) || value;
            var rect = icon.contentRect;
            float centerX = Mathf.Round(rect.width / 2f), centerY = Mathf.Round(rect.height / 2f);
            var painter = context.painter2D;
            painter.strokeColor = linked ? LinkColor : new Color(0.6f, 0.6f, 0.6f);
            painter.lineWidth = 1.5f;
            painter.lineJoin = LineJoin.Round;
            painter.lineCap = LineCap.Round;
            void Loop(float left, float right) {
                const float cornerRadius = 3f;
                painter.BeginPath();
                painter.MoveTo(new Vector2(left + cornerRadius, centerY - cornerRadius));
                painter.LineTo(new Vector2(right - cornerRadius, centerY - cornerRadius));
                painter.Arc(new Vector2(right - cornerRadius, centerY), cornerRadius, Angle.Degrees(-90f), Angle.Degrees(90f));
                painter.LineTo(new Vector2(left + cornerRadius, centerY + cornerRadius));
                painter.Arc(new Vector2(left + cornerRadius, centerY), cornerRadius, Angle.Degrees(90f), Angle.Degrees(270f));
                painter.ClosePath();
                painter.Stroke();
            }
            Loop(centerX - 6.5f, centerX + 1f);
            Loop(centerX - 1f, centerX + 6.5f);
            if (!linked) {
                painter.BeginPath();
                painter.MoveTo(new Vector2(centerX - 4f, centerY + 5f));
                painter.LineTo(new Vector2(centerX + 4f, centerY - 5f));
                painter.Stroke();
            }
        }

        internal static void SetLink(Button button, bool linked, string tooltip = null) {
            var icon = button.Q("link-icon");
            icon.userData = linked;
            icon.MarkDirtyRepaint();
            button.tooltip = tooltip;
        }

        internal static Button IconButton(Texture image, string tooltip, Action click) {
            var button = MiniButton("", click);
            button.tooltip = tooltip;
            button.style.marginLeft = 2f;
            button.style.alignItems = Align.Center;
            button.style.justifyContent = Justify.Center;
            button.Add(new Image { image = image, pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit, style = { width = 16f, height = 16f, flexShrink = 0f } });
            return button;
        }

        internal static Button SearchButton(string tooltip, string title, string empty, Func<List<(string group, string[] names)>> groups, Action<string> pick) {
            Button button = null;
            button = IconButton(VAPParameterBehaviorsEditor.SearchContent.image, tooltip, () => new SearchDropdown(title, empty, groups(), pick).Show(button.worldBound));
            return button;
        }

        internal const string StatusIconName = "vap-status-icon";

        internal static Image StatusIcon() => new Image { name = StatusIconName, style = { width = 16f, height = 16f, flexShrink = 0f, marginLeft = 2f, display = DisplayStyle.None } };

        internal static Button Select(string title, string empty, string none, Func<List<(string group, string[] names)>> groups, Action<string> pick) {
            Button button = null;
            button = new Button(() => new SearchDropdown(title, empty, groups(), pick, none).Show(button.worldBound));
            button.AddToClassList("unity-base-popup-field__input");
            button.AddToClassList("unity-popup-field__input");
            button.style.flexDirection = FlexDirection.Row;
            button.style.alignItems = Align.Center;
            button.style.height = Line;
            button.style.marginLeft = button.style.marginRight = 0f;
            button.style.marginTop = button.style.marginBottom = 0f;
            var text = new Label { name = "vap-select-text", pickingMode = PickingMode.Ignore };
            text.AddToClassList("unity-base-popup-field__text");
            text.style.unityTextAlign = TextAnchor.MiddleLeft;
            text.style.overflow = Overflow.Hidden;
            text.style.textOverflow = TextOverflow.Ellipsis;
            Grow(text);
            var status = StatusIcon();
            status.pickingMode = PickingMode.Position;
            var arrow = new VisualElement { pickingMode = PickingMode.Ignore };
            arrow.AddToClassList("unity-base-popup-field__arrow");
            button.Add(text);
            button.Add(status);
            button.Add(arrow);
            return button;
        }

        internal static void SetSelect(Button select, string text) {
            var label = select.Q<Label>("vap-select-text");
            if (label.text != text) {
                label.text = text;
            }
        }

        internal static Image FieldStatus(VisualElement field) {
            var icon = StatusIcon();
            icon.style.position = Position.Absolute;
            icon.style.marginLeft = 0f;
            var input = field.Q(className: BaseField<string>.inputUssClassName);
            field.Add(icon);
            if (input != null) {
                icon.userData = input;
                input.RegisterCallback<GeometryChangedEvent>(_ => {
                    icon.style.left = input.layout.xMax - 18f;
                    icon.style.top = input.layout.y + (input.layout.height - 16f) * 0.5f;
                });
            }
            return icon;
        }

        internal static void SetStatus(Image icon, string tooltip, bool error = false) {
            SetStatus(icon, tooltip, error ? "console.erroricon.sml" : "console.warnicon.sml");
        }

        internal static void SetStatus(Image icon, string tooltip, string iconName) {
            SetVisible(icon, tooltip != null);
            icon.tooltip = tooltip;
            if (icon.userData is VisualElement input) {
                input.style.paddingRight = tooltip != null ? 18f : StyleKeyword.Null;
            }
            if (tooltip != null) {
                icon.image = EditorGUIUtility.IconContent(iconName).image;
            }
        }

        internal static void SetOverride(VisualElement element, bool on) {
            element.style.unityFontStyleAndWeight = on ? FontStyle.Bold : StyleKeyword.Null;
        }

        internal static void MarkOverride(VisualElement field, bool on) {
            SetOverride(field, on);
            bool placed = field.hierarchy.Children().Any(element => element.name == "vap-margin-bar");
            var bar = ToggleOverrideBar(field, "vap-margin-bar", on);
            if (bar == null || placed) {
                return;
            }
            void Place() {
                VisualElement margin = null;
                for (var element = field.parent; element != null; element = element.parent) {
                    if (element is ScrollView scroll) {
                        margin = margin ?? scroll.contentContainer;
                        break;
                    }
                    if (element.GetType().Name == "InspectorElement") {
                        margin = element;
                    }
                }
                bar.style.left = margin != null ? margin.worldBound.x - field.worldBound.x : -2f;
            }
            field.RegisterCallback<GeometryChangedEvent>(_ => Place());
            Place();
        }

        internal static void SetBar(VisualElement element, bool on) => ToggleOverrideBar(element, "vap-bar", on);

        internal static void Toggled(Button button, bool on) {
            button.style.backgroundColor = on ? Selected : StyleKeyword.Null;
        }

        internal static void ContextMenu(VisualElement element, Action<DropdownMenu> populate, bool first = true) {
            element.AddManipulator(new ContextualMenuManipulator(null));
            element.RegisterCallback<ContextualMenuPopulateEvent>(menuEvent => {
                menuEvent.menu.ClearItems();
                populate(menuEvent.menu);
                menuEvent.StopImmediatePropagation();
            }, first ? TrickleDown.TrickleDown : TrickleDown.NoTrickleDown);
        }

        internal static void KeepScroll(Action action) {
            var windows = Resources.FindObjectsOfTypeAll<EditorWindow>().Where(window => window.GetType().Name == "InspectorWindow").ToList();
            var saved = windows.Select(window => (window, offset: window.rootVisualElement.Q<ScrollView>()?.scrollOffset)).Where(item => item.offset.HasValue).ToList();
            action();
            void Restore() {
                foreach (var (window, offset) in saved) {
                    var scroll = window != null ? window.rootVisualElement.Q<ScrollView>() : null;
                    if (scroll != null) {
                        scroll.scrollOffset = offset.Value;
                    }
                }
            }
            foreach (var (openWindow, _) in saved) {
                openWindow.rootVisualElement.schedule.Execute(Restore).Every(16).ForDuration(400);
            }
            EditorApplication.delayCall += Restore;
        }

        internal static void ApplyRevertItems(DropdownMenu menu, IList<SerializedProperty> properties, Action after, bool canRevert = true) {
            foreach (var (label, apply) in VAPEditorGUI.ApplyItems(properties)) {
                menu.AppendAction(label, _ => KeepScroll(() => {
                    WrappedToggles.KeepHidden(properties, apply);
                    after?.Invoke();
                }));
            }
            var changed = properties.Where(property => property != null && property.prefabOverride).ToList();
            if (!canRevert) {
                return;
            }
            menu.AppendAction("Revert", _ => KeepScroll(() => {
                WrappedToggles.KeepHidden(changed, () => {
                    foreach (var property in changed) {
                        var current = VAPEditorGUI.Fresh(property.serializedObject, property.propertyPath);
                        if (current != null && current.prefabOverride) {
                            PrefabUtility.RevertPropertyOverride(current, InteractionMode.UserAction);
                        }
                    }
                });
                after?.Invoke();
            }), changed.Count > 0 ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);
        }

        static readonly System.Reflection.PropertyInfo InspectorEditor =
            typeof(UnityEditor.UIElements.InspectorElement).GetProperty("editor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

        internal static void HideNonPrefabOverrides(VisualElement root, Func<UnityEngine.Object[]> targets) {
            Every(root, 50, () => {
                bool prefab = targets().Any(asset => asset is Component component && PrefabUtility.IsPartOfPrefabInstance(component));
                var inspector = root.GetFirstAncestorOfType<UnityEditor.UIElements.InspectorElement>();
                var bars = inspector?.Q("unity-prefab-override-bars-container");
                if (bars != null) {
                    bars.style.display = prefab ? StyleKeyword.Null : DisplayStyle.None;
                }
                root.Query(name: "unity-prefab-override-bars-container").ForEach(nested => nested.style.display = prefab ? StyleKeyword.Null : DisplayStyle.None);
                if (prefab) {
                    return;
                }
                root.Query(className: UnityEditor.UIElements.BindingExtensions.prefabOverrideUssClassName).ForEach(element => element.RemoveFromClassList(UnityEditor.UIElements.BindingExtensions.prefabOverrideUssClassName));
            });
        }

        internal static void Every(VisualElement element, long milliseconds, Action action) {
            element.schedule.Execute(() => {
                if (!Stale(element)) {
                    action();
                }
            }).Every(milliseconds);
        }

        static bool Stale(VisualElement element) {
            if (element.panel == null) {
                return true;
            }
            for (var currentElement = element; currentElement != null; currentElement = currentElement.parent) {
                if (currentElement is UnityEditor.UIElements.InspectorElement inspector) {
                    if (InspectorEditor == null) {
                        return false;
                    }
                    var editor = InspectorEditor.GetValue(inspector) as UnityEditor.Editor;
                    if (editor == null) {
                        VAPReloadRefresh.Rebuild();
                        return true;
                    }
                    return editor.targets.Any(asset => asset == null);
                }
            }
            return false;
        }

        internal static bool Focused(VisualElement element) {
            var focused = element.panel?.focusController?.focusedElement as VisualElement;
            for (var currentElement = focused; currentElement != null; currentElement = currentElement.parent) {
                if (currentElement == element) {
                    return true;
                }
            }
            return false;
        }

        internal static void Set<T>(BaseField<T> field, T value) {
            if (!Focused(field) && !EqualityComparer<T>.Default.Equals(field.value, value)) {
                field.SetValueWithoutNotify(value);
            }
        }

        internal static VisualElement PickerField(string label, string tooltip, string path, Func<IEnumerable<string>> names, string empty, Func<SerializedObject> serializedObject) {
            var field = new TextField(label) { bindingPath = path, tooltip = tooltip };
            field.AddToClassList(TextField.alignedFieldUssClassName);
            Grow(field);
            field.style.marginRight = 0f;
            var pick = SearchButton("Pick a Blendshapes Set from this avatar.", "Blendshapes Set", empty, () => {
                var list = names().OrderBy(name => name).ToArray();
                return list.Length > 0 ? new List<(string, string[])> { ("Blendshapes Set", list) } : new List<(string, string[])>();
            }, value => {
                var serialized = serializedObject();
                VAPEditorGUI.Store(serialized, path, property => property.stringValue = value);
            });
            var row = Row(field, pick);
            row.style.marginRight = 3f;
            return row;
        }

        internal static void SetMessages(VisualElement messages, List<(string text, HelpBoxMessageType type)> list) {
            string key = string.Join("|", list.Select(item => item.type + item.text));
            if (messages.userData as string == key) {
                return;
            }
            messages.userData = key;
            messages.Clear();
            foreach (var (text, type) in list) {
                messages.Add(new HelpBox(text, type));
            }
        }

        internal static HelpBoxMessageType Type(MessageType type) {
            if (type == MessageType.Error) {
                return HelpBoxMessageType.Error;
            } else if (type == MessageType.Warning) {
                return HelpBoxMessageType.Warning;
            } else if (type == MessageType.Info) {
                return HelpBoxMessageType.Info;
            } else {
                return HelpBoxMessageType.None;
            }
        }

        internal static HelpBox Status(long milliseconds, Func<(string text, MessageType type)> make) {
            var box = new HelpBox("", HelpBoxMessageType.None);
            void Refresh() {
                var (text, type) = make();
                SetVisible(box, !string.IsNullOrEmpty(text));
                box.text = text ?? "";
                box.messageType = Type(type);
            }
            Refresh();
            Every(box, milliseconds, Refresh);
            return box;
        }

        internal static Action Placeholder(TextField field, Func<string> text) {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.RegisterCallback<ChangeEvent<string>>(change => change.StopImmediatePropagation());
            label.style.position = Position.Absolute;
            label.style.left = 3f;
            label.style.top = 0f;
            label.style.bottom = 0f;
            label.style.unityTextAlign = TextAnchor.MiddleLeft;
            label.style.opacity = 0.5f;
            label.style.overflow = Overflow.Hidden;
            var input = field.Q(className: TextField.inputUssClassName);
            field.Add(label);
            if (input != null) {
                input.RegisterCallback<GeometryChangedEvent>(_ => {
                    label.style.left = input.layout.x + 3f;
                    label.style.right = field.layout.width - input.layout.xMax;
                });
            }
            void Update() {
                string value = text() ?? "";
                if (label.text != value) {
                    label.text = value;
                }
                SetVisible(label, string.IsNullOrEmpty(field.value) && !field.showMixedValue && !Focused(field) && !string.IsNullOrEmpty(value));
            }
            field.RegisterValueChangedCallback(_ => Update());
            field.RegisterCallback<FocusInEvent>(_ => Update());
            field.RegisterCallback<FocusOutEvent>(_ => Update());
            return Update;
        }

        internal static UnityEditor.UIElements.PropertyField Field(string path, GUIContent label) =>
            new UnityEditor.UIElements.PropertyField { bindingPath = path, label = label.text, tooltip = label.tooltip };

        internal static UnityEditor.UIElements.PropertyField Field(SerializedProperty property, GUIContent label) =>
            new UnityEditor.UIElements.PropertyField(property, label.text) { tooltip = label.tooltip };

        internal static UnityEditor.UIElements.ToolbarSearchField Search(Action<string> changed) {
            var field = new UnityEditor.UIElements.ToolbarSearchField();
            field.style.flexGrow = 1f;
            field.style.flexShrink = 1f;
            field.style.flexBasis = 0f;
            field.style.width = StyleKeyword.Auto;
            field.style.minWidth = 0f;
            field.style.marginLeft = 0f;
            field.style.marginRight = 4f;
            field.RegisterValueChangedCallback(change => changed(change.newValue ?? ""));
            return field;
        }

        internal static VisualElement Resizer(Func<float> get, Action<float> set) {
            var handle = new VisualElement { style = { height = 8f, alignItems = Align.Center, justifyContent = Justify.Center } };
            var grip = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 30f, height = 2f, backgroundColor = new Color(0.5f, 0.5f, 0.5f, 0.5f) } };
            handle.Add(grip);
            float start = 0f, height = 0f;
            bool dragging = false;
            handle.RegisterCallback<PointerEnterEvent>(_ => grip.style.backgroundColor = new Color(0.5f, 0.5f, 0.5f, 0.9f));
            handle.RegisterCallback<PointerLeaveEvent>(_ => {
                if (!dragging) {
                    grip.style.backgroundColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
                }
            });
            handle.RegisterCallback<PointerDownEvent>(pointerDown => {
                if (pointerDown.button != 0) {
                    return;
                }
                dragging = true;
                start = pointerDown.position.y;
                height = get();
                handle.CapturePointer(pointerDown.pointerId);
                pointerDown.StopPropagation();
            });
            handle.RegisterCallback<PointerMoveEvent>(pointerMove => {
                if (dragging) {
                    set(height + pointerMove.position.y - start);
                }
            });
            handle.RegisterCallback<PointerUpEvent>(pointerUp => {
                dragging = false;
                handle.ReleasePointer(pointerUp.pointerId);
                grip.style.backgroundColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            });
            return handle;
        }

        internal static VisualElement OnlyOne(string what, Func<Component> other, VisualElement content) {
            var root = new VisualElement();
            var box = new HelpBox("", HelpBoxMessageType.Error);
            root.Add(box);
            root.Add(content);
            void Refresh() {
                var found = other();
                SetVisible(box, found != null);
                SetVisible(content, found == null);
                if (found != null) {
                    box.text = VAPEditorGUI.OnlyOne(what, found);
                }
            }
            Refresh();
            Every(root, 300, Refresh);
            return root;
        }

    }

    internal class VAPPill : Toggle {
        const float Width = 28f, Height = 16f, Border = 1f, Gap = 1f;
        const float KnobSize = Height - 2f * (Border + Gap);
        const float Travel = Width - Height;

        readonly VisualElement track;
        readonly VisualElement knob;

        static Color OffColor => VAPUI.SkinColor(new Color(0.16f, 0.16f, 0.16f), new Color(0.58f, 0.58f, 0.58f));
        static Color FocusColor => VAPUI.SkinColor(new Color(0.5f, 0.7f, 0.95f), new Color(0.05f, 0.25f, 0.5f));

        internal VAPPill() {
            VAPUI.Margin(style, 0f);
            style.flexShrink = 0f;
            track = this.Q(className: inputUssClassName);
            VAPUI.SetVisible(this.Q(className: checkmarkUssClassName), false);
            var trackStyle = track.style;
            trackStyle.width = trackStyle.minWidth = Width;
            trackStyle.height = trackStyle.minHeight = Height;
            trackStyle.flexGrow = trackStyle.flexShrink = 0f;
            VAPUI.Padding(trackStyle, 0f);
            VAPUI.Frame(trackStyle, Border, Color.clear, Height / 2f);
            Animate(trackStyle, "background-color");
            knob = new VisualElement { pickingMode = PickingMode.Ignore };
            var knobStyle = knob.style;
            knobStyle.position = Position.Absolute;
            knobStyle.left = knobStyle.top = Gap;
            knobStyle.width = knobStyle.height = KnobSize;
            VAPUI.Radius(knobStyle, KnobSize / 2f);
            knobStyle.backgroundColor = VAPUI.SkinColor(new Color(0.85f, 0.85f, 0.85f), Color.white);
            Animate(knobStyle, "translate");
            track.Add(knob);
            RegisterCallback<FocusInEvent>(_ => VAPUI.BorderColor(track.style, FocusColor));
            RegisterCallback<FocusOutEvent>(_ => VAPUI.BorderColor(track.style, Color.clear));
            Show();
        }

        static void Animate(IStyle target, string property) {
            target.transitionProperty = new List<StylePropertyName> { property };
            target.transitionDuration = new List<TimeValue> { new TimeValue(100f, TimeUnit.Millisecond) };
        }

        void Show() {
            if (knob == null) {
                return;
            }
            float position = value ? Travel : 0f;
            if (showMixedValue) {
                position = Travel / 2f;
            }
            track.style.backgroundColor = value && !showMixedValue ? VAPUI.LinkColor : OffColor;
            knob.style.translate = new Translate(position, 0f);
        }

        public override void SetValueWithoutNotify(bool newValue) {
            base.SetValueWithoutNotify(newValue);
            Show();
        }

        protected override void UpdateMixedValueContent() => Show();
    }

    internal class VAPBox {
        internal const float Spacing = 6f;

        readonly string key;
        readonly bool persistent;
        readonly bool openByDefault;
        readonly bool collapsible;
        readonly Foldout foldout;
        readonly Toggle toggle;
        readonly VisualElement arrow;
        readonly Label title;
        readonly Label right;
        readonly VisualElement rightBox;
        VisualElement error;
        VisualElement footer;
        bool footerShown = true;
        Label disabledLabel;
        bool allowed = true;
        bool filled;

        internal VisualElement Root { get; }
        internal VisualElement Body => foldout.contentContainer;
        internal Func<SerializedProperty[]> Overrides { get; set; }
        internal bool Open => foldout.value;
        internal Action AfterRevert { get; set; }

        internal static VisualElement GrowInput(Toggle toggle) {
            var input = toggle.Q(className: Toggle.inputUssClassName) ?? toggle;
            input.style.flexGrow = 1f;
            input.style.minWidth = 0f;
            return input;
        }

        internal static void Style(VisualElement root, Foldout foldout) {
            root.style.marginTop = Spacing;
            VAPUI.Frame(root.style, 1f, VAPUI.Separator, 3f);
            var body = foldout.contentContainer.style;
            body.marginLeft = 0f;
            VAPUI.Padding(body, 4f);
            body.borderTopWidth = 1f;
            body.borderTopColor = VAPUI.Separator;
            var header = foldout.Q<Toggle>().style;
            header.height = 26f;
            VAPUI.Margin(header, 0f);
            header.paddingLeft = 4f;
        }

        internal static VAPBox Flat(string text) {
            var box = new VAPBox(null, text, collapsible: false);
            box.SetExpanded(true);
            var style = box.Root.style;
            box.Root.RegisterCallback<GeometryChangedEvent>(_ => {
                var before = box.Root.parent?.Children().TakeWhile(sibling => sibling != box.Root);
                bool spaced = before != null && before.Any(sibling => sibling.resolvedStyle.display != DisplayStyle.None && sibling.layout.height > 0f);
                style.marginTop = spaced ? 12f : 0f;
            });
            style.marginTop = 12f;
            VAPUI.BorderWidth(style, 0f);
            VAPUI.Radius(style, 0f);
            box.toggle.style.paddingLeft = 0f;
            box.toggle.style.height = 20f;
            box.title.style.marginLeft = 0f;
            box.rightBox.style.marginRight = 0f;
            box.Body.style.marginTop = 2f;
            box.Body.style.paddingLeft = box.Body.style.paddingRight = 0f;
            return box;
        }

        internal static VAPBox Group(string key, string text, string icon, bool open) {
            var box = new VAPBox(key, text, false, open);
            box.AddRight(new Image { image = VAPUI.PackageIcon(icon), pickingMode = PickingMode.Ignore, style = { width = 16f, height = 16f, flexShrink = 0f } });
            return box;
        }

        internal VAPBox(string key, string text, bool persistent = true, bool openByDefault = false, bool collapsible = true) {
            this.key = key;
            this.persistent = persistent;
            this.openByDefault = openByDefault;
            this.collapsible = collapsible;
            Root = new VisualElement();
            foldout = new Foldout { text = text, value = collapsible && IsOpen() };
            Style(Root, foldout);
            Body.style.paddingLeft = 10f;
            toggle = foldout.Q<Toggle>();
            arrow = toggle.Q(className: Foldout.checkmarkUssClassName);
            title = toggle.Q<Label>(className: Toggle.textUssClassName);
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.flexShrink = title.style.flexGrow = 0f;
            title.style.marginRight = 8f;
            if (!collapsible) {
                VAPUI.SetVisible(arrow, false);
                toggle.focusable = false;
                title.style.marginLeft = 4f;
            }
            rightBox = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexGrow = 1f, flexShrink = 1000f, minWidth = 0f, maxWidth = Length.Percent(60f), marginLeft = StyleKeyword.Auto, marginRight = 8f, flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.FlexEnd } };
            right = new Label { pickingMode = PickingMode.Ignore, style = { unityTextAlign = TextAnchor.MiddleRight, fontSize = 10f, flexShrink = 1f, minWidth = 0f, overflow = Overflow.Hidden, whiteSpace = WhiteSpace.NoWrap, textOverflow = TextOverflow.Ellipsis } };
            rightBox.Add(right);
            GrowInput(toggle).Add(rightBox);
            foldout.RegisterValueChangedCallback(change => {
                if (change.target != foldout) {
                    return;
                }
                if (!collapsible) {
                    foldout.SetValueWithoutNotify(change.previousValue);
                    return;
                }
                if (!allowed && change.newValue) {
                    foldout.SetValueWithoutNotify(false);
                    return;
                }
                SetOpen(change.newValue);
            });
            foldout.RegisterValueChangedCallback(_ => SyncFooter());
            toggle.RegisterCallback<PointerDownEvent>(down => BlockDisabled(down, down.button, down.ctrlKey), TrickleDown.TrickleDown);
            toggle.RegisterCallback<MouseDownEvent>(down => BlockDisabled(down, down.button, down.ctrlKey), TrickleDown.TrickleDown);
            VAPUI.ContextMenu(toggle, menu => {
                if (Overrides != null) {
                    VAPUI.ApplyRevertItems(menu, Overrides() ?? Array.Empty<SerializedProperty>(), AfterRevert);
                }
                Menu?.Invoke(menu);
            });
            Root.Add(foldout);
        }

        void BlockDisabled(EventBase down, int button, bool control) {
            if (!allowed && button == 0 && !control && !rightBox.Contains(down.target as VisualElement)) {
                down.StopImmediatePropagation();
            }
        }

        internal void Steps(List<string> steps) {
            VAPUI.SetVisible(title, false);
            var path = VAPMenuUI.Steps(steps);
            path.style.justifyContent = Justify.FlexStart;
            path.style.marginLeft = -VAPUI.Indent;
            rightBox.parent.Insert(rightBox.parent.IndexOf(rightBox), path);
        }

        internal Action<DropdownMenu> Menu { get; set; }

        internal void FillTitle() {
            filled = true;
            VAPMenuUI.FillTitle(Root, toggle);
        }

        internal VisualElement Footer() {
            if (footer == null) {
                footer = VAPUI.Row();
                footer.style.height = 26f;
                footer.style.paddingLeft = 4f;
                footer.style.paddingRight = 8f;
                footer.style.borderTopWidth = 1f;
                footer.style.borderTopColor = VAPUI.Separator;
                footer.style.borderBottomLeftRadius = footer.style.borderBottomRightRadius = 2f;
                foldout.hierarchy.Add(footer);
                SyncFooter();
            }
            return footer;
        }

        internal void ShowFooter(bool shown) {
            footerShown = shown;
            SyncFooter();
        }

        void SyncFooter() {
            if (footer != null) {
                VAPUI.SetVisible(footer, footerShown && foldout.value);
            }
        }

        internal void FlushBody() => Body.style.paddingLeft = 0f;

        internal void AddRight(VisualElement element) {
            element.RegisterCallback<PointerDownEvent>(pointerDown => pointerDown.StopPropagation());
            element.RegisterCallback<PointerUpEvent>(pointerUp => pointerUp.StopPropagation());
            element.RegisterCallback<ClickEvent>(click => click.StopPropagation());
            element.style.marginLeft = 4f;
            rightBox.Add(element);
        }

        internal void SetExpanded(bool open) {
            if (foldout.value != open) {
                foldout.SetValueWithoutNotify(open);
            }
            SyncFooter();
        }

        internal Action AddEnabled(Func<bool> get, Action<bool> set, Func<bool> locked, Func<bool> mixed = null, string tooltip = null) {
            var pill = new VAPPill();
            pill.RegisterValueChangedCallback(change => {
                if (change.target == pill) {
                    set(change.newValue);
                }
            });
            AddRight(pill);
            return () => {
                bool on = get();
                bool isLocked = locked();
                pill.tooltip = isLocked ? "Use Edit in Prefab to change it." : tooltip ?? "";
                pill.SetValueWithoutNotify(on);
                pill.showMixedValue = mixed != null && mixed();
                pill.SetEnabled(!isLocked);
            };
        }

        internal void SetError(string message) {
            if (error == null) {
                if (message == null) {
                    return;
                }
                error = VAPUI.ErrorBox(message);
                error.style.marginLeft = error.style.marginRight = 6f;
                error.style.marginBottom = 4f;
                foldout.hierarchy.Insert(1, error);
            }
            error.Q<Label>().text = message ?? "";
            VAPUI.SetVisible(error, message != null);
        }

        internal void SetDependencyDisabled(bool disabled) {
            if (disabledLabel == null) {
                disabledLabel = new Label("Disabled") { pickingMode = PickingMode.Ignore, style = { unityTextAlign = TextAnchor.MiddleRight, fontSize = 10f } };
                rightBox.Add(disabledLabel);
            }
            VAPUI.SetVisible(disabledLabel, disabled);
            VAPUI.SetVisible(right, !disabled);
            SetAllowed(!disabled, true);
        }

        internal void SetAllowed(bool on, bool keepOpenState = false) {
            if (allowed == on) {
                return;
            }
            allowed = on;
            arrow.style.opacity = on ? 1f : 0.4f;
            toggle.focusable = on && collapsible;
            title.style.color = on ? StyleKeyword.Null : (StyleColor)VAPUI.DisabledText;
            if (!collapsible) {
                return;
            }
            if (!on && foldout.value) {
                foldout.SetValueWithoutNotify(false);
                if (!keepOpenState) {
                    SetOpen(false);
                }
            } else if (on && keepOpenState && IsOpen()) {
                foldout.SetValueWithoutNotify(true);
            }
            SyncFooter();
        }

        internal void SetHeader(string left, string rightText, bool changed) {
            if (foldout.text != left) {
                foldout.text = left;
            }
            right.text = rightText ?? "";
            if (filled) {
                VAPMenuUI.SetEdge(toggle, changed, ExpressionsOverrides.Bar, false);
            } else {
                VAPUI.SetBar(Root, changed);
            }
        }

        bool IsOpen() => persistent ? EditorPrefs.GetBool(key, openByDefault) : SessionState.GetBool(key, openByDefault);

        void SetOpen(bool open) {
            if (persistent) {
                EditorPrefs.SetBool(key, open);
            } else {
                SessionState.SetBool(key, open);
            }
        }
    }
}
