using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    [CustomEditor(typeof(VAPPhysBoneColliderLink))]
    public class VAPPhysBoneColliderLinkEditor : UnityEditor.Editor {
        const float ModeWidth = 110f;

        static readonly List<HumanBodyBones> Bones = Enum.GetValues(typeof(HumanBodyBones)).Cast<HumanBodyBones>().Where(bone => bone != HumanBodyBones.LastBone).ToList();

        VAPList list, ignoreList;

        static string BoneName(HumanBodyBones bone) => ObjectNames.NicifyVariableName(bone.ToString());

        static string Group(HumanBodyBones bone) {
            string name = bone.ToString();
            string side = name.StartsWith("Left") ? "Left " : name.StartsWith("Right") ? "Right " : "";
            if (name.Contains("Thumb") || name.Contains("Index") || name.Contains("Middle") || name.Contains("Ring") || name.Contains("Little")) {
                return side + "Fingers";
            } else if (name.Contains("Shoulder") || name.Contains("Arm") || name.Contains("Hand")) {
                return side + "Arm";
            } else if (name.Contains("Leg") || name.Contains("Foot") || name.Contains("Toes")) {
                return side + "Leg";
            } else if (name.Contains("Eye") || bone == HumanBodyBones.Neck || bone == HumanBodyBones.Head || bone == HumanBodyBones.Jaw) {
                return "Head";
            }
            return "Body";
        }

        static readonly string[] GroupOrder = { "Body", "Head", "Left Arm", "Right Arm", "Left Leg", "Right Leg", "Left Fingers", "Right Fingers" };

        static List<(string group, string[] names)> BoneGroups() =>
            GroupOrder.Select(group => (group, Bones.Where(bone => Group(bone) == group).Select(BoneName).ToArray())).Where(item => item.Item2.Length > 0).ToList();

        VAPPhysBoneColliderLink Link => target as VAPPhysBoneColliderLink;

        public override VisualElement CreateInspectorGUI() {
            var root = new VisualElement();
            var error = new HelpBox("", HelpBoxMessageType.Error);
            root.Add(error);
            var several = new HelpBox("Affects every VRC PhysBone on this game object. Put a PhysBone on its own game object to link only that one.", HelpBoxMessageType.Info);
            root.Add(several);
            var content = new VisualElement();
            root.Add(content);
            list = MakeList(content, "Add Collisions", nameof(VAPPhysBoneColliderLink.entries), () => Link.entries, PhysBoneColliderLinkBuild.EntryProblem);
            ignoreList = MakeList(content, "Ignore Global Collision", nameof(VAPPhysBoneColliderLink.ignoreGlobalCollision), () => Link.ignoreGlobalCollision, PhysBoneColliderLinkBuild.IgnoreProblem);
            void Refresh() {
                if (Link == null) {
                    return;
                }
                serializedObject.Update();
                string problem = PhysBoneColliderLinkBuild.PhysBoneProblem(Link);
                VAPUI.SetVisible(error, problem != null);
                error.text = problem ?? "";
                VAPUI.SetVisible(several, Link.GetComponents<VRC.SDK3.Dynamics.PhysBone.Components.VRCPhysBone>().Length > 1);
                bool locked = targets.Any(VAPPrefabLock.IsFromPrefab);
                content.SetEnabled(!locked);
                list.Refresh(!locked, !locked);
                ignoreList.Refresh(!locked, !locked);
            }
            Refresh();
            VAPUI.Every(root, 250, Refresh);
            VAPInspectorHeader.Attach(root, "VRC PhysBone Collider Link", this);
            return VAPPrefabLock.AddEditButton(root, this);
        }

        VAPList MakeList(VisualElement parent, string title, string field, Func<List<VAPPhysBoneColliderLink.Entry>> entries, Func<VAPPhysBoneColliderLink, VAPPhysBoneColliderLink.Entry, string> problem) {
            var box = VAPBox.Flat(title);
            parent.Add(box.Root);
            var result = new VAPList(serializedObject, field, () => MakeRow(field), (row, element, added) => BindRow(row, element, added, entries, problem), property => {
                property.FindPropertyRelative(nameof(VAPPhysBoneColliderLink.Entry.mode)).intValue = (int)VAPPhysBoneColliderLink.Mode.Bone;
                property.FindPropertyRelative(nameof(VAPPhysBoneColliderLink.Entry.bone)).intValue = (int)HumanBodyBones.Hips;
                property.FindPropertyRelative(nameof(VAPPhysBoneColliderLink.Entry.targetName)).stringValue = "";
            }, null);
            result.Empty("Click + to add a PhysBone Collider");
            result.AddHint();
            box.Body.Add(result.Root);
            return result;
        }

        VAPListRow MakeRow(string field) {
            var row = new VAPListRow();
            var mode = new EnumField(VAPPhysBoneColliderLink.Mode.Bone) { style = { width = ModeWidth, flexShrink = 0f, marginLeft = 0f, marginRight = 4f } };
            var boneField = VAPUI.Select("Bone", "No bones", null, BoneGroups, picked => {
                var bone = Bones.FirstOrDefault(candidate => BoneName(candidate) == picked);
                Write(field, row.Index, property => property.FindPropertyRelative(nameof(VAPPhysBoneColliderLink.Entry.bone)).intValue = (int)bone);
            });
            var nameField = new TextField { isDelayed = true };
            VAPUI.Margin(boneField.style, 0f);
            VAPUI.Margin(nameField.style, 0f);
            var icon = VAPUI.StatusIcon();
            mode.RegisterValueChangedCallback(change => Write(field, row.Index, property => property.FindPropertyRelative(nameof(VAPPhysBoneColliderLink.Entry.mode)).intValue = (int)(VAPPhysBoneColliderLink.Mode)change.newValue));
            nameField.RegisterValueChangedCallback(change => Write(field, row.Index, property => property.FindPropertyRelative(nameof(VAPPhysBoneColliderLink.Entry.targetName)).stringValue = change.newValue ?? ""));
            row.Root.Add(VAPUI.Row(mode, VAPUI.Grow(boneField), VAPUI.Grow(nameField), icon));
            return row;
        }

        void Write(string field, int index, Action<SerializedProperty> set) {
            var entries = VAPEditorGUI.Fresh(serializedObject, field);
            if (index < 0 || index >= entries.arraySize) {
                return;
            }
            set(entries.GetArrayElementAtIndex(index));
            serializedObject.ApplyModifiedProperties();
        }

        void BindRow(VAPListRow row, SerializedProperty element, bool added, Func<List<VAPPhysBoneColliderLink.Entry>> entries, Func<VAPPhysBoneColliderLink, VAPPhysBoneColliderLink.Entry, string> problem) {
            var mode = row.Root.Q<EnumField>();
            var boneField = row.Root.Q<Button>(className: "unity-popup-field__input");
            var nameField = row.Root.Q<TextField>();
            var icon = row.Root.Query<Image>(VAPUI.StatusIconName).Last();
            var modeProperty = element.FindPropertyRelative(nameof(VAPPhysBoneColliderLink.Entry.mode));
            var boneProperty = element.FindPropertyRelative(nameof(VAPPhysBoneColliderLink.Entry.bone));
            var nameProperty = element.FindPropertyRelative(nameof(VAPPhysBoneColliderLink.Entry.targetName));
            var modeValue = (VAPPhysBoneColliderLink.Mode)modeProperty.intValue;
            if (!Equals(mode.value, modeValue)) {
                mode.SetValueWithoutNotify(modeValue);
            }
            var boneValue = (HumanBodyBones)boneProperty.intValue;
            VAPUI.SetSelect(boneField, Bones.Contains(boneValue) ? BoneName(boneValue) : "");
            if (nameField.value != nameProperty.stringValue && !VAPUI.Focused(nameField)) {
                nameField.SetValueWithoutNotify(nameProperty.stringValue);
            }
            bool byName = modeValue != VAPPhysBoneColliderLink.Mode.Bone;
            VAPUI.SetVisible(boneField, !byName);
            VAPUI.SetVisible(nameField, byName);
            VAPUI.SetOverride(mode, !added && modeProperty.prefabOverride);
            VAPUI.SetOverride(boneField, !added && boneProperty.prefabOverride);
            VAPUI.SetOverride(nameField, !added && nameProperty.prefabOverride);
            bool inAvatar = VAPEditorGUI.InAvatar(Link);
            var list = inAvatar ? entries() : null;
            var entry = list != null && row.Index >= 0 && row.Index < list.Count ? list[row.Index] : null;
            VAPUI.SetStatus(icon, entry != null ? problem(Link, entry) : null);
        }
    }
}
