using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace VAP.Editor {
    internal class BlinkTrees {
        internal readonly List<VAPEyeLook.BlinkTree> Trees;
        internal readonly bool Legacy;
        internal int Root = -1;
        internal int RightRoot = -1;
        internal List<int> Eases = new List<int>();
        internal List<int> RightEases = new List<int>();
        internal List<int> Directs = new List<int>();
        internal List<int> RightDirects = new List<int>();
        internal const int DirectSide = 1000;
        internal const int RightSide = 10000;

        BlinkTrees(List<VAPEyeLook.BlinkTree> trees, bool legacy) {
            Trees = trees;
            Legacy = legacy;
        }

        internal static int Slot(int side) => side % RightSide;

        internal static bool IsRight(int side) => side >= RightSide;

        internal int EntryOf(bool left) => left ? Root : RightRoot;

        internal List<int> EasesOf(bool left) => left ? Eases : RightEases;

        internal List<int> DirectsOf(bool left) => left ? Directs : RightDirects;

        internal bool EasedOn(bool left) => EasesOf(left).Any(ease => Tree(ease) != null);

        internal IEnumerable<int> AllRoots => new[] { Root }.Concat(Eases).Concat(Directs).Concat(new[] { RightRoot }).Concat(RightEases).Concat(RightDirects);

        internal int RootOf(int side) {
            bool left = !IsRight(side);
            int slot = Slot(side);
            if (slot == 0) {
                return EntryOf(left);
            }
            var (list, index) = slot >= DirectSide ? (DirectsOf(left), slot - DirectSide) : (EasesOf(left), slot - 1);
            return index < list.Count ? list[index] : -1;
        }

        internal static bool UsesLegacy(VAPEyeLook eyeLook) => eyeLook.blinkTrees.Count == 0 && EyeLookBuild.ForceBlinks(eyeLook).Count > 0;

        internal static BlinkTrees Of(VAPEyeLook eyeLook) {
            var trees = eyeLook.blinkTrees;
            if (!UsesLegacy(eyeLook)) {
                return new BlinkTrees(trees, false) {
                    Root = Valid(trees, eyeLook.blinkEntryLeft),
                    RightRoot = Valid(trees, eyeLook.blinkEntryRight),
                    Eases = eyeLook.blinkEasesLeft.Select(ease => Valid(trees, ease)).ToList(),
                    RightEases = eyeLook.blinkEasesRight.Select(ease => Valid(trees, ease)).ToList(),
                    Directs = eyeLook.blinkDirectsLeft.Select(direct => Valid(trees, direct)).ToList(),
                    RightDirects = eyeLook.blinkDirectsRight.Select(direct => Valid(trees, direct)).ToList(),
                };
            }
            var forceBlinks = EyeLookBuild.ForceBlinks(eyeLook);
            var result = new BlinkTrees(new List<VAPEyeLook.BlinkTree>(), true);
            result.Root = ConvertSide(result.Trees, forceBlinks.Where(blink => blink.useLeft).ToList());
            result.RightRoot = ConvertSide(result.Trees, forceBlinks.Where(blink => blink.useRight).ToList());
            return result;
        }

        internal static bool UsesPupilLegacy(VAPEyeLook eyeLook) => eyeLook.pupilTrees.Count == 0 && PupilDilationBuild.Behaviors(eyeLook).Any();

        internal static BlinkTrees OfPupil(VAPEyeLook eyeLook) {
            var trees = eyeLook.pupilTrees;
            if (!UsesPupilLegacy(eyeLook)) {
                return new BlinkTrees(trees, false) {
                    Root = Valid(trees, eyeLook.pupilEntryLeft),
                    RightRoot = Valid(trees, eyeLook.pupilEntryRight),
                    Eases = eyeLook.pupilEasesLeft.Select(ease => Valid(trees, ease)).ToList(),
                    RightEases = eyeLook.pupilEasesRight.Select(ease => Valid(trees, ease)).ToList(),
                    Directs = eyeLook.pupilDirectsLeft.Select(direct => Valid(trees, direct)).ToList(),
                    RightDirects = eyeLook.pupilDirectsRight.Select(direct => Valid(trees, direct)).ToList(),
                };
            }
            var result = new BlinkTrees(new List<VAPEyeLook.BlinkTree>(), true);
            foreach (bool left in new[] { true, false }) {
                foreach (var behavior in PupilDilationBuild.Behaviors(eyeLook)) {
                    bool used = left ? behavior.useLeft : behavior.useRight;
                    var tree = new VAPEyeLook.BlinkTree { parameter = behavior.parameter };
                    foreach (var threshold in behavior.thresholds.GroupBy(threshold => threshold.value).Select(group => group.First()).OrderBy(threshold => threshold.value)) {
                        tree.children.Add(new VAPEyeLook.BlinkChild { threshold = threshold.value, blink = used ? Mathf.Clamp(threshold.dilation, -1f, 1f) : 0f });
                    }
                    int index = Add(result.Trees, tree);
                    bool eased = behavior.mode == VAPEyeLook.PupilBehaviorMode.EasedAdditive;
                    (eased ? result.EasesOf(left) : result.DirectsOf(left)).Add(index);
                }
            }
            return result;
        }

        internal bool Uses(int root) {
            var (shut, open) = Range(root);
            return shut > 0f || open > 0f;
        }

        internal (float shut, float open) Range(int root) {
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
                        float value = Mathf.Clamp(child.blink, -1f, 1f);
                        shut = Mathf.Max(shut, value);
                        open = Mathf.Max(open, -value);
                    }
                }
            }
            Visit(root);
            return (shut, open);
        }

        internal static BlinkTrees Empty => new BlinkTrees(new List<VAPEyeLook.BlinkTree>(), false);

        static int Valid(List<VAPEyeLook.BlinkTree> trees, int index) => index >= 0 && index < trees.Count ? index : -1;

        internal VAPEyeLook.BlinkTree Tree(int index) => Valid(Trees, index) >= 0 ? Trees[index] : null;

        internal static string Label(VAPEyeLook.BlinkTree tree) => tree.type switch {
            VAPEyeLook.BlinkTreeType.Direct => "Direct",
            VAPEyeLook.BlinkTreeType.Cartesian2D => tree.parameter + " " + tree.parameterY,
            _ => tree.parameter,
        };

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
                if (tree.type != VAPEyeLook.BlinkTreeType.Direct) {
                    result.Add(tree.parameter);
                    if (tree.type == VAPEyeLook.BlinkTreeType.Cartesian2D) {
                        result.Add(tree.parameterY);
                    }
                }
                foreach (var child in tree.children) {
                    Visit(child.tree);
                }
            }
            foreach (int root in AllRoots) {
                Visit(root);
            }
            return result.Where(name => !string.IsNullOrEmpty(name)).Distinct();
        }
    }
}
