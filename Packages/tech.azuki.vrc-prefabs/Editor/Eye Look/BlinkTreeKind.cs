using System;
using System.Collections.Generic;
using System.Linq;

namespace VAP.Editor {
    internal sealed class BlinkTreeKind {
        internal string Title;
        internal string ValueName;
        internal string ValueTip;
        internal string EaseText;
        internal string DirectText;
        internal string HeightKey;
        internal string EntryText;
        internal bool AbsoluteEntry;
        internal string EntryTip;
        internal Func<VAPEyeLook, float> EntryNeutral = target => 0.5f;
        internal string EmptyEntryText;
        internal string TreesField;
        internal string EntryField;
        internal string EasesField;
        internal string DirectsField;
        internal string RightEntryField;
        internal string RightEasesField;
        internal string RightDirectsField;
        internal Func<VAPEyeLook, BlinkTrees> Of;
        internal Func<VAPEyeLook, bool> UsesLegacy;
        internal Action<VAPEyeLook> ClearLegacy;
        internal Func<VAPEyeLook, List<VAPEyeLook.BlinkTree>> Trees;
        internal Action<VAPEyeLook, List<VAPEyeLook.BlinkTree>> SetTrees;
        internal Func<VAPEyeLook, int> Entry;
        internal Action<VAPEyeLook, int> SetEntry;
        internal Func<VAPEyeLook, List<int>> Eases;
        internal Action<VAPEyeLook, List<int>> SetEases;
        internal Func<VAPEyeLook, List<int>> Directs;
        internal Action<VAPEyeLook, List<int>> SetDirects;
        internal Func<VAPEyeLook, int> RightEntry;
        internal Action<VAPEyeLook, int> SetRightEntry;
        internal Func<VAPEyeLook, List<int>> RightEases;
        internal Action<VAPEyeLook, List<int>> SetRightEases;
        internal Func<VAPEyeLook, List<int>> RightDirects;
        internal Action<VAPEyeLook, List<int>> SetRightDirects;

        internal string Eye(bool left) => left ? " Left" : " Right";

        internal int EntryOf(VAPEyeLook target, bool left) => left ? Entry(target) : RightEntry(target);

        internal void SetEntryOf(VAPEyeLook target, bool left, int value) {
            if (left) {
                SetEntry(target, value);
            } else {
                SetRightEntry(target, value);
            }
        }

        internal List<int> EasesOf(VAPEyeLook target, bool left) => left ? Eases(target) : RightEases(target);

        internal List<int> DirectsOf(VAPEyeLook target, bool left) => left ? Directs(target) : RightDirects(target);

        internal string EntryFieldOf(bool left) => left ? EntryField : RightEntryField;

        internal string EasesFieldOf(bool left) => left ? EasesField : RightEasesField;

        internal string DirectsFieldOf(bool left) => left ? DirectsField : RightDirectsField;

        internal void Materialize(VAPEyeLook target) {
            if (!UsesLegacy(target)) {
                return;
            }
            var converted = Of(target);
            SetTrees(target, converted.Trees);
            SetEntry(target, converted.Root);
            SetEases(target, converted.Eases.ToList());
            SetDirects(target, converted.Directs.ToList());
            SetRightEntry(target, converted.RightRoot);
            SetRightEases(target, converted.RightEases.ToList());
            SetRightDirects(target, converted.RightDirects.ToList());
            ClearLegacy(target);
        }

        internal void Remap(VAPEyeLook target, Func<int, int> map) {
            SetEntry(target, map(Entry(target)));
            SetEases(target, Eases(target).Select(map).ToList());
            SetDirects(target, Directs(target).Select(map).ToList());
            SetRightEntry(target, map(RightEntry(target)));
            SetRightEases(target, RightEases(target).Select(map).ToList());
            SetRightDirects(target, RightDirects(target).Select(map).ToList());
        }

        internal IEnumerable<int> Roots(VAPEyeLook target) => new[] { Entry(target) }.Concat(Eases(target)).Concat(Directs(target)).Concat(new[] { RightEntry(target) }).Concat(RightEases(target)).Concat(RightDirects(target));

