#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace VAP.Editor {
    internal static class TrackingKeyGroups {
        internal static readonly string[] Keys = Enumerable.Range(0, (int)VRCAvatarDescriptor.FaceTrackingKey.Max)
            .Select(index => ((VRCAvatarDescriptor.FaceTrackingKey)index).ToString()).ToArray();

        static readonly (string group, string[] keys)[] CustomGroups =
        {
            ("MouthRight", new[] { "MouthUpperRight", "MouthLowerRight" }),
            ("MouthLeft", new[] { "MouthUpperLeft", "MouthLowerLeft" }),
        };

        static Dictionary<string, int[]> members;
        static List<(string path, string name, bool group)> menu;

        static string[] Words(string name) => Regex.Split(name, "(?<!^)(?=[A-Z])");

        internal static int[] Resolve(string name) {
            Build();
            return !string.IsNullOrEmpty(name) && members.TryGetValue(name, out var keys) ? keys : null;
        }

        static void Build() {
            if (members != null) {
                return;
            }

            members = new Dictionary<string, int[]>();
            for (int index = 0; index < Keys.Length; index++) {
                members[Keys[index]] = new[] { index };
            }

            var groups = new Dictionary<string, List<int>>();
            void Add(string group, int key) {
                if (!groups.TryGetValue(group, out var list)) {
                    groups[group] = list = new List<int>();
                }

                list.Add(key);
            }
            for (int index = 0; index < Keys.Length; index++) {
                var names = Words(Keys[index]);
                int count = names.Length;
                for (int keyIndex = 2; keyIndex < count; keyIndex++)                     // LipFunnel, LipFunnelUpper
{
                    Add(string.Concat(names.Take(keyIndex)), index);
                }

                string side = names[count - 1];
                if (side == "Left" || side == "Right") {
                    for (int keyIndex = 2; keyIndex < count - 1; keyIndex++)             // LipFunnelLeft
{
                        Add(string.Concat(names.Take(keyIndex)) + side, index);
                    }
                }
            }

            var seen = new HashSet<string>();
            foreach (var pair in groups.OrderByDescending(entry => entry.Key.Length)) {
                if (pair.Value.Count < 2 || members.ContainsKey(pair.Key)) {
                    continue;
                }

                bool sideOnly = pair.Value.Any(index => Keys[index] == pair.Key + "Left" || Keys[index] == pair.Key + "Right");
                bool longer = pair.Value.Any(index => Keys[index] != pair.Key + "Left" && Keys[index] != pair.Key + "Right");
                if (sideOnly && longer) {
                    continue;
                }

                if (!seen.Add(string.Join(",", pair.Value))) {
                    continue;
                }

                members[pair.Key] = pair.Value.ToArray();
            }

            foreach (var (customName, customKeys) in CustomGroups) {
                var indices = customKeys.Select(key => Array.IndexOf(Keys, key)).Where(index => index >= 0).ToArray();
                if (indices.Length > 1 && !members.ContainsKey(customName)) {
                    members[customName] = indices;
                }
            }

            var items = members.Select(pair => (name: pair.Key, keys: pair.Value, group: pair.Value.Length > 1)).ToList();
            var bucketSize = items.GroupBy(item => Bucket(item.name)).ToDictionary(group => group.Key, group => group.Count());
            string Folder(string name) {
                var names = Words(name);
                return bucketSize[Bucket(name)] > 1 ? names[0] + "/" + Bucket(name) : names[0];
            }
            var folderStart = new Dictionary<string, int>();
            foreach (var item in items) {
                string folder = Folder(item.name);
                folderStart[folder] = Math.Min(folderStart.TryGetValue(folder, out int step) ? step : int.MaxValue, item.keys.Min());
            }
            menu = items
                .OrderBy(item => folderStart[Folder(item.name)])
                .ThenBy(item => item.group ? 0 : 1)
                .ThenBy(item => item.group ? -item.keys.Length : 0)
                .ThenBy(item => item.keys.Min())
                .Select(item => (Folder(item.name) + "/" + (item.group ? $"{item.name}  ({item.keys.Length} keys)" : item.name), item.name, item.group))
                .ToList();
        }

        static string Bucket(string name) {
            foreach (var (customName, customKeys) in CustomGroups) {
                if (name == customName || customKeys.Contains(name)) {
                    return customName;
                }
            }

            return string.Concat(Words(name).Take(2));
        }

        internal static void ShowMenu(Rect rect, string current, Action<string> onPick) {
            Build();
            new Dropdown(onPick).Show(rect);
        }

        class Dropdown : AdvancedDropdown {
            readonly Action<string> onPick;
            readonly Dictionary<int, string> names = new Dictionary<int, string>();

            public Dropdown(Action<string> onPick) : base(new AdvancedDropdownState()) {
                this.onPick = onPick;
                minimumSize = new Vector2(280f, 360f);
            }

            protected override AdvancedDropdownItem BuildRoot() {
                var root = new AdvancedDropdownItem("Tracking Key");
                var folders = new Dictionary<string, AdvancedDropdownItem>();
                int id = 1;
                foreach (var (path, name, group) in menu) {
                    var parts = path.Split('/');
                    var parent = root;
                    string folderPath = "";
                    for (int index = 0; index < parts.Length - 1; index++) {
                        folderPath += "/" + parts[index];
                        if (!folders.TryGetValue(folderPath, out var folder)) {
                            folder = new AdvancedDropdownItem(parts[index]) { id = id++ };
                            parent.AddChild(folder);
                            folders[folderPath] = folder;
                        }
                        parent = folder;
                    }
                    var item = new AdvancedDropdownItem(parts[parts.Length - 1]) { id = id++ };
                    names[item.id] = name;
                    parent.AddChild(item);
                }
                return root;
            }

            protected override void ItemSelected(AdvancedDropdownItem item) {
                if (names.TryGetValue(item.id, out var name)) {
                    onPick(name);
                }
            }
        }
    }
}
#endif
