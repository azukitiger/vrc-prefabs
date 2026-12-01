#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;

namespace VAP.Editor {
    [CustomEditor(typeof(VAPEyeLook))]
    public class VAPEyeLookEditor : UnityEditor.Editor {
        System.Collections.Generic.Dictionary<string, (string name, string[] paths)> found;
        string foundKey;
        float[] preview;
        float[] limitedPreview;
        bool previewDirty;
        int testing = -1;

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
            testing = -1;
        }

        void ClearFound() {
            found = null;
        }

        static System.Collections.Generic.HashSet<OldPrefab> Compatible(VAPEyeLook c) {
            var descriptor = VAPAvatar.Descriptor(c);
            return EyeLookBuild.Compatible(descriptor != null ? descriptor.gameObject : null);
        }

        System.Collections.Generic.Dictionary<string, (string name, string[] paths)> Found(VAPEyeLook c) {
            var names = EyeLookBuild.ShapeNames(c);
            string key = string.Join("|", names.Values);
            if (found == null || key != foundKey) {
                foundKey = key;
                var descriptor = VAPAvatar.Descriptor(c);
                var meshes = descriptor != null ? EyeLookBuild.ShapeMeshes(descriptor.gameObject, names.Values) : new System.Collections.Generic.List<(string path, Mesh mesh)>();
                found = EyeLookBuild.BlendShapes.ToDictionary(shape => shape, shape => (names[shape], meshes.Where(m => m.mesh.GetBlendShapeIndex(names[shape]) >= 0).Select(m => m.path).ToArray()));
            }
            return found;
        }

        public override VisualElement CreateInspectorGUI() {
            var root = new VisualElement();
            root.Add(new IMGUIContainer(DrawWarning));
            root.Add(ShapeFoldout("EyeLook", "Eye Look Blendshapes", 0));
            root.Add(ShapeFoldout("EyeRotate", "Eye Rotate Blendshapes", 8));
            root.Add(new IMGUIContainer(DrawMiddle));
            root.Add(new VAPFoldout("VAP.EyeLook.Fade", DrawFadeBar, DrawFadeBody, null, true, false) {
                Overrides = () => {
                    if (target == null || fadePreviewing) {
                        return new SerializedProperty[0];
                    }
                    serializedObject.Update();
                    return new[] { serializedObject.FindProperty(nameof(VAPEyeLook.verticalEaseOuts)) };
                },
            }.Root);
            root.Add(new VAPFoldout("VAP.EyeLook.ForceBlink", DrawForceBlinkBar, DrawForceBlinkBody, null, true, false) {
                Overrides = () => {
                    if (target == null) {
                        return new SerializedProperty[0];
                    }
                    serializedObject.Update();
                    return new[] { serializedObject.FindProperty(nameof(VAPEyeLook.forceBlinks)) };
                },
            }.Root);
            root.Add(new IMGUIContainer(DrawParameters));
            VAPInspectorHeader.Attach(root, "VRC Eye Look", this);
            return VAPPrefabLock.AddEditButton(root, this);
        }

        VisualElement ShapeFoldout(string key, string title, int start) =>
            new VAPFoldout("VAP.EyeLook." + key, bar => DrawShapesBar(bar, title, start), () => DrawShapes(start), null, true, false) {
                Overrides = () => {
                    if (target == null) {
                        return new SerializedProperty[0];
                    }
                    serializedObject.Update();
                    return EyeLookBuild.ShapeFields.Skip(start).Take(8).Select(serializedObject.FindProperty).ToArray();
                },
            }.Root;

        void DrawShapesBar(Rect bar, string title, int start) {
            if (target == null) {
                return;
            }
            var shapes = Found((VAPEyeLook)target);
            int count = EyeLookBuild.BlendShapes.Skip(start).Take(8).Count(s => shapes[s].paths.Length > 0);
            serializedObject.Update();
            bool changed = EyeLookBuild.ShapeFields.Skip(start).Take(8).Any(f => VRCFuryWrap.Changed(serializedObject.FindProperty(f)));
            VRCFuryWrap.BarLabels(bar, bar.x, title, count + "/8 Found", 0.6f, changed);
        }

        void DrawFadeBar(Rect bar) {
            if (target == null) {
                return;
            }
            serializedObject.Update();
            var list = serializedObject.FindProperty(nameof(VAPEyeLook.verticalEaseOuts));
            VRCFuryWrap.BarLabels(bar, bar.x, "Eye Look Fade", list.arraySize + (list.arraySize == 1 ? " Blendshape" : " Blendshapes"), 0.6f, VRCFuryWrap.Changed(list));
        }

        void DrawForceBlinkBar(Rect bar) {
            if (target == null) {
                return;
            }
            serializedObject.Update();
            var list = serializedObject.FindProperty(nameof(VAPEyeLook.forceBlinks));
            VRCFuryWrap.BarLabels(bar, bar.x, "Eye Look Force Blink", list.arraySize + (list.arraySize == 1 ? " Parameter" : " Parameters"), 0.6f, VRCFuryWrap.Changed(list));
        }

        void DrawForceBlinkBody() {
            if (target != null) {
                DrawForceBlinks((VAPEyeLook)target);
            }
        }

        void DrawFadeBody() {
            if (target != null) {
                DrawFades((VAPEyeLook)target);
            }
        }

