using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;

namespace VAP.Editor {
    internal class ParameterNamesSpec {
        internal string Title;
        internal string Id;
        internal string EnabledField;
        internal string ArrayField;
        internal Func<VAPExpressions, bool> Enabled;
        internal Func<VAPExpressions, List<VAPExpressions.ParameterName>> Names;
        internal Func<VAPExpressions, List<(string key, string name, string group, string type, string range, bool renamed)>> Shown;
        internal Func<VAPExpressions, string, string> NameProblem;
        internal Func<string, string, bool> Shared = (first, second) => first == second;
        internal Dictionary<string, string> Labels;
        internal Func<VRCAvatarDescriptor, bool> Missing;
        internal string MissingText;
        internal string Description;
        internal string EnabledTooltip;

        static HashSet<OldPrefab> Kinds(VAPExpressions expressions) {
            var descriptor = expressions != null ? VAPAvatar.Descriptor(expressions) : null;
            return EyeLookBuild.Compatible(descriptor != null ? descriptor.gameObject : null);
        }

        internal static readonly ParameterNamesSpec EyeLook = new ParameterNamesSpec {
            Title = "Eye Look Parameters",
            Id = "EyeLookNames",
            EnabledField = nameof(VAPExpressions.eyeLookParameters),
            ArrayField = nameof(VAPExpressions.eyeLookNames),
            Enabled = expressions => expressions.eyeLookParameters,
            Names = expressions => expressions.eyeLookNames,
            Shown = expressions => EyeLookBuild.Shown(Kinds(expressions)).Concat(PupilDilationBuild.Shown()).ToList(),
            NameProblem = (expressions, key) => PupilDilationBuild.IsKey(key) ? PupilDilationBuild.NameProblem(expressions, key) : EyeLookBuild.NameProblem(expressions, key, Kinds(expressions)),
            Shared = PupilDilationBuild.Shared,
            Labels = new Dictionary<string, string>(PupilDilationBuild.Labels) {
                { "sens", "Eye Tracking Sensitivity" }, { "derp", "Derpy Eyes" }, { "blink", "Simulated Blinking" },
                { "overL", "Left Blink Override" }, { "overR", "Right Blink Override" },
                { "fadeL", "Left Fade" }, { "fadeR", "Right Fade" }, { "vFadeL", "Left Vertical Fade" }, { "vFadeR", "Right Vertical Fade" },
                { "oLX", "Left Eye X" }, { "oLY", "Left Eye Y" }, { "oRX", "Right Eye X" }, { "oRY", "Right Eye Y" },
                { "oLidL", "Left Eyelid" }, { "oLidR", "Right Eyelid" }, { "blinkL", "Left Blink" }, { "blinkR", "Right Blink" },
                { "ftLidL", "Left Tracked Eyelid" }, { "ftLidR", "Right Tracked Eyelid" },
                { "ftLX", "Left Tracked Eye X" }, { "ftLY", "Left Tracked Eye Y" }, { "ftRX", "Right Tracked Eye X" }, { "ftRY", "Right Tracked Eye Y" },
            },
            Missing = descriptor => descriptor.GetComponentInChildren<VAPEyeLook>(true) == null,
            MissingText = "This avatar has no VRC Eye Look, so these won't do anything.",
            EnabledTooltip = "Uses the parameters picked here for VRC Eye Look.",
            Description = "Picks the existing parameters to use for each VRC Eye Look parameter, so the avatar's animators keep their own names.",
        };
    }

    internal class ParameterNamesGUI {
        const float TypeWidth = 50f;

        readonly UnityEditor.Editor editor;
        readonly ParameterNamesSpec specification;
        readonly VAPBox box;
        readonly VisualElement body = new VisualElement();
        readonly Dictionary<string, (VisualElement row, Button field, Image status)> rows = new Dictionary<string, (VisualElement, Button, Image)>();
        string key;
        Action enabled;

        VAPExpressions Owner => editor.target as VAPExpressions;
        SerializedObject Serialized => editor.serializedObject;

        internal VisualElement Root => box.Root;

        bool Instance => Owner != null && PrefabUtility.IsPartOfPrefabInstance(Owner);

        (List<(string name, string type)> expression, List<(string controller, string name, string type)> animator) availableCache;
        string availableKey;

        static bool IsInput((string key, string name, string group, string type, string range, bool renamed) field) => field.group == "Expression Parameters Inputs";

        static bool Matches((List<(string name, string type)> expression, List<(string controller, string name, string type)> animator) available,
            (string key, string name, string group, string type, string range, bool renamed) field, string value) =>
            IsInput(field) ? available.expression.Any(parameter => parameter.name == value && parameter.type == field.type) : available.animator.Any(parameter => parameter.name == value && parameter.type == field.type);

