using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    public partial class VAPEyeLookEditor {
        const string PupilBlinksName = nameof(VAPEyeLook.pupilBlinks);
        const string PupilLidName = nameof(VAPEyeLook.pupilEyelidTracking);
        const string DilationBlinkAmountName = nameof(VAPEyeLook.dilationBlinkAmount);
        const string PupilBehaviorsName = nameof(VAPEyeLook.pupilBehaviors);
        const string PupilDilationName = nameof(VAPEyeLook.pupilDilation);
        const string PupilNeutralName = nameof(VAPEyeLook.pupilNeutral);
        static readonly (string field, string label, string at)[] PupilRanges = {
            (nameof(VAPEyeLook.pupilRangeLow), "Constricted Range", "0"),
            (nameof(VAPEyeLook.pupilRangeNeutral), "Neutral Range", "the Neutral Value"),
            (nameof(VAPEyeLook.pupilRangeHigh), "Dilated Range", "1"),
        };

        VAPBox pupilBlinkBox, pupilBehaviorBox, pupilRangeBox;
        readonly List<(MinMaxSlider slider, Label values)> pupilRangeFields = new List<(MinMaxSlider, Label)>();
        VAPList pupilBlinks;
        BlinkTreePreview pupilPreview;
        Toggle pupilLid;
        Slider dilationBlinkAmount;
        Slider pupilNeutral;
        VisualElement pupilRangeTable;
        System.Action refreshPupilEnabled;

        void BuildPupil(VisualElement root) {
            pupilRangeBox = VAPBox.Flat("VAP.EyeLook.PupilRange", "Dilation Range");
            pupilRangeBox.Description = "Limits how far the pupils can constrict or dilate, depending on the user's Dilation Set. Values in between blend.";
            pupilRangeBox.Overrides = () => PupilRanges.Select(row => Prop(row.field)).Append(Prop(PupilNeutralName)).Append(Prop(PupilDilationName)).ToArray();
            pupilRangeBox.AfterRevert = Rehide;
            refreshPupilEnabled = pupilRangeBox.AddEnabled(() => Prop(PupilDilationName).boolValue, on => {
                VAPEditorGUI.Store(serializedObject, PupilDilationName, property => property.boolValue = on);
                Refresh();
            }, () => Locked, null, "Builds the pupil dilation, Blink Dilation and Pupil Behavior. Off adds nothing for the pupils.");
            pupilRangeFields.Clear();
            var table = new VisualElement();
            pupilRangeTable = table;
            foreach (var (field, label, at) in PupilRanges) {
                var slider = Aligned(new MinMaxSlider(label, 0f, 1f, 0f, 1f));
                slider.labelElement.tooltip = "The range when Dilation Set is at " + at + ".";
                VAPUI.Grow(slider);
                var values = new Label { style = { width = 130f, unityTextAlign = TextAnchor.MiddleRight } };
                slider.RegisterValueChangedCallback(change => {
                    serializedObject.Update();
                    var range = serializedObject.FindProperty(field);
                    range.FindPropertyRelative(nameof(VAPEyeLook.DilationRange.min)).floatValue = Mathf.Round(Mathf.Clamp01(change.newValue.x) * 100f) / 100f;
                    range.FindPropertyRelative(nameof(VAPEyeLook.DilationRange.max)).floatValue = Mathf.Round(Mathf.Clamp01(change.newValue.y) * 100f) / 100f;
                    serializedObject.ApplyModifiedProperties();
                    Refresh();
                    ApplyPreview();
                });
                VAPUI.ContextMenu(slider, menu => VAPUI.ApplyRevertItems(menu, new[] { Prop(field) }, Rehide));
                pupilRangeFields.Add((slider, values));
                table.Add(VAPUI.Row(slider, values));
            }
            pupilRangeBox.Body.Add(table);
            pupilNeutral = PupilSlider("Neutral Value", PupilNeutralName, 0.01f, 0.99f, ApplyPreview);
            pupilNeutral.tooltip = "The neutral point for the Dilation Set, Pupil Behavior Entry values and the output. The Neutral Range applies at this Dilation Set.";
            pupilRangeBox.Body.Add(pupilNeutral);
            root.Add(pupilRangeBox.Root);

            pupilBlinkBox = new VAPBox("VAP.EyeLook.PupilBlink", "Blink Dilation") {
                Description = "Dilates the pupils while these blendshapes close the eyes. Builds as an Ease tree on top of Pupil Behavior.",
                Overrides = () => new[] { Prop(PupilBlinksName), Prop(DilationBlinkAmountName), Prop(PupilLidName) },
                AfterRevert = Rehide,
            };
            dilationBlinkAmount = PupilSlider("Amount", DilationBlinkAmountName, 0f, 1f, null);
            pupilBlinkBox.Body.Add(dilationBlinkAmount);
            pupilLid = new Toggle("Use Eyelid Tracking") { tooltip = "Also dilates the pupils when the tracked eyelids are nearly shut." };
            pupilLid.style.marginLeft = pupilLid.style.marginRight = 0f;
            pupilLid.style.marginTop = 4f;
            pupilLid.RegisterValueChangedCallback(change => {
                VAPEditorGUI.Store(serializedObject, PupilLidName, property => property.boolValue = change.newValue);
                Refresh();
            });
            VAPUI.ContextMenu(pupilLid, menu => VAPUI.ApplyRevertItems(menu, new[] { Prop(PupilLidName) }, Rehide));
            pupilBlinkBox.Body.Add(pupilLid);
            pupilBlinks = new VAPList(serializedObject, PupilBlinksName, () => BlendshapeRow(PupilBlinksName, nameof(VAPEyeLook.EyeShape.blendshape)), (row, property, added) => BindBlendshape((EntryRow)row, property, nameof(VAPEyeLook.EyeShape.blendshape), added), AddPupilEye, Refresh) { AfterRevert = Rehide };
            pupilBlinks.Picker = button => PickPupilEyes(button, pupilBlinks, PupilBlinksName);
            pupilBlinkBox.Body.Add(UIDefaults(pupilBlinks.Root));
            root.Add(pupilBlinkBox.Root);

            pupilBehaviorBox = new VAPBox("VAP.EyeLook.PupilBehavior", "Pupil Behavior") {
                Description = "Adds to the pupil dilation from parameters, like contacts or physbones.",
                Overrides = () => PupilBehaviorProperties(),
                AfterRevert = Rehide,
            };
            pupilPreview = new BlinkTreePreview(BlinkTreeKind.Pupil);
            pupilBehaviorBox.Body.Add(UIDefaults(pupilPreview));
            root.Add(pupilBehaviorBox.Root);
        }

        Slider PupilSlider(string label, string path, float lowest, float highest, System.Action changed) {
            var slider = Aligned(new Slider(label, lowest, highest) { showInputField = true });
            slider.style.marginTop = 4f;
            slider.RegisterValueChangedCallback(change => {
                VAPEditorGUI.Store(serializedObject, path, property => property.floatValue = Mathf.Clamp(change.newValue, lowest, highest));
                Refresh();
                changed?.Invoke();
            });
            VAPUI.ContextMenu(slider, menu => VAPUI.ApplyRevertItems(menu, new[] { Prop(path) }, Rehide));
            return slider;
        }

        void RefreshPupil(VAPEyeLook eyeLook) {
            bool enabled = Prop(PupilDilationName).boolValue;
            refreshPupilEnabled();
            pupilRangeTable.SetEnabled(enabled);
            pupilNeutral.SetEnabled(enabled);
            var neutral = Prop(PupilNeutralName);
            VAPUI.Set(pupilNeutral, neutral.floatValue);
            VAPUI.SetOverride(pupilNeutral, neutral.prefabOverride);
            pupilBlinkBox.SetDependencyDisabled(!enabled);
            pupilBehaviorBox.SetDependencyDisabled(!enabled);
            var blinkAmount = Prop(DilationBlinkAmountName);
            VAPUI.Set(dilationBlinkAmount, blinkAmount.floatValue);
            VAPUI.SetOverride(dilationBlinkAmount, blinkAmount.prefabOverride);
            var lid = serializedObject.FindProperty(PupilLidName);
            VAPUI.Set(pupilLid, lid.boolValue);
            VAPUI.SetOverride(pupilLid, lid.prefabOverride);
            var blinkList = serializedObject.FindProperty(PupilBlinksName);
            pupilBlinkBox.SetHeader("Blink Dilation", VAPUI.Count(blinkList.arraySize, "Blendshape", "Blendshapes"), VRCFuryWrap.Changed(blinkList) || VRCFuryWrap.Changed(blinkAmount) || VRCFuryWrap.Changed(lid));
            pupilBlinks.Refresh(!Locked && enabled, !Locked && enabled);
            int treeCount = BlinkTreePreview.Count(BlinkTrees.OfPupil(eyeLook));
            pupilBehaviorBox.SetHeader("Pupil Behavior", treeCount == 0 ? "Off" : VAPUI.Count(treeCount, "Tree", "Trees"), PupilBehaviorProperties().Any(VRCFuryWrap.Changed));
            pupilPreview.Refresh(eyeLook);
            bool rangeChanged = false;
            for (int index = 0; index < PupilRanges.Length; index++) {
                var range = serializedObject.FindProperty(PupilRanges[index].field);
                var min = range.FindPropertyRelative(nameof(VAPEyeLook.DilationRange.min));
                var max = range.FindPropertyRelative(nameof(VAPEyeLook.DilationRange.max));
                var (slider, values) = pupilRangeFields[index];
                float lowest = min.floatValue;
                float highest = max.floatValue;
                slider.SetValueWithoutNotify(new Vector2(lowest, highest));
                values.text = "Min " + lowest.ToString("0.00") + " / Max " + highest.ToString("0.00");
                VAPUI.SetOverride(slider.labelElement, min.prefabOverride || max.prefabOverride);
                rangeChanged |= VRCFuryWrap.Changed(range);
            }
            pupilRangeBox.SetHeader("Dilation Range", null, rangeChanged || VRCFuryWrap.Changed(neutral) || VRCFuryWrap.Changed(Prop(PupilDilationName)));
        }

        SerializedProperty[] PupilBehaviorProperties() => new[] { Prop(PupilBehaviorsName), Prop(nameof(VAPEyeLook.pupilTrees)),
            Prop(nameof(VAPEyeLook.pupilEntryLeft)), Prop(nameof(VAPEyeLook.pupilEntryRight)), Prop(nameof(VAPEyeLook.pupilEasesLeft)), Prop(nameof(VAPEyeLook.pupilEasesRight)), Prop(nameof(VAPEyeLook.pupilDirectsLeft)), Prop(nameof(VAPEyeLook.pupilDirectsRight)) };

        string BlendshapeProblem(string shape) {
            if (string.IsNullOrEmpty(shape)) {
                return "Empty; type a name or pick one with the search button.";
            } else if (!AvatarShapes().Contains(shape)) {
                return "The avatar doesn't have this blendshape.";
            } else {
                return null;
            }
        }

        void PickPupilEyes(Button button, VAPList list, string array) {
            var items = VAPEditorGUI.Fresh(serializedObject, array);
            var existing = Enumerable.Range(0, items.arraySize).Select(index => items.GetArrayElementAtIndex(index).FindPropertyRelative(nameof(VAPEyeLook.EyeShape.blendshape)).stringValue).ToList();
            MultiPick.Show(button, "Blendshapes", "No blendshapes on this avatar", VAPParameterBehaviorsEditor.AvatarBlendshapes(VAPAvatar.Descriptor(Target)), existing, picked => list.Append(picked, (entry, name) => {
                int side = MultiPick.Side(name);
                entry.FindPropertyRelative(nameof(VAPEyeLook.EyeShape.blendshape)).stringValue = name;
                entry.FindPropertyRelative(nameof(VAPEyeLook.EyeShape.useLeft)).boolValue = side != 1;
                entry.FindPropertyRelative(nameof(VAPEyeLook.EyeShape.useRight)).boolValue = side != 0;
            }));
        }

        static void AddPupilEye(SerializedProperty entry) {
            entry.FindPropertyRelative(nameof(VAPEyeLook.EyeShape.blendshape)).stringValue = "";
            entry.FindPropertyRelative(nameof(VAPEyeLook.EyeShape.useLeft)).boolValue = true;
            entry.FindPropertyRelative(nameof(VAPEyeLook.EyeShape.useRight)).boolValue = true;
        }

    }
}
