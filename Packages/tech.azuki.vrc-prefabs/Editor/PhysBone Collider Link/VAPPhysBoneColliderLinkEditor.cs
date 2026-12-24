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
        const float ModeWidth = 80f;

        static readonly List<HumanBodyBones> Bones = Enum.GetValues(typeof(HumanBodyBones)).Cast<HumanBodyBones>().Where(bone => bone != HumanBodyBones.LastBone).ToList();

        VAPList list;

        static string BoneName(HumanBodyBones bone) => ObjectNames.NicifyVariableName(bone.ToString());

        VAPPhysBoneColliderLink Link => target as VAPPhysBoneColliderLink;

        public override VisualElement CreateInspectorGUI() {
            var root = new VisualElement();
            var error = new HelpBox("", HelpBoxMessageType.Error);
            root.Add(error);
            var content = new VisualElement();
            root.Add(content);
            list = new VAPList(serializedObject, nameof(VAPPhysBoneColliderLink.entries), MakeRow, BindRow, property => {
                property.FindPropertyRelative(nameof(VAPPhysBoneColliderLink.Entry.mode)).enumValueIndex = (int)VAPPhysBoneColliderLink.Mode.Bone;
                property.FindPropertyRelative(nameof(VAPPhysBoneColliderLink.Entry.bone)).intValue = (int)HumanBodyBones.Hips;
                property.FindPropertyRelative(nameof(VAPPhysBoneColliderLink.Entry.targetName)).stringValue = "";
            }, null);
            list.Empty("Click + to add a PhysBone Collider");
            list.AddHint();
            content.Add(list.Root);
            void Refresh() {
                if (Link == null) {
                    return;
                }
                serializedObject.Update();
                string problem = PhysBoneColliderLinkBuild.PhysBoneProblem(Link);
                VAPUI.SetVisible(error, problem != null);
                error.text = problem ?? "";
                bool locked = targets.Any(VAPPrefabLock.IsFromPrefab);
                content.SetEnabled(!locked);
                list.Refresh(!locked, !locked);
            }
            Refresh();
            VAPUI.Every(root, 250, Refresh);
            VAPInspectorHeader.Attach(root, "VRC PhysBone Collider Link", this);
            return VAPPrefabLock.AddEditButton(root, this);
        }

        VAPListRow MakeRow() {
            var row = new VAPListRow();
            var mode = new EnumField(VAPPhysBoneColliderLink.Mode.Bone) { style = { width = ModeWidth, flexShrink = 0f, marginLeft = 0f, marginRight = 4f } };
            var boneField = new PopupField<HumanBodyBones>(Bones, HumanBodyBones.Hips, BoneName, BoneName);
            var nameField = new TextField { isDelayed = true };
            VAPUI.Margin(boneField.style, 0f);
            VAPUI.Margin(nameField.style, 0f);
            var icon = VAPUI.StatusIcon();
            mode.RegisterValueChangedCallback(change => Write(row.Index, property => property.FindPropertyRelative(nameof(VAPPhysBoneColliderLink.Entry.mode)).enumValueIndex = (int)(VAPPhysBoneColliderLink.Mode)change.newValue));
            boneField.RegisterValueChangedCallback(change => Write(row.Index, property => property.FindPropertyRelative(nameof(VAPPhysBoneColliderLink.Entry.bone)).intValue = (int)change.newValue));
            nameField.RegisterValueChangedCallback(change => Write(row.Index, property => property.FindPropertyRelative(nameof(VAPPhysBoneColliderLink.Entry.targetName)).stringValue = change.newValue ?? ""));
            row.Root.Add(VAPUI.Row(mode, VAPUI.Grow(boneField), VAPUI.Grow(nameField), icon));
            return row;
        }

        void Write(int index, Action<SerializedProperty> set) {
            var entries = VAPEditorGUI.Fresh(serializedObject, nameof(VAPPhysBoneColliderLink.entries));
            if (index < 0 || index >= entries.arraySize) {
                return;
            }
            set(entries.GetArrayElementAtIndex(index));
            serializedObject.ApplyModifiedProperties();
        }

        void BindRow(VAPListRow row, SerializedProperty element, bool added) {
            var mode = row.Root.Q<EnumField>();
            var boneField = row.Root.Q<PopupField<HumanBodyBones>>();
            var nameField = row.Root.Q<TextField>();
            var icon = row.Root.Q<Image>(VAPUI.StatusIconName);
            var modeProperty = element.FindPropertyRelative(nameof(VAPPhysBoneColliderLink.Entry.mode));
            var boneProperty = element.FindPropertyRelative(nameof(VAPPhysBoneColliderLink.Entry.bone));
            var nameProperty = element.FindPropertyRelative(nameof(VAPPhysBoneColliderLink.Entry.targetName));
            var modeValue = (VAPPhysBoneColliderLink.Mode)modeProperty.enumValueIndex;
            if (!Equals(mode.value, modeValue)) {
                mode.SetValueWithoutNotify(modeValue);
            }
            var boneValue = (HumanBodyBones)boneProperty.intValue;
            if (boneField.value != boneValue && Bones.Contains(boneValue)) {
                boneField.SetValueWithoutNotify(boneValue);
            }
            if (nameField.value != nameProperty.stringValue && !VAPUI.Focused(nameField)) {
                nameField.SetValueWithoutNotify(nameProperty.stringValue);
            }
            bool byName = modeValue == VAPPhysBoneColliderLink.Mode.Name;
            VAPUI.SetVisible(boneField, !byName);
            VAPUI.SetVisible(nameField, byName);
            VAPUI.SetOverride(mode, !added && modeProperty.prefabOverride);
            VAPUI.SetOverride(boneField, !added && boneProperty.prefabOverride);
            VAPUI.SetOverride(nameField, !added && nameProperty.prefabOverride);
            bool inAvatar = VAPEditorGUI.InAvatar(Link);
            var entry = inAvatar && row.Index >= 0 && row.Index < Link.entries.Count ? Link.entries[row.Index] : null;
            VAPUI.SetStatus(icon, entry != null ? PhysBoneColliderLinkBuild.EntryProblem(Link, entry) : null);
        }
    }
}
