#if UNITY_EDITOR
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
        static readonly GUIContent DefaultsLabel = new GUIContent("Defaults", "Values every avatar with frame time gets.");
        static readonly GUIContent FactorsLabel = new GUIContent("Custom Factors",
            "Smoothing gives a smoothing factor for the given speed. Linear gives the value multiplied by the frame time, like StepSizeOne. " +
            "Use the parameter name your animators use. At build time it is renamed by its value (like VAP/Smooth/Speed2.5 or VAP/Smooth/Linear2) " +
            "in the animators here and made global, so equal values share one parameter and different values never clash.");
        const float KindWidth = 80f;
        const float ValueWidth = 50f;

        readonly SerializedObject serializedObject;
        readonly string property;
        VAPList list;
        VisualElement warnings;
        string warningsKey;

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
            var row = VAPUI.Row(name, kind, value);
            row.style.marginTop = row.style.marginBottom = 1f;
            return row;
        }

        internal VisualElement Build() {
            var root = new VisualElement();
            var defaults = VAPUI.Section(root, DefaultsLabel.text, DefaultsLabel.tooltip);
            foreach (var factor in ContactSmoothingBuild.Defaults()) {
                var row = Line(new TextField { value = factor.parameter }, new EnumField(factor.kind), new TextField { value = factor.value.ToString(CultureInfo.InvariantCulture) });
                row.SetEnabled(false);
                defaults.Add(row);
            }
            root.Add(VAPUI.Space(8f));
            list = new VAPList(serializedObject, property, () => {
                var row = new VAPListRow();
                var parameter = new TextField();
                var kind = new EnumField(VAPFrameTime.Kind.Smoothing);
                var value = new FloatField();
                parameter.RegisterValueChangedCallback(change => Write(row.Index, property => property.FindPropertyRelative(nameof(VAPFrameTime.Factor.parameter)).stringValue = change.newValue));
                kind.RegisterValueChangedCallback(change => Write(row.Index, property => property.FindPropertyRelative(nameof(VAPFrameTime.Factor.kind)).enumValueIndex = (int)(VAPFrameTime.Kind)change.newValue));
                value.RegisterValueChangedCallback(change => Write(row.Index, property => property.FindPropertyRelative(nameof(VAPFrameTime.Factor.value)).floatValue = change.newValue));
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
            }, element => {
                element.FindPropertyRelative(nameof(VAPFrameTime.Factor.parameter)).stringValue = "";
                element.FindPropertyRelative(nameof(VAPFrameTime.Factor.kind)).enumValueIndex = (int)VAPFrameTime.Kind.Smoothing;
                element.FindPropertyRelative(nameof(VAPFrameTime.Factor.value)).floatValue = 8f;
            }, null);
            VAPUI.Section(root, FactorsLabel.text, FactorsLabel.tooltip).Add(list.Root);
            warnings = new VisualElement();
            root.Add(warnings);
            return root;
        }

        void Write(int index, Action<SerializedProperty> set) {
            serializedObject.Update();
            var items = serializedObject.FindProperty(property);
            if (index < 0 || index >= items.arraySize) {
                return;
            }
            set(items.GetArrayElementAtIndex(index));
            serializedObject.ApplyModifiedProperties();
        }

        internal void Refresh(List<VAPFrameTime.Factor> factors, bool locked) {
            list.Root.SetEnabled(!locked);
            list.Refresh(!locked, !locked);
            var seen = new HashSet<string>();
            var problems = new List<string>();
            foreach (var factor in factors) {
                string problem = ContactSmoothingBuild.FactorProblem(factor);
                if (problem == null && !seen.Add(factor.parameter)) {
                    problem = $"\"{factor.parameter}\" is already in the list; only the first one is used.";
                }

                if (problem != null) {
                    problems.Add(problem);
                }
            }
            string key = string.Join("|", problems);
            if (key == warningsKey) {
                return;
            }
            warningsKey = key;
            warnings.Clear();
            foreach (var problem in problems) {
                warnings.Add(new HelpBox(problem, HelpBoxMessageType.Warning));
            }
        }
    }
}
#endif
