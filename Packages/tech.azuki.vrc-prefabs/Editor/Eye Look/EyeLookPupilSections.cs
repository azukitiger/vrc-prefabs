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
            (nameof(VAPEyeLook.pupilRangeLow), "Set Constricted", "0"),
            (nameof(VAPEyeLook.pupilRangeNeutral), "Set Neutral", "the Neutral Value"),
            (nameof(VAPEyeLook.pupilRangeHigh), "Set Dilated", "1"),
        };

        VAPBox pupilBlinkBox, pupilBehaviorBox, pupilRangeBox;
        readonly List<(FloatField min, FloatField max)> pupilRangeFields = new List<(FloatField, FloatField)>();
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
            var table = VAPUI.Box();
            pupilRangeTable = table;
            var header = VAPUI.TableRow(new[] { "", "Min Constrict Value", "Max Dilation Value" }, RangeColumns, true, false);
            header[1].tooltip = "How far the pupils can constrict at that Dilation Set.";
            header[2].tooltip = "How far the pupils can dilate at that Dilation Set.";
            table.Add(header);
            table.Add(new VisualElement { style = { height = 1f, backgroundColor = VAPUI.Separator, marginBottom = 1f } });
            for (int index = 0; index < PupilRanges.Length; index++) {
                var (field, label, at) = PupilRanges[index];
                var row = VAPUI.TableRow(new[] { label, "", "" }, RangeColumns, false, index % 2 == 1);
                row[0].tooltip = "The range when Dilation Set is at " + at + ".";
                FloatField Cell(int column, string part, string tip) {
                    var value = new FloatField { isDelayed = true, tooltip = tip };
                    VAPUI.Grow(value);
                    value.style.marginLeft = value.style.marginRight = 0f;
                    value.RegisterValueChangedCallback(change => {
                        VAPEditorGUI.Store(serializedObject, field, property => property.FindPropertyRelative(part).floatValue = Mathf.Clamp01(change.newValue));
                        Refresh();
                        ApplyPreview();
                    });
                    row[column].Clear();
                    row[column].Add(value);
                    return value;
                }
                var min = Cell(1, nameof(VAPEyeLook.DilationRange.min), "How far the pupils can constrict when Dilation Set is at " + at + ".");
                var max = Cell(2, nameof(VAPEyeLook.DilationRange.max), "How far the pupils can dilate when Dilation Set is at " + at + ".");
                pupilRangeFields.Add((min, max));
                table.Add(row);
            }
            pupilRangeBox.Body.Add(table);
            pupilNeutral = new Slider("Neutral Value", 0.01f, 0.99f) { showInputField = true, tooltip = "The neutral point for the Dilation Set, Pupil Behavior Entry values and the output. The Set Neutral row applies at this Dilation Set." };
            pupilNeutral.AddToClassList(Slider.alignedFieldUssClassName);
            pupilNeutral.style.marginLeft = pupilNeutral.style.marginRight = 0f;
            pupilNeutral.style.marginTop = 4f;
            pupilNeutral.RegisterValueChangedCallback(change => {
                VAPEditorGUI.Store(serializedObject, PupilNeutralName, property => property.floatValue = Mathf.Clamp(change.newValue, 0.01f, 0.99f));
                Refresh();
                ApplyPreview();
            });
            VAPUI.ContextMenu(pupilNeutral, menu => VAPUI.ApplyRevertItems(menu, new[] { Prop(PupilNeutralName) }, Rehide));
            pupilRangeBox.Body.Add(pupilNeutral);
            root.Add(pupilRangeBox.Root);

            pupilBlinkBox = new VAPBox("VAP.EyeLook.PupilBlink", "Blink Dilation") {
                Description = "Dilates the pupils while these blendshapes close the eyes. Builds as an Ease tree on top of Pupil Behavior.",
                Overrides = () => new[] { Prop(PupilBlinksName), Prop(DilationBlinkAmountName), Prop(PupilLidName) },
                AfterRevert = Rehide,
            };
            dilationBlinkAmount = new Slider("Amount", 0f, 1f) { showInputField = true };
            dilationBlinkAmount.AddToClassList(Slider.alignedFieldUssClassName);
            dilationBlinkAmount.style.marginLeft = dilationBlinkAmount.style.marginRight = 0f;
            dilationBlinkAmount.style.marginTop = 4f;
            dilationBlinkAmount.RegisterValueChangedCallback(change => {
                VAPEditorGUI.Store(serializedObject, DilationBlinkAmountName, property => property.floatValue = Mathf.Clamp01(change.newValue));
                Refresh();
            });
            VAPUI.ContextMenu(dilationBlinkAmount, menu => VAPUI.ApplyRevertItems(menu, new[] { Prop(DilationBlinkAmountName) }, Rehide));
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
                VAPUI.Set(pupilRangeFields[index].min, min.floatValue);
                VAPUI.Set(pupilRangeFields[index].max, max.floatValue);
                VAPUI.SetOverride(pupilRangeFields[index].min, min.prefabOverride);
                VAPUI.SetOverride(pupilRangeFields[index].max, max.prefabOverride);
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
