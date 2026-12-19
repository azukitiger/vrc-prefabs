using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;

namespace VAP.Editor {
    [CustomEditor(typeof(VAPEyeLook))]
    public partial class VAPEyeLookEditor : UnityEditor.Editor {
        const string FadesName = nameof(VAPEyeLook.verticalEaseOuts);
        const string BlinksName = nameof(VAPEyeLook.forceBlinks);
        static readonly string Deg = ((char)176).ToString();
        static readonly List<string> DirectionNames = new List<string> { "Up & Down", "Whole" };
        static readonly List<string> SideNames = new List<string> { "Left Eye", "Right Eye", "Both Eyes" };
        const float AngleWidth = 38f;
        static readonly float[] RangeColumns = { 0.4f, 0.3f, 0.3f };
        static readonly float[] PreviewColumns = { 0.4f, 0.3f, 0.3f, 0f };

        Dictionary<string, (string name, string[] paths)> found;
        string foundKey;
        float[] preview;
        float[] limitedPreview;
        int testLeft = -1, testRight = -1;
        string lastTestKey;

        HelpBox warning;
        VAPBox[] shapeBoxes;
        ShapeCell[] cells;
        VisualElement middle, lockRoot;
        const string PreviewClass = "vap-eye-look-preview";

        bool Locked => targets.Any(VAPPrefabLock.IsFromPrefab);
        string middleKey;
        VAPBox fadeBox, blinkBox;
        VAPList fades;
        BlinkTreePreview blinkPreview;
        (string name, float min, float max)[] limits, rig;
        List<(string field, VisualElement row, FloatField min, FloatField max)> rangeFields;
        readonly HashSet<FloatField> focusedRanges = new HashSet<FloatField>();
        HashSet<string> avatarShapes;
        string avatarShapesKey;
        Label[] previewAngles;

        VAPEyeLook Target => target as VAPEyeLook;
        bool Previewing => preview != null && EyeLookPreview.Active && EyeLookPreview.Owner == Target;

        internal static VAPEyeLookEditor PreviewEditor { get; private set; }

        internal bool IsPreviewing => Previewing;

        internal float PreviewValue(string muscle) {
            int index = limits == null || preview == null ? -1 : Array.FindIndex(limits, limit => limit.name == muscle);
            return index >= 0 && index < preview.Length ? preview[index] : 0f;
        }

        internal void SetPreview(params (string muscle, float value)[] values) {
            if (!Previewing || limits == null) {
                return;
            }
            foreach (var (muscle, value) in values) {
                int index = Array.FindIndex(limits, limit => limit.name == muscle);
                if (index < 0 || index >= preview.Length) {
                    continue;
                }
                preview[index] = Mathf.Clamp(value, -1f, 1f);
            }
            ApplyPreview();
        }

        void OnEnable() {
            EditorApplication.hierarchyChanged += ClearFound;
            Undo.undoRedoPerformed += ClearFound;
        }

        void OnDisable() {
            EditorApplication.hierarchyChanged -= ClearFound;
            Undo.undoRedoPerformed -= ClearFound;
            StopPreview();
        }

        void StopPreview() {
            if (EyeLookPreview.Active && (EyeLookPreview.Owner == null || targets.Contains(EyeLookPreview.Owner))) {
                EyeLookPreview.Stop();
            }
            preview = null;
            testLeft = testRight = -1;
            if (PreviewEditor == this) {
                PreviewEditor = null;
            }
        }

        void ClearFound() {
            found = null;
        }

        void Rehide() => WrappedToggles.Rehide(target as Component);

        static HashSet<OldPrefab> Compatible(VAPEyeLook eyeLook) {
            var descriptor = VAPAvatar.Descriptor(eyeLook);
            return EyeLookBuild.Compatible(descriptor != null ? descriptor.gameObject : null);
        }

        Dictionary<string, (string name, string[] paths)> Found(VAPEyeLook eyeLook) {
            var names = EyeLookBuild.ShapeNames(eyeLook);
            string key = string.Join("|", names.Values);
            if (found == null || key != foundKey) {
                foundKey = key;
                var descriptor = VAPAvatar.Descriptor(eyeLook);
                var meshes = descriptor != null ? EyeLookBuild.ShapeMeshes(descriptor.gameObject, names.Values) : new List<(string path, Mesh mesh)>();
                found = EyeLookBuild.BlendShapes.ToDictionary(shape => shape, shape => (names[shape], meshes.Where(item => item.mesh.GetBlendShapeIndex(names[shape]) >= 0).Select(item => item.path).ToArray()));
            }
            return found;
        }

        public override VisualElement CreateInspectorGUI() {
            var content = new VisualElement();
            var root = VAPUI.OnlyOne("VRC Eye Look", () => Target != null ? VAPAvatar.Other(Target) : null, content);
            lockRoot = content;
            root.RegisterCallback<ContextualMenuPopulateEvent>(menuEvent => {
                if (Locked) {
                    menuEvent.menu.ClearItems();
                    menuEvent.StopImmediatePropagation();
                }
            }, TrickleDown.TrickleDown);
            BuildContent(content);
            VAPUI.Every(root, 150, Refresh);
            VAPInspectorHeader.Attach(root, "VRC Eye Look", this);
            return VAPPrefabLock.AddEditButton(root, this);
        }

