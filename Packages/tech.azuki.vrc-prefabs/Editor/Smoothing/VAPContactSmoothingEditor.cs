#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    [CustomEditor(typeof(VAPSmoothing), true)]
    [CanEditMultipleObjects]
    public class VAPContactSmoothingEditor : UnityEditor.Editor {
        static readonly GUIContent ContactLabel = new GUIContent("Contact Parameter",
            "The VRC Contact Receiver parameter to smooth, from a component on this object.");
        static readonly GUIContent PhysBoneLabel = new GUIContent("PhysBone Parameter",
            "The VRC PhysBone IsGrabbed, IsPosed, Angle, Stretch or Squish parameter to smooth, from a component on this object.");
        static readonly GUIContent OutputLabel = new GUIContent("Output Parameter",
            "Animator parameter that receives the smoothed value. If empty, VAP/ followed by the input parameter.");
        static readonly GUIContent SmoothingLabel = new GUIContent("Smoothing Factor",
            "How fast the output follows the input. Custom sets your own speed.");
        static readonly GUIContent IncreaseLabel = new GUIContent("Rise Factor",
            "Smoothing used when the value goes up. None follows the input directly.");
        static readonly GUIContent DecreaseLabel = new GUIContent("Drop Factor",
            "Smoothing used when the value goes down. None follows the input directly.");
        const string LinkedTip = "Rise and drop use the same factor. Click to set them separately.";
        const string UnlinkedTip = "Rise and drop use separate factors. Click to use one factor for both.";
        static readonly GUIContent PassesLabel = new GUIContent("Passes",
            "Double smooths through an extra hidden step for a softer curve. Single moves the output straight toward the input.");
        static readonly GUIContent SpeedLabel = new GUIContent("Speed", "Higher follows faster. Touch is 8, Gesture is 20.");
        static readonly GUIContent TimerLabel = new GUIContent("Timer",
            "Also count, in seconds, how long the input is above 0. Goes back to 0 when it is.");
        static readonly GUIContent TimerStartLabel = new GUIContent("Start Above Value (>)",
            "The timer counts while the input is above this value and resets when it is at or below it.");
        static readonly GUIContent TimerResetLabel = new GUIContent("Reset Below Value (<=)",
            "The timer resets when the input is at or below this value. In between, a timer that has started keeps counting.");
        static readonly GUIContent TimerParameterLabel = new GUIContent("Timer Parameter",
            "Animator parameter that receives the touch time. If empty, the output parameter followed by Timer.");
        const string TimerLinkedTip = "The timer resets at the start value. Click to reset at a lower value.";
        const string TimerUnlinkedTip = "The timer resets at its own value. Click to reset at the start value.";

        static readonly GUIContent TransformLabel = new GUIContent("Transform Output",
            "Map the smoothed value and another parameter to the output with a 2D blend, like a PhysBone Stretch that fades in and out with a smoothed IsGrabbed.");
        static readonly GUIContent TransformByLabel = new GUIContent("Y Parameter",
            "Parameter used as the Y axis. It is not smoothed itself.");
        static readonly GUIContent BeforeLabel = new GUIContent("Apply Before Smoothing",
            "Transform the input before it is smoothed, so the smoothing follows the 2D blend result. Off transforms the smoothed value.");
        const string PointsTip = "Drag points in the graph to move them, hold Shift to move freely.";
        const string ValueTip = "Value at this point. With Apply Before Smoothing on it is what gets smoothed, otherwise it is the output.";

        bool PhysBone => target is VAPPhysBoneSmoothing;
        bool Single => targets.Length == 1;

        VisualElement content, messages, transformBody, timerBody, resetRow;
        Pick input, axis;
        Factor rise, drop;
        VAPBox transformBox, timerBox;
        System.Action transformEnabled, timerEnabled;

        static readonly string[] TransformPaths = {
            nameof(VAPSmoothing.transformOutput), nameof(VAPSmoothing.transformParameter), nameof(VAPSmoothing.transformBeforeSmoothing), nameof(VAPSmoothing.transformPoints),
        };

        static readonly string[] TimerPaths = {
            nameof(VAPSmoothing.timer), nameof(VAPSmoothing.timerParameter), nameof(VAPSmoothing.timerStart), nameof(VAPSmoothing.timerReset), nameof(VAPSmoothing.splitTimer),
        };
        TextField output, timerParameter;
        System.Action outputPlaceholder, timerPlaceholder;
        CartesianGraph graph;
        VAPList points;
        Button timerLink;
        string messagesKey;

        public override VisualElement CreateInspectorGUI() {
            var root = new VisualElement();
            content = new VisualElement();
            root.Add(content);
            input = new Pick(this, PhysBone ? PhysBoneLabel : ContactLabel, PhysBone ? nameof(VAPPhysBoneSmoothing.physBoneParameter) : nameof(VAPContactSmoothing.contactParameter),
                PhysBone ? "No PhysBone parameters found" : "No contacts found");
            content.Add(input.Root);
            rise = new Factor(this, nameof(VAPSmoothing.smoothing), nameof(VAPSmoothing.customSpeed), nameof(VAPSmoothing.splitSmoothing));
            drop = new Factor(this, nameof(VAPSmoothing.decreaseSmoothing), nameof(VAPSmoothing.decreaseCustomSpeed), null);
            content.Add(rise.Root);
            content.Add(drop.Root);
            content.Add(Field(nameof(VAPSmoothing.passes), PassesLabel));
            output = Text(nameof(VAPSmoothing.outputParameter), OutputLabel);
            outputPlaceholder = VAPUI.Placeholder(output, () => Single ? ContactSmoothingBuild.Output((VAPSmoothing)target, ContactSmoothingBuild.Input((VAPSmoothing)target)) : null);
            content.Add(output);

            transformBody = new VisualElement();
            axis = new Pick(this, TransformByLabel, nameof(VAPSmoothing.transformParameter), PhysBone ? "No PhysBone parameters found" : "No contacts found");
            transformBody.Add(axis.Root);
            transformBody.Add(Field(nameof(VAPSmoothing.transformBeforeSmoothing), BeforeLabel));
            graph = new CartesianGraph { tooltip = PointsTip };
            graph.style.marginTop = graph.style.marginBottom = 2f;
            graph.Moved = (index, position) => WritePoint(index, p => p.FindPropertyRelative(nameof(VAPSmoothing.TransformPoint.position)).vector2Value = position);
            graph.Picked = index => points.Select(index);
            transformBody.Add(graph);
            points = new VAPList(serializedObject, nameof(VAPSmoothing.transformPoints), PointRow, BindPoint, element => {
                element.FindPropertyRelative(nameof(VAPSmoothing.TransformPoint.position)).vector2Value = new Vector2(0.5f, 0.5f);
                element.FindPropertyRelative(nameof(VAPSmoothing.TransformPoint.value)).floatValue = 0f;
            }, Refresh);
            points.SelectionChanged = _ => Refresh();
            var header = VAPUI.Row(Column(VAPUI.Text("Pos X")), Column(VAPUI.Text("Pos Y")), Column(new Label("Value") { tooltip = ValueTip }));
            header.style.height = VAPUI.Line;
            points.Header(header);
            transformBody.Add(points.Root);
            transformBox = EnabledBox(nameof(VAPSmoothing.transformOutput), TransformLabel, transformBody, TransformPaths, out transformEnabled);
            content.Add(transformBox.Root);

            timerBody = new VisualElement();
            timerParameter = Text(nameof(VAPSmoothing.timerParameter), TimerParameterLabel);
            timerPlaceholder = VAPUI.Placeholder(timerParameter, () => {
                if (!Single) {
                    return null;
                }
                var c = (VAPSmoothing)target;
                string i = ContactSmoothingBuild.Input(c);
                return i == null ? null : i + "_Timer";
            });
            timerBody.Add(timerParameter);
            var start = new FloatField(TimerStartLabel.text) { bindingPath = nameof(VAPSmoothing.timerStart), tooltip = TimerStartLabel.tooltip };
            start.AddToClassList(BaseField<float>.alignedFieldUssClassName);
            timerLink = LinkButton(start.labelElement, () => Flip(nameof(VAPSmoothing.splitTimer)));
            start.RegisterValueChangedCallback(_ => ClampTimer(true));
            timerBody.Add(start);
            var reset = new FloatField(TimerResetLabel.text) { bindingPath = nameof(VAPSmoothing.timerReset), tooltip = TimerResetLabel.tooltip };
            reset.AddToClassList(BaseField<float>.alignedFieldUssClassName);
            reset.RegisterValueChangedCallback(_ => ClampTimer(false));
            resetRow = reset;
            timerBody.Add(reset);
            timerBox = EnabledBox(nameof(VAPSmoothing.timer), TimerLabel, timerBody, TimerPaths, out timerEnabled);
            content.Add(timerBox.Root);

            messages = new VisualElement();
            root.Add(messages);
            Refresh();
            VAPUI.Every(root, 200, Refresh);
            VAPInspectorHeader.Attach(root, PhysBone ? "VRC PhysBone Smoothing" : "VRC Contact Smoothing", this);
            return VAPPrefabLock.AddEditButton(root, this);
        }

        static VisualElement Column(VisualElement element) {
            VAPUI.Grow(element);
            element.style.marginRight = 4f;
            return element;
        }

        static PropertyField Field(string path, GUIContent label) => new PropertyField { bindingPath = path, label = label.text, tooltip = label.tooltip };

        static TextField Text(string path, GUIContent label) {
            var field = new TextField(label.text) { bindingPath = path, tooltip = label.tooltip };
            field.AddToClassList(BaseField<string>.alignedFieldUssClassName);
            return field;
        }

        VAPBox EnabledBox(string path, GUIContent label, VisualElement body, string[] paths, out System.Action refresh) {
            var box = new VAPBox("VAP.Smoothing." + path, label.text, false, false, false);
            box.Root.Q<UnityEngine.UIElements.Toggle>().tooltip = label.tooltip;
            box.Body.Add(body);
            refresh = box.AddEnabled(() => Prop(path).boolValue, on => {
                serializedObject.Update();
                serializedObject.FindProperty(path).boolValue = on;
                serializedObject.ApplyModifiedProperties();
                Refresh();
            }, () => false, () => Prop(path).hasMultipleDifferentValues);
            box.Overrides = () => paths.Select(p => serializedObject.FindProperty(p)).ToArray();
            box.AfterRevert = Refresh;
            return box;
        }

        void RefreshBox(VAPBox box, System.Action refresh, string path, string[] paths, GUIContent label, bool open) {
            var prop = serializedObject.FindProperty(path);
            bool on = prop.boolValue && !prop.hasMultipleDifferentValues;
            box.SetAllowed(on);
            box.SetExpanded(on && open);
            refresh();
            box.SetHeader(label.text, null, paths.Any(p => VRCFuryWrap.Changed(serializedObject.FindProperty(p))));
        }

        static Button LinkButton(VisualElement label, System.Action click) {
            var button = VAPUI.LinkButton(click);
            button.style.position = Position.Absolute;
            label.RegisterCallback<GeometryChangedEvent>(_ => {
                button.style.left = Mathf.Round(label.layout.xMax - 20f);
                button.style.top = Mathf.Round(label.layout.center.y - VAPUI.Line / 2f);
            });
            label.parent.Add(button);
            return button;
        }

        static void SetLink(Button button, SerializedProperty link, string linkedTip, string unlinkedTip) {
            bool linked = !link.boolValue || link.hasMultipleDifferentValues;
            VAPUI.SetLink(button, linked, linked ? linkedTip : unlinkedTip);
        }

        void Flip(string path) {
            serializedObject.Update();
            var link = serializedObject.FindProperty(path);
            link.boolValue = !link.boolValue || link.hasMultipleDifferentValues;
            serializedObject.ApplyModifiedProperties();
            Refresh();
        }

        void ClampTimer(bool startChanged) {
            serializedObject.Update();
            var split = serializedObject.FindProperty(nameof(VAPSmoothing.splitTimer));
            var start = serializedObject.FindProperty(nameof(VAPSmoothing.timerStart));
            var reset = serializedObject.FindProperty(nameof(VAPSmoothing.timerReset));
            if (!split.boolValue || split.hasMultipleDifferentValues || start.hasMultipleDifferentValues || reset.hasMultipleDifferentValues || reset.floatValue <= start.floatValue) {
                return;
            }
            if (startChanged) {
                start.floatValue = reset.floatValue;
            } else {
                reset.floatValue = start.floatValue;
            }
            serializedObject.ApplyModifiedProperties();
        }

        class Pick {
            readonly VAPContactSmoothingEditor editor;
            readonly string path, empty;
            readonly PopupField<string> popup;
            List<string> found = new List<string>();
            string key;

            internal VisualElement Root => popup;

            internal Pick(VAPContactSmoothingEditor editor, GUIContent label, string path, string empty) {
                this.editor = editor;
                this.path = path;
                this.empty = empty;
                popup = new PopupField<string>(label.text, new List<string> { "" }, 0) { tooltip = label.tooltip };
                popup.AddToClassList(BaseField<string>.alignedFieldUssClassName);
                popup.RegisterValueChangedCallback(e => {
                    int index = popup.index;
                    if (index < 0 || index >= found.Count) {
                        return;
                    }
                    editor.serializedObject.Update();
                    editor.serializedObject.FindProperty(path).stringValue = found[index];
                    editor.serializedObject.ApplyModifiedProperties();
                });
                VAPUI.ContextMenu(popup, menu => VAPUI.ApplyRevertItems(menu, new[] { editor.Prop(path) }, null));
            }

            internal void Refresh(List<string> parameters, string current) {
                found = parameters;
                var options = found.Select(VAPEditorGUI.MenuName).ToList();
                int index = current == null ? -1 : found.IndexOf(current);
                if (current != null && index < 0) {
                    index = options.Count;
                    options.Add(VAPEditorGUI.MenuName(current) + " (missing)");
                }
                bool none = options.Count == 0;
                if (none) {
                    options.Add(empty);
                    index = 0;
                }
                string next = string.Join("|", options) + "|" + index;
                if (next != key) {
                    key = next;
                    popup.choices = options;
                    popup.SetValueWithoutNotify(options[Mathf.Max(index, 0)]);
                }
                popup.SetEnabled(!none);
                VAPUI.MarkOverride(popup, editor.Prop(path).prefabOverride);
            }
        }

        class Factor {
            readonly VAPContactSmoothingEditor editor;
            readonly string path, customPath;
            readonly PopupField<string> popup;
            readonly FloatField speed;
            readonly Button link;
            List<string> values = new List<string>();
            string key;

            internal VisualElement Root => popup;

            internal Factor(VAPContactSmoothingEditor editor, string path, string customPath, string linkPath) {
                this.editor = editor;
                this.path = path;
                this.customPath = customPath;
                popup = new PopupField<string>(SmoothingLabel.text, new List<string> { "" }, 0);
                popup.AddToClassList(BaseField<string>.alignedFieldUssClassName);
                popup.RegisterValueChangedCallback(e => {
                    int index = popup.index;
                    if (index < 0 || index >= values.Count) {
                        return;
                    }
                    editor.serializedObject.Update();
                    editor.serializedObject.FindProperty(path).stringValue = values[index];
                    editor.serializedObject.ApplyModifiedProperties();
                    editor.Refresh();
                });
                speed = new FloatField { bindingPath = customPath, tooltip = SpeedLabel.tooltip };
                VAPUI.Grow(speed);
                speed.style.marginRight = 0f;
                popup.Add(speed);
                if (linkPath != null) {
                    link = LinkButton(popup.labelElement, () => editor.Flip(linkPath));
                }
                VAPUI.ContextMenu(popup, menu => VAPUI.ApplyRevertItems(menu, new[] { editor.Prop(path), editor.Prop(customPath) }, null));
            }

            internal void Refresh(GUIContent label, bool allowNone, SerializedProperty linkProp) {
                popup.label = label.text;
                popup.tooltip = label.tooltip;
                var smoothing = editor.serializedObject.FindProperty(path);
                values = SmoothingSpeeds.Entries.Select(e => e.name).Append("").ToList();
                if (allowNone) {
                    values.Add(VAPSmoothing.None);
                }
                var options = values.Select(Display).ToList();
                string current = smoothing.stringValue;
                int index = values.IndexOf(current);
                if (index < 0) {
                    index = options.Count;
                    options.Add(current + " (missing)");
                }
                string next = string.Join("|", options) + "|" + index;
                if (next != key) {
                    key = next;
                    popup.choices = options;
                    popup.SetValueWithoutNotify(options[index]);
                }
                popup.showMixedValue = smoothing.hasMultipleDifferentValues;
                bool custom = !smoothing.hasMultipleDifferentValues && string.IsNullOrEmpty(smoothing.stringValue);
                speed.style.display = custom ? DisplayStyle.Flex : DisplayStyle.None;
                var input = popup.Q(className: BasePopupField<string, string>.inputUssClassName);
                if (input != null) {
                    VAPUI.Grow(input);
                    input.style.marginRight = custom ? 4f : 0f;
                }
                VAPUI.MarkOverride(popup, smoothing.prefabOverride);
                if (link != null && linkProp != null) {
                    SetLink(link, linkProp, LinkedTip, UnlinkedTip);
                }
            }
        }

        SerializedProperty Prop(string path) {
            serializedObject.Update();
            return serializedObject.FindProperty(path);
        }

        VAPListRow PointRow() {
            var row = new VAPListRow();
            var x = new FloatField();
            var y = new FloatField();
            var value = new FloatField();
            x.RegisterValueChangedCallback(e => WritePoint(row.Index, p => {
                var position = p.FindPropertyRelative(nameof(VAPSmoothing.TransformPoint.position));
                position.vector2Value = new Vector2(e.newValue, position.vector2Value.y);
            }));
            y.RegisterValueChangedCallback(e => WritePoint(row.Index, p => {
                var position = p.FindPropertyRelative(nameof(VAPSmoothing.TransformPoint.position));
                position.vector2Value = new Vector2(position.vector2Value.x, e.newValue);
            }));
            value.RegisterValueChangedCallback(e => WritePoint(row.Index, p => p.FindPropertyRelative(nameof(VAPSmoothing.TransformPoint.value)).floatValue = e.newValue));
            var line = VAPUI.Row(Column(x), Column(y), Column(value));
            line.style.marginTop = line.style.marginBottom = 1f;
            row.Root.Add(line);
            return row;
        }

        void BindPoint(VAPListRow row, SerializedProperty element, bool added) {
            var fields = row.Root.Query<FloatField>().ToList();
            var position = element.FindPropertyRelative(nameof(VAPSmoothing.TransformPoint.position));
            var value = element.FindPropertyRelative(nameof(VAPSmoothing.TransformPoint.value));
            VAPUI.Set(fields[0], position.vector2Value.x);
            VAPUI.Set(fields[1], position.vector2Value.y);
            VAPUI.Set(fields[2], value.floatValue);
            VAPUI.SetOverride(fields[0], !added && position.prefabOverride);
            VAPUI.SetOverride(fields[1], !added && position.prefabOverride);
            VAPUI.SetOverride(fields[2], !added && value.prefabOverride);
        }

        void WritePoint(int index, System.Action<SerializedProperty> set) {
            serializedObject.Update();
            var list = serializedObject.FindProperty(nameof(VAPSmoothing.transformPoints));
            if (index < 0 || index >= list.arraySize) {
                return;
            }
            set(list.GetArrayElementAtIndex(index));
            serializedObject.ApplyModifiedProperties();
            Refresh();
        }

        void Refresh() {
            if (target == null || serializedObject == null) {
                return;
            }
            serializedObject.Update();
            var c = (VAPSmoothing)target;
            content.SetEnabled(!targets.Any(VAPPrefabLock.IsFromPrefab));
            input.Root.style.display = Single ? DisplayStyle.Flex : DisplayStyle.None;
            if (Single) {
                input.Refresh(ContactSmoothingBuild.Parameters(c), ContactSmoothingBuild.Input(c));
            }
            var split = serializedObject.FindProperty(nameof(VAPSmoothing.splitSmoothing));
            bool splitOn = split.boolValue && !split.hasMultipleDifferentValues;
            rise.Refresh(splitOn ? IncreaseLabel : SmoothingLabel, splitOn, split);
            drop.Root.style.display = splitOn ? DisplayStyle.Flex : DisplayStyle.None;
            if (splitOn) {
                drop.Refresh(DecreaseLabel, true, null);
            }
            outputPlaceholder();
            timerPlaceholder();

            var transform = serializedObject.FindProperty(nameof(VAPSmoothing.transformOutput));
            RefreshBox(transformBox, transformEnabled, nameof(VAPSmoothing.transformOutput), TransformPaths, TransformLabel, Single);
            if (Single && transform.boolValue) {
                string inputName = ContactSmoothingBuild.Input(c);
                string axisName = ContactSmoothingBuild.Axis(c, inputName);
                axis.Refresh(ContactSmoothingBuild.Parameters(c), axisName);
                var before = serializedObject.FindProperty(nameof(VAPSmoothing.transformBeforeSmoothing));
                string xName = VAPEditorGUI.MenuName(inputName ?? "Input") + (before.boolValue ? "" : " (smoothed)");
                var list = serializedObject.FindProperty(nameof(VAPSmoothing.transformPoints));
                var values = Enumerable.Range(0, list.arraySize).Select(i => {
                    var e = list.GetArrayElementAtIndex(i);
                    return (e.FindPropertyRelative(nameof(VAPSmoothing.TransformPoint.position)).vector2Value, e.FindPropertyRelative(nameof(VAPSmoothing.TransformPoint.value)).floatValue);
                }).ToList();
                graph.Set(values, points.Selected, xName, VAPEditorGUI.MenuName(axisName ?? "None"));
                points.Refresh(true);
            }

            RefreshBox(timerBox, timerEnabled, nameof(VAPSmoothing.timer), TimerPaths, TimerLabel, true);
            var splitTimer = serializedObject.FindProperty(nameof(VAPSmoothing.splitTimer));
            SetLink(timerLink, splitTimer, TimerLinkedTip, TimerUnlinkedTip);
            resetRow.style.display = splitTimer.boolValue && !splitTimer.hasMultipleDifferentValues ? DisplayStyle.Flex : DisplayStyle.None;

            RefreshMessages(c);
        }

        void RefreshMessages(VAPSmoothing c) {
            var list = new List<(string text, HelpBoxMessageType type)>();
            if (Single) {
                if (VAPAvatar.Descriptor(c) != null && ContactSmoothingBuild.SmoothedBy(c) is VAPSmoothing owner) {
                    list.Add(($"This does nothing because {ContactSmoothingBuild.Input(c)} is already smoothed on {owner.name}.", HelpBoxMessageType.Error));
                } else if (ContactSmoothingBuild.Problem(c, ContactSmoothingBuild.Resolve(c)) is string problem) {
                    list.Add((problem, HelpBoxMessageType.Warning));
                } else {
                    foreach (var (name, by) in ContactSmoothingBuild.Repeats(c)) {
                        list.Add((ContactSmoothingBuild.RepeatMessage(name, by), HelpBoxMessageType.Error));
                    }
                }
            }
            string key = string.Join("|", list.Select(x => x.type + x.text));
            if (key == messagesKey) {
                return;
            }
            messagesKey = key;
            messages.Clear();
            foreach (var (text, type) in list) {
                messages.Add(new HelpBox(text, type));
            }
        }

        static string Display(string value) {
            if (value == "") {
                return "Custom";
            }

            var entry = SmoothingSpeeds.Find(value);
            return entry == null ? value : $"{entry.name} ({entry.speed.ToString(System.Globalization.CultureInfo.InvariantCulture)})";
        }
    }
}
#endif
