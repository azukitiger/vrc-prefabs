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
            foreach (var c in components) {
                if (c is VAPFullController f) {
                    FullControllerSource.WriteMenuPath(f, false);
                    FullControllerSource.Resolve(f);
                }
                if (c is VAPDescriptorExpressions d && d.Other() is VAPDescriptorExpressions other) {
                    Debug.LogError(Log + $"{c.name}: does nothing because \"{other.name}\" already has a VRC Avatar Descriptor Enhancements; skipped.", c);
                    continue;
                }
                var roots = c.RootMenus();
                var parameterAssets = c.ParameterAssets();
                if (roots.Count == 0 && parameterAssets.Count == 0) {
                    Debug.LogWarning(Log + $"{c.name}: no menu or parameters to work with; skipped.", c);
                    continue;
                }
                var ownCopies = new List<VRCExpressionParameters>();
                foreach (var asset in parameterAssets) {
                    var copy = ScriptableObject.CreateInstance<VRCExpressionParameters>();
                    copy.name = asset.name + " (VAP)";
                    copy.parameters = c.BuildParameters(asset);
                    if (EyeLookBuild.PendingNames.TryGetValue(c, out var renamed)) {
                        foreach (var p in copy.parameters) {
                            if (p != null && renamed.TryGetValue(p.name, out string to)) {
                                p.name = to;
                            }
                        }
                        copy.parameters = copy.parameters.Where(p => p != null).GroupBy(p => p.name).Select(g => g.First()).ToArray();
                    }
                    swaps.Add((c, asset, copy));
                    ownCopies.Add(copy);
                }
                parameterCopies[c] = ownCopies;
                foreach (var menu in roots.Concat(c.SubMenus())) {
                    var menuCopy = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
                    menuCopy.name = menu.name + " (VAP)";
                    menuCopy.controls = c.BuildControls(menu);
                    if (EyeLookBuild.PendingNames.TryGetValue(c, out var menuNames)) {
                        foreach (var control in menuCopy.controls.Where(x => x != null)) {
                            foreach (var p in new[] { control.parameter }.Concat(control.subParameters ?? new VRCExpressionsMenu.Control.Parameter[0])) {
                                if (p != null && p.name != null && menuNames.TryGetValue(p.name, out string to)) {
                                    p.name = to;
                                }
                            }
                        }
                    }
                    menuCopy.Parameters = menu.Parameters;
                    swaps.Add((c, menu, menuCopy));
                }
            }

            var copyOf = new Dictionary<Object, Object>();
            foreach (var (_, original, copy) in swaps) {
                if (!copyOf.ContainsKey(original)) {
                    copyOf[original] = copy;
                }
            }

            foreach (var (owner, _, copy) in swaps) {
                if (copy is VRCExpressionsMenu m) {
                    if (m.Parameters != null && copyOf.TryGetValue(m.Parameters, out var p)) {
                        m.Parameters = (VRCExpressionParameters)p;
                    } else if (parameterCopies.TryGetValue((VAPExpressions)owner, out var own) && own.Count == 1) {
                        m.Parameters = own[0];
                    }

                    foreach (var control in m.controls) {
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

                bool inMenu = swaps.Any(s => s.copy is VRCExpressionsMenu m && m.controls.Any(c => c?.subMenu == copy));
                if (replaced == 0 && !inMenu) {
                    Debug.LogWarning(Log + $"{owner.name}: nothing on the avatar references \"{original.name}\", so this instance's values aren't used.", owner);
                } else if (replaced > 0) {
                    Debug.Log(Log + $"{owner.name}: {replaced} reference{(replaced == 1 ? "" : "s")} to \"{original.name}\" now use this instance's values.", owner);
                }
            }
            foreach (var c in components) {
                Object.DestroyImmediate(c);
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

                using var so = new SerializedObject(component);
                var it = so.GetIterator();
                bool enter = true;
                bool changed = false;
                while (it.Next(enter)) {
                    enter = !(it.isArray && it.propertyType == SerializedPropertyType.Generic && PlainTypes.Contains(it.arrayElementType))
                            && it.propertyType != SerializedPropertyType.String;
                    if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue == from) {
                        it.objectReferenceValue = to;
                        changed = true;
                        count++;
                    }
                }
                if (changed) {
                    so.ApplyModifiedPropertiesWithoutUndo();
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
                .Run("Apply parameter start values and menu names", ctx =>
                    ExpressionsBuild.Process(ctx.AvatarRootObject, o => ctx.AssetSaver.SaveAsset(o)));
        }
    }
#endif
}
#endif
