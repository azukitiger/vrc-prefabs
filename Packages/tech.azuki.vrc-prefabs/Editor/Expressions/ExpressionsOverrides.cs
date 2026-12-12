#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;
using Object = UnityEngine.Object;

namespace VAP.Editor {
    internal static class ExpressionsOverrides {
        internal static readonly Color Bar = new Color(0.004f, 0.6f, 0.85f);

        static void Changed(VAPExpressions expressions) {
            expressions.defaultOverrides.RemoveAll(defaultOverride => defaultOverride == null);
            expressions.controlOverrides.RemoveAll(controlOverride => controlOverride == null || controlOverride.IsEmpty);
            EditorUtility.SetDirty(expressions);
            PrefabUtility.RecordPrefabInstancePropertyModifications(expressions);
            ClearUnchanged(expressions, "defaultOverrides", "controlOverrides");
        }

        internal static void ClearUnchanged(Object asset, params string[] names) {
            var source = PrefabUtility.GetCorrespondingObjectFromSource(asset);
            if (source == null) {
                return;
            }

            using var mine = new SerializedObject(asset);
            using var theirs = new SerializedObject(source);
            bool cleared = false;
            foreach (var name in names) {
                var property = mine.FindProperty(name);
                var theirProperty = theirs.FindProperty(name);
                if (property == null || theirProperty == null || !property.prefabOverride || !SerializedProperty.DataEquals(property, theirProperty)) {
                    continue;
                }

                WrappedToggles.KeepHidden(new[] { property }, () => PrefabUtility.RevertPropertyOverride(property, InteractionMode.AutomatedAction));
                cleared = true;
            }
            if (cleared && asset is Component component) {
                var root = PrefabUtility.GetOutermostPrefabInstanceRoot(component);
                if (root != null) {
                    RemoveUnusedOverrides(root);
                }
            }
            if (cleared && asset is Component owner) {
                WrappedToggles.Rehide(owner);
            }
        }

        static readonly System.Reflection.MethodInfo RemoveUnusedOverridesMethod = typeof(PrefabUtility).GetMethod("RemoveUnusedOverrides",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
            null, new[] { typeof(GameObject[]), typeof(InteractionMode) }, null);

        static void RemoveUnusedOverrides(GameObject root) {
            if (RemoveUnusedOverridesMethod == null) {
                return;
            }

            try {
                RemoveUnusedOverridesMethod.Invoke(null, new object[] { new[] { root }, InteractionMode.AutomatedAction });
            } catch (System.Exception) {
            }
        }

        internal static void SetDefault(VAPExpressions expressions, string name, float value, float assetValue) {
            Undo.RecordObject(expressions, "Change Default");
            var defaultOverride = expressions.FindDefault(name);
            if (Mathf.Approximately(value, assetValue)) {
                expressions.defaultOverrides.Remove(defaultOverride);
            } else if (defaultOverride != null) {
                defaultOverride.value = value;
            } else {
                expressions.defaultOverrides.Add(new VAPExpressions.DefaultOverride { name = name, value = value });
            }

            Changed(expressions);
        }

        static VAPExpressions Source(VAPExpressions expressions) => PrefabUtility.GetCorrespondingObjectFromSource(expressions);

        internal static bool DefaultChanged(VAPExpressions expressions, string name) {
            var mine = expressions.FindDefault(name);
            var source = Source(expressions);
            if (source == null) {
                return mine != null;
            }

            var theirs = source.FindDefault(name);
            if (mine == null || theirs == null) {
                return (mine == null) != (theirs == null);
            }

            return !Mathf.Approximately(mine.value, theirs.value);
        }

        internal static bool RemovedChanged(VAPExpressions expressions, VRCExpressionsMenu menu, int control) {
            var source = Source(expressions);
            return expressions.IsRemoved(menu, control) != (source != null && source.IsRemoved(menu, control));
        }

