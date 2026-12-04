#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
#if VAP_NDMF
using nadena.dev.ndmf;
#endif
using Object = UnityEngine.Object;

#if VAP_NDMF
[assembly: ExportsPlugin(typeof(VAP.Editor.RemoveEmptySubMenusPlugin))]
#endif

namespace VAP.Editor {
    internal static class RemoveEmptySubMenusBuild {
        const string Log = "[VAP Remove Empty SubMenus] ";

        internal static void Process(GameObject avatarRoot, Action<Object> saveAsset) {
            var all = avatarRoot.GetComponentsInChildren<VAPRemoveEmptySubMenus>(true);
            if (all.Length == 0) {
                return;
            }

            if (all.Length > 1) {
                Debug.LogWarning(Log + "More than one on the avatar; only one is used.", avatarRoot);
            }

            foreach (var remover in all) {
                Object.DestroyImmediate(remover);
            }

            var descriptor = avatarRoot.GetComponent<VRCAvatarDescriptor>();
            if (descriptor == null || descriptor.expressionsMenu == null) {
                Debug.Log(Log + "The avatar has no Expressions Menu.", avatarRoot);
                return;
            }

            var root = descriptor.expressionsMenu;
            var menus = Reachable(root);
            var full = Full(menus);
            if (!menus.Exists(menu => menu.controls.Exists(control => IsSubMenu(control) && !Leads(control, full)))) {
                Debug.Log(Log + $"Checked {menus.Count} menu(s), none empty.", avatarRoot);
                return;
            }

            var copies = new Dictionary<VRCExpressionsMenu, VRCExpressionsMenu>();
            foreach (var menu in menus) {
                var copy = Object.Instantiate(menu);
                copy.name = menu.name;
                copies[menu] = copy;
                saveAsset(copy);
            }
            int removed = 0;
            foreach (var copy in copies.Values) {
                removed += copy.controls.RemoveAll(control => IsSubMenu(control) && !Leads(control, full));
                foreach (var control in copy.controls) {
                    if (IsSubMenu(control)) {
                        control.subMenu = copies[control.subMenu];
                    }
                }
            }
            descriptor.expressionsMenu = copies[root];
            Debug.Log(Log + $"Checked {menus.Count} menu(s), removed {removed} empty sub menu item(s).", avatarRoot);
        }

        static bool IsSubMenu(VRCExpressionsMenu.Control control) =>
            control != null && control.type == VRCExpressionsMenu.Control.ControlType.SubMenu;

        static bool Leads(VRCExpressionsMenu.Control control, HashSet<VRCExpressionsMenu> full) =>
            control.subMenu != null && full.Contains(control.subMenu);

        static List<VRCExpressionsMenu> Reachable(VRCExpressionsMenu root) {
            var seen = new HashSet<VRCExpressionsMenu> { root };
            var list = new List<VRCExpressionsMenu> { root };
            for (int index = 0; index < list.Count; index++) {
                foreach (var control in list[index].controls) {
                    if (IsSubMenu(control) && control.subMenu != null && seen.Add(control.subMenu)) {
                        list.Add(control.subMenu);
                    }
                }
            }

            return list;
        }

        static HashSet<VRCExpressionsMenu> Full(List<VRCExpressionsMenu> menus) {
            var full = new HashSet<VRCExpressionsMenu>();
            bool changed = true;
            while (changed) {
                changed = false;
                foreach (var menu in menus) {
                    if (full.Contains(menu)) {
                        continue;
                    }

                    if (menu.controls.Exists(control => control != null && (!IsSubMenu(control) || Leads(control, full)))) {
                        full.Add(menu);
                        changed = true;
                    }
                }
            }
            return full;
        }
    }

#if VAP_NDMF
    public class RemoveEmptySubMenusPlugin : Plugin<RemoveEmptySubMenusPlugin> {
        public override string QualifiedName => "tech.azuki.vrc-prefabs.remove-empty-sub-menus";
        public override string DisplayName => "VAP Remove Empty SubMenus";

        protected override void Configure() {
            InPhase(BuildPhase.Optimizing)
                .Run("Remove empty sub menus", ctx =>
                    RemoveEmptySubMenusBuild.Process(ctx.AvatarRootObject, asset => ctx.AssetSaver.SaveAsset(asset)));
        }
    }
#endif
}
#endif
