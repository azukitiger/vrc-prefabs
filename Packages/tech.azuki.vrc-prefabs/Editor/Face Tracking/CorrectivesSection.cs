#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;

namespace VAP.Editor {
    internal class CorrectivesSection {
        static readonly GUIContent HeaderLabel = new GUIContent("Corrective Behaviors",
            "At build time, adds an Apply to Blendshape behavior for every blendshape named [A][B]Corrective or [A][B]Morph, where " +
            "A and B are blendshapes the Blendshapes Set uses (e.g. MouthClosedLipPuckerCorrective). A Morph may leave out the start B shares " +
            "with A (TongueDown + TongueLeft = TongueDownLeftMorph). Its expression is KeyA * KeyB; when keys " +
            "share a blendshape, it is max() of every KeyA * KeyB pair. A key whose blendshape has a Limit Blendshape behavior " +
            "on this component is limited the same way. The set's weight scales them. Blendshapes another " +
            "Apply to Blendshape behavior already drives are skipped.");
        static readonly GUIContent SetLabel = new GUIContent("Blendshapes Set", "The Blendshapes Set whose blendshapes the correctives combine.");
        static readonly GUIContent ExpressionLabel = new GUIContent("Expression",
            "Made from the tracking keys of the two blendshapes, with this component's Limit Blendshape behaviors applied.");
        const float LabelWidth = 90f;

        readonly SerializedObject serializedObject;
        readonly Func<VRCAvatarDescriptor> descriptor;
        readonly Cached<Dictionary<string, string[]>> sets;
        readonly Cached<(string note, List<(string shape, string expression)> made, List<string> skipped)> preview;
        VisualElement picker, box;
        string key;

        internal CorrectivesSection(SerializedObject serializedObject, Func<VRCAvatarDescriptor> descriptor, Cached<Dictionary<string, string[]>> sets) {
            this.serializedObject = serializedObject;
            this.descriptor = descriptor;
            this.sets = sets;
            preview = new Cached<(string, List<(string, string)>, List<string>)>(0.5, MakePreview);
        }

        internal int Count => preview.Value.made is List<(string shape, string expression)> made
            ? made.Count(item => !Disabled(item.shape)) : 0;

        internal VisualElement Build() {
            var root = new VisualElement();
            picker = VAPUI.PickerField(SetLabel.text, SetLabel.tooltip, nameof(VAPParameterBehaviors.correctivesSet), () => sets.Value.Keys,
                "No Blendshapes Sets on this avatar", () => serializedObject);
            picker.style.marginBottom = 2f;
            root.Add(picker);
            box = VAPUI.Box();
            root.Add(box);
            return root;
        }

        internal void Refresh(bool locked) {
            picker.style.display = serializedObject.FindProperty(nameof(VAPParameterBehaviors.perBehaviorSet)).boolValue ? DisplayStyle.Flex : DisplayStyle.None;
            picker.SetEnabled(!locked);
            var (note, made, skipped) = preview.Value;
            string next = note + "|" + (made == null ? "" : string.Join(";", made.Select(item => item.shape + "=" + item.expression + "=" + Disabled(item.shape)))) + "|" +
                          (skipped == null ? "" : string.Join(",", skipped)) + "|" + locked;
            if (next == key) {
                return;
            }
            key = next;
            box.Clear();
            if (note != null) {
                box.Add(Wrapped(note));
                return;
            }
            int on = made.Count(item => !Disabled(item.shape));
            var title = new Label($"Creates {on} behavior{(on == 1 ? "" : "s")} at build:") { tooltip = HeaderLabel.tooltip };
            title.style.fontSize = 10f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            box.Add(title);
            foreach (var (shape, expression) in made) {
                box.Add(Behavior(shape, expression));
            }
            if (skipped.Count > 0) {
                var label = Wrapped($"Already driven by another Apply to Blendshape behavior, not created: {string.Join(", ", skipped)}");
                label.tooltip = string.Join("\n", skipped);
                box.Add(label);
            }
        }

        static Label Wrapped(string text) => new Label(text) { style = { fontSize = 10f, whiteSpace = WhiteSpace.Normal } };

