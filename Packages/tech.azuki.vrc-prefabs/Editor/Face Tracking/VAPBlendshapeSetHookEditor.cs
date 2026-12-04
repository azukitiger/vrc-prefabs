#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;

namespace VAP.Editor {
    [CustomEditor(typeof(VAPBlendshapeSetHook))]
    [CanEditMultipleObjects]
    public class VAPBlendshapeSetHookEditor : UnityEditor.Editor {
        static readonly GUIContent TargetLabel = new GUIContent("Target Blendshapes Set",
            "The Blendshapes Set to hook onto. At build time, each hooked blendshape (e.g. MouthClosedHook) is renamed to the " +
            "blendshape this set uses for the same tracking key (e.g. \"Mouth Closed Corrective\"), so this set drives it. " +
            "Where this set has no blendshape for a key, the hooked one only loses the format (MouthClosedHook becomes MouthClosed).");
        static readonly GUIContent FormatLabel = new GUIContent("Blendshape Format",
            "How the hooked blendshapes are named. * is the tracking key name: *Hook finds JawOpenHook, Hook* finds HookJawOpen. " +
            "Without *, it is a suffix.");
        static readonly GUIContent MeshesLabel = new GUIContent("Face Tracking Meshes",
            "Meshes whose blendshapes are hooked. The ones with blendshapes renamed to the target set are added to the " +
            "avatar's Face Tracking Meshes at build time.");

        public override VisualElement CreateInspectorGUI() {
            var root = new VisualElement();
            var fields = new VisualElement();
            fields.Add(new PropertyField(serializedObject.FindProperty("meshes"), MeshesLabel.text) { tooltip = MeshesLabel.tooltip });
            fields.Add(VAPUI.PickerField(TargetLabel.text, TargetLabel.tooltip, "blendshapesSet.setName", () => VAPEditorGUI.AvatarSets(Descriptor).Keys, "No Blendshapes Sets on this avatar", () => serializedObject));
            var format = new TextField(FormatLabel.text) { bindingPath = "nameFormat", tooltip = FormatLabel.tooltip };
            format.AddToClassList(TextField.alignedFieldUssClassName);
            fields.Add(format);
            root.Add(fields);
            root.Add(VAPUI.Status(500, () => targets.Length == 1 && target != null ? MakeStatus() : (null, MessageType.None)));
            VAPUI.Every(root, 300, () => fields.SetEnabled(!targets.Any(VAPPrefabLock.IsFromPrefab)));
            VAPInspectorHeader.Attach(root, "VRC Face Tracking BlendShape Set Hook", this);
            return VAPPrefabLock.AddEditButton(root, this);
        }

        VRCAvatarDescriptor Descriptor => VAPAvatar.Descriptor(target as Component);

        (string, MessageType) MakeStatus() {
            var hook = (VAPBlendshapeSetHook)target;
            var descriptor = Descriptor;
            if (descriptor == null) {
                return (null, MessageType.None);
            }

            string targetName = hook.blendshapesSet?.setName ?? "";
            var sets = VAPEditorGUI.AvatarSets(descriptor);
            if (string.IsNullOrEmpty(targetName)) {
                return ("Pick the Blendshapes Set to hook onto.", MessageType.Info);
            }

            if (!sets.TryGetValue(targetName, out var targetNames)) {
                return ($"No Blendshapes Set named \"{targetName}\" on this avatar.", MessageType.Warning);
            }

            string format = FaceTrackingDebugSetFiller.Normalize(hook.nameFormat);
            if (format.Length == 0) {
                return ("Enter the Blendshape Format, e.g. *Hook for JawOpenHook.", MessageType.Info);
            }

            var meshes = BlendshapeSetHookBuild.HookMeshes(hook);
            if (meshes.Count == 0) {
                return ("Add the meshes with the hooked blendshapes to Face Tracking Meshes.", MessageType.Info);
            }

            var shapes = FaceTrackingDebugSetFiller.BlendshapeNames(meshes);
            var keyNames = new HashSet<string>();
            int renamed = 0, stripped = 0;
            for (int index = 0; index < (int)VRCAvatarDescriptor.FaceTrackingKey.Max; index++) {
                string key = ((VRCAvatarDescriptor.FaceTrackingKey)index).ToString();
                string shape = FaceTrackingDebugSetFiller.FormatName(format, key);
                keyNames.Add(shape);
                if (!shapes.Contains(shape)) {
                    continue;
                }

                if (index < targetNames.Length && !string.IsNullOrEmpty(targetNames[index])) {
                    renamed++;
                } else {
                    stripped++;
                }
            }
            var unknown = shapes.Where(shape => FaceTrackingDebugSetFiller.Matches(format, shape) && !keyNames.Contains(shape)).OrderBy(shape => shape).ToList();
            string unknownText;
            if (unknown.Count == 0) {
                unknownText = "";
            } else {
                string plural = unknown.Count == 1 ? "" : "s";
                string more = unknown.Count > 8 ? ", ..." : "";
                unknownText = $"\n{unknown.Count} blendshape{plural} fit the format but aren't tracking key names, so they're left alone: " +
                    string.Join(", ", unknown.Take(8)) + more;
            }
            if (renamed + stripped == 0) {
                return ($"No blendshapes named like {format} on the Face Tracking Meshes." + unknownText, MessageType.Warning);
            }

            string text = $"Format is correct: found {renamed + stripped} hooked blendshape{(renamed + stripped == 1 ? "" : "s")} " +
                          $"on {meshes.Count} mesh{(meshes.Count == 1 ? "" : "es")}.\n" +
                          $"{renamed} renamed to \"{targetName}\"'s blendshapes." +
                          (stripped > 0 ? $" {stripped} need to be linked with a VRCFury Blendshape Link." : "");
            if (format != (hook.nameFormat ?? "").Trim()) {
                text += $"\nRead as {format}.";
            }

            return (text + unknownText, unknown.Count > 0 ? MessageType.Warning : MessageType.Info);
        }
    }
}
#endif