        void BuildContent(VisualElement root) {
            warning = new HelpBox("", HelpBoxMessageType.Warning) { style = { display = DisplayStyle.None } };
            root.Add(warning);
            middle = new VisualElement { style = { marginBottom = 6f } };
            root.Add(middle);
            cells = new ShapeCell[16];
            shapeBoxes = new[] {
                ShapeBox("EyeLook", "Eye Look Blendshapes", 0, "Blendshapes that shape the face around the eyes as they look around, like the eyelids following the eyes."),
                ShapeBox("EyeRotate", "Eye Rotate Blendshapes", 8, "Blendshapes that turn the eyes themselves, for eyes rotated by blendshapes instead of bones."),
            };
            foreach (var box in shapeBoxes) {
                root.Add(box.Root);
            }
            fadeBox = new VAPBox("VAP.EyeLook.Fade", "Eye Look Fade") {
                Description = "Fades the EyeLook blendshapes while these blendshapes are moved, for eye shapes that look wrong combined with them.",
                Overrides = () => Previewing ? new SerializedProperty[0] : new[] { Prop(FadesName) },
                AfterRevert = Rehide,
            };
            fades = new VAPList(serializedObject, FadesName, MakeFade, (row, property, added) => BindFade((EntryRow)row, property, added), AddFade, Refresh) {
                Moved = () => testLeft = testRight = -1,
                AfterRevert = Rehide,
                CanDelete = () => !Previewing,
                Deleted = index => {
                    testLeft = AfterDelete(testLeft, index);
                    testRight = AfterDelete(testRight, index);
                },
            };
            fades.Picker = button => {
                var items = VAPEditorGUI.Fresh(serializedObject, FadesName);
                var existing = Enumerable.Range(0, items.arraySize).Select(index => items.GetArrayElementAtIndex(index).FindPropertyRelative(nameof(VAPEyeLook.Fade.blendshape)).stringValue).ToList();
                MultiPick.Show(button, "Blendshapes", "No blendshapes on this avatar", VAPParameterBehaviorsEditor.AvatarBlendshapes(VAPAvatar.Descriptor(Target)), existing, picked => fades.Append(picked, (entry, name) => {
                    int side = MultiPick.Side(name);
                    entry.FindPropertyRelative(nameof(VAPEyeLook.Fade.blendshape)).stringValue = name;
                    entry.FindPropertyRelative(nameof(VAPEyeLook.Fade.useLeft)).boolValue = side != 1;
                    entry.FindPropertyRelative(nameof(VAPEyeLook.Fade.useRight)).boolValue = side != 0;
                }));
            };
            fadeBox.Body.Add(UIDefaults(fades.Root));
            root.Add(fadeBox.Root);

            BuildBlinking(root);

            blinkBox = new VAPBox("VAP.EyeLook.ForceBlink", "Blink Behavior") {
                Description = "Shuts the eyelids from parameters, like contacts or physbones, while the user's own eye tracking is off.",
                Overrides = () => BlinkProperties(),
                AfterRevert = Rehide,
            };
            blinkPreview = new BlinkTreePreview(BlinkTreeKind.Blink);
            blinkBox.Body.Add(UIDefaults(blinkPreview));
            root.Add(blinkBox.Root);

            BuildPupil(root);

            Refresh();
        }

        readonly List<Action> blinkingRefreshers = new List<Action>();

        static readonly string[] BlinkPaths = {
            nameof(VAPEyeLook.blinkDurationMin), nameof(VAPEyeLook.blinkDurationMax), nameof(VAPEyeLook.blinkPhaseUpEnd), nameof(VAPEyeLook.blinkPhaseStayEnd), nameof(VAPEyeLook.blinkRepeatChance),
            nameof(VAPEyeLook.blinkMaxRepeats), nameof(VAPEyeLook.blinkRepeatIntervalMin), nameof(VAPEyeLook.blinkRepeatIntervalMax),
        };

        bool Unlocked(string path) {
            var property = Prop(path);
            return property.propertyType == SerializedPropertyType.Integer ? property.intValue >= 0 : !float.IsNaN(property.floatValue);
        }

        float ResolvedValue(string path) {
            if (!Unlocked(path)) {
                return RecommendedValue(path);
            }
            var property = Prop(path);
            return property.propertyType == SerializedPropertyType.Integer ? property.intValue : property.floatValue;
        }

        static float RecommendedValue(string path) {
            return System.Convert.ToSingle(typeof(VAPConfiguration.EyeLook).GetField(path).GetValue(VAPConfiguration.Current.eyeLook));
        }

        void BuildBlinking(VisualElement root) {
            var box = VAPBox.Flat("VAP.EyeLook.Blinking", "Blinking");
            box.Description = "Seconds a whole blink takes, picked at random within the duration, split into closing, held shut and opening by the phases. By chance, blinks again after a random delay within the repeat interval, up to a set number of times.";
            box.Overrides = () => BlinkPaths.Select(Prop).ToArray();
            box.AfterRevert = Rehide;
            blinkingRefreshers.Clear();
            box.Body.Add(Range("Duration", nameof(VAPEyeLook.blinkDurationMin), nameof(VAPEyeLook.blinkDurationMax), 0.05f, 1f));
            box.Body.Add(Range("Phases", nameof(VAPEyeLook.blinkPhaseUpEnd), nameof(VAPEyeLook.blinkPhaseStayEnd), 0f, 1f));
            var chance = Aligned(new Slider("Repeat Chance", 0f, 1f) { showInputField = true });
            chance.RegisterValueChangedCallback(change => VAPEditorGUI.Store(serializedObject, nameof(VAPEyeLook.blinkRepeatChance), property => property.floatValue = Mathf.Clamp01(change.newValue)));
            blinkingRefreshers.Add(() => chance.SetValueWithoutNotify(ResolvedValue(nameof(VAPEyeLook.blinkRepeatChance))));
            box.Body.Add(Lockable(chance, chance.labelElement, nameof(VAPEyeLook.blinkRepeatChance)));
            var repeats = Aligned(new SliderInt("Max Repeats", 0, 2) { showInputField = true });
            repeats.RegisterValueChangedCallback(change => VAPEditorGUI.Store(serializedObject, nameof(VAPEyeLook.blinkMaxRepeats), property => property.intValue = Mathf.Clamp(change.newValue, 0, 2)));
            blinkingRefreshers.Add(() => repeats.SetValueWithoutNotify(Mathf.RoundToInt(ResolvedValue(nameof(VAPEyeLook.blinkMaxRepeats)))));
            box.Body.Add(Lockable(repeats, repeats.labelElement, nameof(VAPEyeLook.blinkMaxRepeats)));
            box.Body.Add(Range("Repeat Interval", nameof(VAPEyeLook.blinkRepeatIntervalMin), nameof(VAPEyeLook.blinkRepeatIntervalMax), 0f, 1f));
            root.Add(box.Root);
            RefreshBlinking();
        }

