#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace VAP.Editor {
    internal class SearchDropdown : AdvancedDropdown {
        readonly string title, empty;
        readonly List<(string group, string[] names)> groups;
        readonly Action<string> onPick;
        readonly Dictionary<int, string> ids = new Dictionary<int, string>();

        internal SearchDropdown(string title, string empty, List<(string group, string[] names)> groups, Action<string> onPick)
            : base(new AdvancedDropdownState()) {
            this.title = title;
            this.empty = empty;
            this.groups = groups;
            this.onPick = onPick;
            minimumSize = new Vector2(320f, 400f);
            typeof(AdvancedDropdown).GetProperty("maximumSize", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(this, new Vector2(4000f, 400f));
        }

        protected override AdvancedDropdownItem BuildRoot() {
            var root = new AdvancedDropdownItem(title);
            int id = 1;
            if (groups.Count == 0) {
                root.AddChild(new AdvancedDropdownItem(empty) { id = id++, enabled = false });
            }

            foreach (var (group, names) in groups) {
                var parent = groups.Count == 1 ? root : new AdvancedDropdownItem(group) { id = id++ };
                if (parent != root) {
                    root.AddChild(parent);
                }

                foreach (var name in names) {
                    var item = new AdvancedDropdownItem(name) { id = id++ };
                    ids[item.id] = name;
                    parent.AddChild(item);
                }
            }
            return root;
        }

        protected override void ItemSelected(AdvancedDropdownItem item) {
            if (ids.TryGetValue(item.id, out var name)) {
                onPick(name);
            }
        }
    }
}
#endif
