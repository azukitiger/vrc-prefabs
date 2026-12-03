#if UNITY_EDITOR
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
        internal Func<string, string, bool> Shared = (a, b) => a == b;
        internal Dictionary<string, string> Labels;
        internal Func<VRCAvatarDescriptor, bool> Missing;
        internal string MissingText;
        internal string Description;
        internal string EnabledTooltip;

        static HashSet<OldPrefab> Kinds(VAPExpressions d) {
            var descriptor = d != null ? VAPAvatar.Descriptor(d) : null;
            return EyeLookBuild.Compatible(descriptor != null ? descriptor.gameObject : null);
        }

        internal static readonly ParameterNamesSpec EyeLook = new ParameterNamesSpec {
            Title = "Eye Look Parameters",
            Id = "EyeLookNames",
            EnabledField = nameof(VAPExpressions.eyeLookParameters),
            ArrayField = nameof(VAPExpressions.eyeLookNames),
            Enabled = d => d.eyeLookParameters,
            Names = d => d.eyeLookNames,
            Shown = d => EyeLookBuild.Shown(Kinds(d)).Concat(PupilDilationBuild.Shown()).ToList(),
            NameProblem = (d, key) => PupilDilationBuild.IsKey(key) ? PupilDilationBuild.NameProblem(d, key) : EyeLookBuild.NameProblem(d, key, Kinds(d)),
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
        readonly ParameterNamesSpec spec;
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

        static bool IsInput((string key, string name, string group, string type, string range, bool renamed) f) => f.group == "Expression Parameters Inputs";

        static bool Matches((List<(string name, string type)> expression, List<(string controller, string name, string type)> animator) available,
            (string key, string name, string group, string type, string range, bool renamed) f, string value) =>
            IsInput(f) ? available.expression.Any(p => p.name == value && p.type == f.type) : available.animator.Any(p => p.name == value && p.type == f.type);

        List<(string group, string[] names)> Options((string key, string name, string group, string type, string range, bool renamed) f) {
            var d = Owner;
            var available = Available();
            var taken = new HashSet<string>(spec.Shown(d).Where(x => !spec.Shared(x.key, f.key)).Select(x => x.name).Where(x => x != f.name));
            if (d != null) {
                taken.UnionWith(spec.Names(d).Where(e => e != null && !spec.Shared(e.key, f.key) && !string.IsNullOrEmpty(e.name)).Select(e => e.name));
            }
            if (IsInput(f)) {
                var names = available.expression.Where(p => p.type == f.type && !taken.Contains(p.name)).Select(p => p.name).Distinct().ToArray();
                return names.Length > 0 ? new List<(string, string[])> { ("Expression Parameters", names) } : new List<(string, string[])>();
            }
            return available.animator.Where(p => p.type == f.type && !taken.Contains(p.name)).GroupBy(p => p.controller)
                .Select(g => (g.Key, g.Select(p => p.name).Distinct().ToArray())).ToList();
        }

        (List<(string name, string type)> expression, List<(string controller, string name, string type)> animator) Available() {
            var d = Owner;
            var controllers = EyeLookBuild.Controllers(d).Where(c => c != null).ToList();
            var parameters = d != null ? d.ParameterAssets().Where(a => a != null && a.parameters != null).SelectMany(a => a.parameters).ToArray() : null;
            string next = string.Join(",", controllers.Select(c => c.GetInstanceID() + ":" + c.parameters.Length)) + "|" +
                          (parameters != null ? string.Join(",", parameters.Where(p => p != null).Select(p => p.name)) : "");
            if (next != availableKey) {
                availableKey = next;
                availableCache = ((parameters ?? new VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionParameters.Parameter[0]).Where(p => p != null && !string.IsNullOrEmpty(p.name))
                        .Select(p => (p.name, p.valueType.ToString())).ToList(),
                    controllers.SelectMany(c => c.parameters.Select(p => (c.name, p.name, p.type.ToString()))).ToList());
            }
            return availableCache;
        }

        internal ParameterNamesGUI(UnityEditor.Editor editor, ParameterNamesSpec spec) {
            this.editor = editor;
            this.spec = spec;
            box = new VAPBox("VAP.Expressions." + editor.target.GetInstanceID() + "." + spec.Id, spec.Title, false);
            box.Description = spec.Description;
            box.Overrides = () => {
                Serialized.Update();
                return new[] { Serialized.FindProperty(spec.EnabledField), Serialized.FindProperty(spec.ArrayField) };
            };
            box.Body.Add(body);
            enabled = box.AddEnabled(() => Owner != null && spec.Enabled(Owner), on => {
                Serialized.Update();
                Serialized.FindProperty(spec.EnabledField).boolValue = on;
                Serialized.ApplyModifiedProperties();
            }, () => Owner != null && VAPPrefabLock.IsFromPrefab(Owner), null, spec.EnabledTooltip);
            Refresh();
            VAPUI.Every(box.Root, 300, Refresh);
        }

        int Index(SerializedProperty list, string k) {
            for (int i = 0; i < list.arraySize; i++) {
                if (list.GetArrayElementAtIndex(i).FindPropertyRelative(nameof(VAPExpressions.ParameterName.key)).stringValue == k) {
                    return i;
                }
            }
            return -1;
        }

        void SetName(string k, string value) {
            Serialized.Update();
            var list = Serialized.FindProperty(spec.ArrayField);
            int i = Index(list, k);
            if (i < 0) {
                if (string.IsNullOrEmpty(value)) {
                    return;
                }
                i = list.arraySize;
                list.arraySize++;
                list.GetArrayElementAtIndex(i).FindPropertyRelative(nameof(VAPExpressions.ParameterName.key)).stringValue = k;
            }
            list.GetArrayElementAtIndex(i).FindPropertyRelative(nameof(VAPExpressions.ParameterName.name)).stringValue = value;
            Serialized.ApplyModifiedProperties();
            Refresh();
        }

        void Rebuild(List<(string key, string name, string group, string type, string range, bool renamed)> shown) {
            body.Clear();
            rows.Clear();
            foreach (var group in shown.Select(f => f.group).Distinct().OrderBy(g => g == "Expression Parameters Inputs" ? 0 : g == "Animator Parameters Inputs" ? 1 : 2)) {
                var section = VAPUI.Section(body, group);
                foreach (var f in shown.Where(x => x.group == group)) {
                    string k = f.key;
                    var field = VAPUI.Select("Parameter", "No matching parameters", "None", () => Options(f), value => SetName(k, value));
                    VAPUI.Grow(field);
                    field.style.marginRight = 4f;
                    var status = field.Q<Image>(VAPUI.StatusIconName);
                    var type = VAPUI.Text(f.type);
                    type.style.width = TypeWidth;
                    type.style.flexShrink = 0f;
                    var label = VAPUI.Text(spec.Labels.TryGetValue(k, out var text) ? text : f.name);
                    label.style.width = Length.Percent(38f);
                    label.style.flexShrink = 0f;
                    label.style.overflow = Overflow.Hidden;
                    var row = VAPUI.Row(label, field, type);
                    row.style.marginTop = row.style.marginBottom = 1f;
                    VAPUI.ContextMenu(row, menu => {
                        Serialized.Update();
                        var list = Serialized.FindProperty(spec.ArrayField);
                        int i = Index(list, k);
                        if (i >= 0) {
                            VAPUI.ApplyRevertItems(menu, new[] { list.GetArrayElementAtIndex(i) }, Refresh, i < VAPEditorGUI.SourceArraySize(list));
                        }
                    });
                    section.Add(row);
                    rows[k] = (row, field, status);
                }
            }
        }

        internal void Refresh() {
            var d = Owner;
            var descriptor = d != null ? VAPAvatar.Descriptor(d) : null;
            bool show = d != null && !(d is VAPDescriptorExpressions de && de.Other() != null);
            box.Root.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) {
                return;
            }
            enabled();
            bool on = spec.Enabled(d);
            box.SetAllowed(on);
            var shown = spec.Shown(d);
            string next = string.Join(",", shown.Select(f => f.key + "=" + f.name));
            if (next != key) {
                key = next;
                Rebuild(shown);
            }
            Serialized.Update();
            var list = Serialized.FindProperty(spec.ArrayField);
            int source = VAPEditorGUI.SourceArraySize(list);
            bool locked = VAPPrefabLock.IsFromPrefab(d);
            var available = Available();
            var missing = new List<string>();
            foreach (var f in shown) {
                var (row, field, status) = rows[f.key];
                int i = Index(list, f.key);
                var entry = i >= 0 ? list.GetArrayElementAtIndex(i) : null;
                var name = entry?.FindPropertyRelative(nameof(VAPExpressions.ParameterName.name));
                bool auto = (name == null || name.stringValue.Length == 0) && Matches(available, f, f.name);
                if (auto && !Instance && !locked) {
                    SetName(f.key, f.name);
                    return;
                }
                VAPUI.SetSelect(field, name != null && name.stringValue.Length > 0 ? name.stringValue : auto ? f.name : "None");
                VAPUI.SetOverride(field, entry != null && entry.prefabOverride);
                VAPUI.SetBar(row, entry != null && (i >= source || entry.prefabOverride));
                string problem = spec.NameProblem(d, f.key);
                string value = name != null ? name.stringValue : "";
                if (problem == null && !string.IsNullOrEmpty(value) && !Matches(available, f, value)) {
                    problem = IsInput(f) ? "Not a " + f.type + " in the descriptor's expression parameters." : "Not a " + f.type + " in the descriptor's animators.";
                    missing.Add(value);
                }
                VAPUI.SetStatus(status, problem);
                field.SetEnabled(!locked);
            }
            bool absent = descriptor != null && spec.Missing(descriptor);
            box.SetError(!on ? null
                : absent ? spec.MissingText
                : missing.Count > 0 ? "These parameters weren't found with the right type: " + string.Join(", ", missing) + "." : null);
            box.SetHeader(spec.Title, null, VRCFuryWrap.Changed(list) || VRCFuryWrap.Changed(Serialized.FindProperty(spec.EnabledField)));
        }
    }
}
#endif