        internal static bool MenuChanged(VAPExpressions expressions, VRCExpressionsMenu menu) {
            if (menu == null || menu.controls == null) {
                return false;
            }

            for (int index = 0; index < menu.controls.Count; index++) {
                if (RemovedChanged(expressions, menu, index)) {
                    return true;
                }

                var control = menu.controls[index];
                if (control == null || expressions.IsRemoved(menu, index)) {
                    continue;
                }

                if (control.parameter != null && !string.IsNullOrEmpty(control.parameter.name) && DefaultChanged(expressions, control.parameter.name)) {
                    return true;
                }

                if (control.subParameters != null) {
                    foreach (var sub in control.subParameters) {
                        if (sub != null && !string.IsNullOrEmpty(sub.name) && DefaultChanged(expressions, sub.name)) {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        internal static void RevertDefault(VAPExpressions expressions, string name) {
            Undo.RecordObject(expressions, "Revert Default");
            var theirs = Source(expressions)?.FindDefault(name);
            expressions.defaultOverrides.RemoveAll(defaultOverride => defaultOverride != null && defaultOverride.name == name);
            if (theirs != null) {
                expressions.defaultOverrides.Add(new VAPExpressions.DefaultOverride { name = name, value = theirs.value });
            }

            Changed(expressions);
        }

        static VAPExpressions.ControlOverride Get(VAPExpressions expressions, VRCExpressionsMenu menu, int control, int label) {
            var controlOverride = expressions.FindControl(menu, control, label);
            if (controlOverride == null) {
                controlOverride = new VAPExpressions.ControlOverride { menu = menu, control = control, label = label };
                expressions.controlOverrides.Add(controlOverride);
            }
            return controlOverride;
        }

        internal static void SetRemoved(VAPExpressions expressions, VRCExpressionsMenu menu, int control, bool removed) {
            Undo.RecordObject(expressions, removed ? "Remove Menu Item" : "Restore Menu Item");
            Get(expressions, menu, control, -1).removed = removed;
            Changed(expressions);
        }

        static HashSet<string> RelatedNames(VAPExpressions expressions, VRCExpressionsMenu menu, int control) {
            var names = new HashSet<string>();
            var item = menu != null && menu.controls != null && control >= 0 && control < menu.controls.Count ? menu.controls[control] : null;
            if (item == null) {
                return names;
            }

            names.UnionWith(VAPExpressions.ControlParameters(item));
            if (item.subMenu == null) {
                return names;
            }

            var menus = new List<VRCExpressionsMenu> { item.subMenu };
            var seen = new HashSet<VRCExpressionsMenu> { item.subMenu };
            for (int middle = 0; middle < menus.Count; middle++) {
                if (menus[middle].controls != null) {
                    foreach (var sub in menus[middle].controls) {
                        names.UnionWith(VAPExpressions.ControlParameters(sub));
                        if (sub?.subMenu != null && seen.Add(sub.subMenu)) {
                            menus.Add(sub.subMenu);
                        }
                    }
                }
            }

            return names;
        }

        static List<(VRCExpressionsMenu menu, int control)> RelatedItems(VAPExpressions expressions, VRCExpressionsMenu menu, int control) {
            var names = RelatedNames(expressions, menu, control);
            var result = new List<(VRCExpressionsMenu, int)> { (menu, control) };
            if (names.Count == 0) {
                return result;
            }

            foreach (var subMenu in expressions.AllMenus()) {
                if (subMenu.controls != null) {
                    for (int index = 0; index < subMenu.controls.Count; index++) {
                        if ((subMenu != menu || index != control) && VAPExpressions.ControlParameters(subMenu.controls[index]).Any(names.Contains)) {
                            result.Add((subMenu, index));
                        }
                    }
                }
            }

            return result;
        }

        static void SetRelatedRemoved(VAPExpressions expressions, VRCExpressionsMenu menu, int control, bool removed) {
            Undo.RecordObject(expressions, removed ? "Remove Menu Item" : "Restore Menu Item");
            foreach (var (subMenu, index) in RelatedItems(expressions, menu, control)) {
                Get(expressions, subMenu, index, -1).removed = removed;
            }

            Changed(expressions);
        }

        internal static void AddRemoveActions(UnityEngine.UIElements.DropdownMenu context, VAPExpressions expressions, VRCExpressionsMenu menu, int control, bool subMenu) {
            string item = subMenu ? "Sub Menu" : "Menu Item";
            if (expressions.IsRemoved(menu, control)) {
                context.AppendAction($"Restore {item}", _ => SetRemoved(expressions, menu, control, false));
                if (!subMenu) {
                    context.AppendAction("Restore Related Menu Items", _ => SetRelatedRemoved(expressions, menu, control, false));
                }

                return;
            }
            context.AppendAction($"Remove {item}", _ => SetRemoved(expressions, menu, control, true));
            if (!subMenu) {
                context.AppendAction("Remove Related Menu Items", _ => SetRelatedRemoved(expressions, menu, control, true));
            }
        }

        internal static bool ContextClick(Rect rect) {
            var currentEvent = Event.current;
            return (currentEvent.type == EventType.ContextClick || (currentEvent.type == EventType.MouseDown && currentEvent.button == 1)) && rect.Contains(currentEvent.mousePosition);
        }
    }
}
#endif
