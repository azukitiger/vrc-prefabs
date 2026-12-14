#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    internal sealed class BlinkTreePreview : VisualElement {
        const float MinimumHeight = 120f;

        readonly BlinkTreeKind kind;
        readonly BlinkTreeGraph graph;
        readonly Label note;
        VAPEyeLook eyeLook;
        string signature;

        internal BlinkTreePreview(BlinkTreeKind kind) {
            this.kind = kind;
            note = new Label { style = { whiteSpace = WhiteSpace.Normal, opacity = 0.7f, marginBottom = 4f } };
            Add(note);
            graph = new BlinkTreeGraph {
                ReadOnly = true,
                Opened = key => BlinkTreeWindow.Open(eyeLook, key, kind),
                tooltip = "Double-click a node to edit it.",
            };
            graph.style.flexGrow = 0f;
            graph.style.height = Mathf.Max(MinimumHeight, EditorPrefs.GetFloat(kind.HeightKey, 220f));
            Add(graph);
            Add(VAPUI.Resizer(() => graph.resolvedStyle.height, height => {
                height = Mathf.Max(MinimumHeight, height);
                graph.style.height = height;
                EditorPrefs.SetFloat(kind.HeightKey, height);
                graph.Frame();
            }));
            var open = new Button(() => BlinkTreeWindow.Open(eyeLook, null, kind)) { text = "Edit Blend Tree", style = { height = VAPUI.Line, marginTop = 2f, marginLeft = 0f, marginRight = 0f } };
            Add(open);
        }

        internal static int Count(BlinkTrees data) {
            var seen = new HashSet<int>();
            void Visit(int index) {
                var tree = data.Tree(index);
                if (tree == null || !seen.Add(index)) {
                    return;
                }
                foreach (var child in tree.children) {
                    Visit(child.tree);
                }
            }
            Visit(data.Root);
            foreach (int ease in data.Eases.Concat(data.Directs)) {
                Visit(ease);
            }
            return seen.Count;
        }

        internal void Refresh(VAPEyeLook target) {
            eyeLook = target;
            string current = target == null ? "" : EditorJsonUtility.ToJson(target) + PrefabUtility.GetPropertyModifications(target)?.Length;
            if (current == signature) {
                return;
            }
            signature = current;
            if (eyeLook == null) {
                graph.Show(new List<BlinkTreeGraph.GraphBox>());
                return;
            }
            var data = kind.Of(eyeLook);
            note.text = data.Legacy ? "Converted from the old " + kind.Title + " list. The first edit in the editor saves it as blend trees." : "";
            VAPUI.SetVisible(note, data.Legacy);
            graph.Show(BlinkTreeWindow.Boxes(kind, eyeLook, data));
            graph.Frame();
        }
    }
}
#endif
