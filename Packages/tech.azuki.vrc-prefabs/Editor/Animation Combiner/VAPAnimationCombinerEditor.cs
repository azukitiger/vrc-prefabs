#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    [CustomEditor(typeof(VAPAnimationCombiner))]
    public class VAPAnimationCombinerEditor : UnityEditor.Editor {
        static readonly GUIContent AnimationLabel = new GUIContent("Target Animation",
            "At build time, every animator controller on the avatar that uses this animation uses the new animation instead.");
        static readonly GUIContent ModeLabel = new GUIContent("Mode",
            "Combine adds the curves of the animation being combined; where both animate the same property, the animation being combined is used. Replace uses only the curves of the animation being combined. Either way the result keeps the animation's settings and length.");
        static readonly GUIContent CombineLabel = new GUIContent("With Source Animation",
            "The animation being combined. If it is longer than the animation, it is compressed to fit.");
        static readonly GUIContent StartLabel = new GUIContent("Source Animations Root",
            "The object the animations being combined were recorded from. At build time their paths are fixed to work from the avatar root. Leave empty if they were recorded from the avatar root.");
        const float ModeWidth = 70f;

        VAPList list;
        readonly Dictionary<(AnimationClip, Transform, Transform), List<string>> missing = new Dictionary<(AnimationClip, Transform, Transform), List<string>>();

        void OnEnable() {
            EditorApplication.hierarchyChanged += ClearMissing;
            Undo.undoRedoPerformed += ClearMissing;
            AnimationUtility.onCurveWasModified += CurveModified;
        }

        void OnDisable() {
            EditorApplication.hierarchyChanged -= ClearMissing;
            Undo.undoRedoPerformed -= ClearMissing;
            AnimationUtility.onCurveWasModified -= CurveModified;
        }

        void ClearMissing() => missing.Clear();

        void CurveModified(AnimationClip clip, EditorCurveBinding binding, AnimationUtility.CurveModifiedType type) => ClearMissing();

        static VisualElement Line(VisualElement left, VisualElement mode, VisualElement right) {
            VAPUI.Grow(left);
            VAPUI.Grow(right);
            mode.style.width = ModeWidth;
            mode.style.flexShrink = 0f;
            left.style.marginLeft = right.style.marginRight = 0f;
            mode.style.marginLeft = mode.style.marginRight = 4f;
            var row = VAPUI.Row(left, mode, right);
            row.style.marginTop = row.style.marginBottom = 2f;
            return row;
        }

        public override VisualElement CreateInspectorGUI() {
            var root = new VisualElement();
            var content = new VisualElement();
            root.Add(content);
            var start = new PropertyField(serializedObject.FindProperty(nameof(VAPAnimationCombiner.startingPoint)), StartLabel.text) { tooltip = StartLabel.tooltip };
            content.Add(start);
            list = new VAPList(serializedObject, nameof(VAPAnimationCombiner.entries), MakeRow, BindRow, property => {
                property.FindPropertyRelative(nameof(VAPAnimationCombiner.Entry.animation)).objectReferenceValue = null;
                property.FindPropertyRelative(nameof(VAPAnimationCombiner.Entry.combine)).objectReferenceValue = null;
                property.FindPropertyRelative(nameof(VAPAnimationCombiner.Entry.mode)).enumValueIndex = (int)VAPAnimationCombiner.Mode.Combine;
            }, null);
            list.Header(Line(new Label(AnimationLabel.text) { tooltip = AnimationLabel.tooltip }, new Label(ModeLabel.text) { tooltip = ModeLabel.tooltip },
                new Label(CombineLabel.text) { tooltip = CombineLabel.tooltip }));
            content.Add(list.Root);
            void Refresh() {
                if (target == null) {
                    return;
                }
                serializedObject.Update();
                bool locked = targets.Any(VAPPrefabLock.IsFromPrefab);
                content.SetEnabled(!locked);
                list.Refresh(!locked, !locked);
            }
            Refresh();
            VAPUI.Every(root, 250, Refresh);
            VAPInspectorHeader.Attach(root, "Animation Combiner", this);
            return VAPPrefabLock.AddEditButton(root, this);
        }

        VAPListRow MakeRow() {
            var row = new VAPListRow();
            var animation = new ObjectField { objectType = typeof(AnimationClip), allowSceneObjects = false };
            var mode = new EnumField(VAPAnimationCombiner.Mode.Combine);
            var combine = new ObjectField { objectType = typeof(AnimationClip), allowSceneObjects = false };
            var animationIcon = VAPUI.StatusIcon();
            var combineIcon = VAPUI.StatusIcon();
            animation.RegisterValueChangedCallback(change => Write(row.Index, property => property.FindPropertyRelative(nameof(VAPAnimationCombiner.Entry.animation)).objectReferenceValue = change.newValue));
            mode.RegisterValueChangedCallback(change => Write(row.Index, property => property.FindPropertyRelative(nameof(VAPAnimationCombiner.Entry.mode)).enumValueIndex = (int)(VAPAnimationCombiner.Mode)change.newValue));
            combine.RegisterValueChangedCallback(change => Write(row.Index, property => property.FindPropertyRelative(nameof(VAPAnimationCombiner.Entry.combine)).objectReferenceValue = change.newValue));
            var left = VAPUI.Row(VAPUI.Grow(animation), animationIcon);
            var right = VAPUI.Row(VAPUI.Grow(combine), combineIcon);
            row.Root.Add(Line(left, mode, right));
            return row;
        }

        void Write(int index, System.Action<SerializedProperty> set) {
            serializedObject.Update();
            var entries = serializedObject.FindProperty(nameof(VAPAnimationCombiner.entries));
            if (index < 0 || index >= entries.arraySize) {
                return;
            }
            set(entries.GetArrayElementAtIndex(index));
            serializedObject.ApplyModifiedProperties();
        }

        void BindRow(VAPListRow row, SerializedProperty element, bool added) {
            var fields = row.Root.Query<ObjectField>().ToList();
            var mode = row.Root.Q<EnumField>();
            var icons = row.Root.Query<Image>(VAPUI.StatusIconName).ToList();
            var animation = element.FindPropertyRelative(nameof(VAPAnimationCombiner.Entry.animation));
            var combine = element.FindPropertyRelative(nameof(VAPAnimationCombiner.Entry.combine));
            var modeProperty = element.FindPropertyRelative(nameof(VAPAnimationCombiner.Entry.mode));
            if (fields[0].value != animation.objectReferenceValue && !VAPUI.Focused(fields[0])) {
                fields[0].SetValueWithoutNotify(animation.objectReferenceValue);
            }
            if (fields[1].value != combine.objectReferenceValue && !VAPUI.Focused(fields[1])) {
                fields[1].SetValueWithoutNotify(combine.objectReferenceValue);
            }
            if (!Equals(mode.value, (VAPAnimationCombiner.Mode)modeProperty.enumValueIndex)) {
                mode.SetValueWithoutNotify((VAPAnimationCombiner.Mode)modeProperty.enumValueIndex);
            }
            VAPUI.SetOverride(fields[0], !added && animation.prefabOverride);
            VAPUI.SetOverride(fields[1], !added && combine.prefabOverride);
            VAPUI.SetOverride(mode, !added && modeProperty.prefabOverride);
            var from = animation.objectReferenceValue as AnimationClip;
            var add = combine.objectReferenceValue as AnimationClip;
            string animationProblem = AnimationCombinerBuild.AnimationProblem(from);
            string combineProblem = animationProblem == null ? AnimationCombinerBuild.CombineProblem(add) : null;
            mode.SetEnabled(animationProblem == null);
            fields[1].SetEnabled(animationProblem == null);
            string warning = null;
            if (animationProblem == null && combineProblem == null) {
                var warnings = new List<string>();
                if (AnimationCombinerBuild.Compressed(from, add)) {
                    warnings.Add($"{add.name} is longer than {from.name} and will be compressed to {(from.length <= 0f ? "1 frame" : "fit")}.");
                }
                var paths = Missing(add);
                if (paths.Count > 0) {
                    warnings.Add($"{add.name} has paths that don't match anything:\n" + string.Join("\n", paths.Take(5)) +
                                 (paths.Count > 5 ? $"\nand {paths.Count - 5} more" : ""));
                }
                warning = warnings.Count > 0 ? string.Join("\n", warnings) : null;
            }
            VAPUI.SetStatus(icons[0], animationProblem, true);
            VAPUI.SetStatus(icons[1], combineProblem ?? warning, combineProblem != null);
        }

        List<string> Missing(AnimationClip clip) {
            var combiner = (VAPAnimationCombiner)target;
            var descriptor = VAPAvatar.Descriptor(combiner);
            if (clip == null || descriptor == null) {
                return new List<string>();
            }

            var root = descriptor.transform;
            var start = combiner.startingPoint != null && combiner.startingPoint.IsChildOf(root) ? combiner.startingPoint : root;
            var key = (clip, start, root);
            if (!missing.TryGetValue(key, out var paths)) {
                missing[key] = paths = AnimationCombinerBuild.MissingPaths(clip, root, start);
            }

            return paths;
        }
    }
}
#endif