        VisualElement Lockable(VisualElement row, Label label, params string[] paths) {
            var button = VAPUI.LabelLockButton(label, () => {
                bool unlock = !Unlocked(paths[0]);
                serializedObject.Update();
                foreach (string path in paths) {
                    float value = RecommendedValue(path);
                    var property = serializedObject.FindProperty(path);
                    if (property.propertyType == SerializedPropertyType.Integer) {
                        property.intValue = unlock ? Mathf.RoundToInt(value) : -1;
                    } else {
                        property.floatValue = unlock ? value : float.NaN;
                    }
                }
                serializedObject.ApplyModifiedProperties();
                Refresh();
            });
            blinkingRefreshers.Add(() => {
                bool unlocked = Unlocked(paths[0]);
                bool locked = Locked;
                VAPUI.SetLock(button, !unlocked, unlocked ? "Use Custom" : "Use Recommended");
                button.SetEnabled(!locked);
                foreach (var element in row.Query<VisualElement>().ToList()) {
                    bool inField = element.parent == label.parent;
                    bool beside = element.parent == row && !element.Contains(label);
                    if ((inField || beside) && element != button && element != label) {
                        element.SetEnabled(unlocked && !locked);
                    }
                }
            });
            return row;
        }

        VisualElement Range(string label, string shortestPath, string longestPath, float lowest, float highest) {
            var slider = Aligned(new MinMaxSlider(label, lowest, highest, lowest, highest));
            VAPUI.Grow(slider);
            bool phases = label == "Phases";
            var values = new Label { style = { width = phases ? 180f : 80f, unityTextAlign = TextAnchor.MiddleRight } };
            float Round(float value) => Mathf.Round(Mathf.Clamp(value, lowest, highest) * 100f) / 100f;
            slider.RegisterValueChangedCallback(change => {
                serializedObject.Update();
                serializedObject.FindProperty(shortestPath).floatValue = Round(change.newValue.x);
                serializedObject.FindProperty(longestPath).floatValue = Round(change.newValue.y);
                serializedObject.ApplyModifiedProperties();
                RefreshBlinking();
            });
            blinkingRefreshers.Add(() => {
                float shortest = ResolvedValue(shortestPath);
                float longest = ResolvedValue(longestPath);
                slider.SetValueWithoutNotify(new Vector2(shortest, longest));
                if (phases) {
                    values.text = VAPUI.PhasesText(shortest, longest, "Close", "Open");
                } else {
                    values.text = shortest.ToString("0.00") + " - " + longest.ToString("0.00") + " s";
                }
            });
            return Lockable(VAPUI.Row(slider, values), slider.labelElement, shortestPath, longestPath);
        }

        void RefreshBlinking() {
            foreach (var refresh in blinkingRefreshers) {
                refresh();
            }
        }

        static T Aligned<T>(T field) where T : VisualElement {
            field.AddToClassList(BaseField<float>.alignedFieldUssClassName);
            field.style.marginLeft = field.style.marginRight = 0f;
            return field;
        }

        static VisualElement UIDefaults(VisualElement element) {
            element.style.marginTop = 4f;
            return element;
        }

        SerializedProperty[] BlinkProperties() => new[] { Prop(BlinksName), Prop(nameof(VAPEyeLook.blinkTrees)),
            Prop(nameof(VAPEyeLook.blinkEntryLeft)), Prop(nameof(VAPEyeLook.blinkEntryRight)), Prop(nameof(VAPEyeLook.blinkEasesLeft)), Prop(nameof(VAPEyeLook.blinkEasesRight)), Prop(nameof(VAPEyeLook.blinkDirectsLeft)), Prop(nameof(VAPEyeLook.blinkDirectsRight)) };

        SerializedProperty Prop(string path) => VAPEditorGUI.Fresh(serializedObject, path);

        void Refresh() {
            if (target == null || serializedObject == null || VAPAvatar.Other(Target) != null) {
                return;
            }
            serializedObject.Update();
            var eyeLook = Target;
            if (preview != null && !Previewing) {
                preview = null;
                testLeft = testRight = -1;
            }

            var kinds = Compatible(eyeLook);
            warning.text = kinds.Count > 0 ? "The old parameter names are used for " + string.Join(" and ", kinds.OrderBy(kind => kind).Select(EyeLookBuild.Label)) +
                " because this avatar has a VRC Eye Look Deprecated Compatibility component." : "";
            VAPUI.SetVisible(warning, kinds.Count > 0);

            var shapes = Found(eyeLook);
            for (int bit = 0; bit < 2; bit++) {
                int start = bit * 8;
                int count = EyeLookBuild.BlendShapes.Skip(start).Take(8).Count(text => shapes[text].paths.Length > 0);
                bool changed = EyeLookBuild.ShapeFields.Skip(start).Take(8).Any(field => VRCFuryWrap.Changed(serializedObject.FindProperty(field)));
                shapeBoxes[bit].SetHeader(bit == 0 ? "Eye Look Blendshapes" : "Eye Rotate Blendshapes", count + "/8 Found", changed);
            }
            foreach (var cell in cells) {
                cell.Refresh(serializedObject, shapes);
            }

            RefreshMiddle(eyeLook);

            var fadeList = serializedObject.FindProperty(FadesName);
            fadeBox.SetHeader("Eye Look Fade", VAPUI.Count(fadeList.arraySize, "Blendshape", "Blendshapes"), VRCFuryWrap.Changed(fadeList));
            bool fadeAllowed = !kinds.Contains(OldPrefab.EyeRotation);
            if (!fadeAllowed) {
                testLeft = testRight = -1;
            }
            fadeBox.SetDependencyDisabled(!fadeAllowed);
            fades.Refresh(!Previewing && !Locked, !Locked);
            int treeCount = BlinkTreePreview.Count(BlinkTrees.Of(eyeLook));
            blinkBox.SetHeader("Blink Behavior", treeCount == 0 ? "Off" : VAPUI.Count(treeCount, "Tree", "Trees"), BlinkProperties().Any(VRCFuryWrap.Changed));
            blinkBox.SetDependencyDisabled(kinds.Contains(OldPrefab.BetterBlink));
            blinkPreview.Refresh(eyeLook);

            RefreshBlinking();
            RefreshPupil(eyeLook);

            ApplyLock();

            RefreshTest(eyeLook);
        }

