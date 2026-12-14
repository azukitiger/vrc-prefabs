using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    internal class BlinkTreeWindow : EditorWindow {
        [SerializeField] VAPEyeLook eyeLook;
        [SerializeField] string selected;

        BlinkTreeGraph graph;
        Label heading;
        HelpBox notice;
        ToolbarMenu add;
        Button editInPrefab;
        string signature;

        protected virtual BlinkTreeKind Kind => BlinkTreeKind.Blink;

        internal static void Open(VAPEyeLook target, string key = null, BlinkTreeKind kind = null) {
            BlinkTreeWindow window = kind == BlinkTreeKind.Pupil ? GetWindow<PupilTreeWindow>() : GetWindow<BlinkTreeWindow>();
            window.titleContent = new GUIContent(window.Kind.Title, EditorGUIUtility.IconContent("BlendTree Icon").image);
            window.minSize = new Vector2(640f, 320f);
            window.eyeLook = target;
            window.selected = key;
            window.Rebuild();
            window.graph?.FitUntilMoved();
            window.Show();
            window.Focus();
        }

        void OnEnable() {
            Undo.undoRedoPerformed += Rebuild;
            Selection.selectionChanged += FollowSelection;
        }

        void OnDisable() {
            Undo.undoRedoPerformed -= Rebuild;
            Selection.selectionChanged -= FollowSelection;
        }

        void FollowSelection() {
            var picked = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<VAPEyeLook>() : null;
            if (picked == null || picked == eyeLook) {
                return;
            }
            eyeLook = picked;
            selected = null;
            Rebuild();
            graph?.Frame();
        }

        void CreateGUI() {
            var root = rootVisualElement;
            var toolbar = new Toolbar();
            heading = new Label { style = { unityFontStyleAndWeight = FontStyle.Bold, unityTextAlign = TextAnchor.MiddleLeft, marginLeft = 4f, marginRight = 8f } };
            toolbar.Add(heading);
            toolbar.Add(new ToolbarSpacer { style = { flexGrow = 1f } });
            add = new ToolbarMenu { text = "Add", tooltip = Kind.HasEntry ? "Add an Ease or Direct entry, or a tree to an empty Entry." : "Add an Ease or Direct entry." };
            add.menu.AppendAction("Ease", _ => AddEase(), _ => DropdownMenuAction.Status.Normal);
            add.menu.AppendAction("Direct", _ => AddDirect(), _ => DropdownMenuAction.Status.Normal);
            foreach (var (label, type) in Types) {
                add.menu.AppendAction("Entry Tree/" + label, _ => SetRoot(0, type), _ => !Kind.HasEntry || Data.Root >= 0 ? DropdownMenuAction.Status.Hidden : DropdownMenuAction.Status.Normal);
            }
            toolbar.Add(add);
            toolbar.Add(new ToolbarButton(() => graph.Frame()) { text = "Frame All", tooltip = "Fit the whole graph in view (A). F frames the selected node." });
            root.Add(toolbar);
            var bar = VAPUI.Row();
            notice = new HelpBox("", HelpBoxMessageType.Info) { style = { flexGrow = 1f, marginLeft = 4f, marginRight = 4f } };
            bar.Add(notice);
            editInPrefab = new Button(() => VAPPrefabLock.Open(eyeLook)) { text = "Edit in Prefab" };
            bar.Add(editInPrefab);
            root.Add(bar);
            graph = new BlinkTreeGraph {
                Picked = key => selected = key,
                Opened = key => graph.FrameBox(key),
                Populate = PopulateMenu,
                Deleted = Remove,
                Reordered = (tree, from, to) => Edit("Reorder Blink Tree", target => Reorder(Kind.Trees(target)[tree], from, to)),
                Reparented = (tree, child, into) => Edit("Move Blink", target => MoveChild(target, tree, child, into)),
                Rooted = (tree, child, side) => Edit("Move Blink", target => MoveToRoot(target, tree, child, side)),
                Editable = () => !Locked,
                tooltip = "Right-click a node for options. Drag a node up or down to reorder it, scroll to zoom and drag the background to pan.",
            };
            root.Add(graph);
            root.schedule.Execute(() => {
                if (Signature() != signature) {
                    Rebuild();
                }
            }).Every(250);
            Rebuild();
        }

        bool Locked => eyeLook != null && VAPPrefabLock.IsFromPrefab(eyeLook);

        string Signature() => eyeLook == null ? "" : EditorJsonUtility.ToJson(eyeLook) + PrefabUtility.GetPropertyModifications(eyeLook)?.Length;

        BlinkTrees Data => eyeLook != null ? Kind.Of(eyeLook) : BlinkTrees.Empty;

        string Notice(BlinkTrees data, bool locked) {
            if (eyeLook == null) {
                return "Select an object with a VRC Eye Look, or open this from its " + Kind.Title + " section.";
            } else if (locked) {
                return "This VRC Eye Look comes from a prefab, so it can only be edited in the prefab.";
            } else if (data.Legacy) {
                return "Converted from the old " + Kind.Title + " list. The first edit saves it as blend trees.";
            } else if (data.Trees.Any(tree => tree.children.Any(child => !string.IsNullOrEmpty(child.weight)))) {
                return "Some Direct children have a weight parameter. The first edit turns each into a 1D tree on that parameter.";
            }
            return "";
        }

        void Rebuild() {
            if (graph == null) {
                return;
            }
            signature = Signature();
            heading.text = eyeLook != null ? eyeLook.name : "Select a VRC Eye Look";
            var data = Data;
            bool locked = Locked;
            notice.text = Notice(data, locked);
            VAPUI.SetVisible(notice, notice.text.Length > 0);
            VAPUI.SetVisible(editInPrefab, locked);
            VAPUI.SetVisible(add, eyeLook != null && !locked);
            if (eyeLook == null) {
                graph.Show(new List<BlinkTreeGraph.GraphBox>());
            } else {
                graph.Show(Boxes(Kind, eyeLook, data, locked ? null : this));
            }
            if (selected != null && !Exists(data, selected)) {
                selected = null;
            }
            graph.Select(selected);
        }

        static bool Exists(BlinkTrees data, string key) {
            var (kind, tree, child) = Parse(key);
            return kind == 's' || (kind == 't' && data.Tree(tree) != null) || (kind == 'c' && data.Tree(tree) != null && child < data.Tree(tree).children.Count);
        }

        static (char kind, int first, int second) Parse(string key) {
            if (string.IsNullOrEmpty(key)) {
                return (' ', -1, -1);
            }
            var parts = key.Substring(1).Split('.');
            int first = int.TryParse(parts[0], out var parsed) ? parsed : -1;
            int second = parts.Length > 1 && int.TryParse(parts[1], out var parsedSecond) ? parsedSecond : -1;
            return (key[0], first, second);
        }

        static bool Changed(SerializedObject serializedObject, string path) {
            if (serializedObject == null) {
                return false;
            }
            var property = serializedObject.FindProperty(path);
            return property != null && property.prefabOverride;
        }

        static string TreePath(BlinkTreeKind kind, int tree) => kind.TreesField + ".Array.data[" + tree + "]";

        static string ChildPath(BlinkTreeKind kind, int tree, int child) => TreePath(kind, tree) + "." + nameof(VAPEyeLook.BlinkTree.children) + ".Array.data[" + child + "]";

        static string Name(string parameter) => string.IsNullOrEmpty(parameter) ? "(none)" : parameter;

        internal static string TreeTitle(VAPEyeLook.BlinkTree tree) => tree.type switch {
            VAPEyeLook.BlinkTreeType.Direct => "Direct",
            VAPEyeLook.BlinkTreeType.Cartesian2D => "2D Cartesian",
            _ => "1D",
        };

        internal static string TypeText(VAPEyeLook.BlinkTree tree) => tree.type switch {
            VAPEyeLook.BlinkTreeType.Direct => "",
            VAPEyeLook.BlinkTreeType.Cartesian2D => Name(tree.parameter) + ", " + Name(tree.parameterY),
            _ => Name(tree.parameter),
        };

        internal static string RowText(BlinkTreeKind kind, BlinkTrees data, VAPEyeLook.BlinkTree tree, VAPEyeLook.BlinkChild child) {
            switch (tree.type) {
                case VAPEyeLook.BlinkTreeType.Direct:
                    var subtree = data.Tree(child.tree);
                    if (!string.IsNullOrEmpty(child.weight)) {
                        return child.weight;
                    }
                    return subtree != null ? TreeTitle(subtree) : ValueText(kind, child);
                case VAPEyeLook.BlinkTreeType.Cartesian2D:
                    return "(" + Number(child.position.x) + ", " + Number(child.position.y) + ")";
                default:
                    return Number(child.threshold);
            }
        }

        internal static string Number(float value) => value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

        internal static string ValueText(BlinkTreeKind kind, VAPEyeLook.BlinkChild child) =>
            child.unlinked ? kind.ValueName + " L " + Number(child.blink) + "  R " + Number(child.blinkRight) : kind.ValueName + " " + Number(child.blink);

        internal static Color TypeColor(VAPEyeLook.BlinkTreeType type) => type switch {
            VAPEyeLook.BlinkTreeType.Direct => BlinkTreeGraph.DirectColor,
            VAPEyeLook.BlinkTreeType.Cartesian2D => BlinkTreeGraph.TwoDimensionColor,
            _ => BlinkTreeGraph.OneDimensionColor,
        };

        internal static IEnumerable<int> Order(VAPEyeLook.BlinkTree tree) {
            var indices = Enumerable.Range(0, tree.children.Count);
            return tree.type == VAPEyeLook.BlinkTreeType.Simple1D ? indices.OrderBy(index => tree.children[index].threshold) : indices;
        }

        internal static List<BlinkTreeGraph.GraphBox> Boxes(BlinkTreeKind kind, VAPEyeLook target, BlinkTrees data, BlinkTreeWindow editor = null) {
            var serializedObject = target != null && !data.Legacy ? new SerializedObject(target) : null;
            var result = new List<BlinkTreeGraph.GraphBox>();
            if (kind.HasEntry) {
                result.Add(Output(kind, serializedObject, data, editor, 0));
            }
            for (int index = 0; index < data.Eases.Count; index++) {
                result.Add(Output(kind, serializedObject, data, editor, index + 1));
            }
            for (int index = 0; index < data.Directs.Count; index++) {
                result.Add(Output(kind, serializedObject, data, editor, BlinkTrees.DirectSide + index));
            }
            return result;
        }

        static BlinkTreeGraph.GraphBox Output(BlinkTreeKind kind, SerializedObject serializedObject, BlinkTrees data, BlinkTreeWindow editor, int side) {
            int root = data.RootOf(side);
            string title, description, field;
            Color color;
            if (side >= BlinkTrees.DirectSide) {
                (title, description, color) = ("Direct", kind.DirectText, BlinkTreeGraph.AddedColor);
                field = kind.DirectsField + ".Array.data[" + (side - BlinkTrees.DirectSide) + "]";
            } else if (side > 0) {
                (title, description, color) = ("Ease", kind.EaseText, BlinkTreeGraph.EaseColor);
                field = kind.EasesField + ".Array.data[" + (side - 1) + "]";
            } else {
                (title, description, color) = ("Entry", "Blink", BlinkTreeGraph.OutputColor);
                field = kind.EntryField;
            }
            if (root < 0 && editor != null) {
                description = "Right-click to add a tree";
            } else if (root < 0) {
                description = side > 0 ? "Empty" : "Eyelid tracking only";
            }
            var box = new BlinkTreeGraph.GraphBox {
                Key = "s" + side,
                Side = side,
                Title = title,
                Subtitle = description,
                Color = color,
                Changed = Changed(serializedObject, field),
            };
            if (root >= 0) {
                box.Kids.Add(TreeBox(kind, serializedObject, data, editor, root, -1, -1, new HashSet<int>()));
                box.KidRows.Add(-1);
            }
            return box;
        }

        static BlinkTreeGraph.GraphBox TreeBox(BlinkTreeKind kind, SerializedObject serializedObject, BlinkTrees data, BlinkTreeWindow editor, int index, int parentTree, int parentChild, HashSet<int> path) {
            var tree = data.Tree(index);
            var box = new BlinkTreeGraph.GraphBox {
                Key = "t" + index,
                Tree = index,
                ParentTree = parentTree,
                ParentChild = parentChild,
                Title = TreeTitle(tree),
                Subtitle = TypeText(tree),
                Color = TypeColor(tree.type),
                Changed = Changed(serializedObject, TreePath(kind, index)),
            };
            if (!path.Add(index)) {
                box.Subtitle = "Loops back to itself";
                return box;
            }
            if (editor != null) {
                box.TitleField = () => editor.AddButton(index);
            }
            if (editor != null && tree.type != VAPEyeLook.BlinkTreeType.Direct) {
                bool plane = tree.type == VAPEyeLook.BlinkTreeType.Cartesian2D;
                box.Fields.Add(() => FieldLabel(plane ? "Parameters" : "Parameter", 0f));
                box.Fields.Add(() => editor.ParameterField(index, false, tree.parameter, plane ? "X" : null));
                if (plane) {
                    box.Fields.Add(() => editor.ParameterField(index, true, tree.parameterY, "Y"));
                }
                if (tree.children.Count > 0) {
                    box.Fields.Add(() => FieldLabel(plane ? "Positions" : "Thresholds", 0f));
                }
            }
            foreach (int child in Order(tree)) {
                var item = tree.children[child];
                box.Rows.Add(RowText(kind, data, tree, item));
                if (editor != null && tree.type != VAPEyeLook.BlinkTreeType.Direct) {
                    box.RowFields.Add(() => editor.PlaceField(tree.type, index, child, item));
                }
                var kid = data.Tree(item.tree) != null ? TreeBox(kind, serializedObject, data, editor, item.tree, index, child, path) : new BlinkTreeGraph.GraphBox {
                    Key = "c" + index + "." + child,
                    ParentTree = index,
                    ParentChild = child,
                    Title = editor != null ? kind.ValueName : ValueText(kind, item),
                    Color = BlinkTreeGraph.BlinkColor,
                    Changed = Changed(serializedObject, ChildPath(kind, index, child)),
                };
                if (editor != null && kid.Tree < 0) {
                    VisualElement[] parts = null;
                    Func<VisualElement[]> make = () => parts = parts ?? editor.ValueFields(index, child, item);
                    kid.TitleField = () => make()[0];
                    kid.Fields.Add(() => make()[1]);
                    kid.Fields.Add(() => make()[2]);
                }
                box.Kids.Add(kid);
                box.KidRows.Add(box.Rows.Count - 1);
            }
            path.Remove(index);
            return box;
        }

        void Edit(string label, Action<VAPEyeLook> change, bool redraw = true) {
            if (eyeLook == null || Locked) {
                return;
            }
            Undo.RecordObject(eyeLook, label);
            Kind.Materialize(eyeLook);
            Kind.ClearLegacy(eyeLook);
            MoveWeights(eyeLook);
            change(eyeLook);
            Compact(eyeLook);
            PrefabUtility.RecordPrefabInstancePropertyModifications(eyeLook);
            EditorUtility.SetDirty(eyeLook);
            if (redraw) {
                Rebuild();
            } else {
                signature = Signature();
            }
        }

        void MoveWeights(VAPEyeLook target) {
            foreach (var tree in Kind.Trees(target).ToList()) {
                foreach (var child in tree.children.Where(child => !string.IsNullOrEmpty(child.weight))) {
                    if (tree.type == VAPEyeLook.BlinkTreeType.Direct) {
                        Kind.Trees(target).Add(new VAPEyeLook.BlinkTree {
                            parameter = child.weight,
                            children = new List<VAPEyeLook.BlinkChild> {
                                new VAPEyeLook.BlinkChild { threshold = 0f },
                                new VAPEyeLook.BlinkChild { threshold = 1f, blink = child.blink, tree = child.tree },
                            },
                        });
                        child.tree = Kind.Trees(target).Count - 1;
                    }
                    child.weight = "";
                }
            }
        }

        void Compact(VAPEyeLook target) {
            var trees = Kind.Trees(target);
            var map = new Dictionary<int, int>();
            var kept = new List<VAPEyeLook.BlinkTree>();
            void Visit(int index) {
                if (index < 0 || index >= trees.Count || map.ContainsKey(index)) {
                    return;
                }
                map[index] = kept.Count;
                kept.Add(trees[index]);
                foreach (var child in trees[index].children) {
                    Visit(child.tree);
                }
            }
            foreach (int root in Kind.Roots(target)) {
                Visit(root);
            }
            if (kept.Count == trees.Count && map.All(pair => pair.Key == pair.Value)) {
                return;
            }
            foreach (var tree in kept) {
                foreach (var child in tree.children) {
                    child.tree = map.TryGetValue(child.tree, out var moved) ? moved : -1;
                }
            }
            Kind.Remap(target, index => map.TryGetValue(index, out var moved) ? moved : -1);
            Kind.SetTrees(target, kept);
        }

        static void Reorder(VAPEyeLook.BlinkTree tree, int from, int to) {
            if (tree.type != VAPEyeLook.BlinkTreeType.Simple1D) {
                Move(tree.children, from, to);
                return;
            }
            var order = Order(tree).ToList();
            var values = order.Select(index => tree.children[index].threshold).ToList();
            Move(order, order.IndexOf(from), order.IndexOf(to));
            for (int index = 0; index < order.Count; index++) {
                tree.children[order[index]].threshold = values[index];
            }
        }

        static void Move<T>(List<T> list, int from, int to) {
            if (from < 0 || to < 0 || from >= list.Count || to >= list.Count || from == to) {
                return;
            }
            var item = list[from];
            list.RemoveAt(from);
            list.Insert(to, item);
        }

        int NewTree(VAPEyeLook target, VAPEyeLook.BlinkTreeType type, float blink, VAPEyeLook.BlinkChild from = null) {
            var tree = new VAPEyeLook.BlinkTree { type = type };
            switch (type) {
                case VAPEyeLook.BlinkTreeType.Direct:
                    tree.children.Add(new VAPEyeLook.BlinkChild { blink = blink });
                    break;
                case VAPEyeLook.BlinkTreeType.Cartesian2D:
                    tree.children.Add(new VAPEyeLook.BlinkChild { position = new Vector2(0f, 0f), blink = blink, blinkRight = from != null ? from.blinkRight : blink, unlinked = from != null && from.unlinked });
                    tree.children.Add(new VAPEyeLook.BlinkChild { position = new Vector2(1f, 0f), blink = blink, blinkRight = from != null ? from.blinkRight : blink, unlinked = from != null && from.unlinked });
                    tree.children.Add(new VAPEyeLook.BlinkChild { position = new Vector2(0f, 1f), blink = blink, blinkRight = from != null ? from.blinkRight : blink, unlinked = from != null && from.unlinked });
                    break;
                default:
                    tree.children.Add(new VAPEyeLook.BlinkChild { threshold = 0f, blink = blink, blinkRight = from != null ? from.blinkRight : blink, unlinked = from != null && from.unlinked });
                    tree.children.Add(new VAPEyeLook.BlinkChild { threshold = 1f, blink = blink, blinkRight = from != null ? from.blinkRight : blink, unlinked = from != null && from.unlinked });
                    break;
            }
            Kind.Trees(target).Add(tree);
            return Kind.Trees(target).Count - 1;
        }

        void AddChild(VAPEyeLook target, int index, VAPEyeLook.BlinkTreeType? type) {
            var child = new VAPEyeLook.BlinkChild();
            if (type.HasValue) {
                child.tree = NewTree(target, type.Value, 0f);
            }
            Append(Kind.Trees(target)[index], child);
        }

        static void Append(VAPEyeLook.BlinkTree tree, VAPEyeLook.BlinkChild child) {
            if (tree.type == VAPEyeLook.BlinkTreeType.Simple1D) {
                child.threshold = tree.children.Count == 0 ? 0f : Mathf.Floor(tree.children.Max(item => item.threshold)) + 1f;
            } else if (tree.type == VAPEyeLook.BlinkTreeType.Cartesian2D) {
                child.position = tree.children.Count == 0 ? Vector2.zero : new Vector2(Mathf.Floor(tree.children.Max(item => item.position.x)) + 1f, 0f);
            }
            tree.children.Add(child);
        }

        bool Contains(VAPEyeLook target, int root, int index) {
            var seen = new HashSet<int>();
            bool Visit(int current) {
                if (current < 0 || current >= Kind.Trees(target).Count || !seen.Add(current)) {
                    return false;
                }
                return current == index || Kind.Trees(target)[current].children.Any(child => Visit(child.tree));
            }
            return Visit(root);
        }

        void MoveChild(VAPEyeLook target, int tree, int child, int into) {
            var item = Kind.Trees(target)[tree].children[child];
            if (item.tree >= 0 && Contains(target, item.tree, into)) {
                return;
            }
            Kind.Trees(target)[tree].children.RemoveAt(child);
            Append(Kind.Trees(target)[into], item);
        }

        void MoveToRoot(VAPEyeLook target, int tree, int child, int side) {
            var item = Kind.Trees(target)[tree].children[child];
            int root = item.tree;
            if (root < 0) {
                root = NewTree(target, VAPEyeLook.BlinkTreeType.Direct, item.blink, item);
            }
            Kind.Trees(target)[tree].children.RemoveAt(child);
            SetRootIndex(target, side, root);
        }

        void SetRootIndex(VAPEyeLook target, int side, int root) {
            if (side == 0) {
                Kind.SetEntry(target, root);
                return;
            }
            var (list, index) = Entries(target, side);
            if (index < list.Count) {
                list[index] = root;
            }
        }

        (List<int> list, int index) Entries(VAPEyeLook target, int side) =>
            side >= BlinkTrees.DirectSide ? (Kind.Directs(target), side - BlinkTrees.DirectSide) : (Kind.Eases(target), side - 1);

        void SetRoot(int side, VAPEyeLook.BlinkTreeType? type) => Edit(type.HasValue ? "Create Blink Tree" : "Remove Blink Tree", target => SetRootIndex(target, side, type.HasValue ? NewTree(target, type.Value, 0f) : -1));

        void AddEase() => Edit("Add Ease", target => Kind.Eases(target).Add(-1));

        void AddDirect() => Edit("Add Direct", target => Kind.Directs(target).Add(-1));

        void RemoveEntry(int side) => Edit(side >= BlinkTrees.DirectSide ? "Remove Direct" : "Remove Ease", target => {
            var (list, index) = Entries(target, side);
            if (index < list.Count) {
                list.RemoveAt(index);
            }
        });

        static readonly (string label, VAPEyeLook.BlinkTreeType type)[] Types = {
            ("1D", VAPEyeLook.BlinkTreeType.Simple1D),
            ("2D Cartesian", VAPEyeLook.BlinkTreeType.Cartesian2D),
            ("Direct", VAPEyeLook.BlinkTreeType.Direct),
        };

        void PopulateMenu(BlinkTreeGraph.GraphBox box, DropdownMenu menu) {
            var status = Locked || eyeLook == null ? DropdownMenuAction.Status.Disabled : DropdownMenuAction.Status.Normal;
            if (box == null) {
                menu.AppendAction("Add Ease", _ => AddEase(), status);
                menu.AppendAction("Add Direct", _ => AddDirect(), status);
                menu.AppendAction("Frame All", _ => graph.Frame());
                return;
            }
            if (box.Side >= 0) {
                int root = Data.RootOf(box.Side);
                foreach (var (label, type) in Types) {
                    menu.AppendAction("Create Tree/" + label, _ => SetRoot(box.Side, type), root >= 0 ? DropdownMenuAction.Status.Disabled : status);
                }
                menu.AppendAction("Remove Tree", _ => SetRoot(box.Side, null), root >= 0 ? status : DropdownMenuAction.Status.Disabled);
                menu.AppendSeparator();
                menu.AppendAction("Add Ease", _ => AddEase(), status);
                menu.AppendAction("Add Direct", _ => AddDirect(), status);
                if (box.Side > 0) {
                    menu.AppendAction(box.Side >= BlinkTrees.DirectSide ? "Remove Direct" : "Remove Ease", _ => RemoveEntry(box.Side), status);
                }
                return;
            }
            if (box.Tree >= 0) {
                int index = box.Tree;
                var tree = Data.Tree(index);
                string add = "Add " + ChildWord(tree.type) + "/";
                menu.AppendAction(add + "Value", _ => Edit("Add Blink", target => AddChild(target, index, null)), status);
                foreach (var (label, type) in Types) {
                    menu.AppendAction(add + label, _ => Edit("Add Blink Tree", target => AddChild(target, index, type)), status);
                }
                foreach (var (label, type) in Types) {
                    menu.AppendAction("Change To/" + label, _ => Edit("Change Blend Type", target => ChangeType(Kind.Trees(target)[index], type)), tree.type == type ? DropdownMenuAction.Status.Checked | DropdownMenuAction.Status.Disabled : status);
                }
                if (box.ParentTree >= 0) {
                    int parent = box.ParentTree, child = box.ParentChild;
                    menu.AppendAction("Change To/Value", _ => Edit("Replace With Blink", target => Kind.Trees(target)[parent].children[child].tree = -1), status);
                }
            } else if (box.ParentTree >= 0) {
                int parent = box.ParentTree, child = box.ParentChild;
                foreach (var (label, type) in Types) {
                    menu.AppendAction("Change To/" + label, _ => Edit("Expand Into Blink Tree", target => {
                        var item = Kind.Trees(target)[parent].children[child];
                        item.tree = NewTree(target, type, item.blink, item);
                    }), status);
                }
                menu.AppendAction("Change To/Value", null, DropdownMenuAction.Status.Checked | DropdownMenuAction.Status.Disabled);
            }
            foreach (var (label, type) in Types) {
                menu.AppendAction("Insert Tree/" + label, _ => Edit("Insert Blink Tree", target => Insert(target, box, type)), status);
            }
            menu.AppendSeparator();
            menu.AppendAction("Remove", _ => Remove(box), status);
        }

        void Insert(VAPEyeLook target, BlinkTreeGraph.GraphBox box, VAPEyeLook.BlinkTreeType type) {
            var wrapper = new VAPEyeLook.BlinkTree { type = type };
            if (box.ParentTree >= 0) {
                var item = Kind.Trees(target)[box.ParentTree].children[box.ParentChild];
                wrapper.children.Add(new VAPEyeLook.BlinkChild { blink = item.blink, blinkRight = item.blinkRight, unlinked = item.unlinked, tree = item.tree });
                Kind.Trees(target).Add(wrapper);
                item.tree = Kind.Trees(target).Count - 1;
                return;
            }
            if (box.Tree < 0) {
                return;
            }
            wrapper.children.Add(new VAPEyeLook.BlinkChild { tree = box.Tree });
            Kind.Trees(target).Add(wrapper);
            int added = Kind.Trees(target).Count - 1;
            Kind.Remap(target, root => root == box.Tree ? added : root);
        }

        VisualElement AddButton(int index) {
            var tree = Data.Tree(index);
            string tooltip = tree == null ? "Add " : "Add " + ChildWord(tree.type);
            Button button = null;
            button = VAPUI.IconButton(EditorGUIUtility.IconContent("Toolbar Plus").image, tooltip, () => {
                var menu = new GenericMenu();
                menu.AddItem(new GUIContent("Value"), false, () => Edit("Add Blink", target => AddChild(target, index, null)));
                foreach (var (label, type) in Types) {
                    menu.AddItem(new GUIContent(label), false, () => Edit("Add Blink Tree", target => AddChild(target, index, type)));
                }
                menu.DropDown(button.worldBound);
            });
            button.style.height = 16f;
            return button;
        }

        static string ChildWord(VAPEyeLook.BlinkTreeType type) => type switch {
            VAPEyeLook.BlinkTreeType.Simple1D => "Threshold",
            VAPEyeLook.BlinkTreeType.Cartesian2D => "Position",
            _ => "Child",
        };

        static Vector2 DefaultPosition(int index) => index switch {
            0 => Vector2.zero,
            1 => Vector2.right,
            2 => Vector2.up,
            _ => new Vector2(index - 2, index - 2),
        };

        void Remove(BlinkTreeGraph.GraphBox box) {
            if (box == null || Locked) {
                return;
            }
            if (box.Side > 0) {
                RemoveEntry(box.Side);
            } else if (box.Side == 0 && Kind.HasEntry) {
                SetRoot(0, null);
            } else if (box.ParentTree >= 0) {
                int parent = box.ParentTree, child = box.ParentChild;
                Edit(box.Tree >= 0 ? "Remove Blink Tree" : "Remove Blink", target => Kind.Trees(target)[parent].children.RemoveAt(child));
            } else if (box.Tree >= 0) {
                int index = box.Tree;
                Edit("Remove Blink Tree", target => {
                    Kind.Remap(target, root => root == index ? -1 : root);
                });
            }
        }

        static void ChangeType(VAPEyeLook.BlinkTree tree, VAPEyeLook.BlinkTreeType type) {
            tree.type = type;
            var children = tree.children;
            if (type == VAPEyeLook.BlinkTreeType.Simple1D && children.Select(child => child.threshold).Distinct().Count() < children.Count) {
                for (int index = 0; index < children.Count; index++) {
                    children[index].threshold = index;
                }
            } else if (type == VAPEyeLook.BlinkTreeType.Cartesian2D && children.Select(child => child.position).Distinct().Count() < children.Count) {
                for (int index = 0; index < children.Count; index++) {
                    children[index].position = DefaultPosition(index);
                }
            }
        }

        VisualElement ParameterField(int index, bool vertical, string value, string axis) {
            Action<string> set = picked => Edit("Set " + Kind.ValueName + " Parameter", target => {
                if (vertical) {
                    Kind.Trees(target)[index].parameterY = picked;
                } else {
                    Kind.Trees(target)[index].parameter = picked;
                }
            });
            var field = new TextField { value = value, isDelayed = true, tooltip = axis == null ? "Parameter" : "Parameter " + axis };
            field.RegisterValueChangedCallback(change => set(change.newValue));
            VAPUI.Grow(field);
            field.style.minWidth = 0f;
            var search = VAPUI.SearchButton("Pick a parameter from the avatar", "Parameter", "No parameters on this avatar",
                () => VAPEyeLookEditor.AvatarParameters(eyeLook != null ? VAPAvatar.Descriptor(eyeLook) : null), set);
            return axis == null ? VAPUI.Row(field, search) : VAPUI.Row(FieldLabel(axis, 14f), field, search);
        }

        VisualElement PlaceField(VAPEyeLook.BlinkTreeType type, int index, int child, VAPEyeLook.BlinkChild item) {
            if (type == VAPEyeLook.BlinkTreeType.Cartesian2D) {
                var horizontal = new FloatField { value = item.position.x, isDelayed = true, tooltip = "X position" };
                horizontal.RegisterValueChangedCallback(change => Edit("Set Position", target => Kind.Trees(target)[index].children[child].position.x = change.newValue));
                var vertical = new FloatField { value = item.position.y, isDelayed = true, tooltip = "Y position" };
                vertical.RegisterValueChangedCallback(change => Edit("Set Position", target => Kind.Trees(target)[index].children[child].position.y = change.newValue));
                return VAPUI.Row(FieldLabel("X", 14f), VAPUI.Grow(horizontal), FieldLabel("Y", 14f), VAPUI.Grow(vertical));
            }
            var threshold = new FloatField { value = item.threshold, isDelayed = true, tooltip = "Threshold" };
            threshold.RegisterValueChangedCallback(change => Edit("Set Threshold", target => Kind.Trees(target)[index].children[child].threshold = change.newValue));
            var spacer = new FloatField { pickingMode = PickingMode.Ignore, focusable = false, style = { visibility = Visibility.Hidden } };
            return VAPUI.Row(FieldLabel("", 14f), VAPUI.Grow(spacer), FieldLabel("", 14f), VAPUI.Grow(threshold));
        }

        static Label FieldLabel(string text, float width) {
            var label = new Label(text) { pickingMode = PickingMode.Ignore, style = { fontSize = 11f, unityTextAlign = TextAnchor.MiddleLeft, marginLeft = 2f, opacity = 0.85f } };
            if (width > 0f) {
                label.style.width = width;
                label.style.flexShrink = 0f;
            }
            return label;
        }

        VisualElement[] ValueFields(int index, int child, VAPEyeLook.BlinkChild item) {
            bool linked = !item.unlinked;
            var left = new Slider(-1f, 1f) { value = item.blink, showInputField = true, tooltip = Kind.LeftTip };
            var right = new Slider(-1f, 1f) { value = BlinkTrees.Value(item, false), showInputField = true, tooltip = Kind.RightTip };
            Button link = null;
            link = VAPUI.LinkButton(() => Edit(linked ? "Unlink " + Kind.ValueName : "Link " + Kind.ValueName, target => {
                var entry = Kind.Trees(target)[index].children[child];
                entry.unlinked = linked;
                entry.blinkRight = entry.blink;
            }));
            link.style.height = 16f;
            VAPUI.SetLink(link, linked, linked ? "Left and Right are linked. Click to set them apart." : "Left and Right are set apart. Click to link them.");
            void Set(bool isLeft, float value) {
                value = Mathf.Clamp(value, -1f, 1f);
                if (linked) {
                    (isLeft ? right : left).SetValueWithoutNotify(value);
                }
                Edit("Set " + Kind.ValueName, target => {
                    var entry = Kind.Trees(target)[index].children[child];
                    if (linked || isLeft) {
                        entry.blink = value;
                    }
                    if (linked || !isLeft) {
                        entry.blinkRight = value;
                    }
                }, false);
            }
            left.RegisterValueChangedCallback(change => Set(true, change.newValue));
            right.RegisterValueChangedCallback(change => Set(false, change.newValue));
            foreach (var slider in new[] { left, right }) {
                slider.RegisterCallback<FocusOutEvent>(_ => rootVisualElement.schedule.Execute(Rebuild));
            }
            return new[] { link, VAPUI.Row(FieldLabel("Left", 34f), VAPUI.Grow(left)), VAPUI.Row(FieldLabel("Right", 34f), VAPUI.Grow(right)) };
        }
    }
}
