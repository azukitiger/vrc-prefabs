using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    internal class FrameTimeFactorsGUI {
        const float KindWidth = 80f;
        const float ValueWidth = 50f;

        readonly SerializedObject serializedObject;
        readonly string property;
        VAPList list;
        readonly List<(string name, string value)> problems = new List<(string, string)>();

        internal FrameTimeFactorsGUI(SerializedObject serializedObject, string property) {
            this.serializedObject = serializedObject;
            this.property = property;
        }

        static VisualElement Line(VisualElement name, VisualElement kind, VisualElement value) {
            VAPUI.Grow(name);
            name.style.marginRight = 4f;
            kind.style.width = KindWidth;
            kind.style.marginRight = 4f;
            value.style.width = ValueWidth;
            foreach (var element in new[] { name, kind, value }) {
                element.style.marginLeft = 0f;
            }
            value.style.marginRight = 0f;
            return VAPUI.Row(name, kind, value);
        }

        internal void Build(VAPBox box) {
            list = new VAPList(serializedObject, property, () => {
                var row = new VAPListRow();
                var parameter = new TextField();
                var kind = new EnumField(VAPFrameTime.Kind.Smoothing);
                var value = new FloatField();
                parameter.RegisterValueChangedCallback(change => Write(row.Index, property => property.FindPropertyRelative(nameof(VAPFrameTime.Factor.parameter)).stringValue = change.newValue));
                kind.RegisterValueChangedCallback(change => Write(row.Index, property => property.FindPropertyRelative(nameof(VAPFrameTime.Factor.kind)).enumValueIndex = (int)(VAPFrameTime.Kind)change.newValue));
                value.RegisterValueChangedCallback(change => Write(row.Index, property => property.FindPropertyRelative(nameof(VAPFrameTime.Factor.value)).floatValue = change.newValue));
                VAPUI.FieldStatus(parameter);
                VAPUI.FieldStatus(value);
                row.Root.Add(Line(parameter, kind, value));
                return row;
            }, (row, element, added) => {
                var parameter = row.Root.Q<TextField>();
                var kind = row.Root.Q<EnumField>();
                var value = row.Root.Q<FloatField>();
                var property = element.FindPropertyRelative(nameof(VAPFrameTime.Factor.parameter));
                var kindProperty = element.FindPropertyRelative(nameof(VAPFrameTime.Factor.kind));
                var valueProperty = element.FindPropertyRelative(nameof(VAPFrameTime.Factor.value));
                VAPUI.Set(parameter, property.stringValue);
                if (!Equals(kind.value, (VAPFrameTime.Kind)kindProperty.enumValueIndex)) {
                    kind.SetValueWithoutNotify((VAPFrameTime.Kind)kindProperty.enumValueIndex);
                }
                VAPUI.Set(value, valueProperty.floatValue);
                VAPUI.SetOverride(parameter, !added && property.prefabOverride);
                VAPUI.SetOverride(kind, !added && kindProperty.prefabOverride);
                VAPUI.SetOverride(value, !added && valueProperty.prefabOverride);
                var problem = row.Index < problems.Count ? problems[row.Index] : default;
                VAPUI.SetStatus(parameter.Q<Image>(VAPUI.StatusIconName), problem.name);
                VAPUI.SetStatus(value.Q<Image>(VAPUI.StatusIconName), problem.value);
            }, element => {
                element.FindPropertyRelative(nameof(VAPFrameTime.Factor.parameter)).stringValue = "";
                element.FindPropertyRelative(nameof(VAPFrameTime.Factor.kind)).enumValueIndex = (int)VAPFrameTime.Kind.Smoothing;
                element.FindPropertyRelative(nameof(VAPFrameTime.Factor.value)).floatValue = 8f;
            }, null);
            foreach (var factor in ContactSmoothingBuild.Defaults()) {
                var row = Line(new TextField { value = factor.parameter }, new EnumField(factor.kind), new TextField { value = factor.value.ToString(CultureInfo.InvariantCulture) });
                row.SetEnabled(false);
                list.AddFixed(row);
            }
            list.FillBox(box);
        }

        void Write(int index, Action<SerializedProperty> set) {
            var items = VAPEditorGUI.Fresh(serializedObject, property);
            if (index < 0 || index >= items.arraySize) {
                return;
            }
            set(items.GetArrayElementAtIndex(index));
            serializedObject.ApplyModifiedProperties();
        }

        internal void Refresh(List<VAPFrameTime.Factor> factors, bool locked) {
            var defaults = ContactSmoothingBuild.Defaults().ToList();
            var seen = new HashSet<string>();
            problems.Clear();
            foreach (var factor in factors) {
                string problem = ContactSmoothingBuild.FactorProblem(factor);
                bool named = !string.IsNullOrEmpty(factor.parameter) && !defaults.Any(candidate => candidate.parameter == factor.parameter);
                if (problem == null && !seen.Add(factor.parameter)) {
                    problem = $"\"{factor.parameter}\" is already in the list; only the first one is used.";
                    named = false;
                }
                if (problem != null && named) {
                    problems.Add((null, problem));
                } else {
                    problems.Add((problem, null));
                }
            }
            list.Root.SetEnabled(!locked);
            list.Refresh(!locked, !locked);
        }
    }
}