        void ApplyLock() {
            bool locked = Locked;
            fades.Reorderable = !locked;
            pupilBlinks.Reorderable = !locked;
            if (!locked) {
                return;
            }
            lockRoot.Query<VisualElement>().ForEach(element => {
                if (element.ClassListContains(PreviewClass) || !element.enabledSelf) {
                    return;
                }
                if (IsControl(element)) {
                    element.SetEnabled(false);
                }
            });
            foreach (var list in new[] { fades, pupilBlinks }) {
                list.Root.Query<Label>().ForEach(label => {
                    if (!InControl(label)) {
                        label.style.color = VAPFoldout.DisabledText;
                    }
                });
            }
        }

        static bool IsControl(VisualElement element) =>
            element is Button || element is TextField || element is FloatField || element is Slider || element is SliderInt || element is MinMaxSlider || element is PopupField<string> || element is Toggle && !(element.parent is Foldout);

        static bool InControl(VisualElement element) {
            for (var current = element; current != null; current = current.parent) {
                if (IsControl(current)) {
                    return true;
                }
            }
            return false;
        }

        void RefreshTest(VAPEyeLook eyeLook) {
            if (!Previewing) {
                return;
            }
            var list = eyeLook.verticalEaseOuts;
            int count = list.Count;
            testLeft = testLeft < count ? testLeft : -1;
            testRight = testRight < count ? testRight : -1;
            foreach (int index in new[] { testLeft, testRight }.Where(position => position >= 0).Distinct()) {
                int side = FadeSide(list[index]);
                if (side == 2) {
                    testLeft = testRight = index;
                } else if (side == 0 && testRight == index) {
                    testRight = -1;
                } else if (side == 1 && testLeft == index) {
                    testLeft = -1;
                }
            }
            var tests = new List<(string shape, float left, float right, bool all)>();
            if (testLeft >= 0 && testLeft == testRight) {
                var fade = list[testLeft];
                tests.Add((fade.blendshape, fade.amount, fade.amount, fade.direction == VAPEyeLook.FadeDirection.All));
            } else {
                if (testLeft >= 0) {
                    var fade = list[testLeft];
                    tests.Add((fade.blendshape, fade.amount, 0f, fade.direction == VAPEyeLook.FadeDirection.All));
                }
                if (testRight >= 0) {
                    var fade = list[testRight];
                    tests.Add((fade.blendshape, 0f, fade.amount, fade.direction == VAPEyeLook.FadeDirection.All));
                }
            }
            string key = string.Join("|", tests.Where(shapeEntry => !string.IsNullOrEmpty(shapeEntry.shape)).Select(shapeEntry => $"{shapeEntry.shape}:{Mathf.Clamp01(shapeEntry.left)}:{Mathf.Clamp01(shapeEntry.right)}:{shapeEntry.all}"));
            if (key != lastTestKey || key != EyeLookPreview.TestKey) {
                EyeLookPreview.Test(tests);
                lastTestKey = key;
            }
        }

        static int AfterDelete(int test, int index) {
            if (test == index) {
                return -1;
            } else if (test > index) {
                return test - 1;
            } else {
                return test;
            }
        }

        static int FadeSide(VAPEyeLook.Fade fade) => SideIndex(fade.useLeft, fade.useRight);

        static int SideIndex(bool left, bool right) {
            if (left && !right) {
                return 0;
            } else if (right && !left) {
                return 1;
            } else {
                return 2;
            }
        }

        internal static (int left, int right) ClickEye(int left, int right, int index, int side) {
            bool both = left >= 0 && left == right;
            if (side == 2) {
                bool on = left == index && right == index;
                return on ? (-1, -1) : (index, index);
            }
            if (side == 0) {
                if (left == index && !both) {
                    return (-1, right);
                } else {
                    return (index, both ? -1 : right);
                }
            }
            if (right == index && !both) {
                return (left, -1);
            } else {
                return (both ? -1 : left, index);
            }
        }

        void ClickTest(int index) {
            var list = Target.verticalEaseOuts;
            if (index < 0 || index >= list.Count) {
                return;
            }
            (testLeft, testRight) = ClickEye(testLeft, testRight, index, FadeSide(list[index]));
            Refresh();
        }

        VAPBox ShapeBox(string key, string title, int start, string description) {
            var box = new VAPBox("VAP.EyeLook." + key, title) {
                Description = description,
                Overrides = () => {
                    serializedObject.Update();
                    return EyeLookBuild.ShapeFields.Skip(start).Take(8).Select(serializedObject.FindProperty).ToArray();
                },
                AfterRevert = Rehide,
            };
            for (int row = 0; row < 4; row++) {
                var line = VAPUI.Row();
                line.style.height = VAPUI.Line + 2f;
                for (int column = 0; column < 2; column++) {
                    int index = start + column * 4 + row;
                    var cell = new ShapeCell(this, index);
                    cells[index] = cell;
                    VAPUI.Grow(cell.Root);
                    if (column == 0) {
                        cell.Root.style.marginRight = 8f;
                    }
                    line.Add(cell.Root);
                }
                box.Body.Add(line);
            }
            return box;
        }

        class ShapeCell {
            readonly VAPEyeLookEditor editor;
            readonly int index;
            readonly TextField field;
            readonly Action updatePlaceholder;
            readonly Image icon;

            internal VisualElement Root { get; }

