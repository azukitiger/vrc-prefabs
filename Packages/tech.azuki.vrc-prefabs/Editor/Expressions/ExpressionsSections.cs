#if UNITY_EDITOR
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
            var frame = new VAPBox(key + ".FrameTime", "Frame Time", false) { Description = "Adds the Frame Time parameters, for smoothing and counting time in animators." };
            var enabled = frame.AddEnabled(() => Owner != null && Owner.frameTime, on => {
                Serialized.Update();
                Serialized.FindProperty(nameof(VAPExpressions.frameTime)).boolValue = on;
                Serialized.ApplyModifiedProperties();
            }, () => Locked, null, "Adds the Frame Time parameters to the avatar.");
            var factors = new FrameTimeFactorsGUI(Serialized, nameof(VAPExpressions.frameTimeFactors));
            frame.Body.Add(factors.Build());
            var audio = new VAPBox(key + ".Audio", "Play Audio Clips", false) { Description = "Sets the clips of every VRC Animator Play Audio behaviour in these animators, without changing the controllers." };
            audio.Body.Add(Clips.Build(() => {
                var list = AudioControllers();
                return list.Select(controller => (controller, list.Count > 1));
            }));
            void Refresh() {
                bool show = Owner != null && (visible == null || visible());
                frame.Root.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                var list = show ? AudioControllers() : new List<AnimatorController>();
                audio.Root.style.display = list.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                if (!show) {
                    return;
                }
                Serialized.Update();
                var frameTime = Serialized.FindProperty(nameof(VAPExpressions.frameTime));
                frame.SetAllowed(Owner.frameTime);
                enabled();
                frame.SetHeader("Frame Time", null, VRCFuryWrap.Changed(frameTime) || VRCFuryWrap.Changed(Serialized.FindProperty(nameof(VAPExpressions.frameTimeFactors))));
                factors.Refresh(Owner.frameTimeFactors, Locked);
                int count = list.Sum(controller => Clips.Found(controller).Count);
                audio.SetHeader("Play Audio Clips", count + (count == 1 ? " Play Audio" : " Play Audios"), list.Any(controller => Clips.AnyChanged(controller, PlayAudioClipsBuild.Prefix(controller))));
            }
            Refresh();
            VAPUI.Every(root, 500, Refresh);
            root.Add(audio.Root);
            root.Add(frame.Root);
            root.Add(new ParameterNamesGUI(editor, ParameterNamesSpec.EyeLook).Root);
            return root;
        }
    }
}
#endif
