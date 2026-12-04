#if UNITY_EDITOR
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
        static bool Validate(MenuCommand command) =>
            command.context is VAPDescriptorExpressions expressions && expressions.Descriptor != null && expressions.Other() == null &&
            VRCFuryWrap.FindType(VRCFuryWrap.VRCFuryType) != null && VRCFuryWrap.FindType(FullControllerSource.FeatureType) != null;

        [MenuItem("CONTEXT/VAPDescriptorExpressions/" + Title)]
        static void Convert(MenuCommand command) {
            var expressions = (VAPDescriptorExpressions)command.context;
            var descriptor = expressions.Descriptor;
            var vfType = VRCFuryWrap.FindType(VRCFuryWrap.VRCFuryType);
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
            string message = "Are you sure? This will remove the following assets from the VRC Avatar Descriptor and add them to a new VRCFury Full Controller:\n\n" +
                list + "\n\nYou will need to revert it manually if you ever need to.";
            if (!EditorUtility.DisplayDialog(Title, message, "Convert", "Cancel")) {
                return;
            }
            Undo.SetCurrentGroupName(Title);
            int group = Undo.GetCurrentGroup();
            var go = expressions.gameObject;
            var vf = Undo.AddComponent(go, vfType);
            using (var so = new SerializedObject(vf)) {
                so.FindProperty("content").managedReferenceValue = Activator.CreateInstance(feature, true);
                so.ApplyModifiedPropertiesWithoutUndo();
                so.Update();
                var content = so.FindProperty("content");
                var controllers = content.FindPropertyRelative("controllers");
                controllers.arraySize = layers.Count;
                for (int index = 0; index < layers.Count; index++) {
                    var entry = controllers.GetArrayElementAtIndex(index);
                    entry.FindPropertyRelative("controller.objRef").objectReferenceValue = layers[index].animatorController;
                    entry.FindPropertyRelative("type").intValue = (int)layers[index].type;
                }
                var menus = content.FindPropertyRelative("menus");
                menus.arraySize = descriptor.expressionsMenu != null ? 1 : 0;
                if (descriptor.expressionsMenu != null) {
                    menus.GetArrayElementAtIndex(0).FindPropertyRelative("menu.objRef").objectReferenceValue = descriptor.expressionsMenu;
                    menus.GetArrayElementAtIndex(0).FindPropertyRelative("prefix").stringValue = "";
                }
                var prms = content.FindPropertyRelative("prms");
                prms.arraySize = descriptor.expressionParameters != null ? 1 : 0;
                if (descriptor.expressionParameters != null) {
                    prms.GetArrayElementAtIndex(0).FindPropertyRelative("parameters.objRef").objectReferenceValue = descriptor.expressionParameters;
                }
                var globals = content.FindPropertyRelative("globalParams");
                globals.arraySize = 1;
                globals.GetArrayElementAtIndex(0).stringValue = "*";
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var fc = Undo.AddComponent<VAPFullController>(go);
            EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(expressions), fc);
            fc.wrapped = vf;
            EditorUtility.SetDirty(fc);
            WrappedToggles.Set(vf, true);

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
#endif