            string Path => EyeLookBuild.ShapeFields[index];

            internal ShapeCell(VAPEyeLookEditor editor, int index) {
                this.editor = editor;
                this.index = index;
                Root = VAPUI.Row();
                icon = new Image { image = EditorGUIUtility.IconContent("TestPassed").image, style = { width = 16f, height = 16f, flexShrink = 0f, marginRight = 4f } };
                field = new TextField();
                VAPUI.Grow(field);
                field.style.marginLeft = field.style.marginRight = 0f;
                updatePlaceholder = VAPUI.Placeholder(field, () => EyeLookBuild.BlendShapes[index]);
                field.RegisterValueChangedCallback(change => {
                    var serializedObject = editor.serializedObject;
                    VAPEditorGUI.Store(serializedObject, Path, property => property.stringValue = change.newValue);
                });
                var search = VAPUI.SearchButton("Pick a blendshape from the avatar", "Blendshape", "No blendshapes on this avatar",
                    () => VAPParameterBehaviorsEditor.AvatarBlendshapes(VAPAvatar.Descriptor(editor.Target)), Set);
                Root.Add(icon);
                Root.Add(field);
                Root.Add(search);
                VAPUI.ContextMenu(Root, menu => VAPUI.ApplyRevertItems(menu, new[] { editor.Prop(Path) }, editor.Rehide));
            }

            void Set(string value) {
                var serializedObject = editor.serializedObject;
                VAPEditorGUI.Store(serializedObject, Path, property => property.stringValue = value);
                field.SetValueWithoutNotify(value);
                updatePlaceholder();
            }

            internal void Refresh(SerializedObject serializedObject, Dictionary<string, (string name, string[] paths)> shapes) {
                var property = serializedObject.FindProperty(Path);
                VAPUI.Set(field, property.stringValue);
                VAPUI.MarkOverride(field, property.prefabOverride);
                var entry = shapes[EyeLookBuild.BlendShapes[index]];
                bool isFound = entry.paths.Length > 0;
                icon.style.visibility = isFound ? Visibility.Visible : Visibility.Hidden;
                icon.tooltip = string.Join("\n", entry.paths);
                field.style.opacity = isFound ? 1f : 0.6f;
                updatePlaceholder();
            }
        }

        void RefreshMiddle(VAPEyeLook eyeLook) {
            var descriptor = VAPAvatar.Descriptor(eyeLook);
            var animator = descriptor != null ? descriptor.GetComponent<Animator>() : null;
            var avatar = animator != null ? animator.avatar : null;
            bool human = avatar != null && avatar.isHuman;
            var currentRig = human ? EyeLimits(avatar, HumanBodyBones.LeftEye).Concat(EyeLimits(avatar, HumanBodyBones.RightEye)).ToArray() : new (string name, float min, float max)[0];
            var overrides = EyeLookBuild.RangeOverrides(eyeLook);
            var current = currentRig.Select(limit => {
                int offset = Array.FindIndex(overrides, candidate => candidate.muscle == limit.name);
                if (offset < 0) {
                    return limit;
                }
                return (limit.name, overrides[offset].min ?? limit.min, overrides[offset].max ?? limit.max);
            }).ToArray();
            string Text((string name, float min, float max)[] limit) => string.Join(",", limit.Select(candidate => $"{candidate.name}:{candidate.min:0.#}:{candidate.max:0.#}"));
            string key = string.Join("|", descriptor != null ? descriptor.GetInstanceID() : 0, human, Previewing, EditorApplication.isPlayingOrWillChangePlaymode, Text(currentRig));
            limits = current;
            rig = currentRig;
            if (key == middleKey) {
                UpdateRanges();
                if (Previewing) {
                    ApplyPreview();
                }
                return;
            }
            middleKey = key;
            middle.Clear();
            BuildRotations(eyeLook, animator, human, descriptor != null);
        }

        void BuildRotations(VAPEyeLook eyeLook, Animator animator, bool human, bool inAvatar) {
            var previewButton = VAPUI.MiniButton("Preview", () => {
                if (!Previewing && EyeLookPreview.Start(eyeLook, animator)) {
                    preview = new float[4];
                    limitedPreview = null;
                    testLeft = testRight = -1;
                    lastTestKey = null;
                } else {
                    StopPreview();
                }
                Refresh();
            }, 60f);
            VAPUI.Toggled(previewButton, Previewing);
            previewButton.AddToClassList(PreviewClass);
            previewButton.SetEnabled(human && !EditorApplication.isPlayingOrWillChangePlaymode);
            var box = VAPBox.Flat("VAP.EyeLook.Rotations." + target.GetInstanceID(), "Eye Rotations");
            box.Description = "How far the eyes turn, in degrees. Defaults come from the rig's Muscles & Settings.";
            box.AddRight(previewButton);
            middle.Add(box.Root);
            previewAngles = null;
            rangeFields = null;
            if (inAvatar && !human) {
                box.Body.Add(new HelpBox("The avatar has no humanoid rig, so the eyes can't be turned with muscles.", HelpBoxMessageType.Warning));
            }
            BuildRanges(box.Body, Previewing && human);
        }

