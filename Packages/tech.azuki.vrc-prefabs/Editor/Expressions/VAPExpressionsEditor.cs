using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine.UIElements;

namespace VAP.Editor {
    public abstract class VAPExpressionsEditor : UnityEditor.Editor {
        const string MenuHint = "Right-click an item to remove, restore or revert it";

        protected void Group(VisualElement parent, int start, string configurationText, VisualElement[] configured, VisualElement[] customized) {
            var configuration = VAPBox.Flat("VAP.Expressions.Configuration", "Configuration");
            configuration.Description = configurationText;
            foreach (var element in configured) {
                configuration.Body.Add(element);
            }
            var customize = VAPBox.Flat("VAP.Expressions.Customize", "Customize");
            customize.Description = "Menu and audio changes for this avatar.";
            foreach (var element in customized) {
                customize.Body.Add(element);
            }
            bool? arranged = null;
            void Arrange() {
                bool locked = VAPPrefabLock.IsFromPrefab(target);
                if (arranged == locked) {
                    return;
                }
                arranged = locked;
                parent.Insert(start, locked ? customize.Root : configuration.Root);
                parent.Insert(start + 1, locked ? configuration.Root : customize.Root);
            }
            Arrange();
            VAPUI.Every(parent, 500, Arrange);
        }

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
            var box = VAPBox.Section("VAP.Expressions.Menu." + target.GetInstanceID(), "Menu", false);
            box.Description = "Changes defaults and removes items on a build copy of the menu.";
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
                VAPUI.SetVisible(box.Root, hasMenu);
                VAPUI.SetVisible(bitsOnly, !hasMenu && bits != null);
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
