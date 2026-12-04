#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    public partial class VAPEyeLookEditor {
        const string PupilBlinksName = nameof(VAPEyeLook.pupilBlinks);
        const string PupilLidName = nameof(VAPEyeLook.pupilEyelidTracking);
        const string PupilBehaviorsName = nameof(VAPEyeLook.pupilBehaviors);
        static readonly (string field, string label, string at)[] PupilRanges = {
            (nameof(VAPEyeLook.pupilRangeLow), "Set Constricted", "0"),
            (nameof(VAPEyeLook.pupilRangeNeutral), "Set Neutral", "0.5"),
            (nameof(VAPEyeLook.pupilRangeHigh), "Set Dilated", "1"),
        };

        VAPBox pupilBlinkBox, pupilBehaviorBox, pupilRangeBox;
        readonly List<(FloatField min, FloatField max)> pupilRangeFields = new List<(FloatField, FloatField)>();
        VAPList pupilBlinks, pupilBehaviors;
        Toggle pupilLid;
        float pupilLeft = PupilDilationBuild.Neutral, pupilRight = PupilDilationBuild.Neutral;
        List<(int side, BlendTree tree)> pupilTrees;

        List<(int side, BlendTree tree)> PupilTrees {
            get {
                if (pupilTrees == null) {
                    var descriptor = Target != null ? VAPAvatar.Descriptor(Target) : null;
                    pupilTrees = PupilDilationBuild.PreviewTrees(descriptor != null ? descriptor.gameObject : null);
                }
                return pupilTrees;
            }
        }

        internal bool HasPupils => Target != null && PupilTrees.Count > 0;

        internal float PupilValue(bool left) => left ? pupilLeft : pupilRight;

        internal void SetPupil(bool left, float value, bool both) {
            value = Mathf.Clamp01(value);
            if (left || both) {
                pupilLeft = value;
            }
            if (!left || both) {
                pupilRight = value;
            }
            ApplyPreview();
        }

        void ResetPupilPreview() {
            pupilLeft = pupilRight = PupilDilationBuild.Neutral;
            pupilTrees = null;
        }

        void ApplyPupilPreview() {
            EyeLookPreview.Pupils(PupilDilationBuild.PreviewWeights(PupilTrees, PupilDilationBuild.Map(Target, pupilLeft, PupilDilationBuild.Neutral), PupilDilationBuild.Map(Target, pupilRight, PupilDilationBuild.Neutral)));
        }

        void BuildPupil(VisualElement root) {
            pupilBlinkBox = new VAPBox("VAP.EyeLook.PupilBlink", "Blink Dilation") {
                Description = "Dilates the pupils while these blendshapes close the eyes.",
                Overrides = () => new[] { Prop(PupilBlinksName), Prop(PupilLidName) },
                AfterRevert = Rehide,
            };
            pupilLid = new Toggle("Use Eyelid Tracking") { tooltip = "Also dilates the pupils when the tracked eyelids are nearly shut." };
            pupilLid.style.marginLeft = pupilLid.style.marginRight = 0f;
            pupilLid.style.marginTop = 4f;
            pupilLid.RegisterValueChangedCallback(change => {
                serializedObject.Update();
                serializedObject.FindProperty(PupilLidName).boolValue = change.newValue;
                serializedObject.ApplyModifiedProperties();
                Refresh();
            });
            VAPUI.ContextMenu(pupilLid, menu => VAPUI.ApplyRevertItems(menu, new[] { Prop(PupilLidName) }, Rehide));
            pupilBlinkBox.Body.Add(pupilLid);
            pupilBlinks = new VAPList(serializedObject, PupilBlinksName, () => MakePupilEye(PupilBlinksName), (row, property, added) => BindPupilEye((PupilRow)row, property, added), AddPupilEye, Refresh) { AfterRevert = Rehide };
            pupilBlinks.Picker = button => PickPupilEyes(button, pupilBlinks, PupilBlinksName);
            pupilBlinkBox.Body.Add(UIDefaults(pupilBlinks.Root));
            root.Add(pupilBlinkBox.Root);

            pupilBehaviorBox = new VAPBox("VAP.EyeLook.PupilBehavior", "Pupil Behavior") {
                Description = "Adds to the pupil dilation from parameters, like contacts or physbones.",
                Overrides = () => new[] { Prop(PupilBehaviorsName) },
                AfterRevert = Rehide,
            };
            pupilBehaviors = new VAPList(serializedObject, PupilBehaviorsName, MakePupilBehavior, (row, property, added) => BindBehavior((EntryRow)row, property, added), AddPupilBehavior, Refresh) {
                AfterRevert = Rehide,
            };
            pupilBehaviorBox.Body.Add(UIDefaults(pupilBehaviors.Root));
            root.Add(pupilBehaviorBox.Root);

            pupilRangeBox = new VAPBox("VAP.EyeLook.PupilRange", "Dilation Range") {
                Description = "Limits how far the pupils can constrict or dilate, depending on the user's Dilation Set. Values in between blend.",
                Overrides = () => PupilRanges.Select(row => Prop(row.field)).ToArray(),
                AfterRevert = Rehide,
            };
            pupilRangeFields.Clear();
            var table = VAPUI.Box();
            var header = VAPUI.TableRow(new[] { "", "Min Constrict Value", "Max Dilation Value" }, RangeColumns, true, false, false, false);
            header[1].tooltip = "How far the pupils can constrict at that Dilation Set.";
            header[2].tooltip = "How far the pupils can dilate at that Dilation Set.";
            table.Add(header);
            table.Add(new VisualElement { style = { height = 1f, backgroundColor = VAPUI.Separator, marginBottom = 1f } });
            for (int index = 0; index < PupilRanges.Length; index++) {
                var (field, label, at) = PupilRanges[index];
                var row = VAPUI.TableRow(new[] { label, "", "" }, RangeColumns, false, index % 2 == 1, false, false);
                row[0].tooltip = "The range when Dilation Set is at " + at + ".";
                FloatField Cell(int column, string part, string tip) {
                    var value = new FloatField { isDelayed = true, tooltip = tip };
                    VAPUI.Grow(value);
                    value.style.marginLeft = value.style.marginRight = 0f;
                    value.RegisterValueChangedCallback(change => {
                        serializedObject.Update();
                        serializedObject.FindProperty(field).FindPropertyRelative(part).floatValue = Mathf.Clamp01(change.newValue);
                        serializedObject.ApplyModifiedProperties();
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
            root.Add(pupilRangeBox.Root);
        }

        void RefreshPupil(VAPEyeLook eyeLook) {
            var lid = serializedObject.FindProperty(PupilLidName);
            VAPUI.Set(pupilLid, lid.boolValue);
            VAPUI.SetOverride(pupilLid, lid.prefabOverride);
            var blinkList = serializedObject.FindProperty(PupilBlinksName);
            pupilBlinkBox.SetHeader("Blink Dilation", blinkList.arraySize + (blinkList.arraySize == 1 ? " Blendshape" : " Blendshapes"), VRCFuryWrap.Changed(blinkList) || VRCFuryWrap.Changed(lid));
            pupilBlinks.Refresh(!Locked, !Locked);
            var behaviorList = serializedObject.FindProperty(PupilBehaviorsName);
            pupilBehaviorBox.SetHeader("Pupil Behavior", behaviorList.arraySize + (behaviorList.arraySize == 1 ? " Parameter" : " Parameters"), VRCFuryWrap.Changed(behaviorList));
            pupilBehaviors.Refresh(!Locked, !Locked);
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
            pupilRangeBox.SetHeader("Dilation Range", null, rangeChanged);
        }

        class PupilRow : VAPListRow {
            internal VisualElement First;
            internal PopupField<string> Side;
            internal TextField Name;
            internal Image Warning;
        }

        static void NewPupilRow(PupilRow row) {
            row.Root.style.paddingTop = 3f;
            row.Root.style.paddingLeft = 5f;
            row.Root.style.paddingBottom = 4f;
            row.First = VAPUI.Row();
            row.First.style.height = VAPUI.Line;
            row.Root.Add(row.First);
        }

        PupilRow MakePupilEye(string array) {
            var row = new PupilRow();
            NewPupilRow(row);
            row.Side = VAPUI.Inline(new PopupField<string>(SideNames, 2));
            row.Side.style.width = 90f;
            row.Side.style.marginLeft = 0f;
            row.Side.style.marginRight = 4f;
            row.Side.RegisterValueChangedCallback(change => Sides(array, row.Index, Mathf.Max(0, SideNames.IndexOf(change.newValue))));
            row.Name = new TextField();
            VAPUI.Grow(row.Name);
            row.Name.style.marginLeft = row.Name.style.marginRight = 0f;
            row.Name.RegisterValueChangedCallback(change => Write(array, row.Index, property => property.FindPropertyRelative(nameof(VAPEyeLook.EyeShape.blendshape)).stringValue = change.newValue));
            row.Warning = VAPUI.FieldStatus(row.Name);
            row.First.Add(row.Side);
            row.First.Add(row.Name);
            row.First.Add(VAPUI.SearchButton("Pick a blendshape from the avatar", "Blendshape", "No blendshapes on this avatar",
                () => VAPParameterBehaviorsEditor.AvatarBlendshapes(VAPAvatar.Descriptor(Target)),
                value => Write(array, row.Index, property => property.FindPropertyRelative(nameof(VAPEyeLook.EyeShape.blendshape)).stringValue = value)));
            return row;
        }

        void BindPupilEye(PupilRow row, SerializedProperty entry, bool plain) {
            var shape = entry.FindPropertyRelative(nameof(VAPEyeLook.EyeShape.blendshape));
            VAPUI.Set(row.Name, shape.stringValue);
            VAPUI.SetOverride(row.Name, !plain && shape.prefabOverride);
            VAPUI.SetStatus(row.Warning, BlendshapeProblem(shape.stringValue));
            var property = entry.FindPropertyRelative(nameof(VAPEyeLook.EyeShape.useLeft));
            var useRight = entry.FindPropertyRelative(nameof(VAPEyeLook.EyeShape.useRight));
            int side;
            if (property.boolValue && !useRight.boolValue) {
                side = 0;
            } else if (useRight.boolValue && !property.boolValue) {
                side = 1;
            } else {
                side = 2;
            }
            if (row.Side.index != side) {
                row.Side.SetValueWithoutNotify(SideNames[side]);
            }
            VAPUI.SetOverride(row.Side, !plain && (property.prefabOverride || useRight.prefabOverride));
        }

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
            serializedObject.Update();
            var items = serializedObject.FindProperty(array);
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
#endif