        void BuildRanges(VisualElement container, bool previewing) {
            var columns = previewing ? PreviewColumns : RangeColumns;
            var table = VAPUI.Box();
            void AngleCell(VisualElement row) {
                if (previewing) {
                    row[3].style.flexBasis = row[3].style.width = AngleWidth;
                    row[3].style.flexShrink = 0f;
                    row[3].style.marginRight = 0f;
                }
            }
            var header = VAPUI.TableRow(previewing ? new[] { "Muscle", "Min", "Max", "" } : new[] { "Muscle", "Min", "Max" }, columns, true, false);
            AngleCell(header);
            table.Add(header);
            table.Add(new VisualElement { style = { height = 1f, backgroundColor = VAPUI.Separator, marginBottom = 1f } });
            rangeFields = new List<(string field, VisualElement row, FloatField min, FloatField max)>();
            focusedRanges.Clear();
            var names = rig.Length > 0 ? rig.Select(limit => limit.name).ToArray() : EyeLookBuild.Ranges.Select(limit => limit.muscle).ToArray();
            int count = previewing ? Mathf.Min(names.Length, preview.Length) : names.Length;
            if (previewing) {
                previewAngles = new Label[count];
            }
            for (int index = 0; index < count; index++) {
                int at = Array.FindIndex(EyeLookBuild.Ranges, candidate => candidate.muscle == names[index]);
                if (at < 0) {
                    continue;
                }
                string field = EyeLookBuild.Ranges[at].field;
                var row = VAPUI.TableRow(previewing ? new[] { names[index], "", "", "" } : new[] { names[index], "", "" }, columns, false, index % 2 == 1);
                FloatField Cell(int column, bool isMax) {
                    var floatField = new FloatField { isDelayed = true };
                    VAPUI.Grow(floatField);
                    floatField.style.marginLeft = floatField.style.marginRight = 0f;
                    floatField.RegisterValueChangedCallback(change => SetRange(field, isMax, change.newValue));
                    void ClearIfEmpty() {
                        string text = floatField.text?.Trim() ?? "";
                        if (text != "" && text != "-") {
                            return;
                        }
                        var limit = RigRange(field);
                        float rigValue = isMax ? limit.max : limit.min;
                        floatField.SetValueWithoutNotify(rigValue);
                        SetRange(field, isMax, rigValue);
                    }
                    floatField.RegisterCallback<KeyDownEvent>(keyDown => {
                        if (keyDown.keyCode == KeyCode.Return || keyDown.keyCode == KeyCode.KeypadEnter) {
                            ClearIfEmpty();
                        }
                    }, TrickleDown.TrickleDown);
                    floatField.RegisterCallback<FocusInEvent>(focusIn => {
                        focusedRanges.Add(floatField);
                        floatField.style.opacity = 1f;
                    });
                    floatField.RegisterCallback<FocusOutEvent>(focusOut => {
                        ClearIfEmpty();
                        focusedRanges.Remove(floatField);
                        UpdateRanges();
                    }, TrickleDown.TrickleDown);
                    row[column].Clear();
                    row[column].Add(floatField);
                    return floatField;
                }
                var min = Cell(1, false);
                var max = Cell(2, true);
                VAPUI.ContextMenu(row, menu => {
                    serializedObject.Update();
                    VAPUI.ApplyRevertItems(menu, new[] { serializedObject.FindProperty(field) }, Refresh);
                });
                rangeFields.Add((field, row, min, max));
                if (previewing) {
                    var angle = VAPUI.Text("");
                    VAPUI.Grow(angle);
                    angle.style.unityTextAlign = TextAnchor.MiddleRight;
                    row[3].Clear();
                    AngleCell(row);
                    row[3].Add(angle);
                    previewAngles[index] = angle;
                }
                table.Add(row);
            }
            container.Add(table);
            UpdateRanges();
            if (previewing) {
                ApplyPreview();
            }
        }

        void UpdateRanges() {
            if (rangeFields == null) {
                return;
            }
            serializedObject.Update();
            foreach (var (field, row, min, max) in rangeFields) {
                var property = serializedObject.FindProperty(field);
                var limit = RigRange(field);
                bool anyOverride = false;
                foreach (bool isMax in new[] { false, true }) {
                    var floatField = isMax ? max : min;
                    var value = property.FindPropertyRelative(isMax ? nameof(VAPEyeLook.EyeRange.max) : nameof(VAPEyeLook.EyeRange.min));
                    var flag = property.FindPropertyRelative(isMax ? nameof(VAPEyeLook.EyeRange.maxOverridden) : nameof(VAPEyeLook.EyeRange.minOverridden));
                    float rigValue = isMax ? limit.max : limit.min;
                    VAPUI.Set(floatField, flag.boolValue ? value.floatValue : rigValue);
                    if (flag.boolValue || focusedRanges.Contains(floatField)) {
                        floatField.style.opacity = 1f;
                    } else {
                        floatField.style.opacity = 0.6f;
                    }
                    bool fieldOverride = value.prefabOverride || flag.prefabOverride;
                    VAPUI.SetOverride(floatField, fieldOverride);
                    anyOverride |= fieldOverride;
                }
                VAPUI.SetBar(row, anyOverride);
            }
        }

        (string name, float min, float max) RigRange(string field) {
            string muscle = EyeLookBuild.Ranges.First(row => row.field == field).muscle;
            return rig.FirstOrDefault(limit => limit.name == muscle);
        }

        void SetRange(string field, bool isMax, float value) {
            var property = VAPEditorGUI.Fresh(serializedObject, field);
            var flag = property.FindPropertyRelative(isMax ? nameof(VAPEyeLook.EyeRange.maxOverridden) : nameof(VAPEyeLook.EyeRange.minOverridden));
            var stored = property.FindPropertyRelative(isMax ? nameof(VAPEyeLook.EyeRange.max) : nameof(VAPEyeLook.EyeRange.min));
            var limit = RigRange(field);
            float rigValue = isMax ? limit.max : limit.min;
            float clamped = isMax ? Mathf.Clamp(value, 0f, 180f) : Mathf.Clamp(value, -180f, 0f);
            flag.boolValue = !Mathf.Approximately(clamped, rigValue);
            stored.floatValue = flag.boolValue ? clamped : rigValue;
            serializedObject.ApplyModifiedProperties();
            Refresh();
        }

        void ApplyPreview() {
            if (!Previewing || limits == null) {
                return;
            }
            PreviewEditor = this;
            var limited = Limited(limits, preview);
            limitedPreview = limited;
            var muscles = new List<(string, float)>();
            for (int index = 0; index < limits.Length; index++) {
                float value = limited[index];
                float angle = Angle(value, limits[index].min, limits[index].max);
                var limit = rig.FirstOrDefault(candidate => candidate.name == limits[index].name);
                float muscle;
                if (limit.name == null) {
                    muscle = value;
                } else if (angle >= 0f) {
                    muscle = limit.max > 0.01f ? angle / limit.max : 0f;
                } else {
                    muscle = limit.min < -0.01f ? angle / -limit.min : 0f;
                }
                muscles.Add((limits[index].name, muscle));
            }
            EyeLookPreview.Apply(muscles);
            UpdatePreviewRows();
        }