        void DrawWarning() {
            if (target == null) {
                return;
            }
            var kinds = Compatible((VAPEyeLook)target);
            if (kinds.Count > 0) {
                EditorGUILayout.HelpBox("The old parameter names are used for " + string.Join(" and ", kinds.OrderBy(k => k).Select(EyeLookBuild.Label)) +
                    " because this avatar has a VRC Eye Look Deprecated Compatibility component.", MessageType.Warning);
            }
        }

        void DrawMiddle() {
            if (target == null) {
                return;
            }
            var c = (VAPEyeLook)target;
            DrawMovement(VAPAvatar.Descriptor(c));
            DrawRotations(c);
        }

        void DrawParameters() {
            if (target == null) {
                return;
            }
            var kinds = Compatible((VAPEyeLook)target);
            foreach (var group in EyeLookBuild.Fields.Select(f => f.group).Distinct()) {
                var rows = EyeLookBuild.Fields.Where(f => f.group == group && !Hidden.Contains(f.key))
                    .Select(f => (name: EyeLookBuild.Used(f, kinds), f))
                    .Where(r => r.name != null)
                    .Select(r => (new[] { r.name, r.f.type, r.f.range }, r.name != r.f.name)).ToArray();
                if (rows.Length == 0) {
                    continue;
                }
                EditorGUILayout.Space();
                EditorGUILayout.LabelField(group, EditorStyles.boldLabel);
                Table(new[] { "Parameter", "Type", "Range" }, ParameterColumns, rows, true);
            }
        }

        static readonly string[] Hidden = { "vFadeL", "vFadeR", "fadeL", "fadeR", "overL", "overR" };

