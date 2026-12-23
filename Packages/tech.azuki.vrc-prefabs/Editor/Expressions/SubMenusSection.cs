using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace VAP.Editor {
    internal class SubMenusSection {
        const string RootLabel = "Main Menu";

        class Entry {
            public VRCExpressionsMenu menu;
            public VRCExpressionsMenu root;
            public List<string> steps;
            public VRCExpressionsMenu parent;
            public int control = -1;
            public List<(VRCExpressionsMenu menu, int control)> removedLinks = new List<(VRCExpressionsMenu, int)>();
            public bool Removed => removedLinks.Count > 0;
        }

        readonly VAPExpressions owner;
        readonly Dictionary<VRCExpressionsMenu, MenuSection> sections = new Dictionary<VRCExpressionsMenu, MenuSection>();
        readonly List<Action> updates = new List<Action>();
        string key;

        internal VisualElement Root { get; } = new VisualElement();
        internal VisualElement Lead { get; set; }

        internal SubMenusSection(VAPExpressions owner) {
            this.owner = owner;
        }

        List<Entry> Entries() {
            var result = new List<Entry>();
            var roots = owner.RootMenus();
            var seen = new HashSet<VRCExpressionsMenu>(roots);
            foreach (var root in roots) {
                string at = owner.RootPath(root);
                string label = at ?? (roots.Count == 1 ? RootLabel : $"{RootLabel} ({root.name})");
                var entry = new Entry {
                    menu = root,
                    root = root,
                    steps = at != null ? at.Split('/').ToList() : new List<string> { label },
                };
                result.Add(entry);
                Walk(root, root, at != null ? entry : null, seen, result);
            }
            return result;
        }

        void Walk(VRCExpressionsMenu root, VRCExpressionsMenu menu, Entry parent, HashSet<VRCExpressionsMenu> seen, List<Entry> result) {
            if (menu.controls == null) {
                return;
            }

            for (int index = 0; index < menu.controls.Count; index++) {
                var control = menu.controls[index];
                var subMenu = control?.subMenu;
                if (subMenu == null || !seen.Add(subMenu)) {
                    continue;
                }

                string name = MenuSection.CleanName(control.name);
                if (name.Length == 0) {
                    name = subMenu.name;
                }

                var entry = new Entry {
                    menu = subMenu,
                    root = root,
                    parent = menu,
                    control = index,
                    steps = parent == null ? new List<string>() : new List<string>(parent.steps),
                };
                entry.steps.Add(name);
                if (parent != null) {
                    entry.removedLinks.AddRange(parent.removedLinks);
                }

                if (owner.IsRemoved(menu, index)) {
                    entry.removedLinks.Add((menu, index));
                }

                result.Add(entry);
                Walk(root, subMenu, entry, seen, result);
            }
        }

        Action Restore(Entry entry) {
            var links = entry.removedLinks;
            return () => {
                foreach (var (menu, index) in links) {
                    ExpressionsOverrides.SetRemoved(owner, menu, index, false);
                }
            };
        }

        MenuSection Section(VRCExpressionsMenu menu) {
            if (!sections.TryGetValue(menu, out var section)) {
                sections[menu] = section = new MenuSection(owner, menu);
            }

            return section;
        }

        internal void Refresh() {
            var entries = Entries();
            string next = string.Join(";", entries.Select(entry => entry.menu.GetInstanceID() + ":" + string.Join("/", entry.steps) + ":" + entry.Removed + ":" + (entry.parent != null)));
            if (next != key) {
                key = next;
                Rebuild(entries);
            }
            foreach (var update in updates) {
                update();
            }
        }

        void Rebuild(List<Entry> entries) {
            Root.Clear();
            updates.Clear();
            var groups = entries.GroupBy(entry => entry.root).ToList();
            var holders = new Dictionary<VRCExpressionsMenu, VisualElement>();
            foreach (var group in groups) {
                var root = group.Key;
                var members = group.ToList();
                var outer = VAPBox.Group("VAP.Menu." + root.GetInstanceID(), "Menu", "VAP Expressions Menu Icon", groups.Count == 1);
                holders[root] = outer.Body;
                if (Lead != null && holders.Count == 1) {
                    outer.Body.Add(Lead);
                }
                outer.Footer().Add(VAPUI.FooterHint());
                updates.Add(() => outer.SetHeader("Menu", VAPUI.Count(members.Count, "Menu", "Menus"), members.Any(member => ExpressionsOverrides.MenuChanged(owner, member.menu))));
                Root.Add(outer.Root);
            }
            foreach (var currentEntry in entries) {
                var entry = currentEntry;
                var menu = currentEntry.menu;
                var box = new VisualElement();
                var foldout = VAPMenuUI.MenuFoldout(box, currentEntry.steps, "VAP.SubMenu." + menu.GetInstanceID(), entries.Count == 1, !currentEntry.Removed);
                foldout.tooltip = menu.name;
                var toggle = foldout.Q<Toggle>();
                var section = Section(menu);
                section.RestoreSection = currentEntry.Removed ? Restore(currentEntry) : null;
                foldout.Add(section.Root);
                foldout.RegisterValueChangedCallback(changeEvent => {
                    if (changeEvent.target == foldout && changeEvent.newValue) {
                        section.Refresh();
                    }
                });
                if (currentEntry.parent != null) {
                    VAPUI.ContextMenu(toggle, context => {
                        if (entry.Removed && !owner.IsRemoved(entry.parent, entry.control)) {
                            context.AppendAction("Restore Sub Menu", _ => Restore(entry)());
                        } else {
                            ExpressionsOverrides.AddRemoveActions(context, owner, entry.parent, entry.control, true);
                        }
                    });
                }
                updates.Add(() => {
                    bool changed = ExpressionsOverrides.MenuChanged(owner, menu);
                    bool parentRemoved = entry.parent != null && owner.IsRemoved(entry.parent, entry.control);
                    VAPMenuUI.SetEdge(toggle, changed, parentRemoved ? VAPMenuUI.RemovedBar : ExpressionsOverrides.Bar, false);
                    if (foldout.value) {
                        section.Refresh();
                    }
                });
                holders[currentEntry.root].Add(box);
            }
        }
    }
}