        void UpdatePreviewRows() {
            if (previewAngles == null || preview == null) {
                return;
            }
            for (int index = 0; index < previewAngles.Length; index++) {
                float value = limitedPreview != null && index < limitedPreview.Length ? limitedPreview[index] : preview[index];
                previewAngles[index].text = $"{Angle(value, limits[index].min, limits[index].max):0.#}{Deg}";
            }
        }


        void Write(string array, int index, Action<SerializedProperty> set) {
            var list = VAPEditorGUI.Fresh(serializedObject, array);
            if (index < 0 || index >= list.arraySize) {
                return;
            }
            set(list.GetArrayElementAtIndex(index));
            serializedObject.ApplyModifiedProperties();
            Refresh();
        }

        void Sides(string array, int index, int side) {
            Write(array, index, property => {
                property.FindPropertyRelative("useLeft").boolValue = side != 1;
                property.FindPropertyRelative("useRight").boolValue = side != 0;
            });
        }

        class EntryRow : VAPListRow {
            internal VisualElement First, Second;
            internal Button Test;
            internal TextField Name;
            internal PopupField<string> Side;
            internal Slider Amount;
            internal PopupField<string> Direction;
            internal Image Warning;
        }

        EntryRow BlendshapeRow(string array, string nameField) {
            var row = new EntryRow();
            var search = VAPUI.SearchButton("Pick a blendshape from the avatar", "Blendshape", "No blendshapes on this avatar",
                () => VAPParameterBehaviorsEditor.AvatarBlendshapes(VAPAvatar.Descriptor(Target)),
                value => Write(array, row.Index, property => property.FindPropertyRelative(nameField).stringValue = value));
            return NewRow(array, nameField, search, row);
        }

        void BindBlendshape(EntryRow row, SerializedProperty entry, string nameField, bool plain) {
            var shape = entry.FindPropertyRelative(nameField);
            VAPUI.Set(row.Name, shape.stringValue);
            VAPUI.SetOverride(row.Name, !plain && shape.prefabOverride);
            VAPUI.SetStatus(row.Warning, BlendshapeProblem(shape.stringValue));
            SetSides(row, entry, plain);
        }

        EntryRow NewRow(string array, string nameField, Button search, EntryRow row) {
            row.Root.style.paddingTop = 3f;
            row.Root.style.paddingLeft = 5f;
            row.Root.style.paddingBottom = 4f;
            row.First = VAPUI.Row();
            row.First.style.height = VAPUI.Line;
            row.Name = new TextField();
            VAPUI.Grow(row.Name);
            row.Name.style.marginLeft = row.Name.style.marginRight = 0f;
            row.Name.RegisterValueChangedCallback(change => Write(array, row.Index, property => property.FindPropertyRelative(nameField).stringValue = change.newValue));
            row.Warning = VAPUI.FieldStatus(row.Name);
            row.Side = VAPUI.Inline(new PopupField<string>(SideNames, 2));
            row.Side.style.width = 90f;
            row.Side.style.marginLeft = 0f;
            row.Side.style.marginRight = 4f;
            row.Side.RegisterValueChangedCallback(change => Sides(array, row.Index, Mathf.Max(0, SideNames.IndexOf(change.newValue))));
            row.First.Add(row.Side);
            row.First.Add(row.Name);
            row.First.Add(search);
            row.Root.Add(row.First);
            return row;
        }

        static void SetSides(EntryRow row, SerializedProperty entry, bool plain) {
            var property = entry.FindPropertyRelative("useLeft");
            var useRight = entry.FindPropertyRelative("useRight");
            int side = SideIndex(property.boolValue, useRight.boolValue);
            if (row.Side.index != side) {
                row.Side.SetValueWithoutNotify(SideNames[side]);
            }
            VAPUI.SetOverride(row.Side, !plain && (property.prefabOverride || useRight.prefabOverride));
        }

        EntryRow MakeFade() {
            var row = BlendshapeRow(FadesName, nameof(VAPEyeLook.Fade.blendshape));
            row.Test = VAPUI.IconButton(VAPUI.EyeIcon, "Preview this blendshape", () => {
                ClickTest(row.Index);
            });
            row.Test.AddToClassList(PreviewClass);
            row.Test.style.marginLeft = 0f;
            row.Test.style.marginRight = 4f;
            row.First.Insert(0, row.Test);
            row.Second = VAPUI.Row();
            row.Second.style.height = VAPUI.Line;
            row.Second.style.marginTop = 2f;
            row.Second.Add(VAPUI.Text("Fade"));
            row.Amount = new Slider(0f, 1f) { showInputField = true };
            VAPUI.Grow(row.Amount);
            row.Amount.style.marginLeft = 0f;
            row.Amount.RegisterValueChangedCallback(change => Write(FadesName, row.Index, property => property.FindPropertyRelative(nameof(VAPEyeLook.Fade.amount)).floatValue = change.newValue));
            row.Second.Add(row.Amount);
            row.Direction = VAPUI.Inline(new PopupField<string>(DirectionNames, 0));
            row.Direction.style.width = 92f;
            row.Direction.style.marginLeft = 4f;
            row.Direction.style.marginRight = 0f;
            row.Direction.RegisterValueChangedCallback(change => Write(FadesName, row.Index, property => property.FindPropertyRelative(nameof(VAPEyeLook.Fade.direction)).enumValueIndex = Mathf.Max(0, DirectionNames.IndexOf(change.newValue))));
            row.Second.Add(row.Direction);
            row.Root.Add(row.Second);
            return row;
        }