        List<(string group, string[] names)> Options((string key, string name, string group, string type, string range, bool renamed) field) {
            var expressions = Owner;
            var available = Available();
            var taken = new HashSet<string>(specification.Shown(expressions).Where(candidate => !specification.Shared(candidate.key, field.key)).Select(candidate => candidate.name).Where(candidate => candidate != field.name));
            if (expressions != null) {
                taken.UnionWith(specification.Names(expressions).Where(entry => entry != null && !specification.Shared(entry.key, field.key) && !string.IsNullOrEmpty(entry.name)).Select(entry => entry.name));
            }
            if (IsInput(field)) {
                var names = available.expression.Where(parameter => parameter.type == field.type && !taken.Contains(parameter.name)).Select(parameter => parameter.name).Distinct().ToArray();
                return names.Length > 0 ? new List<(string, string[])> { ("Expression Parameters", names) } : new List<(string, string[])>();
            }
            return available.animator.Where(parameter => parameter.type == field.type && !taken.Contains(parameter.name)).GroupBy(parameter => parameter.controller)
                .Select(group => (group.Key, group.Select(parameter => parameter.name).Distinct().ToArray())).ToList();
        }

        (List<(string name, string type)> expression, List<(string controller, string name, string type)> animator) Available() {
            var expressions = Owner;
            var controllers = EyeLookBuild.Controllers(expressions).Where(controller => controller != null).ToList();
            var parameters = expressions != null ? expressions.ParameterAssets().Where(asset => asset != null && asset.parameters != null).SelectMany(asset => asset.parameters).ToArray() : null;
            string next = string.Join(",", controllers.Select(controller => controller.GetInstanceID() + ":" + string.Join(";", controller.parameters.Select(parameter => parameter.name + "/" + parameter.type)))) + "|" +
                          (parameters != null ? string.Join(",", parameters.Where(parameter => parameter != null).Select(parameter => parameter.name + "/" + parameter.valueType)) : "");
            if (next != availableKey) {
                availableKey = next;
                availableCache = ((parameters ?? new VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionParameters.Parameter[0]).Where(parameter => parameter != null && !string.IsNullOrEmpty(parameter.name))
                        .Select(parameter => (parameter.name, parameter.valueType.ToString())).ToList(),
                    controllers.SelectMany(controller => controller.parameters.Select(parameter => (controller.name, parameter.name, parameter.type.ToString()))).ToList());
            }
            return availableCache;
        }

        internal ParameterNamesGUI(UnityEditor.Editor editor, ParameterNamesSpec specification) {
            this.editor = editor;
            this.specification = specification;
            box = new VAPBox("VAP.Expressions." + editor.target.GetInstanceID() + "." + specification.Id, specification.Title, false);
            box.Description = specification.Description;
            box.Overrides = () => {
                Serialized.Update();
                return new[] { Serialized.FindProperty(specification.EnabledField), Serialized.FindProperty(specification.ArrayField) };
            };
            box.Body.Add(body);
            enabled = box.AddEnabled(() => Owner != null && specification.Enabled(Owner), on => {
                Serialized.Update();
                Serialized.FindProperty(specification.EnabledField).boolValue = on;
                Serialized.ApplyModifiedProperties();
            }, () => Owner != null && VAPPrefabLock.IsFromPrefab(Owner), null, specification.EnabledTooltip);
            Refresh();
            VAPUI.Every(box.Root, 300, Refresh);
        }

        int Index(SerializedProperty list, string key) {
            for (int index = 0; index < list.arraySize; index++) {
                if (list.GetArrayElementAtIndex(index).FindPropertyRelative(nameof(VAPExpressions.ParameterName.key)).stringValue == key) {
                    return index;
                }
            }
            return -1;
        }

        void SetName(string key, string value) {
            Serialized.Update();
            var list = Serialized.FindProperty(specification.ArrayField);
            int index = Index(list, key);
            if (index < 0) {
                if (string.IsNullOrEmpty(value)) {
                    return;
                }
                index = list.arraySize;
                list.arraySize++;
                list.GetArrayElementAtIndex(index).FindPropertyRelative(nameof(VAPExpressions.ParameterName.key)).stringValue = key;
            }
            list.GetArrayElementAtIndex(index).FindPropertyRelative(nameof(VAPExpressions.ParameterName.name)).stringValue = value;
            Serialized.ApplyModifiedProperties();
            Refresh();
        }

