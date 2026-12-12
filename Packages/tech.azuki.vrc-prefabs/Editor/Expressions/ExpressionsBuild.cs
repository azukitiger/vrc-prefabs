#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;
#if VAP_NDMF
using nadena.dev.ndmf;
#endif
using Object = UnityEngine.Object;

#if VAP_NDMF
[assembly: ExportsPlugin(typeof(VAP.Editor.ExpressionsPlugin))]
#endif

namespace VAP.Editor {
    internal static class ExpressionsBuild {
        const string Log = "[VAP VRC Menu & Parameters] ";

        internal static void Process(GameObject avatarRoot, Action<Object> saveAsset) {
            var swaps = new List<(Component owner, Object original, Object copy)>();
            var components = avatarRoot.GetComponentsInChildren<VAPExpressions>(true);
            var parameterCopies = new Dictionary<VAPExpressions, List<VRCExpressionParameters>>();
            foreach (var expressions in components) {
                if (expressions is VAPFullController fullController) {
                    FullControllerSource.WriteMenuPath(fullController, false);
                    FullControllerSource.Resolve(fullController);
                }
                if (expressions is VAPDescriptorExpressions descriptorExpressions && descriptorExpressions.Other() is VAPDescriptorExpressions other) {
                    Debug.LogError(Log + $"{expressions.name}: does nothing because \"{other.name}\" already has a VRC Avatar Descriptor Enhancements; skipped.", expressions);
                    continue;
                }
                var roots = expressions.RootMenus();
                var parameterAssets = expressions.ParameterAssets();
                if (roots.Count == 0 && parameterAssets.Count == 0) {
                    Debug.LogWarning(Log + $"{expressions.name}: no menu or parameters to work with; skipped.", expressions);
                    continue;
                }
                var ownCopies = new List<VRCExpressionParameters>();
                foreach (var asset in parameterAssets) {
                    var copy = ScriptableObject.CreateInstance<VRCExpressionParameters>();
                    copy.name = asset.name + " (VAP)";
                    copy.parameters = expressions.BuildParameters(asset);
                    if (EyeLookBuild.PendingNames.TryGetValue(expressions, out var renamed)) {
                        foreach (var parameter in copy.parameters) {
                            if (parameter != null && renamed.TryGetValue(parameter.name, out string to)) {
                                parameter.name = to;
                            }
                        }
                        copy.parameters = copy.parameters.Where(parameter => parameter != null).GroupBy(parameter => parameter.name).Select(group => group.First()).ToArray();
                    }
                    swaps.Add((expressions, asset, copy));
                    ownCopies.Add(copy);
                }
                parameterCopies[expressions] = ownCopies;
                foreach (var menu in roots.Concat(expressions.SubMenus())) {
                    var menuCopy = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
                    menuCopy.name = menu.name + " (VAP)";
                    menuCopy.controls = expressions.BuildControls(menu);
                    if (EyeLookBuild.PendingNames.TryGetValue(expressions, out var menuNames)) {
                        foreach (var control in menuCopy.controls.Where(menuControl => menuControl != null)) {
                            foreach (var parameter in new[] { control.parameter }.Concat(control.subParameters ?? new VRCExpressionsMenu.Control.Parameter[0])) {
                                if (parameter != null && parameter.name != null && menuNames.TryGetValue(parameter.name, out string to)) {
                                    parameter.name = to;
                                }
                            }
                        }
                    }
                    menuCopy.Parameters = menu.Parameters;
                    swaps.Add((expressions, menu, menuCopy));
                }
            }

            var copyOf = new Dictionary<Object, Object>();
            foreach (var (_, original, copy) in swaps) {
                if (!copyOf.ContainsKey(original)) {
                    copyOf[original] = copy;
                }
            }

            foreach (var (owner, _, copy) in swaps) {
                if (copy is VRCExpressionsMenu menu) {
                    if (menu.Parameters != null && copyOf.TryGetValue(menu.Parameters, out var asset)) {
                        menu.Parameters = (VRCExpressionParameters)asset;
                    } else if (parameterCopies.TryGetValue((VAPExpressions)owner, out var own) && own.Count == 1) {
                        menu.Parameters = own[0];
                    }

                    foreach (var control in menu.controls) {
                        if (control?.subMenu != null && copyOf.TryGetValue(control.subMenu, out var sub)) {
                            control.subMenu = (VRCExpressionsMenu)sub;
                        }
                    }
                }
            }

            foreach (var (owner, original, copy) in swaps) {
                saveAsset?.Invoke(copy);
                int replaced = owner is VAPDescriptorExpressions ? 0 : Replace(owner.gameObject, original, copy, owner);
                if (replaced == 0) {
                    replaced = Replace(avatarRoot, original, copy, owner);
                }

                bool inMenu = swaps.Any(swap => swap.copy is VRCExpressionsMenu menu && menu.controls.Any(control => control?.subMenu == copy));
                if (replaced == 0 && !inMenu) {
                    Debug.LogWarning(Log + $"{owner.name}: nothing on the avatar references \"{original.name}\", so this instance's values aren't used.", owner);
                } else if (replaced > 0) {
                    Debug.Log(Log + $"{owner.name}: {replaced} reference{(replaced == 1 ? "" : "s")} to \"{original.name}\" now use this instance's values.", owner);
                }
            }
            foreach (var expressions in components) {
                Object.DestroyImmediate(expressions);
            }
            EyeLookBuild.PendingNames.Clear();
        }

        internal static readonly HashSet<string> PlainTypes = new HashSet<string>
        {
            "float", "double", "int", "uint", "long", "ulong", "short", "ushort", "byte", "sbyte", "bool", "char", "string",
            "Vector2", "Vector3", "Vector4", "Quaternion", "Color", "Matrix4x4", "BoneWeight",
        };

        internal static int Replace(GameObject root, Object from, Object to, Component skip) {
            int count = 0;
            foreach (var component in root.GetComponentsInChildren<Component>(true)) {
                if (component == null || component == skip || component is Transform) {
                    continue;
                }

                using var serializedObject = new SerializedObject(component);
                var iterator = serializedObject.GetIterator();
                bool enter = true;
                bool changed = false;
                while (iterator.Next(enter)) {
                    enter = !(iterator.isArray && iterator.propertyType == SerializedPropertyType.Generic && PlainTypes.Contains(iterator.arrayElementType))
                            && iterator.propertyType != SerializedPropertyType.String;
                    if (iterator.propertyType == SerializedPropertyType.ObjectReference && iterator.objectReferenceValue == from) {
                        iterator.objectReferenceValue = to;
                        changed = true;
                        count++;
                    }
                }
                if (changed) {
                    serializedObject.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            return count;
        }
    }

#if VAP_NDMF
    public class ExpressionsPlugin : Plugin<ExpressionsPlugin> {
        public override string QualifiedName => "tech.azuki.vrc-prefabs.expressions";
        public override string DisplayName => "VAP VRC Menu & Parameters";

        protected override void Configure() {
            InPhase(BuildPhase.Transforming)
                .Run("Apply parameter start values and menu names", context =>
                    ExpressionsBuild.Process(context.AvatarRootObject, context.AssetSaver.SaveAsset));
        }
    }
#endif
}
#endif
