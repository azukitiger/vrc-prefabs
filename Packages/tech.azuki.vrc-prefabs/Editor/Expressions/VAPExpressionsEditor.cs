using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine.UIElements;

namespace VAP.Editor {
    public abstract class VAPExpressionsEditor : UnityEditor.Editor {
        const string MenuHint = "Right-click an item to remove, restore or revert it";

        string syncedBits;

        protected void Group(VisualElement parent, int start, VisualElement[] configured, VisualElement[] menus, VisualElement audio) {
            var configuration = VAPBox.Flat("VAP.Expressions.Configuration", "Configuration");
            foreach (var element in configured) {
                configuration.Body.Add(element);
            }
            var menu = VAPBox.Flat("VAP.Expressions.Menu", "Customize Menu");
            foreach (var element in menus) {
                menu.Body.Add(element);
            }
            bool? arranged = null;
            void Arrange() {
                menu.SetHeader("Customize Menu", syncedBits, false);
                bool locked = VAPPrefabLock.IsFromPrefab(target);
                if (arranged == locked) {
                    return;
                }
                arranged = locked;
                var order = locked ? new[] { menu.Root, audio, configuration.Root } : new[] { configuration.Root, menu.Root, audio };
                for (int index = 0; index < order.Length; index++) {
                    parent.Insert(start + index, order[index]);
                }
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
            var menu = new VisualElement();
            var path = MenuPath();
            if (path != null) {
                path.style.marginBottom = 2f;
                menu.Add(path);
            }
            var body = new VisualElement();
            menu.Add(body);
            menu.Add(VAPMenuUI.Hint(MenuHint));
            root.Add(menu);
            void Refresh() {
                var expressions = component();
                if (expressions == null) {
                    syncedBits = null;
                    root.style.display = DisplayStyle.None;
                    return;
                }
                root.style.display = DisplayStyle.Flex;
                if (expressions != current) {
                    current = expressions;
                    section = new SubMenusSection(expressions);
                    body.Clear();
                    body.Add(section.Root);
                }
                syncedBits = expressions.ParameterAssets().Count > 0 ? SyncedBits(expressions, expressions.UnsyncedParameters()) : null;
                bool hasMenu = expressions.RootMenus().Count > 0;
                VAPUI.SetVisible(menu, hasMenu);
                if (hasMenu) {
                    section.Refresh();
                }
            }
            Refresh();
            VAPUI.Every(root, 250, Refresh);
            return root;
        }
    }
}
