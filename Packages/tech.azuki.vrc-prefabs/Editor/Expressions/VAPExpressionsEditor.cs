#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine.UIElements;

namespace VAP.Editor {
    public abstract class VAPExpressionsEditor : UnityEditor.Editor {
        const string MenuHint = "Right-click an item to remove, restore or revert it";

        static string SyncedBits(VAPExpressions component, HashSet<string> unsynced) {
            int cost = 0;
            var counted = new HashSet<string>();
            foreach (var asset in component.ParameterAssets()) {
                if (asset.parameters != null) {
                    foreach (var parameter in asset.parameters) {
                        if (parameter != null && parameter.networkSynced && !unsynced.Contains(parameter.name) && counted.Add(parameter.name)) {
                            cost += VAPExpressions.SyncedBits(parameter);
                        }
                    }
                }
            }

            return $"{cost} synced bits";
        }

        protected virtual VisualElement MenuPath() => null;

        protected VisualElement Contents(Func<VAPExpressions> component) {
            var root = new VisualElement();
            SubMenusSection section = null;
            VAPExpressions current = null;
            bool collapsible = target is UnityEngine.Component owner && UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(owner.gameObject) != null;
            var box = new VAPBox("VAP.Expressions.Menu." + target.GetInstanceID(), "Menu", false, true, collapsible);
            box.Description = "Changes parameter defaults and removes menu items on a copy made at build time. The original assets are never changed.";
            box.SetBackground(VAPMenuUI.BoxFill);
            if (!collapsible) {
                box.SetExpanded(true);
            }
            var path = MenuPath();
            if (path != null) {
                path.style.marginBottom = 2f;
                path.style.marginLeft = path.style.marginRight = 3f;
                box.Body.Add(path);
            }
            var body = new VisualElement();
            box.Body.Add(body);
            box.Body.Add(VAPMenuUI.Hint(MenuHint));
            var bitsOnly = new Label { style = { fontSize = 10f } };
            root.Add(box.Root);
            root.Add(bitsOnly);
            string headerKey = null;
            void Refresh() {
                var expressions = component();
                if (expressions == null) {
                    root.style.display = DisplayStyle.None;
                    return;
                }
                root.style.display = DisplayStyle.Flex;
                if (expressions != current) {
                    current = expressions;
                    section = new SubMenusSection(expressions);
                    body.Clear();
                    body.Add(section.Root);
                    headerKey = null;
                }
                string bits = expressions.ParameterAssets().Count > 0 ? SyncedBits(expressions, expressions.UnsyncedParameters()) : null;
                bool hasMenu = expressions.RootMenus().Count > 0;
                box.Root.style.display = hasMenu ? DisplayStyle.Flex : DisplayStyle.None;
                bitsOnly.style.display = !hasMenu && bits != null ? DisplayStyle.Flex : DisplayStyle.None;
                bitsOnly.text = bits ?? "";
                if (!hasMenu) {
                    return;
                }
                var steps = section.SingleSteps();
                string next = (steps != null ? string.Join("/", steps) : "") + "|" + bits;
                if (next != headerKey) {
                    headerKey = next;
                    box.SetHeader(steps != null ? string.Join(" / ", steps) : "Menu", bits, false);
                }
                section.Refresh();
            }
            Refresh();
            VAPUI.Every(root, 250, Refresh);
            return root;
        }
    }
}
#endif