        void DrawRotations(VAPEyeLook c) {
            var descriptor = VAPAvatar.Descriptor(c);
            if (descriptor == null) {
                return;
            }
            bool fromDescriptor = VAPEyeLook.UsesDescriptor(descriptor);
            var animator = descriptor.GetComponent<Animator>();
            var avatar = animator != null ? animator.avatar : null;
            bool human = avatar != null && avatar.isHuman;
            bool previewing = preview != null && EyeLookPreview.Active && EyeLookPreview.Owner == c;
            if (preview != null && !previewing) {
                preview = null;
                testing = -1;
            }
            EditorGUILayout.Space();
            var header = EditorGUILayout.GetControlRect();
            EditorGUI.LabelField(header, "Eye Rotations (" + (fromDescriptor ? "Avatar Descriptor" : "Rig") + ")", EditorStyles.boldLabel);
            if (human && !EditorApplication.isPlayingOrWillChangePlaymode) {
                var button = new Rect(header.xMax - 60f, header.y, 60f, header.height);
                bool toggled = GUI.Toggle(button, previewing, "Preview", EditorStyles.miniButton);
                if (toggled != previewing) {
                    if (toggled && EyeLookPreview.Start(c, animator)) {
                        preview = new float[4];
                        limitedPreview = null;
                        testing = -1;
                        previewing = true;
                    } else {
                        StopPreview();
                        previewing = false;
                    }
                }
            }
            if (!fromDescriptor && !human) {
                EditorGUILayout.HelpBox("The avatar has no humanoid rig, so the eyes can't be turned with muscles.", MessageType.Warning);
                return;
            }
            var limits = (fromDescriptor ? EyeLookBuild.DescriptorLimits(descriptor.customEyeLookSettings)
                : EyeLimits(avatar, HumanBodyBones.LeftEye).Concat(EyeLimits(avatar, HumanBodyBones.RightEye))).ToArray();
            if (!previewing) {
                Table(new[] { "Muscle", "Range" }, RotationColumns, limits.Select(l => (new[] { l.name, $"{l.min:0.#}{Deg} to {l.max:0.#}{Deg}" }, false)).ToArray(), false);
                if (fromDescriptor) {
                    EditorGUILayout.HelpBox("The eye rotations are using the avatar descriptor's eye bones and rotation states. Click the button below to go back to the rig's eye rotations.", MessageType.Info);
                    if (GUILayout.Button("Use Rig Eye Rotations")) {
                        UseRig(descriptor);
                    }
                } else if (human) {
                    EditorGUILayout.HelpBox("To set custom eye rotations, set the avatar's eye bones and their rotation states.", MessageType.Info);
                    if (GUILayout.Button("Set Up Custom Eye Rotations")) {
                        SetUpCustom(descriptor, animator);
                    }
                }
                return;
            }
            var rig = human ? EyeLimits(avatar, HumanBodyBones.LeftEye).Concat(EyeLimits(avatar, HumanBodyBones.RightEye)).ToArray() : limits;
            bool changed = false;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) {
                Row(new[] { "Muscle", "Range", "Preview", "" }, PreviewColumns, EditorStyles.miniBoldLabel, false, false, false);
                var line = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
                if (Event.current.type == EventType.Repaint) {
                    EditorGUI.DrawRect(line, EditorGUIUtility.isProSkin ? new Color(1f, 1f, 1f, 0.12f) : new Color(0f, 0f, 0f, 0.15f));
                }
                for (int i = 0; i < limits.Length && i < preview.Length; i++) {
                    var l = limits[i];
                    float angle = Angle(limitedPreview != null && i < limitedPreview.Length ? limitedPreview[i] : preview[i], l.min, l.max);
                    var rect = Row(new[] { l.name, $"{l.min:0.#}{Deg} to {l.max:0.#}{Deg}", "", $"{angle:0.#}{Deg}" }, PreviewColumns, EditorStyles.label, i % 2 == 1, false, false);
                    float x = rect.x + 2f + Mathf.Round((rect.width - 4f) * (PreviewColumns[0] + PreviewColumns[1]));
                    var slider = new Rect(x, rect.y, Mathf.Round((rect.width - 4f) * PreviewColumns[2]) - 8f, rect.height);
                    float value = GUI.HorizontalSlider(slider, preview[i], -1f, 1f);
                    if (Mathf.Abs(value) < 0.03f) {
                        value = 0f;
                    }
                    if (value != preview[i]) {
                        preview[i] = value;
                        changed = true;
                    }
                }
            }
            if (changed || previewDirty) {
                previewDirty = false;
                var limited = Limited(limits, preview);
                limitedPreview = limited;
                var muscles = new System.Collections.Generic.List<(string, float)>();
                for (int i = 0; i < limits.Length; i++) {
                    float v = limited[i];
                    float angle = Angle(v, limits[i].min, limits[i].max);
                    var r = rig.FirstOrDefault(x => x.name == limits[i].name);
                    float muscle = r.name == null ? v : angle >= 0f ? (r.max > 0.01f ? angle / r.max : 0f) : (r.min < -0.01f ? angle / -r.min : 0f);
                    muscles.Add((limits[i].name, muscle));
                }
                EyeLookPreview.Apply(muscles);
            }
        }

        UnityEditorInternal.ReorderableList fadeList;
        bool fadePreviewing;

        void DrawFades(VAPEyeLook c) {
            var descriptor = VAPAvatar.Descriptor(c);
            fadePreviewing = preview != null && EyeLookPreview.Active && EyeLookPreview.Owner == c;
            EditorGUILayout.Space();
            serializedObject.Update();
            var list = serializedObject.FindProperty(nameof(VAPEyeLook.verticalEaseOuts));
            if (fadeList == null || fadeList.serializedProperty == null || fadeList.serializedProperty.propertyPath != list.propertyPath || fadeList.serializedProperty.serializedObject != serializedObject) {
                fadeList = new UnityEditorInternal.ReorderableList(serializedObject, list, true, false, true, false) {
                    headerHeight = 2f,
                    elementHeight = RowHeight,
                };
                fadeList.drawElementCallback = (rect, index, active, focused) => DrawFadeEntry(rect, index, descriptor);
                fadeList.onAddCallback = l => {
                    var array = l.serializedProperty;
                    array.arraySize++;
                    var entry = array.GetArrayElementAtIndex(array.arraySize - 1);
                    entry.FindPropertyRelative(nameof(VAPEyeLook.Fade.blendshape)).stringValue = "";
                    entry.FindPropertyRelative(nameof(VAPEyeLook.Fade.amount)).floatValue = 0f;
                    entry.FindPropertyRelative(nameof(VAPEyeLook.Fade.useLeft)).boolValue = true;
                    entry.FindPropertyRelative(nameof(VAPEyeLook.Fade.useRight)).boolValue = true;
                    entry.FindPropertyRelative(nameof(VAPEyeLook.Fade.direction)).enumValueIndex = (int)VAPEyeLook.FadeDirection.Vertical;
                };
                fadeList.onReorderCallback = l => testing = -1;
            }
            fadeList.serializedProperty = list;
            fadeList.displayAdd = !fadePreviewing;
            fadeRemove = -1;
            fadeSource = VAPEditorGUI.SourceArraySize(list);
            fadeList.DoLayoutList();
            VAPEditorGUI.PlainRow = false;
            if (fadeRemove >= 0 && fadeRemove < list.arraySize) {
                list.DeleteArrayElementAtIndex(fadeRemove);
                FadeRemoved(fadeRemove);
                Deleted(list.name);
            }
            serializedObject.ApplyModifiedProperties();
            if (!fadePreviewing) {
                return;
            }
            var entryData = testing >= 0 && testing < c.verticalEaseOuts.Count ? c.verticalEaseOuts[testing] : null;
            string testShape = entryData != null && !string.IsNullOrEmpty(entryData.blendshape) ? entryData.blendshape : null;
            float testLeft = entryData != null ? entryData.Left : 0f;
            float testRight = entryData != null ? entryData.Right : 0f;
            bool testAll = entryData != null && entryData.direction == VAPEyeLook.FadeDirection.All;
            if (testShape != EyeLookPreview.TestShape || testShape != null && (testLeft != lastTestLeft || testRight != lastTestRight || testAll != lastTestAll)) {
                EyeLookPreview.Test(testShape, testLeft, testRight, testAll);
                lastTestLeft = testLeft;
                lastTestRight = testRight;
                lastTestAll = testAll;
                previewDirty = true;
                Repaint();
            }
        }

        int fadeRemove = -1;
        static GUIStyle sideLeft, sideRight;

        void PropertyMenu(SerializedProperty prop, string array = null, int index = -1, bool canDelete = true) {
            var menu = new GenericMenu();
            void Rehide() => WrappedToggles.Rehide(target as Component);
            VAPEditorGUI.AddApplyItems(menu, prop, true, Rehide);
            var revert = new GUIContent("Revert");
            if (prop.prefabOverride) {
                menu.AddItem(revert, false, () => {
                    prop.serializedObject.Update();
                    var current = prop.serializedObject.FindProperty(prop.propertyPath);
                    if (current != null && current.prefabOverride) {
                        PrefabUtility.RevertPropertyOverride(current, InteractionMode.UserAction);
                        Rehide();
                    }
                });
            }
            if (array != null && !canDelete) {
                menu.AddDisabledItem(new GUIContent("Delete"));
            } else if (array != null) {
                menu.AddItem(new GUIContent("Delete"), false, () => {
                    serializedObject.Update();
                    var list = serializedObject.FindProperty(array);
                    if (index < list.arraySize) {
                        list.DeleteArrayElementAtIndex(index);
                        Deleted(array);
                        if (array == nameof(VAPEyeLook.verticalEaseOuts)) {
                            FadeRemoved(index);
                        }
                    }
                });
            }
            menu.ShowAsContext();
        }

        void FadeRemoved(int index) {
            if (testing == index) {
                testing = -1;
            } else if (testing > index) {
                testing--;
            }
        }

        static (Rect left, Rect right) SideRects(float xMax, Rect row) {
            sideLeft ??= new GUIStyle(EditorStyles.miniButtonLeft);
            sideRight ??= new GUIStyle(EditorStyles.miniButtonRight);
            float rightWidth = sideRight.CalcSize(RightTip).x + 12f;
            float leftWidth = sideLeft.CalcSize(LeftTip).x + 12f;
            var right = new Rect(xMax - rightWidth, row.y, rightWidth, row.height);
            return (new Rect(right.x - leftWidth, row.y, leftWidth, row.height), right);
        }

        static void SideButtons(Rect leftButton, Rect rightButton, SerializedProperty useLeft, SerializedProperty useRight) {
            sideLeft ??= new GUIStyle(EditorStyles.miniButtonLeft);
            sideRight ??= new GUIStyle(EditorStyles.miniButtonRight);
            bool l = useLeft.boolValue;
            bool r = useRight.boolValue;
            VAPEditorGUI.BeginField(leftButton, useLeft);
            bool pressLeft = GUI.Toggle(leftButton, l, LeftTip, sideLeft) != l;
            VAPEditorGUI.EndField();
            VAPEditorGUI.BeginField(rightButton, useRight);
            bool pressRight = GUI.Toggle(rightButton, r, RightTip, sideRight) != r;
            VAPEditorGUI.EndField();
            if (pressLeft) {
                (l, r) = Press(l, r);
            } else if (pressRight) {
                (r, l) = Press(r, l);
            }
            if (l != useLeft.boolValue) {
                useLeft.boolValue = l;
            }
            if (r != useRight.boolValue) {
                useRight.boolValue = r;
            }
        }

        static float Line => EditorGUIUtility.singleLineHeight;
        static float RowHeight => Line * 2f + 8f;

        static Rect FirstLine(Rect rect) => new Rect(rect.x, rect.y + 3f, rect.width, Line);

        static Rect SecondLine(Rect rect) => new Rect(rect.x, rect.y + 5f + Line, rect.width, Line);

        static float Label(ref float x, float y, string text) {
            var content = new GUIContent(text);
            float width = EditorStyles.label.CalcSize(content).x;
            GUI.Label(new Rect(x, y, width, Line), content, EditorStyles.label);
            x += width + 4f;
            return x;
        }

        void DrawFadeEntry(Rect rect, int index, VRCAvatarDescriptor descriptor) {
            var entry = fadeList.serializedProperty.GetArrayElementAtIndex(index);
            VAPEditorGUI.BeginRow(rect, index >= fadeSource);
            if (VAPEditorGUI.RightClick(new Rect(rect.x - 20f, rect.y, rect.width + 20f, rect.height))) {
                PropertyMenu(entry.Copy(), nameof(VAPEyeLook.verticalEaseOuts), index, !fadePreviewing);
            }
            var shape = entry.FindPropertyRelative(nameof(VAPEyeLook.Fade.blendshape));
            var amount = entry.FindPropertyRelative(nameof(VAPEyeLook.Fade.amount));
            var direction = entry.FindPropertyRelative(nameof(VAPEyeLook.Fade.direction));
            var row = FirstLine(rect);
            float x = row.x;
            if (fadePreviewing) {
                bool on = testing == index;
                bool now = GUI.Toggle(new Rect(x, row.y, 18f, row.height), on, TryTip, EditorStyles.toggle);
                if (now != on) {
                    testing = now ? index : -1;
                }
                x += 20f;
            }

            var (leftButton, rightButton) = SideRects(row.xMax, row);
            var search = new Rect(leftButton.x - 24f, row.y, 20f, row.height);
            var field = new Rect(x, row.y, search.x - x - 2f, row.height);
            VAPEditorGUI.BeginField(field, shape);
            VAPEditorGUI.StringField(field, shape);
            VAPEditorGUI.EndField();
            VAPParameterBehaviorsEditor.SearchButton(search, SearchTip, descriptor, shape);
            SideButtons(leftButton, rightButton, entry.FindPropertyRelative(nameof(VAPEyeLook.Fade.useLeft)), entry.FindPropertyRelative(nameof(VAPEyeLook.Fade.useRight)));

            var second = SecondLine(rect);
            float x2 = x;
            const float gap = 16f;
            const float popupWidth = 80f;

            float dirLabelWidth = EditorStyles.label.CalcSize(new GUIContent("Fade Direction")).x;
            float rightBlockWidth = gap + dirLabelWidth + popupWidth;

            Label(ref x2, second.y, "Fade Value");
            float sliderWidth = Mathf.Max(0f, second.xMax - x2 - rightBlockWidth);
            var slider = new Rect(x2, second.y, sliderWidth, second.height);
            VAPEditorGUI.BeginField(slider, amount);
            EditorGUI.BeginChangeCheck();
            float value = EditorGUI.Slider(slider, amount.floatValue, 0f, 1f);
            if (EditorGUI.EndChangeCheck()) {
                amount.floatValue = value;
            }
            VAPEditorGUI.EndField();

            x2 = slider.xMax + gap;
            Label(ref x2, second.y, "Fade Direction");
            var popup = new Rect(x2, second.y, popupWidth, second.height);
            VAPEditorGUI.BeginField(popup, direction);
            EditorGUI.BeginChangeCheck();
            int picked = EditorGUI.Popup(popup, direction.enumValueIndex, DirectionNames);
            if (EditorGUI.EndChangeCheck()) {
                direction.enumValueIndex = picked;
            }
            VAPEditorGUI.EndField();
        }

        static readonly GUIContent[] DirectionNames = { new GUIContent("Vertical"), new GUIContent("All") };

        static (bool pressed, bool other) Press(bool pressed, bool other) => pressed ? (false, true) : (true, other);

        UnityEditorInternal.ReorderableList forceBlinkList;
        int forceBlinkRemove = -1;
        int forceBlinkSource, fadeSource;

        void DrawForceBlinks(VAPEyeLook c) {
            var descriptor = VAPAvatar.Descriptor(c);
            EditorGUILayout.Space();
            serializedObject.Update();
            var list = serializedObject.FindProperty(nameof(VAPEyeLook.forceBlinks));
            if (forceBlinkList == null || forceBlinkList.serializedProperty == null || forceBlinkList.serializedProperty.propertyPath != list.propertyPath || forceBlinkList.serializedProperty.serializedObject != serializedObject) {
                forceBlinkList = new UnityEditorInternal.ReorderableList(serializedObject, list, true, false, true, false) {
                    headerHeight = 2f,
                    elementHeight = RowHeight,
                };
                forceBlinkList.drawElementCallback = (rect, index, active, focused) => DrawForceBlinkEntry(rect, index, descriptor);
                forceBlinkList.onAddCallback = l => {
                    var array = l.serializedProperty;
                    array.arraySize++;
                    var entry = array.GetArrayElementAtIndex(array.arraySize - 1);
                    entry.FindPropertyRelative(nameof(VAPEyeLook.ForceBlink.parameter)).stringValue = "";
                    entry.FindPropertyRelative(nameof(VAPEyeLook.ForceBlink.inputFrom)).floatValue = 0f;
                    entry.FindPropertyRelative(nameof(VAPEyeLook.ForceBlink.inputTo)).floatValue = 1f;
                    entry.FindPropertyRelative(nameof(VAPEyeLook.ForceBlink.outputFrom)).floatValue = 0f;
                    entry.FindPropertyRelative(nameof(VAPEyeLook.ForceBlink.outputTo)).floatValue = 1f;
                    entry.FindPropertyRelative(nameof(VAPEyeLook.ForceBlink.useLeft)).boolValue = true;
                    entry.FindPropertyRelative(nameof(VAPEyeLook.ForceBlink.useRight)).boolValue = true;
                };
            }
            forceBlinkList.serializedProperty = list;
            forceBlinkRemove = -1;
            forceBlinkSource = VAPEditorGUI.SourceArraySize(list);
            forceBlinkList.DoLayoutList();
            VAPEditorGUI.PlainRow = false;
            if (forceBlinkRemove >= 0 && forceBlinkRemove < list.arraySize) {
                list.DeleteArrayElementAtIndex(forceBlinkRemove);
                Deleted(list.name);
            }
            serializedObject.ApplyModifiedProperties();
        }

        void Deleted(string array) {
            serializedObject.ApplyModifiedProperties();
            ExpressionsOverrides.ClearUnchanged(target, array);
            serializedObject.Update();
        }

        void DrawForceBlinkEntry(Rect rect, int index, VRCAvatarDescriptor descriptor) {
            var entry = forceBlinkList.serializedProperty.GetArrayElementAtIndex(index);
            VAPEditorGUI.BeginRow(rect, index >= forceBlinkSource);
            if (VAPEditorGUI.RightClick(new Rect(rect.x - 20f, rect.y, rect.width + 20f, rect.height))) {
                PropertyMenu(entry.Copy(), nameof(VAPEyeLook.forceBlinks), index);
            }
            var parameter = entry.FindPropertyRelative(nameof(VAPEyeLook.ForceBlink.parameter));
            var row = FirstLine(rect);
            var remover = new Rect(row.xMax - 20f, row.y, 20f, row.height);
            var (leftButton, rightButton) = SideRects(remover.x - 4f, row);
            var pick = new Rect(leftButton.x - 24f, row.y, 20f, row.height);
            var field = new Rect(row.x, row.y, pick.x - row.x - 2f, row.height);
            VAPEditorGUI.BeginField(field, parameter);
            VAPEditorGUI.StringField(field, parameter);
            VAPEditorGUI.EndField();
            if (GUI.Button(pick, ParameterTip, VAPParameterBehaviorsEditor.SearchStyle)) {
                new SearchDropdown("Parameter", "No parameters on this avatar", AvatarParameters(descriptor), VAPEditorGUI.Setter(parameter)).Show(pick);
            }
            SideButtons(leftButton, rightButton, entry.FindPropertyRelative(nameof(VAPEyeLook.ForceBlink.useLeft)), entry.FindPropertyRelative(nameof(VAPEyeLook.ForceBlink.useRight)));

            var second = SecondLine(rect);
            string[] labels = { "Source Min", "Max", "Convert Min", "Max" };
            float labelsWidth = labels.Sum(l => EditorStyles.label.CalcSize(new GUIContent(l)).x + 4f);
            float number = Mathf.Clamp((second.width - labelsWidth - 8f - 8f - 16f) / 4f, 36f, 80f);
            float x = second.x;
            Label(ref x, second.y, labels[0]);
            NumberField(new Rect(x, second.y, number, second.height), entry.FindPropertyRelative(nameof(VAPEyeLook.ForceBlink.inputFrom)));
            x += number + 8f;
            Label(ref x, second.y, labels[1]);
            NumberField(new Rect(x, second.y, number, second.height), entry.FindPropertyRelative(nameof(VAPEyeLook.ForceBlink.inputTo)));
            x += number + 16f;
            Label(ref x, second.y, labels[2]);
            NumberField(new Rect(x, second.y, number, second.height), entry.FindPropertyRelative(nameof(VAPEyeLook.ForceBlink.outputFrom)));
            x += number + 8f;
            Label(ref x, second.y, labels[3]);
            NumberField(new Rect(x, second.y, number, second.height), entry.FindPropertyRelative(nameof(VAPEyeLook.ForceBlink.outputTo)));
        }

        static void NumberField(Rect rect, SerializedProperty prop) {
            VAPEditorGUI.BeginField(rect, prop);
            EditorGUI.BeginChangeCheck();
            float value = EditorGUI.FloatField(rect, prop.floatValue);
            if (EditorGUI.EndChangeCheck()) {
                prop.floatValue = value;
            }
            VAPEditorGUI.EndField();
        }

        static System.Collections.Generic.List<(string group, string[] names)> AvatarParameters(VRCAvatarDescriptor descriptor) {
            var groups = new System.Collections.Generic.List<(string group, string[] names)>();
            if (descriptor == null) {
                return groups;
            }
            string[] Outputs<T>() where T : VAPSmoothing => descriptor.GetComponentsInChildren<T>(true)
                .Select(s => ContactSmoothingBuild.Output(s, ContactSmoothingBuild.Input(s)))
                .Where(p => !string.IsNullOrEmpty(p))
                .Distinct().OrderBy(p => p).ToArray();
            var components = descriptor.GetComponentsInChildren<Component>(true).Where(x => x != null).ToList();
            string[] Sources(string type) => components.Where(x => x.GetType().Name == type)
                .SelectMany(ContactSmoothingBuild.SourceParameters)
                .Distinct().OrderBy(p => p).ToArray();
            foreach (var group in new[] {
                ("Contact Smoothing", Outputs<VAPContactSmoothing>()), ("PhysBone Smoothing", Outputs<VAPPhysBoneSmoothing>()),
                ("Contacts", Sources(ContactSmoothingBuild.ReceiverType)), ("PhysBones", Sources(ContactSmoothingBuild.PhysBoneType)),
            }) {
                if (group.Item2.Length > 0) {
                    groups.Add(group);
                }
            }
            return groups;
        }

        static GUIContent parameterTip;
        static GUIContent ParameterTip => parameterTip ??= new GUIContent(VAPParameterBehaviorsEditor.SearchContent.image, "Pick a parameter from the avatar");

        static readonly GUIContent LeftTip = new GUIContent("Left Eye");
        static readonly GUIContent RightTip = new GUIContent("Right Eye");
        static readonly GUIContent TryTip = new GUIContent("", "Preview this blendshape");
        static GUIContent searchTip;
        static GUIContent SearchTip => searchTip ??= new GUIContent(VAPParameterBehaviorsEditor.SearchContent.image, "Pick a blendshape from the avatar");
        float lastTestLeft, lastTestRight;
        bool lastTestAll;
        static float[] Limited((string name, float min, float max)[] limits, float[] values) {
            float Get(string name) {
                int index = System.Array.FindIndex(limits, l => l.name == name);
                return index >= 0 && index < values.Length ? values[index] : 0f;
            }
            var look = EyeLookPreview.Evaluate(new[] { -Get("Left Eye In-Out"), Get("Left Eye Down-Up"), Get("Right Eye In-Out"), Get("Right Eye Down-Up") });
            var result = new float[limits.Length];
            for (int i = 0; i < limits.Length; i++) {
                switch (limits[i].name) {
                    case "Left Eye In-Out":
                        result[i] = -look[0];
                        break;
                    case "Left Eye Down-Up":
                        result[i] = look[1];
                        break;
                    case "Right Eye In-Out":
                        result[i] = look[2];
                        break;
                    case "Right Eye Down-Up":
                        result[i] = look[3];
                        break;
                }
            }
            return result;
        }

        static readonly string[] EyeLookFoldouts = {
            "VRCSDK3_AvatarDescriptorEditor3_EyeLookFoldout",
            "VRCSDK3_AvatarDescriptorEditor3_EyeTransformFoldout",
            "VRCSDK3_AvatarDescriptorEditor3_EyeRotationFoldout",
        };

        void SetUpCustom(VRCAvatarDescriptor descriptor, Animator animator) {
            StopPreview();
            var states = EyeLookPreview.RigStates(animator);
            Undo.RecordObject(descriptor, "Set Up Custom Eye Rotations");
            var settings = descriptor.customEyeLookSettings;
            settings.leftEye = animator.GetBoneTransform(HumanBodyBones.LeftEye);
            settings.rightEye = animator.GetBoneTransform(HumanBodyBones.RightEye);
            settings.eyeGazeMode = VRCAvatarDescriptor.CustomEyeLookSettings.EyeGazeMode.Both;
            VRCAvatarDescriptor.CustomEyeLookSettings.EyeRotations State(int i) =>
                new VRCAvatarDescriptor.CustomEyeLookSettings.EyeRotations { linked = false, left = states[i].left, right = states[i].right };
            var current = new[] { settings.eyesLookingStraight, settings.eyesLookingUp, settings.eyesLookingDown, settings.eyesLookingLeft, settings.eyesLookingRight };
            if (current.All(r => r == null || Zero(r.left) && Zero(r.right))) {
                settings.eyesLookingStraight = State(0);
                settings.eyesLookingUp = State(1);
                settings.eyesLookingDown = State(2);
                settings.eyesLookingLeft = State(3);
                settings.eyesLookingRight = State(4);
            }
            descriptor.customEyeLookSettings = settings;
            descriptor.enableEyeLook = true;
            PrefabUtility.RecordPrefabInstancePropertyModifications(descriptor);
            foreach (var key in EyeLookFoldouts) {
                EditorPrefs.SetBool(key, true);
            }
            Selection.activeGameObject = descriptor.gameObject;
        }

        static bool Zero(Quaternion q) =>
            q.x == 0f && q.y == 0f && q.z == 0f && (q.w == 0f || q.w == 1f || q.w == -1f);

        void UseRig(VRCAvatarDescriptor descriptor) {
            StopPreview();
            Undo.RecordObject(descriptor, "Use Rig Eye Rotations");
            var settings = descriptor.customEyeLookSettings;
            settings.leftEye = null;
            settings.rightEye = null;
            settings.eyeGazeMode = VRCAvatarDescriptor.CustomEyeLookSettings.EyeGazeMode.FaceTracking;
            descriptor.customEyeLookSettings = settings;
            PrefabUtility.RecordPrefabInstancePropertyModifications(descriptor);
        }

        static readonly float[] MovementColumns = { 0.45f, 0.55f };

        static void DrawMovement(VRCAvatarDescriptor descriptor) {
            if (descriptor == null) {
                return;
            }
            EditorGUILayout.Space();
            var header = EditorGUILayout.GetControlRect();
            EditorGUI.LabelField(header, "Eye Movement", EditorStyles.boldLabel);
            var linkContent = new GUIContent("Edit on Avatar Descriptor");
            float linkWidth = EditorStyles.linkLabel.CalcSize(linkContent).x;
            if (EditorGUI.LinkButton(new Rect(header.xMax - linkWidth, header.y, linkWidth, header.height), linkContent)) {
                EditorPrefs.SetBool("VRCSDK3_AvatarDescriptorEditor3_EyeLookFoldout", true);
                EditorPrefs.SetBool("VRCSDK3_AvatarDescriptorEditor3_EyeLookFoldout_Movement", true);
                Selection.activeGameObject = descriptor.gameObject;
            }
            var movement = descriptor.customEyeLookSettings.eyeMovement;
            Table(new[] { "Setting", "Value" }, MovementColumns, new[] {
                (new[] { "Eye Darting", $"{movement.excitement:0.0} (Calm 0, Excited 1)" }, false),
                (new[] { "Eye Contact", $"{movement.confidence:0.0} (Shy 0, Confident 1)" }, false),
            }, false);
        }

        static float Angle(float value, float min, float max) => value >= 0f ? value * max : -value * min;

        static readonly float[] PreviewColumns = { 0.3f, 0.22f, 0.33f, 0.15f };

        static readonly float[] ParameterColumns = { 0.6f, 0.15f, 0.25f };
        static readonly float[] RotationColumns = { 0.45f, 0.55f };

        static void Table(string[] headers, float[] widths, (string[] cells, bool renamed)[] rows, bool selectable) {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) {
                Row(headers, widths, EditorStyles.miniBoldLabel, false, false, false);
                var line = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
                if (Event.current.type == EventType.Repaint) {
                    EditorGUI.DrawRect(line, EditorGUIUtility.isProSkin ? new Color(1f, 1f, 1f, 0.12f) : new Color(0f, 0f, 0f, 0.15f));
                }
                for (int i = 0; i < rows.Length; i++) {
                    Row(rows[i].cells, widths, EditorStyles.label, i % 2 == 1, selectable, rows[i].renamed);
                }
            }
        }

        const string RenamedIcon = "console.warnicon.sml";
        static GUIContent renamedIcon;

        static Rect Row(string[] cells, float[] widths, GUIStyle style, bool shaded, bool selectable, bool renamed) {
            var rect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);
            if (shaded && Event.current.type == EventType.Repaint) {
                EditorGUI.DrawRect(rect, EditorGUIUtility.isProSkin ? new Color(1f, 1f, 1f, 0.04f) : new Color(0f, 0f, 0f, 0.05f));
            }
            float x = rect.x + 2f;
            float width = rect.width - 4f;
            for (int i = 0; i < cells.Length; i++) {
                var cell = new Rect(x, rect.y, Mathf.Round(width * widths[i]) - 4f, rect.height);
                x += Mathf.Round(width * widths[i]);
                if (i == 0 && renamed) {
                    renamedIcon ??= new GUIContent(EditorGUIUtility.IconContent(RenamedIcon).image);
                    GUI.Label(new Rect(cell.x, cell.y + (cell.height - 16f) * 0.5f, 16f, 16f), renamedIcon, GUIStyle.none);
                    cell.xMin += 18f;
                }
                if (i == 0 && selectable) {
                    EditorGUI.SelectableLabel(cell, cells[i], style);
                } else {
                    EditorGUI.LabelField(cell, new GUIContent(cells[i]), style);
                }
            }
            return rect;
        }

        static System.Collections.Generic.IEnumerable<(string name, float min, float max)> EyeLimits(Avatar avatar, HumanBodyBones bone) {
            string humanName = HumanTrait.BoneName[(int)bone];
            var human = avatar.humanDescription.human.FirstOrDefault(h => h.humanName == humanName);
            for (int dof = 0; dof < 3; dof++) {
                int muscle = HumanTrait.MuscleFromBone((int)bone, dof);
                if (muscle < 0) {
                    continue;
                }
                bool defaults = human.humanName == null || human.limit.useDefaultValues;
                float min = defaults ? HumanTrait.GetMuscleDefaultMin(muscle) : human.limit.min[dof];
                float max = defaults ? HumanTrait.GetMuscleDefaultMax(muscle) : human.limit.max[dof];
                yield return (HumanTrait.MuscleName[muscle], min, max);
            }
        }

        static readonly string Deg = ((char)176).ToString();

        static GUIContent foundIcon;
        static GUIStyle placeholderStyle;

        void DrawShapes(int start) {
            if (target == null) {
                return;
            }
            foundIcon ??= new GUIContent(EditorGUIUtility.IconContent("TestPassed").image);
            var c = (VAPEyeLook)target;
            var shapes = Found(c);
            var descriptor = VAPAvatar.Descriptor(c);
            serializedObject.Update();
            for (int row = 0; row < 4; row++) {
                var rect = EditorGUILayout.GetControlRect();
                float half = rect.width * 0.5f;
                ShapeCell(new Rect(rect.x, rect.y, half - 4f, rect.height), start + row, shapes, descriptor);
                ShapeCell(new Rect(rect.x + half + 4f, rect.y, half - 4f, rect.height), start + 4 + row, shapes, descriptor);
            }
            serializedObject.ApplyModifiedProperties();
        }

        void ShapeCell(Rect rect, int index, System.Collections.Generic.Dictionary<string, (string name, string[] paths)> shapes, VRCAvatarDescriptor descriptor) {
            string defaultName = EyeLookBuild.BlendShapes[index];
            var prop = serializedObject.FindProperty(EyeLookBuild.ShapeFields[index]);
            if (VAPEditorGUI.RightClick(rect)) {
                PropertyMenu(prop.Copy());
            }
            var entry = shapes[defaultName];
            if (entry.paths.Length > 0) {
                GUI.Label(new Rect(rect.x, rect.y + (rect.height - 16f) * 0.5f, 16f, 16f), new GUIContent(foundIcon.image, string.Join("\n", entry.paths)), GUIStyle.none);
            }
            var search = new Rect(rect.xMax - 20f, rect.y, 20f, rect.height);
            var field = new Rect(rect.x + 20f, rect.y, search.x - rect.x - 22f, rect.height);
            string control = "VAPEyeLookShape" + index;
            var color = GUI.color;
            if (entry.paths.Length == 0) {
                GUI.color = new Color(color.r, color.g, color.b, color.a * 0.6f);
            }
            EditorGUI.BeginProperty(field, GUIContent.none, prop);
            GUI.SetNextControlName(control);
            VAPEditorGUI.StringField(field, prop);
            EditorGUI.EndProperty();
            GUI.color = color;
            if (string.IsNullOrEmpty(prop.stringValue) && GUI.GetNameOfFocusedControl() != control && Event.current.type == EventType.Repaint) {
                if (placeholderStyle == null) {
                    placeholderStyle = new GUIStyle(EditorStyles.label) { padding = new RectOffset(3, 3, 0, 0) };
                    var text = placeholderStyle.normal.textColor;
                    placeholderStyle.normal.textColor = new Color(text.r, text.g, text.b, text.a * 0.5f);
                }
                placeholderStyle.Draw(field, new GUIContent(defaultName), false, false, false, false);
            }
            VAPParameterBehaviorsEditor.SearchButton(search, SearchTip, descriptor, prop);
        }
    }
}
#endif
