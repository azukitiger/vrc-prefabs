using System;
using System.Linq;
using UnityEditor;
using VRC.SDK3.Avatars.Components;

namespace VAP.Editor {
    internal static class DescriptorConvert {
        const string Title = "Convert to Full Controller";

        static readonly VRCAvatarDescriptor.AnimLayerType[] Playable = {
            VRCAvatarDescriptor.AnimLayerType.Base, VRCAvatarDescriptor.AnimLayerType.Additive, VRCAvatarDescriptor.AnimLayerType.Gesture,
            VRCAvatarDescriptor.AnimLayerType.Action, VRCAvatarDescriptor.AnimLayerType.FX,
        };

        [MenuItem("CONTEXT/VAPDescriptorExpressions/" + Title, true)]
        internal static bool Validate(MenuCommand command) =>
            command.context is VAPDescriptorExpressions expressions && expressions.Descriptor != null && expressions.Other() == null && Complete(expressions.Descriptor) &&
            VRCFuryWrap.FindType(VRCFuryWrap.VRCFuryType) != null && VRCFuryWrap.FindType(FullControllerSource.FeatureType) != null;

        static bool Complete(VRCAvatarDescriptor descriptor) =>
            descriptor.expressionsMenu != null && descriptor.expressionParameters != null &&
            (descriptor.baseAnimationLayers ?? Array.Empty<VRCAvatarDescriptor.CustomAnimLayer>()).Any(layer => layer.type == VRCAvatarDescriptor.AnimLayerType.FX && !layer.isDefault && layer.animatorController != null);

        [MenuItem("CONTEXT/VAPDescriptorExpressions/" + Title)]
        static void Convert(MenuCommand command) {
            var expressions = (VAPDescriptorExpressions)command.context;
            var descriptor = expressions.Descriptor;
            var vrcFuryType = VRCFuryWrap.FindType(VRCFuryWrap.VRCFuryType);
            var feature = VRCFuryWrap.FindType(FullControllerSource.FeatureType);
            var layers = (descriptor.baseAnimationLayers ?? Array.Empty<VRCAvatarDescriptor.CustomAnimLayer>())
                .Where(layer => !layer.isDefault && layer.animatorController != null && Playable.Contains(layer.type)).ToList();
            var moved = layers.Select(layer => $"{layer.type}: {layer.animatorController.name}").ToList();
            if (descriptor.expressionsMenu != null) {
                moved.Add("Menu: " + descriptor.expressionsMenu.name);
            }
            if (descriptor.expressionParameters != null) {
                moved.Add("Parameters: " + descriptor.expressionParameters.name);
            }
            string list = moved.Count > 0 ? string.Join("\n", moved.Select(item => "- " + item)) : "- Nothing";
            string message = "Moves these assets from the VRC Avatar Descriptor into a new VRCFury Full Controller:\n\n" +
                list + "\n\nThis can only be undone by hand.";
            if (!EditorUtility.DisplayDialog(Title, message, "Convert", "Cancel")) {
                return;
            }
            Undo.SetCurrentGroupName(Title);
            int group = Undo.GetCurrentGroup();
            var gameObject = expressions.gameObject;
            var vrcFury = Undo.AddComponent(gameObject, vrcFuryType);
            using (var serializedObject = new SerializedObject(vrcFury)) {
                var content = VRCFuryWrap.AssignNewFeature(serializedObject, feature);
                VRCFuryWrap.WriteControllers(content, layers.Select(layer => (layer.animatorController, layer.type)).ToList());
                var menus = content.FindPropertyRelative("menus");
                menus.arraySize = descriptor.expressionsMenu != null ? 1 : 0;
                if (descriptor.expressionsMenu != null) {
                    menus.GetArrayElementAtIndex(0).FindPropertyRelative("menu.objRef").objectReferenceValue = descriptor.expressionsMenu;
                    menus.GetArrayElementAtIndex(0).FindPropertyRelative("prefix").stringValue = "";
                }
                var parameterEntries = content.FindPropertyRelative("prms");
                parameterEntries.arraySize = descriptor.expressionParameters != null ? 1 : 0;
                if (descriptor.expressionParameters != null) {
                    parameterEntries.GetArrayElementAtIndex(0).FindPropertyRelative("parameters.objRef").objectReferenceValue = descriptor.expressionParameters;
                }
                var globals = content.FindPropertyRelative("globalParams");
                globals.arraySize = 1;
                globals.GetArrayElementAtIndex(0).stringValue = "*";
                serializedObject.ApplyModifiedPropertiesWithoutUndo();
            }

            var fullController = Undo.AddComponent<VAPFullController>(gameObject);
            EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(expressions), fullController);
            fullController.wrapped = vrcFury;
            EditorUtility.SetDirty(fullController);
            WrappedToggles.Set(vrcFury, true);

            Undo.RecordObject(descriptor, Title);
            var baseLayers = descriptor.baseAnimationLayers;
            for (int index = 0; baseLayers != null && index < baseLayers.Length; index++) {
                if (layers.Any(layer => layer.type == baseLayers[index].type)) {
                    baseLayers[index].animatorController = null;
                    baseLayers[index].isDefault = true;
                }
            }
            descriptor.baseAnimationLayers = baseLayers;
            descriptor.expressionsMenu = null;
            descriptor.expressionParameters = null;
            PrefabUtility.RecordPrefabInstancePropertyModifications(descriptor);

            Undo.DestroyObjectImmediate(expressions);
            Undo.CollapseUndoOperations(group);
            ActiveEditorTracker.sharedTracker.ForceRebuild();
        }
    }
}
