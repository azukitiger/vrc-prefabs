#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;

namespace VAP.Editor {
    internal sealed class BlinkTreeKind {
        internal string Title;
        internal string ValueName;
        internal string LeftTip;
        internal string RightTip;
        internal string EaseText;
        internal string DirectText;
        internal string HeightKey;
        internal bool HasEntry;
        internal string TreesField;
        internal string EntryField;
        internal string EasesField;
        internal string DirectsField;
        internal Func<VAPEyeLook, BlinkTrees> Of;
        internal Func<VAPEyeLook, bool> UsesLegacy;
        internal Action<VAPEyeLook> ClearLegacy;
        internal Func<VAPEyeLook, List<VAPEyeLook.BlinkTree>> GetTrees;
        internal Action<VAPEyeLook, List<VAPEyeLook.BlinkTree>> SetTrees;
        internal Func<VAPEyeLook, int> GetEntry;
        internal Action<VAPEyeLook, int> SetEntry;
        internal Func<VAPEyeLook, List<int>> GetEases;
        internal Action<VAPEyeLook, List<int>> SetEases;
        internal Func<VAPEyeLook, List<int>> GetDirects;
        internal Action<VAPEyeLook, List<int>> SetDirects;

        internal List<VAPEyeLook.BlinkTree> Trees(VAPEyeLook target) {
            if (GetTrees(target) == null) {
                SetTrees(target, new List<VAPEyeLook.BlinkTree>());
            }
            return GetTrees(target);
        }

        internal List<int> Eases(VAPEyeLook target) {
            if (GetEases(target) == null) {
                SetEases(target, new List<int>());
            }
            return GetEases(target);
        }

        internal List<int> Directs(VAPEyeLook target) {
            if (GetDirects(target) == null) {
                SetDirects(target, new List<int>());
            }
            return GetDirects(target);
        }

        internal void Materialize(VAPEyeLook target) {
            if (!UsesLegacy(target)) {
                return;
            }
            var converted = Of(target);
            SetTrees(target, converted.Trees);
            SetEntry(target, converted.Root);
            SetEases(target, converted.Eases.ToList());
            SetDirects(target, converted.Directs.ToList());
            ClearLegacy(target);
        }

        internal void Remap(VAPEyeLook target, Func<int, int> map) {
            SetEntry(target, map(GetEntry(target)));
            SetEases(target, Eases(target).Select(map).ToList());
            SetDirects(target, Directs(target).Select(map).ToList());
        }

        internal IEnumerable<int> Roots(VAPEyeLook target) => new[] { GetEntry(target) }.Concat(Eases(target)).Concat(Directs(target));

        internal static readonly BlinkTreeKind Blink = new BlinkTreeKind {
            Title = "Blink Behavior",
            ValueName = "Blink",
            LeftTip = "How shut the left eyelid is: 1 is shut, 0 is open and below 0 opens it wider.",
            RightTip = "How shut the right eyelid is: 1 is shut, 0 is open and below 0 opens it wider.",
            EaseText = "Eased on top of Entry",
            DirectText = "Added after Ease",
            HeightKey = "VAP.EyeLook.BlinkPreviewHeight",
            HasEntry = true,
            TreesField = nameof(VAPEyeLook.blinkTrees),
            EntryField = nameof(VAPEyeLook.blinkTree),
            EasesField = nameof(VAPEyeLook.blinkEases),
            DirectsField = nameof(VAPEyeLook.blinkDirects),
            Of = BlinkTrees.Of,
            UsesLegacy = BlinkTrees.UsesLegacy,
            ClearLegacy = target => {
                target.forceBlinks = new List<VAPEyeLook.ForceBlink>();
                target.blinkRight = -1;
            },
            GetTrees = target => target.blinkTrees,
            SetTrees = (target, value) => target.blinkTrees = value,
            GetEntry = target => target.blinkTree,
            SetEntry = (target, value) => target.blinkTree = value,
            GetEases = target => target.blinkEases,
            SetEases = (target, value) => target.blinkEases = value,
            GetDirects = target => target.blinkDirects,
            SetDirects = (target, value) => target.blinkDirects = value,
        };

        internal static readonly BlinkTreeKind Pupil = new BlinkTreeKind {
            Title = "Pupil Behavior",
            ValueName = "Dilation",
            LeftTip = "How much the left pupil dilates: 1 dilates fully and -1 constricts fully.",
            RightTip = "How much the right pupil dilates: 1 dilates fully and -1 constricts fully.",
            EaseText = "Eased on top of the dilation",
            DirectText = "Added after Ease",
            HeightKey = "VAP.EyeLook.PupilPreviewHeight",
            HasEntry = false,
            TreesField = nameof(VAPEyeLook.pupilTrees),
            EntryField = null,
            EasesField = nameof(VAPEyeLook.pupilEases),
            DirectsField = nameof(VAPEyeLook.pupilDirects),
            Of = BlinkTrees.OfPupil,
            UsesLegacy = BlinkTrees.UsesPupilLegacy,
            ClearLegacy = target => target.pupilBehaviors = new List<VAPEyeLook.PupilBehavior>(),
            GetTrees = target => target.pupilTrees,
            SetTrees = (target, value) => target.pupilTrees = value,
            GetEntry = target => -1,
            SetEntry = (target, value) => { },
            GetEases = target => target.pupilEases,
            SetEases = (target, value) => target.pupilEases = value,
            GetDirects = target => target.pupilDirects,
            SetDirects = (target, value) => target.pupilDirects = value,
        };
    }
}
#endif