        internal static readonly BlinkTreeKind Blink = new BlinkTreeKind {
            Title = "Blink Behavior",
            ValueName = "Blink",
            ValueTip = "How shut the eyelid is: 1 is shut, 0 is open and below 0 opens it wider.",
            EaseText = "Eased on top of Entry",
            DirectText = "Added after Ease",
            HeightKey = "VAP.EyeLook.BlinkPreviewHeight",
            EntryText = "Blink",
            EmptyEntryText = "Eyelid tracking only",
            TreesField = nameof(VAPEyeLook.blinkTrees),
            EntryField = nameof(VAPEyeLook.blinkEntryLeft),
            EasesField = nameof(VAPEyeLook.blinkEasesLeft),
            DirectsField = nameof(VAPEyeLook.blinkDirectsLeft),
            RightEntryField = nameof(VAPEyeLook.blinkEntryRight),
            RightEasesField = nameof(VAPEyeLook.blinkEasesRight),
            RightDirectsField = nameof(VAPEyeLook.blinkDirectsRight),
            Of = BlinkTrees.Of,
            UsesLegacy = BlinkTrees.UsesLegacy,
            ClearLegacy = target => target.forceBlinks = new List<VAPEyeLook.ForceBlink>(),
            Trees = target => target.blinkTrees,
            SetTrees = (target, value) => target.blinkTrees = value,
            Entry = target => target.blinkEntryLeft,
            SetEntry = (target, value) => target.blinkEntryLeft = value,
            Eases = target => target.blinkEasesLeft,
            SetEases = (target, value) => target.blinkEasesLeft = value,
            Directs = target => target.blinkDirectsLeft,
            SetDirects = (target, value) => target.blinkDirectsLeft = value,
            RightEntry = target => target.blinkEntryRight,
            SetRightEntry = (target, value) => target.blinkEntryRight = value,
            RightEases = target => target.blinkEasesRight,
            SetRightEases = (target, value) => target.blinkEasesRight = value,
            RightDirects = target => target.blinkDirectsRight,
            SetRightDirects = (target, value) => target.blinkDirectsRight = value,
        };

        internal static readonly BlinkTreeKind Pupil = new BlinkTreeKind {
            Title = "Pupil Behavior",
            ValueName = "Dilation",
            ValueTip = "How much the pupil dilates: 1 dilates fully and -1 constricts fully.",
            EaseText = "Eased on top of Entry",
            DirectText = "Added after Ease",
            HeightKey = "VAP.EyeLook.PupilPreviewHeight",
            EntryText = "Dilation",
            AbsoluteEntry = true,
            EntryTip = "How much the pupil dilates: 0 constricts fully, the Neutral Value changes nothing and 1 dilates fully.",
            EntryNeutral = PupilDilationBuild.SetNeutral,
            EmptyEntryText = "Neutral",
            TreesField = nameof(VAPEyeLook.pupilTrees),
            EntryField = nameof(VAPEyeLook.pupilEntryLeft),
            RightEntryField = nameof(VAPEyeLook.pupilEntryRight),
            EasesField = nameof(VAPEyeLook.pupilEasesLeft),
            DirectsField = nameof(VAPEyeLook.pupilDirectsLeft),
            RightEasesField = nameof(VAPEyeLook.pupilEasesRight),
            RightDirectsField = nameof(VAPEyeLook.pupilDirectsRight),
            Of = BlinkTrees.OfPupil,
            UsesLegacy = BlinkTrees.UsesPupilLegacy,
            ClearLegacy = target => target.pupilBehaviors = new List<VAPEyeLook.PupilBehavior>(),
            Trees = target => target.pupilTrees,
            SetTrees = (target, value) => target.pupilTrees = value,
            Entry = target => target.pupilEntryLeft,
            SetEntry = (target, value) => target.pupilEntryLeft = value,
            RightEntry = target => target.pupilEntryRight,
            SetRightEntry = (target, value) => target.pupilEntryRight = value,
            Eases = target => target.pupilEasesLeft,
            SetEases = (target, value) => target.pupilEasesLeft = value,
            Directs = target => target.pupilDirectsLeft,
            SetDirects = (target, value) => target.pupilDirectsLeft = value,
            RightEases = target => target.pupilEasesRight,
            SetRightEases = (target, value) => target.pupilEasesRight = value,
            RightDirects = target => target.pupilDirectsRight,
            SetRightDirects = (target, value) => target.pupilDirectsRight = value,
        };
    }
}