        VisualElement Behavior(string shape, string expression) {
            bool enabled = !Disabled(shape);
            var root = new VisualElement { style = { marginTop = 2f } };
            var header = VAPUI.Box();
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            var check = new Toggle { value = enabled, tooltip = enabled ? "Uncheck to not create this corrective." : "Check to create this corrective." };
            check.style.marginRight = 4f;
            check.RegisterValueChangedCallback(change => {
                serializedObject.Update();
                SetDisabled(shape, !change.newValue);
                serializedObject.ApplyModifiedProperties();
            });
            var mode = new PopupField<string>(new List<string> { "Apply to Blendshape" }, 0) { style = { width = 150f, marginLeft = 0f } };
            mode.SetEnabled(false);
            var name = new TextField { value = shape, isReadOnly = true };
            VAPUI.Grow(name);
            var combine = new PopupField<string>(new List<string> { "Custom" }, 0) { style = { width = 70f, marginRight = 0f } };
            combine.SetEnabled(false);
            var body = VAPUI.Row(mode, name, combine);
            VAPUI.Grow(body);
            body.SetEnabled(enabled);
            header.Add(check);
            header.Add(body);
            root.Add(header);
            var label = new Label(ExpressionLabel.text) { tooltip = ExpressionLabel.tooltip, style = { width = LabelWidth - 15f, marginLeft = 15f, flexShrink = 0f } };
            var text = new TextField { value = expression, isReadOnly = true, multiline = true };
            text.style.whiteSpace = WhiteSpace.Normal;
            VAPUI.Grow(text);
            var row = VAPUI.Row(label, text);
            row.style.alignItems = Align.FlexStart;
            row.style.marginTop = 3f;
            row.SetEnabled(enabled);
            root.Add(row);
            return root;
        }

        (string note, List<(string shape, string expression)> made, List<string> skipped) MakePreview() {
            var avatarDescriptor = descriptor();
            if (avatarDescriptor == null) {
                return (VAPEditorGUI.NotInAvatar, null, null);
            }

            var component = (VAPParameterBehaviors)serializedObject.targetObject;
            string set = component.CorrectivesSet;
            if (string.IsNullOrEmpty(set)) {
                return ("Pick the Blendshapes Set whose blendshapes the correctives combine.", null, null);
            }

            if (!sets.Value.TryGetValue(set, out var names)) {
                return ($"No Blendshapes Set named \"{set}\" on this avatar.", null, null);
            }

            if (!(ParameterBehaviorsBuild.FaceTrackingBlendshapes(avatarDescriptor) is HashSet<string> shapes)) {
                return ("The avatar descriptor has no Face Tracking Meshes.", null, null);
            }

            var limits = ParameterBehaviorsBuild.Limits(ParameterBehaviorsBuild.Behaviors(component, sets.Value, false));
            var found = ParameterBehaviorsBuild.FindCorrectives(names, shapes, limits);
            if (found.Count == 0) {
                return ($"No correctives found for \"{set}\" (blendshapes named like [A][B]Corrective or [A][B]Morph).", null, null);
            }

            var applied = ParameterBehaviorsBuild.AppliedOnAvatar(avatarDescriptor);
            return (null,
                found.Where(field => !applied.Contains(field.shape)).ToList(),
                found.Select(field => field.shape).Where(applied.Contains).Distinct().ToList());
        }

        SerializedProperty DisabledList => serializedObject.FindProperty(nameof(VAPParameterBehaviors.disabledCorrectives));

        bool Disabled(string shape) {
            var list = DisabledList;
            for (int index = 0; index < list.arraySize; index++) {
                if (list.GetArrayElementAtIndex(index).stringValue == shape) {
                    return true;
                }
            }

            return false;
        }

        void SetDisabled(string shape, bool disabled) {
            var list = DisabledList;
            for (int index = list.arraySize - 1; index >= 0; index--) {
                if (list.GetArrayElementAtIndex(index).stringValue == shape) {
                    list.DeleteArrayElementAtIndex(index);
                }
            }

            if (disabled) {
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = shape;
            }
        }
    }
}
#endif
