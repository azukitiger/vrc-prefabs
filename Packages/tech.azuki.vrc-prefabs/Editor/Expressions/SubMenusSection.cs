#if UNITY_EDITOR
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
        const float ChildIndent = 16f, HeaderHeight = 22f;

        class Entry {
            public VRCExpressionsMenu menu;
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
                    steps = at != null ? at.Split('/').ToList() : new List<string> { label },
                };
                result.Add(entry);
                Walk(root, at != null ? entry : null, seen, result);
            }
            return result;
        }

        void Walk(VRCExpressionsMenu menu, Entry parent, HashSet<VRCExpressionsMenu> seen, List<Entry> result) {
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
                Walk(subMenu, entry, seen, result);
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

        internal List<string> SingleSteps() {
            var entries = Entries();
            return entries.Count == 1 ? entries[0].steps : null;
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
            if (entries.Count == 1) {
                var single = Section(entries[0].menu);
                single.RestoreSection = null;
                Root.Add(single.Root);
                updates.Add(single.Refresh);
                return;
            }
            foreach (var currentEntry in entries) {
                var entry = currentEntry;
                var menu = currentEntry.menu;
                var box = VAPUI.Box();
                box.style.marginBottom = 2f;
                string openKey = "VAP.SubMenu." + menu.GetInstanceID();
                var foldout = new Foldout { value = SessionState.GetBool(openKey, false), tooltip = menu.name };
                var toggle = foldout.Q<Toggle>();
                toggle.style.height = HeaderHeight;
                toggle.style.marginLeft = 2f;
                toggle.style.marginTop = toggle.style.marginBottom = 0f;
                var steps = VAPMenuUI.Steps(currentEntry.steps, false);
                steps.SetEnabled(!currentEntry.Removed);
                VAPUI.Grow(steps);
                steps.style.justifyContent = Justify.FlexStart;
                var input = toggle.Q(className: Toggle.inputUssClassName) ?? toggle;
                input.style.flexGrow = 1f;
                input.style.minWidth = 0f;
                input.Add(steps);
                foldout.contentContainer.style.marginLeft = ChildIndent;
                var section = Section(menu);
                section.RestoreSection = currentEntry.Removed ? Restore(currentEntry) : null;
                foldout.Add(section.Root);
                foldout.RegisterValueChangedCallback(changeEvent => {
                    if (changeEvent.target == foldout) {
                        SessionState.SetBool(openKey, changeEvent.newValue);
                        if (changeEvent.newValue) {
                            section.Refresh();
                        }
                    }
                });
                box.Add(foldout);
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
                    VAPMenuUI.SetEdge(box, changed, parentRemoved ? VAPMenuUI.RemovedBar : ExpressionsOverrides.Bar, false);
                    steps.style.unityFontStyleAndWeight = changed ? FontStyle.Bold : StyleKeyword.Null;
                    if (foldout.value) {
                        section.Refresh();
                    }
                });
                Root.Add(box);
            }
        }
    }
}
#endif
