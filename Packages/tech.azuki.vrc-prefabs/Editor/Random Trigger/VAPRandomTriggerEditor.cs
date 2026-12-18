using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    [CustomEditor(typeof(VAPRandomTrigger))]
    [CanEditMultipleObjects]
    public class VAPRandomTriggerEditor : UnityEditor.Editor {
        const float ValueWidth = 50f;

        bool Single => targets.Length == 1;

        VisualElement content, messages;
        readonly List<Action> linkRefreshers = new List<Action>();
        readonly List<VisualElement> repeatFields = new List<VisualElement>();
        VAPList outputs;
        string messagesKey;

        public override VisualElement CreateInspectorGUI() {
            var root = new VisualElement();
            content = new VisualElement();
            root.Add(content);
            outputs = new VAPList(serializedObject, nameof(VAPRandomTrigger.outputs), MakeOutput, BindOutput, element => {
                element.FindPropertyRelative(nameof(VAPRandomTrigger.Output.parameter)).stringValue = "";
                element.FindPropertyRelative(nameof(VAPRandomTrigger.Output.value)).floatValue = 1f;
            }, Refresh);
            linkRefreshers.Clear();
            repeatFields.Clear();
            foreach (var (title, description, paths) in Sections) {
                var section = VAPUI.Section(content, title, description, true);
                foreach (string path in paths) {
                    var pair = Pairs.FirstOrDefault(item => item.shortest == path || item.longest == path);
                    VisualElement field = null;
                    if (path == nameof(VAPRandomTrigger.phaseUpEnd)) {
                        field = Phases();
                    } else if (pair.shortest != null && pair.split != null) {
                        if (path == pair.shortest) {
                            field = LinkedPair(pair.shortest, pair.longest, pair.split, pair.linkedLabel);
                        }
                    } else if (pair.shortest != null) {
                        field = IntervalField(path, Labels[path], pair.shortest, pair.longest);
                    } else {
                        field = Field(path, Labels[path]);
                    }
                    if (field == null) {
                        continue;
                    }
                    section.Add(field);
                    if (path == nameof(VAPRandomTrigger.repeatChance) || path == nameof(VAPRandomTrigger.repeatIntervalMin) || path == nameof(VAPRandomTrigger.repeatIntervalMax)) {
                        repeatFields.Add(field);
                    }
                }
            }
            VAPUI.Section(content, "Outputs", "Each trigger picks one parameter at random and sets it to its value. It is 0 otherwise.", true).Add(outputs.Root);
            messages = new VisualElement();
            root.Add(messages);
            Refresh();
            VAPUI.Every(root, 200, Refresh);
            VAPInspectorHeader.Attach(root, "VRC Random Trigger", this);
            return VAPPrefabLock.AddEditButton(root, this);
        }

        static readonly (string title, string description, string[] paths)[] Sections = {
            ("Timing", "Waits a random time between the shortest and longest interval, then sets the parameter for a random time between the shortest and longest duration. Phase Transition and Phases set how it rises, stays and falls.", new[] { nameof(VAPRandomTrigger.intervalMin), nameof(VAPRandomTrigger.intervalMax), nameof(VAPRandomTrigger.duration), nameof(VAPRandomTrigger.durationMax), nameof(VAPRandomTrigger.phaseTransition), nameof(VAPRandomTrigger.phaseUpEnd) }),
            ("Repeat", "By chance, triggers the same parameter again after a random delay between the shortest and longest interval, up to a set number of times.", new[] { nameof(VAPRandomTrigger.maxRepeats), nameof(VAPRandomTrigger.repeatChance), nameof(VAPRandomTrigger.repeatIntervalMin), nameof(VAPRandomTrigger.repeatIntervalMax) }),
            ("Control", "An optional Bool that turns triggering on and off, and whether other players see the same triggers.", new[] { nameof(VAPRandomTrigger.activeParameter), nameof(VAPRandomTrigger.remoteSyncedTriggers) }),
        };

        static readonly Dictionary<string, string> Labels = new Dictionary<string, string> {
            [nameof(VAPRandomTrigger.intervalMin)] = "Shortest Interval",
            [nameof(VAPRandomTrigger.intervalMax)] = "Longest Interval",
            [nameof(VAPRandomTrigger.duration)] = "Shortest Duration",
            [nameof(VAPRandomTrigger.durationMax)] = "Longest Duration",
            [nameof(VAPRandomTrigger.phaseTransition)] = "Phase Transition",
            [nameof(VAPRandomTrigger.repeatChance)] = "Repeat Chance",
            [nameof(VAPRandomTrigger.maxRepeats)] = "Max Repeats",
            [nameof(VAPRandomTrigger.repeatIntervalMin)] = "Shortest Interval",
            [nameof(VAPRandomTrigger.repeatIntervalMax)] = "Longest Interval",
            [nameof(VAPRandomTrigger.activeParameter)] = "Active Parameter",
            [nameof(VAPRandomTrigger.remoteSyncedTriggers)] = "Remote Synced Triggers",
        };

        void KeepIntervalOrder(string shortestPath, string longestPath, bool shortestChanged) {
            serializedObject.Update();
            var shortest = serializedObject.FindProperty(shortestPath);
            var longest = serializedObject.FindProperty(longestPath);
            shortest.floatValue = Mathf.Max(0f, shortest.floatValue);
            longest.floatValue = Mathf.Max(0f, longest.floatValue);
            if (shortest.hasMultipleDifferentValues || longest.hasMultipleDifferentValues || shortest.floatValue <= longest.floatValue) {
                return;
            }
            if (shortestChanged) {
                longest.floatValue = shortest.floatValue;
            } else {
                shortest.floatValue = longest.floatValue;
            }
            serializedObject.ApplyModifiedProperties();
        }

        static readonly (string shortest, string longest, string split, string linkedLabel)[] Pairs = {
            (nameof(VAPRandomTrigger.intervalMin), nameof(VAPRandomTrigger.intervalMax), nameof(VAPRandomTrigger.splitInterval), "Interval"),
            (nameof(VAPRandomTrigger.duration), nameof(VAPRandomTrigger.durationMax), nameof(VAPRandomTrigger.splitDuration), "Duration"),
            (nameof(VAPRandomTrigger.repeatIntervalMin), nameof(VAPRandomTrigger.repeatIntervalMax), null, null),
        };

        VisualElement LinkedPair(string shortestPath, string longestPath, string splitPath, string linkedLabel) {
            var container = new VisualElement();
            var shortest = IntervalField(shortestPath, Labels[shortestPath], shortestPath, longestPath);
            var longest = IntervalField(longestPath, Labels[longestPath], shortestPath, longestPath);
            shortest.RegisterValueChangedCallback(_ => MatchWhenLinked(shortestPath, longestPath, splitPath));
            var link = VAPUI.LabelLinkButton(shortest.labelElement, () => {
                var split = VAPEditorGUI.Fresh(serializedObject, splitPath);
                split.boolValue = !split.boolValue || split.hasMultipleDifferentValues;
                serializedObject.ApplyModifiedProperties();
                MatchWhenLinked(shortestPath, longestPath, splitPath);
                Refresh();
            });
            container.Add(shortest);
            container.Add(longest);
            linkRefreshers.Add(() => {
                var split = serializedObject.FindProperty(splitPath);
                bool separate = split.boolValue && !split.hasMultipleDifferentValues;
                VAPUI.SetLink(link, !separate);
                shortest.label = separate ? Labels[shortestPath] : linkedLabel;
                VAPUI.SetVisible(longest, separate);
            });
            return container;
        }

        void MatchWhenLinked(string shortestPath, string longestPath, string splitPath) {
            serializedObject.Update();
            var split = serializedObject.FindProperty(splitPath);
            var shortest = serializedObject.FindProperty(shortestPath);
            var longest = serializedObject.FindProperty(longestPath);
            if (split.boolValue || split.hasMultipleDifferentValues || shortest.hasMultipleDifferentValues || Mathf.Approximately(shortest.floatValue, longest.floatValue)) {
                return;
            }
            longest.floatValue = shortest.floatValue;
            serializedObject.ApplyModifiedProperties();
        }

        FloatField IntervalField(string path, string label, string shortestPath, string longestPath) {
            var field = new FloatField(label) { bindingPath = path, isDelayed = true };
            field.AddToClassList(BaseField<float>.alignedFieldUssClassName);
            field.RegisterValueChangedCallback(_ => KeepIntervalOrder(shortestPath, longestPath, path == shortestPath));
            return field;
        }

        VisualElement Phases() {
            var slider = new MinMaxSlider("Phases", 0f, 0f, 0f, 1f);
            slider.AddToClassList(BaseField<float>.alignedFieldUssClassName);
            VAPUI.Grow(slider);
            var values = new Label { style = { width = 180f, unityTextAlign = TextAnchor.MiddleRight } };
            slider.RegisterValueChangedCallback(change => {
                VAPEditorGUI.Store(serializedObject, nameof(VAPRandomTrigger.phaseUpEnd), property => property.floatValue = Mathf.Round(Mathf.Clamp01(change.newValue.x) * 100f) / 100f);
                VAPEditorGUI.Store(serializedObject, nameof(VAPRandomTrigger.phaseStayEnd), property => property.floatValue = Mathf.Round(Mathf.Clamp01(change.newValue.y) * 100f) / 100f);
                Refresh();
            });
            var row = VAPUI.Row(slider, values);
            linkRefreshers.Add(() => {
                var upEnd = serializedObject.FindProperty(nameof(VAPRandomTrigger.phaseUpEnd));
                var stayEnd = serializedObject.FindProperty(nameof(VAPRandomTrigger.phaseStayEnd));
                float up = Mathf.Clamp01(Mathf.Min(upEnd.floatValue, stayEnd.floatValue));
                float stay = Mathf.Clamp01(Mathf.Max(upEnd.floatValue, stayEnd.floatValue));
                slider.SetValueWithoutNotify(new Vector2(up, stay));
                values.text = "Rise " + Percent(up) + " / Hold " + Percent(stay - up) + " / Fall " + Percent(1f - stay);
                VAPUI.MarkOverride(slider, upEnd.prefabOverride || stayEnd.prefabOverride);
            });
            VAPUI.ContextMenu(slider, menu => VAPUI.ApplyRevertItems(menu, new[] { serializedObject.FindProperty(nameof(VAPRandomTrigger.phaseUpEnd)), serializedObject.FindProperty(nameof(VAPRandomTrigger.phaseStayEnd)) }, Refresh));
            return row;
        }

        static string Percent(float value) => Mathf.RoundToInt(value * 100f) + "%";

        static PropertyField Field(string path, string label) => new PropertyField { bindingPath = path, label = label };

        VAPListRow MakeOutput() {
            var row = new VAPListRow();
            var parameter = new TextField("Parameter");
            var value = new FloatField("Value");
            parameter.RegisterValueChangedCallback(change => Write(row.Index, property => property.FindPropertyRelative(nameof(VAPRandomTrigger.Output.parameter)).stringValue = change.newValue));
            value.RegisterValueChangedCallback(change => Write(row.Index, property => property.FindPropertyRelative(nameof(VAPRandomTrigger.Output.value)).floatValue = change.newValue));
            row.Root.Add(Line(parameter, value));
            return row;
        }

        static VisualElement Line(TextField parameter, FloatField value) {
            foreach (var label in new[] { parameter.labelElement, value.labelElement }) {
                label.style.minWidth = label.style.width = StyleKeyword.Auto;
                label.style.marginRight = 4f;
            }
            VAPUI.Grow(parameter);
            parameter.style.marginLeft = 0f;
            parameter.style.marginRight = 4f;
            value.style.width = ValueWidth + 44f;
            value.style.flexShrink = 0f;
            value.style.marginLeft = value.style.marginRight = 0f;
            var line = VAPUI.Row(parameter, value);
            line.style.marginTop = line.style.marginBottom = 1f;
            return line;
        }

        void BindOutput(VAPListRow row, SerializedProperty element, bool added) {
            var parameter = row.Root.Q<TextField>();
            var value = row.Root.Q<FloatField>();
            var parameterProperty = element.FindPropertyRelative(nameof(VAPRandomTrigger.Output.parameter));
            var valueProperty = element.FindPropertyRelative(nameof(VAPRandomTrigger.Output.value));
            VAPUI.Set(parameter, parameterProperty.stringValue);
            VAPUI.Set(value, valueProperty.floatValue);
            VAPUI.SetOverride(parameter, !added && parameterProperty.prefabOverride);
            VAPUI.SetOverride(value, !added && valueProperty.prefabOverride);
        }

        void Write(int index, Action<SerializedProperty> set) {
            var items = VAPEditorGUI.Fresh(serializedObject, nameof(VAPRandomTrigger.outputs));
            if (index < 0 || index >= items.arraySize) {
                return;
            }
            set(items.GetArrayElementAtIndex(index));
            serializedObject.ApplyModifiedProperties();
        }

        void Refresh() {
            if (target == null || serializedObject == null) {
                return;
            }
            serializedObject.Update();
            bool locked = targets.Any(VAPPrefabLock.IsFromPrefab);
            content.SetEnabled(!locked);
            foreach (var refresh in linkRefreshers) {
                refresh();
            }
            var maxRepeats = serializedObject.FindProperty(nameof(VAPRandomTrigger.maxRepeats));
            bool repeats = maxRepeats.hasMultipleDifferentValues || maxRepeats.intValue > 0;
            foreach (var field in repeatFields) {
                field.SetEnabled(repeats);
            }
            VAPUI.SetVisible(outputs.Root, Single);
            outputs.Refresh(!locked && Single, !locked && Single);
            RefreshMessages((VAPRandomTrigger)target);
        }

        void RefreshMessages(VAPRandomTrigger trigger) {
            var list = new List<(string text, HelpBoxMessageType type)>();
            if (Single) {
                if (RandomTriggerBuild.Problem(trigger) is string problem) {
                    list.Add((problem, HelpBoxMessageType.Warning));
                }
                foreach (var (name, by) in RandomTriggerBuild.Repeats(trigger)) {
                    list.Add((RandomTriggerBuild.RepeatMessage(name, by), HelpBoxMessageType.Error));
                }
                var synced = RandomTriggerBuild.SyncedParameters(trigger).ToList();
                if (synced.Count > 0) {
                    list.Add(($"Uses {synced.Count} synced bit{(synced.Count == 1 ? "" : "s")}: " + string.Join(", ", synced) + ".", HelpBoxMessageType.Info));
                }
            }
            string key = string.Join("|", list.Select(item => item.type + item.text));
            if (key == messagesKey) {
                return;
            }
            messagesKey = key;
            messages.Clear();
            foreach (var (text, type) in list) {
                messages.Add(new HelpBox(text, type));
            }
        }
    }
}
