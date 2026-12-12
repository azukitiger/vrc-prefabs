#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using AnimatorController = UnityEditor.Animations.AnimatorController;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    [CustomEditor(typeof(VAPPlayAudioClips))]
    public class VAPPlayAudioClipsEditor : UnityEditor.Editor {
        static readonly GUIContent ControllerLabel = new GUIContent("Controller",
            "Animator controller whose VRC Animator Play Audio behaviours get the clips below at build time. The controller asset itself is never changed.");

        PlayAudioClipsGUI clips;

        void OnEnable() {
            clips = new PlayAudioClipsGUI(serializedObject, nameof(VAPPlayAudioClips.entries));
        }

        public override VisualElement CreateInspectorGUI() {
            var root = new VisualElement();
            root.Add(new HelpBox("Play Audio Clips is now a section of the VRC Avatar Descriptor Enhancements and VRCFury Full Controller components. Move these clips there.", HelpBoxMessageType.Warning));
            var controller = new ObjectField(ControllerLabel.text) { bindingPath = nameof(VAPPlayAudioClips.controller), objectType = typeof(RuntimeAnimatorController), allowSceneObjects = false, tooltip = ControllerLabel.tooltip };
            controller.AddToClassList(ObjectField.alignedFieldUssClassName);
            controller.RegisterValueChangedCallback(change => {
                if (change.previousValue == change.newValue || change.target != controller) {
                    return;
                }
                serializedObject.Update();
                var entries = serializedObject.FindProperty(nameof(VAPPlayAudioClips.entries));
                if (entries.arraySize > 0) {
                    entries.ClearArray();
                    serializedObject.ApplyModifiedProperties();
                }
                clips.Clear();
            });
            root.Add(controller);
            root.Add(VAPUI.Status(300, () => {
                var value = ((VAPPlayAudioClips)target).controller;
                if (value == null) {
                    return ("Select an animator controller.", MessageType.Error);
                }
                if (!(value is AnimatorController animatorController)) {
                    return ("Select an Animator Controller, not an override controller.", MessageType.Error);
                }
                return clips.Found(animatorController).Count == 0 ? ("This controller has no VRC Animator Play Audio.", MessageType.Warning) : (null, MessageType.None);
            }));
            root.Add(clips.Build(() => ((VAPPlayAudioClips)target).controller is AnimatorController animatorController && clips.Found(animatorController).Count > 0
                ? new[] { (animatorController, false) } : Enumerable.Empty<(AnimatorController, bool)>()));
            VAPInspectorHeader.Attach(root, "VRC Animator Play Audio Clips", this);
            return root;
        }
    }
}
#endif