        void BindFade(EntryRow row, SerializedProperty entry, bool plain) {
            var amount = entry.FindPropertyRelative(nameof(VAPEyeLook.Fade.amount));
            var direction = entry.FindPropertyRelative(nameof(VAPEyeLook.Fade.direction));
            bool previewing = Previewing;
            VAPUI.SetVisible(row.Test, previewing);
            VAPUI.Toggled(row.Test, previewing && (testLeft == row.Index || testRight == row.Index));
            row.Second.style.paddingLeft = previewing ? 24f : 0f;
            BindBlendshape(row, entry, nameof(VAPEyeLook.Fade.blendshape), plain);
            VAPUI.Set(row.Amount, amount.floatValue);
            VAPUI.SetOverride(row.Amount, !plain && amount.prefabOverride);
            int index = Mathf.Clamp(direction.enumValueIndex, 0, DirectionNames.Count - 1);
            if (row.Direction.index != index) {
                row.Direction.SetValueWithoutNotify(DirectionNames[index]);
            }
            VAPUI.SetOverride(row.Direction, !plain && direction.prefabOverride);
        }

        HashSet<string> AvatarShapes() {
            var descriptor = Target != null ? VAPAvatar.Descriptor(Target) : null;
            var renderers = descriptor != null ? descriptor.GetComponentsInChildren<SkinnedMeshRenderer>(true) : new SkinnedMeshRenderer[0];
            string key = string.Join(",", renderers.Select(renderer => renderer.sharedMesh != null ? renderer.sharedMesh.GetInstanceID() : 0));
            if (key != avatarShapesKey) {
                avatarShapesKey = key;
                avatarShapes = new HashSet<string>(renderers.Where(renderer => renderer != null).SelectMany(renderer => Blendshapes.Names(renderer.sharedMesh)));
            }
            return avatarShapes ?? new HashSet<string>();
        }

        static void AddFade(SerializedProperty entry) {
            entry.FindPropertyRelative(nameof(VAPEyeLook.Fade.blendshape)).stringValue = "";
            entry.FindPropertyRelative(nameof(VAPEyeLook.Fade.amount)).floatValue = 0f;
            entry.FindPropertyRelative(nameof(VAPEyeLook.Fade.useLeft)).boolValue = true;
            entry.FindPropertyRelative(nameof(VAPEyeLook.Fade.useRight)).boolValue = true;
            entry.FindPropertyRelative(nameof(VAPEyeLook.Fade.direction)).enumValueIndex = (int)VAPEyeLook.FadeDirection.Vertical;
        }

        internal static List<(string group, string[] names)> AvatarParameters(VRCAvatarDescriptor descriptor) {
            var groups = new List<(string group, string[] names)>();
            if (descriptor == null) {
                return groups;
            }
            string[] Outputs<T>() where T : VAPSmoothing => descriptor.GetComponentsInChildren<T>(true)
                .Select(item => ContactSmoothingBuild.Output(item, ContactSmoothingBuild.Input(item)))
                .Where(parameter => !string.IsNullOrEmpty(parameter))
                .Distinct().OrderBy(parameter => parameter).ToArray();
            var components = descriptor.GetComponentsInChildren<Component>(true).Where(component => component != null).ToList();
            string[] Sources(string type) => components.Where(component => component.GetType().Name == type)
                .SelectMany(ContactSmoothingBuild.SourceParameters)
                .Distinct().OrderBy(parameter => parameter).ToArray();
            foreach (var group in new[] {
                ("Contact Smoothing", Outputs<VAPContactSmoothing>()), ("PhysBone Smoothing", Outputs<VAPPhysBoneSmoothing>()),
                ("Contacts", Sources(ContactSmoothingBuild.ReceiverType)), ("PhysBones", Sources(ContactSmoothingBuild.PhysBoneType)),
                ("Random Trigger", descriptor.GetComponentsInChildren<VAPRandomTrigger>(true).SelectMany(RandomTriggerBuild.Outputs).Select(output => output.parameter).Distinct().OrderBy(parameter => parameter).ToArray()),
            }) {
                if (group.Item2.Length > 0) {
                    groups.Add(group);
                }
            }
            return groups;
        }

        static float[] Limited((string name, float min, float max)[] limits, float[] values) {
            float Get(string name) {
                int index = Array.FindIndex(limits, limit => limit.name == name);
                return index >= 0 && index < values.Length ? values[index] : 0f;
            }
            var look = EyeLookPreview.Evaluate(new[] { -Get("Left Eye In-Out"), Get("Left Eye Down-Up"), Get("Right Eye In-Out"), Get("Right Eye Down-Up") });
            var result = new float[limits.Length];
            for (int index = 0; index < limits.Length; index++) {
                switch (limits[index].name) {
                    case "Left Eye In-Out":
                        result[index] = -look[0];
                        break;
                    case "Left Eye Down-Up":
                        result[index] = look[1];
                        break;
                    case "Right Eye In-Out":
                        result[index] = look[2];
                        break;
                    case "Right Eye Down-Up":
                        result[index] = look[3];
                        break;
                }
            }
            return result;
        }

        static float Angle(float value, float min, float max) => value >= 0f ? value * max : -value * min;

        static IEnumerable<(string name, float min, float max)> EyeLimits(Avatar avatar, HumanBodyBones bone) {
            string humanName = HumanTrait.BoneName[(int)bone];
            var human = avatar.humanDescription.human.FirstOrDefault(humanBone => humanBone.humanName == humanName);
            for (int axis = 0; axis < 3; axis++) {
                int muscle = HumanTrait.MuscleFromBone((int)bone, axis);
                if (muscle < 0) {
                    continue;
                }
                bool defaults = human.humanName == null || human.limit.useDefaultValues;
                float min = defaults ? HumanTrait.GetMuscleDefaultMin(muscle) : human.limit.min[axis];
                float max = defaults ? HumanTrait.GetMuscleDefaultMax(muscle) : human.limit.max[axis];
                yield return (HumanTrait.MuscleName[muscle], min, max);
            }
        }
    }
}