        void Rebuild(List<(string key, string name, string group, string type, string range, bool renamed)> shown) {
            body.Clear();
            rows.Clear();
            int GroupOrder(string groupName) {
                if (groupName == "Expression Parameters Inputs") {
                    return 0;
                } else if (groupName == "Animator Parameters Inputs") {
                    return 1;
                } else {
                    return 2;
                }
            }
            foreach (var group in shown.Select(field => field.group).Distinct().OrderBy(GroupOrder)) {
                var section = VAPUI.Section(body, group);
                foreach (var currentField in shown.Where(field => field.group == group)) {
                    string key = currentField.key;
                    var field = VAPUI.Select("Parameter", "No matching parameters", "None", () => Options(currentField), value => SetName(key, value));
                    VAPUI.Grow(field);
                    field.style.marginRight = 4f;
                    var status = field.Q<Image>(VAPUI.StatusIconName);
                    var type = VAPUI.Text(currentField.type);
                    type.style.width = TypeWidth;
                    type.style.flexShrink = 0f;
                    var label = VAPUI.Text(specification.Labels.TryGetValue(key, out var text) ? text : currentField.name);
                    label.style.width = Length.Percent(38f);
                    label.style.flexShrink = 0f;
                    label.style.overflow = Overflow.Hidden;
                    var row = VAPUI.Row(label, field, type);
                    row.style.marginTop = row.style.marginBottom = 1f;
                    VAPUI.ContextMenu(row, menu => {
                        Serialized.Update();
                        var list = Serialized.FindProperty(specification.ArrayField);
                        int index = Index(list, key);
                        if (index >= 0) {
                            VAPUI.ApplyRevertItems(menu, new[] { list.GetArrayElementAtIndex(index) }, Refresh, index < VAPEditorGUI.SourceArraySize(list));
                        }
                    });
                    section.Add(row);
                    rows[key] = (row, field, status);
                }
            }
        }

        internal void Refresh() {
            var expressions = Owner;
            var descriptor = expressions != null ? VAPAvatar.Descriptor(expressions) : null;
            bool show = expressions != null && !(expressions is VAPDescriptorExpressions de && de.Other() != null);
            VAPUI.SetVisible(box.Root, show);
            if (!show) {
                return;
            }
            enabled();
            bool on = specification.Enabled(expressions);
            box.SetAllowed(on);
            var shown = specification.Shown(expressions);
            string next = string.Join(",", shown.Select(field => field.key + "=" + field.name));
            if (next != key) {
                key = next;
                Rebuild(shown);
            }
            Serialized.Update();
            var list = Serialized.FindProperty(specification.ArrayField);
            int source = VAPEditorGUI.SourceArraySize(list);
            bool locked = VAPPrefabLock.IsFromPrefab(expressions);
            var available = Available();
            var missing = new List<string>();
            foreach (var currentField in shown) {
                var (row, field, status) = rows[currentField.key];
                int index = Index(list, currentField.key);
                var entry = index >= 0 ? list.GetArrayElementAtIndex(index) : null;
                var name = entry?.FindPropertyRelative(nameof(VAPExpressions.ParameterName.name));
                bool auto = (name == null || name.stringValue.Length == 0) && Matches(available, currentField, currentField.name);
                if (auto && !Instance && !locked) {
                    SetName(currentField.key, currentField.name);
                    return;
                }
                string selectText;
                if (name != null && name.stringValue.Length > 0) {
                    selectText = name.stringValue;
                } else if (auto) {
                    selectText = currentField.name;
                } else {
                    selectText = "None";
                }
                VAPUI.SetSelect(field, selectText);
                VAPUI.SetOverride(field, entry != null && entry.prefabOverride);
                VAPUI.SetBar(row, entry != null && (index >= source || entry.prefabOverride));
                string problem = specification.NameProblem(expressions, currentField.key);
                string value = name != null ? name.stringValue : "";
                if (problem == null && !string.IsNullOrEmpty(value) && !Matches(available, currentField, value)) {
                    problem = IsInput(currentField) ? "Not a " + currentField.type + " in the descriptor's expression parameters." : "Not a " + currentField.type + " in the descriptor's animators.";
                    missing.Add(value);
                }
                VAPUI.SetStatus(status, problem);
                field.SetEnabled(!locked);
            }
            bool absent = descriptor != null && specification.Missing(descriptor);
            string errorText;
            if (!on) {
                errorText = null;
            } else if (absent) {
                errorText = specification.MissingText;
            } else if (missing.Count > 0) {
                errorText = "These parameters weren't found with the right type: " + string.Join(", ", missing) + ".";
            } else {
                errorText = null;
            }
            box.SetError(errorText);
            box.SetHeader(specification.Title, null, VRCFuryWrap.Changed(list) || VRCFuryWrap.Changed(Serialized.FindProperty(specification.EnabledField)));
        }
    }
}
