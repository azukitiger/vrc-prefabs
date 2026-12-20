using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using AnimatorController = UnityEditor.Animations.AnimatorController;
using UnityEngine.UIElements;

namespace VAP.Editor {
    internal class ExpressionsSections {
        readonly UnityEditor.Editor editor;
        readonly Func<IEnumerable<AnimatorController>> controllers;
        PlayAudioClipsGUI clips;

        internal VisualElement Audio { get; private set; }

        internal ExpressionsSections(UnityEditor.Editor editor, Func<IEnumerable<AnimatorController>> controllers) {
            this.editor = editor;
            this.controllers = controllers;
        }

        VAPExpressions Owner => editor.target as VAPExpressions;
        SerializedObject Serialized => editor.serializedObject;
        bool Locked => VAPPrefabLock.IsFromPrefab(Owner);
        PlayAudioClipsGUI Clips => clips ??= new PlayAudioClipsGUI(Serialized, nameof(VAPExpressions.audioClips));

        List<AnimatorController> AudioControllers() =>
            (controllers() ?? Enumerable.Empty<AnimatorController>()).Where(controller => controller != null).Distinct().Where(controller => Clips.Found(controller).Count > 0).ToList();

        internal VisualElement Build(Func<bool> visible = null) {
            var root = new VisualElement();
            string key = "VAP.Expressions." + editor.target.GetInstanceID();
            var frame = new VAPBox(key + ".FrameTime", "Frame Time", false);
            var enabled = frame.AddEnabled(() => Owner != null && Owner.frameTime, on => {
                VAPEditorGUI.Store(Serialized, nameof(VAPExpressions.frameTime), property => property.boolValue = on);
            }, () => Locked, null, "Adds the Frame Time parameters to the avatar.");
            var factors = new FrameTimeFactorsGUI(Serialized, nameof(VAPExpressions.frameTimeFactors));
            frame.Body.Add(factors.Build());
            var audioSection = VAPBox.Flat(key + ".AudioSection", "Customize Animator");
            var audio = new VAPBox(key + ".Audio", "Play Audio Clips", false);
            audioSection.Body.Add(audio.Root);
            audio.Body.Add(Clips.Build(() => {
                var list = AudioControllers();
                return list.Select(controller => (controller, list.Count > 1));
            }));
            void Refresh() {
                bool show = Owner != null && (visible == null || visible());
                VAPUI.SetVisible(frame.Root, show);
                var list = show ? AudioControllers() : new List<AnimatorController>();
                VAPUI.SetVisible(audioSection.Root, list.Count > 0);
                if (!show) {
                    return;
                }
                var frameTime = VAPEditorGUI.Fresh(Serialized, nameof(VAPExpressions.frameTime));
                frame.SetAllowed(Owner.frameTime);
                enabled();
                frame.SetHeader("Frame Time", null, VRCFuryWrap.Changed(frameTime) || VRCFuryWrap.Changed(Serialized.FindProperty(nameof(VAPExpressions.frameTimeFactors))));
                factors.Refresh(Owner.frameTimeFactors, Locked);
                int count = list.Sum(controller => Clips.Found(controller).Count);
                audio.SetHeader("Play Audio Clips", VAPUI.Count(count, "Play Audio", "Play Audios"), list.Any(controller => Clips.AnyChanged(controller, PlayAudioClipsBuild.Prefix(controller))));
            }
            Refresh();
            VAPUI.Every(root, 500, Refresh);
            Audio = audioSection.Root;
            root.Add(Audio);
            root.Add(frame.Root);
            root.Add(new ParameterNamesGUI(editor, ParameterNamesSpec.EyeLook).Root);
            return root;
        }
    }
}
