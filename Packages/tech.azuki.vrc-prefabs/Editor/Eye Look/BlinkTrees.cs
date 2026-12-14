using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace VAP.Editor {
    internal class BlinkTrees {
        internal readonly List<VAPEyeLook.BlinkTree> Trees;
        internal readonly int Root;
        internal readonly bool Legacy;
        internal List<int> Eases = new List<int>();
        internal List<int> Directs = new List<int>();
        internal const int DirectSide = 1000;

        BlinkTrees(List<VAPEyeLook.BlinkTree> trees, int root, bool legacy) {
            Trees = trees;
            Root = root;
            Legacy = legacy;
        }

        internal bool Eased => Eases.Any(ease => Tree(ease) != null);

        internal int RootOf(int side) {
            if (side == 0) {
                return Root;
            }
            var (list, index) = side >= DirectSide ? (Directs, side - DirectSide) : (Eases, side - 1);
            return index < list.Count ? list[index] : -1;
        }

        internal static bool UsesLegacy(VAPEyeLook eyeLook) {
            var trees = eyeLook.blinkTrees;
            if (trees.Count == 0) {
                return EyeLookBuild.ForceBlinks(eyeLook).Count > 0;
            }
            return Valid(trees, eyeLook.blinkRight) >= 0 && eyeLook.blinkRight != eyeLook.blinkTree;
        }

        internal static BlinkTrees Of(VAPEyeLook eyeLook) {
            var trees = eyeLook.blinkTrees;
            var eases = eyeLook.blinkEases;
            var directs = eyeLook.blinkDirects;
            if (!UsesLegacy(eyeLook)) {
                return new BlinkTrees(trees, Valid(trees, eyeLook.blinkTree), false) { Eases = eases.Select(ease => Valid(trees, ease)).ToList(), Directs = directs.Select(direct => Valid(trees, direct)).ToList() };
            }
            if (trees.Count == 0) {
                return Convert(EyeLookBuild.ForceBlinks(eyeLook));
            }
            var merged = Merge(trees, Valid(trees, eyeLook.blinkTree), Valid(trees, eyeLook.blinkRight));
            merged.Eases = eases.Select(ease => Valid(trees, ease) >= 0 ? Copy(trees, ease, merged.Trees, 0, new HashSet<int>()) : -1).ToList();
            merged.Directs = directs.Select(direct => Valid(trees, direct) >= 0 ? Copy(trees, direct, merged.Trees, 0, new HashSet<int>()) : -1).ToList();
            return merged;
        }

        internal static bool UsesPupilLegacy(VAPEyeLook eyeLook) => eyeLook.pupilTrees.Count == 0 && PupilDilationBuild.Behaviors(eyeLook).Any();

        internal static BlinkTrees OfPupil(VAPEyeLook eyeLook) {
            var trees = eyeLook.pupilTrees;
            if (!UsesPupilLegacy(eyeLook)) {
                return new BlinkTrees(trees, -1, false) {
                    Eases = eyeLook.pupilEases.Select(ease => Valid(trees, ease)).ToList(),
                    Directs = eyeLook.pupilDirects.Select(direct => Valid(trees, direct)).ToList(),
                };
            }
            var result = new BlinkTrees(new List<VAPEyeLook.BlinkTree>(), -1, true);
            foreach (var behavior in PupilDilationBuild.Behaviors(eyeLook)) {
                var tree = new VAPEyeLook.BlinkTree { parameter = behavior.parameter };
                foreach (var threshold in behavior.thresholds.GroupBy(threshold => threshold.value).Select(group => group.First()).OrderBy(threshold => threshold.value)) {
                    var child = new VAPEyeLook.BlinkChild { threshold = threshold.value };
                    float amount = Mathf.Clamp(threshold.dilation, -1f, 1f);
                    SetValue(child, behavior.useLeft ? amount : 0f, behavior.useRight ? amount : 0f);
                    tree.children.Add(child);
                }
                int index = Add(result.Trees, tree);
                (behavior.mode == VAPEyeLook.PupilBehaviorMode.EasedAdditive ? result.Eases : result.Directs).Add(index);
            }
            return result;
        }

        internal bool Uses(int root, bool left) {
            var (shut, open) = Range(root, left);
            return shut > 0f || open > 0f;
        }

        internal (float shut, float open) Range(int root, bool left) {
            float shut = 0f, open = 0f;
            var seen = new HashSet<int>();
            void Visit(int index) {
                var tree = Tree(index);
                if (tree == null || !seen.Add(index)) {
                    return;
                }
                foreach (var child in tree.children) {
                    if (child.tree >= 0) {
                        Visit(child.tree);
                    } else {
                        float value = Mathf.Clamp(Value(child, left), -1f, 1f);
                        shut = Mathf.Max(shut, value);
                        open = Mathf.Max(open, -value);
                    }
                }
            }
            Visit(root);
            return (shut, open);
        }

        internal static BlinkTrees Empty => new BlinkTrees(new List<VAPEyeLook.BlinkTree>(), -1, false);

        static int Valid(List<VAPEyeLook.BlinkTree> trees, int index) => index >= 0 && index < trees.Count ? index : -1;

        internal VAPEyeLook.BlinkTree Tree(int index) => Valid(Trees, index) >= 0 ? Trees[index] : null;

        internal static string Label(VAPEyeLook.BlinkTree tree) => tree.type switch {
            VAPEyeLook.BlinkTreeType.Direct => "Direct",
            VAPEyeLook.BlinkTreeType.Cartesian2D => tree.parameter + " " + tree.parameterY,
            _ => tree.parameter,
        };

        internal static float Value(VAPEyeLook.BlinkChild child, bool left) => left || !child.unlinked ? child.blink : child.blinkRight;

        internal static void SetValue(VAPEyeLook.BlinkChild child, float left, float right) {
            child.blink = left;
            child.blinkRight = right;
            child.unlinked = !Mathf.Approximately(left, right);
        }

        internal static BlinkTrees Convert(List<VAPEyeLook.ForceBlink> forceBlinks) {
            var trees = new List<VAPEyeLook.BlinkTree>();
            if (forceBlinks.All(blink => blink.useLeft && blink.useRight)) {
                return new BlinkTrees(trees, ConvertSide(trees, forceBlinks), true);
            }
            var source = new List<VAPEyeLook.BlinkTree>();
            int left = ConvertSide(source, forceBlinks.Where(blink => blink.useLeft).ToList());
            int right = ConvertSide(source, forceBlinks.Where(blink => blink.useRight).ToList());
            return Merge(source, left, right);
        }

        static BlinkTrees Merge(List<VAPEyeLook.BlinkTree> source, int left, int right) {
            var trees = new List<VAPEyeLook.BlinkTree>();
            int root;
            if (left >= 0 && right >= 0 && Same(source, left, right, new HashSet<int>())) {
                root = Combine(source, left, right, trees);
            } else if (left >= 0 && right >= 0) {
                var both = new VAPEyeLook.BlinkTree { type = VAPEyeLook.BlinkTreeType.Direct };
                both.children.Add(new VAPEyeLook.BlinkChild { tree = Copy(source, left, trees, 1, new HashSet<int>()) });
                both.children.Add(new VAPEyeLook.BlinkChild { tree = Copy(source, right, trees, 2, new HashSet<int>()) });
                root = Add(trees, both);
            } else if (left >= 0) {
                root = Copy(source, left, trees, 1, new HashSet<int>());
            } else {
                root = Copy(source, right, trees, 2, new HashSet<int>());
            }
            return new BlinkTrees(trees, root, true);
        }

        static bool Same(List<VAPEyeLook.BlinkTree> source, int left, int right, HashSet<int> path) {
            if (left == right) {
                return true;
            }
            if (Valid(source, left) < 0 || Valid(source, right) < 0) {
                return false;
            }
            var leftTree = source[left];
            var rightTree = source[right];
            if (leftTree.type != rightTree.type || leftTree.parameter != rightTree.parameter || (leftTree.type == VAPEyeLook.BlinkTreeType.Cartesian2D && leftTree.parameterY != rightTree.parameterY) || leftTree.children.Count != rightTree.children.Count || !path.Add(left)) {
                return false;
            }
            for (int index = 0; index < leftTree.children.Count; index++) {
                var leftChild = leftTree.children[index];
                var rightChild = rightTree.children[index];
                bool place = leftTree.type switch {
                    VAPEyeLook.BlinkTreeType.Simple1D => leftChild.threshold == rightChild.threshold,
                    VAPEyeLook.BlinkTreeType.Cartesian2D => leftChild.position == rightChild.position,
                    _ => true,
                };
                if (!place || leftChild.weight != rightChild.weight || (leftChild.tree >= 0) != (rightChild.tree >= 0) || (leftChild.tree >= 0 && !Same(source, leftChild.tree, rightChild.tree, path))) {
                    path.Remove(left);
                    return false;
                }
            }
            path.Remove(left);
            return true;
        }

        static VAPEyeLook.BlinkTree Shell(VAPEyeLook.BlinkTree tree) => new VAPEyeLook.BlinkTree { type = tree.type, parameter = tree.parameter, parameterY = tree.parameterY };

        static VAPEyeLook.BlinkChild Place(VAPEyeLook.BlinkChild child) => new VAPEyeLook.BlinkChild { threshold = child.threshold, position = child.position, weight = child.weight };

        static int Combine(List<VAPEyeLook.BlinkTree> source, int left, int right, List<VAPEyeLook.BlinkTree> trees) {
            var leftTree = source[left];
            var rightTree = source[right];
            var result = Shell(leftTree);
            int index = Add(trees, result);
            for (int child = 0; child < leftTree.children.Count; child++) {
                var leftChild = leftTree.children[child];
                var rightChild = rightTree.children[child];
                var copy = Place(leftChild);
                if (leftChild.tree >= 0) {
                    copy.tree = leftChild.tree == rightChild.tree ? Copy(source, leftChild.tree, trees, 0, new HashSet<int>()) : Combine(source, leftChild.tree, rightChild.tree, trees);
                } else {
                    SetValue(copy, Value(leftChild, true), Value(rightChild, false));
                }
                result.children.Add(copy);
            }
            return index;
        }

        static int Copy(List<VAPEyeLook.BlinkTree> source, int index, List<VAPEyeLook.BlinkTree> trees, int eye, HashSet<int> path) {
            if (Valid(source, index) < 0 || !path.Add(index)) {
                return -1;
            }
            var tree = source[index];
            var result = Shell(tree);
            int added = Add(trees, result);
            foreach (var child in tree.children) {
                var copy = Place(child);
                if (child.tree >= 0) {
                    copy.tree = Copy(source, child.tree, trees, eye, path);
                } else {
                    float left = Value(child, true), right = Value(child, false);
                    SetValue(copy, eye == 2 ? 0f : left, eye == 1 ? 0f : right);
                }
                result.children.Add(copy);
            }
            path.Remove(index);
            return added;
        }

        static int ConvertSide(List<VAPEyeLook.BlinkTree> trees, List<VAPEyeLook.ForceBlink> entries) {
            var groups = new List<List<VAPEyeLook.ForceBlink>>();
            foreach (var blink in entries) {
                if (blink.mode == VAPEyeLook.ForceBlinkMode.Additive && groups.Count > 0) {
                    groups[groups.Count - 1].Add(blink);
                } else {
                    groups.Add(new List<VAPEyeLook.ForceBlink> { blink });
                }
            }
            int next = -1;
            for (int groupIndex = groups.Count - 1; groupIndex >= 0; groupIndex--) {
                var group = groups[groupIndex];
                int head = Add(trees, Line(group[0], next));
                if (group.Count == 1) {
                    next = head;
                    continue;
                }
                var sum = new VAPEyeLook.BlinkTree { type = VAPEyeLook.BlinkTreeType.Direct };
                sum.children.Add(new VAPEyeLook.BlinkChild { tree = head });
                foreach (var blink in group.Skip(1)) {
                    sum.children.Add(new VAPEyeLook.BlinkChild { tree = Add(trees, Line(blink, -1)) });
                }
                next = Add(trees, sum);
            }
            return next;
        }

        static int Add(List<VAPEyeLook.BlinkTree> trees, VAPEyeLook.BlinkTree tree) {
            trees.Add(tree);
            return trees.Count - 1;
        }

        static VAPEyeLook.BlinkTree Line(VAPEyeLook.ForceBlink blink, int fallback) {
            var tree = new VAPEyeLook.BlinkTree { parameter = blink.parameter };
            foreach (var threshold in blink.thresholds.OrderBy(threshold => threshold.value)) {
                float amount = Mathf.Clamp01(threshold.blink);
                tree.children.Add(amount <= 0f && fallback >= 0
                    ? new VAPEyeLook.BlinkChild { threshold = threshold.value, tree = fallback }
                    : new VAPEyeLook.BlinkChild { threshold = threshold.value, blink = amount });
            }
            return tree;
        }

        internal IEnumerable<string> Parameters() {
            var seen = new HashSet<int>();
            var result = new List<string>();
            void Visit(int index) {
                var tree = Tree(index);
                if (tree == null || !seen.Add(index)) {
                    return;
                }
                if (tree.type == VAPEyeLook.BlinkTreeType.Direct) {
                    result.AddRange(tree.children.Select(child => child.weight));
                } else {
                    result.Add(tree.parameter);
                    if (tree.type == VAPEyeLook.BlinkTreeType.Cartesian2D) {
                        result.Add(tree.parameterY);
                    }
                }
                foreach (var child in tree.children) {
                    Visit(child.tree);
                }
            }
            Visit(Root);
            foreach (int ease in Eases.Concat(Directs)) {
                Visit(ease);
            }
            return result.Where(name => !string.IsNullOrEmpty(name)).Distinct();
        }
    }
}
