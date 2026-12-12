#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3A.Editor;

namespace VAP.Editor {
    [CustomEditor(typeof(VAPParameterBehaviors))]
    [CanEditMultipleObjects]
    public class VAPParameterBehaviorsEditor : UnityEditor.Editor {
        static readonly GUIContent ListLabel = new GUIContent("Parameter Behaviors",
            "Added to the avatar descriptor's face tracking Parameter Behaviors at build time, after the ones already there.");
        static readonly GUIContent TrackingListLabel = new GUIContent("Tracking Key Limits",
            "Each entry limits the blendshapes a Blendshapes Set uses for a tracking key or group of keys. At build time it " +
            "becomes one Limit Blendshape behavior per distinct blendshape, all using the same inputs or expression.");
        static readonly GUIContent CopyAll = new GUIContent("Copy All", "Copy every behavior here, to paste into the avatar descriptor or another component. Tracking Key entries are not included.");
        static readonly GUIContent Paste = new GUIContent("Paste", "Add behaviors copied from the avatar descriptor (Copy All) or another component.");

        const int TabAnimator = 0, TabTrackingKey = 1, TabBlendshape = 2, TabBlendSet = 3;
        static readonly string[] TabNames = { "Animator", "Tracking Key", "Blendshape", "Blend Set" };
        static readonly GUIContent GenerateLabel = new GUIContent("Generate Correctives Based on Tracking Keys",
            "Add Apply to Blendshape behaviors at build time for corrective blendshapes, limited by the limits here.");
        static readonly string[] TabTips =
        {
            "Forward to Animator: sends a value to an animator parameter.",
            "Limits the blendshapes a Blendshapes Set uses for a tracking key or group (LipFunnel, LipFunnelUpper, ...).",
            "Apply to Blendshape, Limit Blendshape (Max) and Limit Blendshape (Min).",
            "Apply Blend Set Weight: drives a Blendshapes Set's weight.",
        };
        const string TabKey = "VAP.ParameterBehaviors.Tab";
        static int Tab {
            get => Mathf.Clamp(SessionState.GetInt(TabKey, 0), 0, TabNames.Length - 1);
            set => SessionState.SetInt(TabKey, value);
        }

        const int ModeForward = 0, ModeBlendSet = 1, ModeApply = 2, ModeLimitMax = 3, ModeLimitMin = 4;
        static readonly int[] BlendshapeModes = { ModeApply, ModeLimitMax, ModeLimitMin };
        static readonly GUIContent[] BlendshapeModeNames =
            { new GUIContent("Apply to Blendshape"), new GUIContent("Limit Blendshape (Max)"), new GUIContent("Limit Blendshape (Min)") };
        static readonly GUIContent[] LimitModeNames =
            { new GUIContent("Limit Blendshape (Max)"), new GUIContent("Limit Blendshape (Min)") };

        static int TabOfMode(int mode) {
            if (mode == ModeForward) {
                return TabAnimator;
            } else if (mode == ModeBlendSet) {
                return TabBlendSet;
            } else {
                return TabBlendshape;
            }
        }
        static int ModeOf(SerializedProperty element) => element.FindPropertyRelative("targetMode").intValue;

        ReorderableList reorderable, trackingList;
        readonly List<int> shown = new List<int>();
        int[] shownSnapshot = new int[0];

        HelpBox multi, note;
        VisualElement single, sharedRow, blendshapeExtras;
        Image setIcon;
        Button copyAll, paste;
        Button[] tabs;
        TextField sharedField;
        Toggle perToggle, generateToggle;
        VisualElement correctivesRoot;

        bool Locked => targets.Any(VAPPrefabLock.IsFromPrefab);

        public override VisualElement CreateInspectorGUI() {
            var root = new VisualElement();
            copyAll = new Button(() => EditorGUIUtility.systemCopyBuffer = FaceTrackingClipboard.SerializeParameterBehaviors(
                Enumerable.Range(0, ((VAPParameterBehaviors)target).parameterBehaviors.Count).Select(BuildCopy).ToList())) {
                text = CopyAll.text,
                tooltip = CopyAll.tooltip,
                style = { width = 70f, marginRight = 0f, borderTopRightRadius = 0f, borderBottomRightRadius = 0f },
            };
            paste = new Button(() => {
                serializedObject.Update();
                PasteBehaviors(serializedObject.FindProperty("parameterBehaviors"));
            }) { text = Paste.text, tooltip = Paste.tooltip, style = { width = 70f, marginLeft = 0f, marginRight = 0f, borderTopLeftRadius = 0f, borderBottomLeftRadius = 0f, borderLeftWidth = 0f } };
            root.Add(VAPUI.Row(VAPUI.Grow(new VisualElement()), copyAll, paste));
            multi = new HelpBox("Select one component to edit its Parameter Behaviors.", HelpBoxMessageType.None);
            root.Add(multi);
            single = new VisualElement();
            root.Add(single);

            sharedField = new TextField(SharedSetLabel.text) { bindingPath = "blendshapesSet", tooltip = SharedSetLabel.tooltip };
            sharedField.AddToClassList(TextField.alignedFieldUssClassName);
            VAPUI.Grow(sharedField);
            setIcon = new Image { style = { width = 16f, height = 16f, flexShrink = 0f, marginRight = 2f } };
            perToggle = new Toggle { text = PerBehaviorLabel.text, tooltip = PerBehaviorLabel.tooltip, bindingPath = "perBehaviorSet" };
            perToggle.style.width = 95f;
            perToggle.style.marginLeft = 6f;
            sharedRow = VAPUI.Row(sharedField, setIcon, perToggle);
            sharedRow.style.marginBottom = 2f;
            single.Add(sharedRow);

            tabs = new Button[TabNames.Length];
            var tabRow = VAPUI.Row();
            for (int position = 0; position < TabNames.Length; position++) {
                int index = position;
                tabs[position] = new Button(() => {
                    Tab = index;
                    if (reorderable != null) {
                        reorderable.index = -1;
                    }
                    if (trackingList != null) {
                        trackingList.index = -1;
                    }
                    Refresh();
                }) { tooltip = TabTips[position] };
                VAPUI.Grow(tabs[position]);
                tabs[position].style.marginLeft = tabs[position].style.marginRight = 0f;
                tabRow.Add(tabs[position]);
            }
            single.Add(tabRow);
            note = new HelpBox("Some entries have a problem. Hover the warning icon in the field for details.", HelpBoxMessageType.Warning);
            single.Add(note);
            single.Add(new IMGUIContainer(DrawLists));
            blendshapeExtras = new VisualElement();
            generateToggle = new Toggle { text = GenerateLabel.text, tooltip = GenerateLabel.tooltip, bindingPath = nameof(VAPParameterBehaviors.generateCorrectives) };
            blendshapeExtras.Add(generateToggle);
            correctivesRoot = correctives.Build();
            blendshapeExtras.Add(correctivesRoot);
            single.Add(blendshapeExtras);
            Refresh();
            VAPUI.Every(root, 250, Refresh);
            VAPInspectorHeader.Attach(root, "VRC Face Tracking Parameter Behaviors", this);
            return VAPPrefabLock.AddEditButton(root, this);
        }

        void Refresh() {
            if (target == null) {
                return;
            }
            serializedObject.Update();
            bool one = targets.Length == 1;
            bool locked = Locked;
            copyAll.SetEnabled(one);
            paste.SetEnabled(one && !locked);
            VAPUI.SetVisible(multi, !one);
            VAPUI.SetVisible(single, one);
            if (!one) {
                return;
            }
            sharedRow.SetEnabled(!locked);
            var setProperty = serializedObject.FindProperty("blendshapesSet");
            bool per = PerBehavior;
            sharedField.SetEnabled(!per);
            string problem = !per && !string.IsNullOrEmpty(setProperty.stringValue) ? SetProblem(setProperty.stringValue) : null;
            bool showIcon = !per && !string.IsNullOrEmpty(setProperty.stringValue) && (problem != null || Descriptor != null);
            setIcon.style.visibility = showIcon ? Visibility.Visible : Visibility.Hidden;
            setIcon.image = EditorGUIUtility.IconContent(problem != null ? "console.warnicon.sml" : "TestPassed").image;
            setIcon.tooltip = problem ?? $"Found \"{setProperty.stringValue}\" on this avatar.";

            var list = serializedObject.FindProperty("parameterBehaviors");
            var keyList = serializedObject.FindProperty("trackingKeyBehaviors");
            var counts = new int[TabNames.Length];
            for (int index = 0; index < list.arraySize; index++) {
                counts[TabOfMode(ModeOf(list.GetArrayElementAtIndex(index)))]++;
            }
            counts[TabTrackingKey] = keyList?.arraySize ?? 0;
            bool generate = serializedObject.FindProperty(nameof(VAPParameterBehaviors.generateCorrectives)).boolValue;
            if (generate) {
                counts[TabBlendshape] += correctives.Count;
            }
            for (int index = 0; index < tabs.Length; index++) {
                tabs[index].text = $"{TabNames[index]} ({counts[index]})";
                VAPUI.Toggled(tabs[index], index == Tab);
            }
            shown.Clear();
            if (Tab != TabTrackingKey) {
                for (int index = 0; index < list.arraySize; index++) {
                    if (TabOfMode(ModeOf(list.GetArrayElementAtIndex(index))) == Tab) {
                        shown.Add(index);
                    }
                }
            }
            VAPUI.SetVisible(note, Tab != TabTrackingKey && HasProblem(list));
            VAPUI.SetVisible(blendshapeExtras, Tab == TabBlendshape);
            generateToggle.SetEnabled(true);
            VAPUI.SetVisible(correctivesRoot, generate);
            if (Tab == TabBlendshape && generate) {
                correctives.Refresh(locked);
            }
        }

        void DrawLists() {
            if (target == null || targets.Length != 1) {
                return;
            }
            serializedObject.Update();
            var list = serializedObject.FindProperty("parameterBehaviors");
            var keyList = serializedObject.FindProperty("trackingKeyBehaviors");
            using (new EditorGUI.DisabledScope(Locked)) {
                if (Tab == TabTrackingKey) {
                    GetTrackingList(keyList).DoLayoutList();
                } else {
                    shown.Clear();
                    for (int index = 0; index < list.arraySize; index++) {
                        if (TabOfMode(ModeOf(list.GetArrayElementAtIndex(index))) == Tab) {
                            shown.Add(index);
                        }
                    }
                    shownSnapshot = shown.ToArray();
                    GetList(list).DoLayoutList();
                }
            }
            serializedObject.ApplyModifiedProperties();
        }

        ReorderableList GetList(SerializedProperty list) {
            if (reorderable != null && reorderable.serializedProperty == null && listOwner == serializedObject) {
                listArray = list;
                return reorderable;
            }
            listOwner = serializedObject;
            listArray = list;
            reorderable = new ReorderableList(shown, typeof(int), true, true, true, true) {
                drawHeaderCallback = rect => EditorGUI.LabelField(rect, ListLabels[Tab] ?? ListLabel),
                elementHeightCallback = index => {
                    if (index >= shownSnapshot.Length) {
                        return EditorGUIUtility.singleLineHeight;
                    }

                    var element = listArray.GetArrayElementAtIndex(shownSnapshot[index]);
                    element.isExpanded = true;
                    return ElementHeight(element, 0f) + 4f;
                },
                drawElementCallback = (rect, index, active, focused) => {
                    if (index >= shownSnapshot.Length) {
                        return;
                    }

                    rect.y += 2f;
                    rect.height -= 4f;
                    if (ContextMenu(rect, reorderable, index, listArray, shownSnapshot[index], true)) {
                        return;
                    }

                    DrawBehavior(rect, listArray.GetArrayElementAtIndex(shownSnapshot[index]), listArray);
                },
                onAddCallback = reorderable => {
                    listArray.arraySize++;
                    var element = listArray.GetArrayElementAtIndex(listArray.arraySize - 1);
                    element.boxedValue = new VRCAvatarDescriptor.FaceTrackingParameterBehavior();
                    int targetMode;
                    if (Tab == TabAnimator) {
                        targetMode = ModeForward;
                    } else if (Tab == TabBlendSet) {
                        targetMode = ModeBlendSet;
                    } else {
                        targetMode = ModeApply;
                    }
                    element.FindPropertyRelative("targetMode").intValue = targetMode;
                    element.isExpanded = true;
                    listArray.serializedObject.ApplyModifiedProperties();
                    GUIUtility.ExitGUI();
                },
                onRemoveCallback = reorderable => {
                    if (reorderable.index < 0 || reorderable.index >= shownSnapshot.Length) {
                        return;
                    }

                    listArray.DeleteArrayElementAtIndex(shownSnapshot[reorderable.index]);
                    reorderable.index = -1;
                    listArray.serializedObject.ApplyModifiedProperties();
                    GUIUtility.ExitGUI();
                },
                onReorderCallbackWithDetails = (reorderable, from, to) => {
                    if (from < 0 || to < 0 || from >= shownSnapshot.Length || to >= shownSnapshot.Length) {
                        return;
                    }

                    listArray.MoveArrayElement(shownSnapshot[from], shownSnapshot[to]);
                    listArray.serializedObject.ApplyModifiedProperties();
                },
            };
            return reorderable;
        }

        SerializedObject listOwner;
        SerializedProperty listArray;

        void DrawBehavior(Rect rect, SerializedProperty element, SerializedProperty array) {
            float headerWidth = rect.width + 25f;
            var header = HeaderGeometry(rect, headerWidth, 25f);
            int tab = TabOfMode(ModeOf(element));
            float stripEnd = header.targetXMax;
            if (!element.isExpanded) {
                element.isExpanded = true;
            }

            DrawSdk(rect, element, rect.width, headerWidth, header.row.x, stripEnd, 0f, null, array, () => DrawBehaviorStrip(header, element, tab, stripEnd));
        }

        VRCAvatarDescriptor.FaceTrackingParameterBehavior BuildCopy(int index) {
            var behaviors = (VAPParameterBehaviors)target;
            return ParameterBehaviorsBuild.WithSharedSet(ParameterBehaviorsBuild.Copy(behaviors.parameterBehaviors[index]), behaviors);
        }

        internal static void SearchButton(Rect search, GUIContent content, VRCAvatarDescriptor descriptor, SerializedProperty property) {
            if (GUI.Button(search, content, SearchStyle)) {
                new SearchDropdown("Blendshape", "No blendshapes on this avatar", AvatarBlendshapes(descriptor), VAPEditorGUI.Setter(property)).Show(search);
            }
        }

        static readonly GUIContent SharedSetLabel = new GUIContent("Blendshapes Set",
            "Used by every Tracking Key and Blendshape behavior here and by the correctives. If empty, each behavior's own set is used.");
        static readonly GUIContent PerBehaviorLabel = new GUIContent("Per Behavior",
            "Give each behavior its own Blendshapes Set instead of this one.");

        bool PerBehavior => serializedObject.FindProperty("perBehaviorSet").boolValue;

        string SharedSet {
            get {
                if (serializedObject.FindProperty("perBehaviorSet").boolValue) {
                    return null;
                }

                string name = serializedObject.FindProperty("blendshapesSet").stringValue;
                return string.IsNullOrEmpty(name) ? null : name;
            }
        }

        void SetIcon(Rect field, string name) {
            if (SetProblem(name) is string problem) {
                VAPEditorGUI.WarningIcon(field, problem);
            } else if (Descriptor != null) {
                VAPEditorGUI.FoundIcon(field, $"Found \"{name}\" on this avatar.");
            }
        }

        VRCAvatarDescriptor Descriptor => VAPAvatar.Descriptor(target as Component);

        string BlendshapeProblem(string name) {
            if (string.IsNullOrEmpty(name)) {
                return "No blendshape selected: this behavior has no effect without one.";
            }

            var shapes = faceTrackingShapes.Value;
            if (shapes != null && !shapes.Contains(name)) {
                return "Not found on any Face Tracking Mesh. It still applies at runtime if the blendshape is added (e.g. by a build-time tool).";
            }

            return null;
        }

        string SetProblem(string name) {
            if (string.IsNullOrEmpty(name)) {
                return "No Blendshapes Set selected.";
            }

            if (Descriptor == null) {
                return null;
            }

            return sets.Value.ContainsKey(name) ? null : "No Blendshapes Set with this name on this avatar.";
        }

        bool HasProblem(SerializedProperty list) {
            foreach (int index in shown) {
                var property = list.GetArrayElementAtIndex(index);
                if (Tab == TabBlendshape ? BlendshapeProblem(property.FindPropertyRelative("targetBlendshapeName").stringValue) != null
                    : Tab == TabBlendSet && SetProblem(property.FindPropertyRelative("targetBlendSetName").stringValue) != null) {
                    return true;
                }
            }
            return false;
        }

        Cached<HashSet<string>> faceTrackingShapes;
        Cached<Dictionary<string, string[]>> sets;
        CorrectivesSection correctives;

        void OnEnable() {
            faceTrackingShapes = new Cached<HashSet<string>>(1.0, () =>
                Descriptor is VRCAvatarDescriptor descriptor ? ParameterBehaviorsBuild.FaceTrackingBlendshapes(descriptor) : null);
            sets = new Cached<Dictionary<string, string[]>>(1.0, () => VAPEditorGUI.AvatarSets(Descriptor));
            correctives = new CorrectivesSection(serializedObject, () => Descriptor, sets);
        }

        static readonly GUIContent DeleteContent = new GUIContent("Delete");
        static readonly GUIContent CopyContent = new GUIContent("Copy Behavior");

        bool ContextMenu(Rect rect, ReorderableList list, int listIndex, SerializedProperty array, int arrayIndex, bool canCopy) {
            if (!ExpressionsOverrides.ContextClick(rect)) {
                return false;
            }

            list.index = listIndex;
            var arrayObject = array.serializedObject;
            string path = array.propertyPath;
            var menu = new GenericMenu();
            if (canCopy) {
                serializedObject.ApplyModifiedProperties();
                var copies = new List<VRCAvatarDescriptor.FaceTrackingParameterBehavior> { BuildCopy(arrayIndex) };
                menu.AddItem(CopyContent, false, () => EditorGUIUtility.systemCopyBuffer =
                    FaceTrackingClipboard.SerializeParameterBehaviors(copies));
            }
            menu.AddItem(DeleteContent, false, () => {
                arrayObject.Update();
                var property = arrayObject.FindProperty(path);
                if (arrayIndex < property.arraySize) {
                    property.DeleteArrayElementAtIndex(arrayIndex);
                }

                arrayObject.ApplyModifiedProperties();
                list.index = -1;
            });
            menu.ShowAsContext();
            Event.current.Use();
            return true;
        }

        static readonly GUIContent ParameterLabel = new GUIContent("Parameter", "Animator parameter that receives the value.");
        static readonly GUIContent BlendSetLabel = new GUIContent("Blendshapes Set", "Blendshapes Set whose weight this drives.");
        static readonly GUIContent[] ListLabels =
        {
            new GUIContent("Animator Parameters", "Forward to Animator behaviors, added to the avatar descriptor at build time."),
            null,
            null,
            new GUIContent("Blendshape Behaviors", "Apply to Blendshape and Limit Blendshape behaviors, added to the avatar descriptor at build time."),
            new GUIContent("Blend Set Behaviors", "Apply Blend Set Weight behaviors, added to the avatar descriptor at build time."),
        };

        void DrawBehaviorStrip(Header header, SerializedProperty element, int tab, float stripEnd) {
            float itemX = header.row.x - EditorStyles.helpBox.padding.left;
            float fieldX = itemX + ItemLabelWidth;
            if (tab == TabAnimator || tab == TabBlendSet) {
                EditorGUI.LabelField(new Rect(itemX + 15f, header.mode.y, fieldX - itemX - 15f, Line),
                    tab == TabAnimator ? ParameterLabel : BlendSetLabel);
            }

            if (tab == TabAnimator) {
                var name = element.FindPropertyRelative("outputParameterName");
                var rect = new Rect(fieldX, header.mode.y, stripEnd - fieldX, Line);
                EditorGUI.BeginChangeCheck();
                string value = EditorGUI.TextField(rect, name.stringValue);
                if (EditorGUI.EndChangeCheck()) {
                    value = value.Replace(" ", "_");
                    name.stringValue = value.Length > 64 ? value.Substring(0, 64) : value;
                }
            } else if (tab == TabBlendSet) {
                var rect = new Rect(fieldX, header.mode.y, stripEnd - fieldX, Line);
                var setName = element.FindPropertyRelative("targetBlendSetName");
                VAPEditorGUI.StringField(rect, setName);
                if (SetProblem(setName.stringValue) is string problem) {
                    VAPEditorGUI.WarningIcon(rect, problem);
                }
            } else {
                var mode = element.FindPropertyRelative("targetMode");
                int at = System.Array.IndexOf(BlendshapeModes, mode.intValue);
                var rect = new Rect(header.row.x, header.mode.y, header.mode.xMax - header.row.x, Line);
                int next = EditorGUI.Popup(rect, Mathf.Max(0, at), BlendshapeModeNames);
                if (next != at) {
                    mode.intValue = BlendshapeModes[next];
                }

                const float searchWidth = 22f;
                var nameProperty = element.FindPropertyRelative("targetBlendshapeName");
                var field = new Rect(header.mode.xMax + 4f, header.mode.y, stripEnd - header.mode.xMax - 6f - searchWidth, Line);
                VAPEditorGUI.StringField(field, nameProperty);
                if (BlendshapeProblem(nameProperty.stringValue) is string problem) {
                    VAPEditorGUI.WarningIcon(field, problem);
                }

                SearchButton(new Rect(field.xMax + 2f, header.mode.y, searchWidth, Line), SearchContent, Descriptor, nameProperty);
            }
        }

        static GUIContent searchContent;
        internal static GUIContent SearchContent => searchContent ??= new GUIContent(
            EditorGUIUtility.IconContent(EditorGUIUtility.isProSkin ? "d_Search Icon" : "Search Icon").image,
            "Search the blendshapes on this avatar's meshes.");
        static GUIStyle searchStyle;
        internal static GUIStyle SearchStyle => searchStyle ??= new GUIStyle(EditorStyles.miniButton) {
            padding = new RectOffset(3, 3, 1, 1),
            imagePosition = ImagePosition.ImageOnly,
        };

        internal static List<(string mesh, string[] names)> AvatarBlendshapes(VRCAvatarDescriptor descriptor) {
            var result = new List<(string, string[])>();
            if (descriptor == null) {
                return result;
            }
            foreach (var skinnedMeshRenderer in descriptor.GetComponentsInChildren<SkinnedMeshRenderer>(true)) {
                var names = Blendshapes.Names(skinnedMeshRenderer.sharedMesh);
                if (names.Length > 0) {
                    result.Add((skinnedMeshRenderer.name, names));
                }
            }
            return result;
        }

        ReorderableList GetTrackingList(SerializedProperty list) {
            if (trackingList != null && trackingList.serializedProperty.serializedObject == serializedObject) {
                trackingList.serializedProperty = list;
                return trackingList;
            }
            trackingList = new ReorderableList(serializedObject, list, true, true, true, true) {
                drawHeaderCallback = rect => EditorGUI.LabelField(rect, TrackingListLabel),
                elementHeightCallback = index => {
                    var behavior = trackingList.serializedProperty.GetArrayElementAtIndex(index).FindPropertyRelative("behavior");
                    behavior.isExpanded = true;
                    var entry = trackingList.serializedProperty.GetArrayElementAtIndex(index);
                    return ElementHeight(behavior, InsertHeightFor(entry)) + 4f;
                },
                drawElementCallback = (rect, index, active, focused) => {
                    rect.y += 2f;
                    rect.height -= 4f;
                    if (ContextMenu(rect, trackingList, index, trackingList.serializedProperty, index, false)) {
                        return;
                    }

                    DrawTrackingEntry(rect, trackingList.serializedProperty, index);
                },
                onAddCallback = reorderable => {
                    var property = reorderable.serializedProperty;
                    property.arraySize++;
                    var element = property.GetArrayElementAtIndex(property.arraySize - 1);
                    element.boxedValue = new VAPParameterBehaviors.TrackingKeyBehavior();
                    var found = sets.Value;
                    if (SharedSet == null && found.Count == 1) {
                        element.FindPropertyRelative("blendshapesSet").stringValue = found.Keys.First();
                    }

                    element.FindPropertyRelative("behavior").isExpanded = true;
                },
            };
            return trackingList;
        }

        float InsertHeightFor(SerializedProperty entry) {
            string key = entry.FindPropertyRelative("trackingKey").stringValue;
            string set = ItemSet(entry.FindPropertyRelative("blendshapesSet"));
            return (PerBehavior ? Step : 0f) + (ItemNote(key, TrackingKeyGroups.Resolve(key), set) != null ? Step : 0f);
        }

        string ItemSet(SerializedProperty setProperty) => PerBehavior ? setProperty.stringValue : SharedSet ?? setProperty.stringValue;

        static readonly GUIContent SetLabel = new GUIContent("Blendshapes Set",
            "Required. The Blendshapes Set whose blendshapes for these tracking keys are limited. " +
            "It also scales how strongly the limit applies (its weight).");
        static readonly GUIContent KeyPrompt = new GUIContent("Select Tracking Key", "A tracking key, or a group of keys such as LipFunnel or LipFunnelUpper.");

        void DrawTrackingEntry(Rect rect, SerializedProperty array, int index) {
            var entry = array.GetArrayElementAtIndex(index);
            var behavior = entry.FindPropertyRelative("behavior");
            var keyProperty = entry.FindPropertyRelative("trackingKey");
            var modeProperty = entry.FindPropertyRelative("mode");
            var setProperty = entry.FindPropertyRelative("blendshapesSet");

            float sdkWidth = rect.width;
            var header = HeaderGeometry(rect, sdkWidth, 0f);
            var full = header;

            if (!behavior.isExpanded) {
                behavior.isExpanded = true;
            }

            float insertHeight = InsertHeightFor(entry);
            var insert = new Rect(rect.x, rect.y + HeaderHeight, sdkWidth, insertHeight);
            DrawSdk(rect, behavior, sdkWidth, sdkWidth, header.row.x, header.targetXMax, insertHeight, insert, null, () =>
                DrawTrackingControls(rect, array, index, header, full, insert, keyProperty, modeProperty, setProperty));
        }

        void DrawTrackingControls(Rect rect, SerializedProperty array, int index, Header header, Header full, Rect insert,
            SerializedProperty keyProperty, SerializedProperty modeProperty, SerializedProperty setProperty) {
            var modeRect = new Rect(header.row.x, header.mode.y, header.mode.xMax - header.row.x, Line);
            int limit = modeProperty.intValue == ModeLimitMin ? 1 : 0;
            int pickedLimit = EditorGUI.Popup(modeRect, limit, LimitModeNames);
            if (pickedLimit != limit) {
                modeProperty.intValue = pickedLimit == 1 ? ModeLimitMin : ModeLimitMax;
            }

            var keyRect = new Rect(modeRect.xMax + 4f, modeRect.y, header.targetXMax - modeRect.xMax - 4f, Line);
            var keys = TrackingKeyGroups.Resolve(keyProperty.stringValue);
            string itemSet = ItemSet(setProperty);
            GUIContent keyLabel;
            if (string.IsNullOrEmpty(keyProperty.stringValue)) {
                keyLabel = KeyPrompt;
            } else {
                string keyText = keys != null && keys.Length > 1 ? $"{keyProperty.stringValue}  ({keys.Length} keys)" : keyProperty.stringValue;
                string keyTooltip = keys == null ? "Unknown tracking key." : string.Join("\n", keys.Select(keyIndex => TrackingKeyGroups.Keys[keyIndex]));
                keyLabel = new GUIContent(keyText, keyTooltip);
            }
            if (EditorGUI.DropdownButton(keyRect, keyLabel, FocusType.Keyboard)) {
                TrackingKeyGroups.ShowMenu(keyRect, keyProperty.stringValue, VAPEditorGUI.Setter(keyProperty));
            }

            if (insert.height > 0f) {
                bool per = PerBehavior;
                float previewY = insert.y + 2f;
                if (per) {
                    var field = DrawSetRow(insert.x, previewY, insert.width, SetLabel, setProperty);
                    SetIcon(field, setProperty.stringValue);
                    previewY += Step;
                }
                if (ItemNote(keyProperty.stringValue, keys, itemSet) is string note) {
                    float previewX = insert.x + ItemLabelWidth;
                    var previewRect = new Rect(previewX, previewY, insert.xMax - previewX, Line);
                    EditorGUI.LabelField(previewRect, note, EditorStyles.miniLabel);
                }
            }
        }

        string ItemNote(string key, int[] keys, string setName) {
            if (string.IsNullOrEmpty(key)) {
                return "Select a tracking key.";
            }

            if (keys == null) {
                return $"Unknown tracking key \"{key}\".";
            }

            if (string.IsNullOrEmpty(setName) || !sets.Value.TryGetValue(setName, out var names)) {
                return null;
            }

            var shapes = ParameterBehaviorsBuild.BlendshapesFor(names, keys);
            if (shapes.Count == 0) {
                return $"\"{setName}\" has no blendshapes for these keys.";
            }

            return $"Creates {shapes.Count} behavior{(shapes.Count == 1 ? "" : "s")}: {string.Join(", ", shapes)}";
        }

        static readonly GUIContent WeightSetLabel = new GUIContent("Blendshapes Set",
            "This Blendshapes Set's weight controls how strongly to apply. Leave empty to always fully apply.");

        static Rect DrawSetRow(float horizontal, float vertical, float width, GUIContent label, SerializedProperty property) {
            float labelWidth = ItemLabelWidth;
            EditorGUI.LabelField(new Rect(horizontal + 15f, vertical, labelWidth - 15f, Line), label);
            var field = new Rect(horizontal + labelWidth, vertical, (width - labelWidth) * 0.5f, Line);
            VAPEditorGUI.StringField(field, property);
            return field;
        }

        static float Line => VAPEditorGUI.Line;

        static float ItemLabelWidth {
            get {
                float longest = EditorStyles.label.CalcSize(WeightSetLabel).x;
                float unity = EditorGUIUtility.labelWidth;
                return Mathf.Max(15f + longest + 4f, 15f + longest + (unity - 15f - longest) * 0.5f);
            }
        }
        static float Step => Line + EditorGUIUtility.standardVerticalSpacing;
        static float HeaderHeight => VAPEditorGUI.BoxHeaderHeight;

        struct Header {
            public Rect row;
            public Rect mode;
            public float targetXMax;
        }

        static Header HeaderGeometry(Rect rect, float width, float controls) {
            var header = new Rect(rect.x, rect.y, width, HeaderHeight);
            var row = EditorStyles.helpBox.padding.Remove(header);
            row.height = Line;
            float combineX = row.xMax - controls - 30f - 70f;
            var mode = new Rect(row.x + 20f, row.y, 150f, Line);
            return new Header { row = row, mode = mode, targetXMax = combineX - 4f };
        }

        void DrawSdk(Rect rect, SerializedProperty sdk, float sdkWidth, float headerWidth, float stripStart, float stripFinish, float insertHeight,
            Rect? insertRect, SerializedProperty array, System.Action drawOwn) {
            float sdkHeight = EditorGUI.GetPropertyHeight(sdk, GUIContent.none, true);
            float headerHeight = HeaderHeight;
            bool custom = HasCustomExpression(sdk);
            float bodyEnd = custom ? sdkHeight - 5f - Step : sdkHeight;
            float rightEnd = headerWidth > rect.width ? rect.xMax - EditorStyles.helpBox.padding.right : rect.xMax;

            var stripBox = new Rect(stripStart, rect.y, stripFinish - stripStart, headerHeight);
            var rightBox = new Rect(rightEnd, rect.y, rect.xMax - rightEnd, headerHeight);
            var currentEvent = Event.current;
            if (currentEvent.type == EventType.Repaint) {
                BoxPiece(stripBox, rect, headerHeight);
                BoxPiece(rightBox, rect, headerHeight);
            }

            drawOwn();

            bool blendshapeMode = IsBlendshapeMode(sdk);
            int count = sdk.FindPropertyRelative("inputTrackingKeys").arraySize;
            float inputsHeight = InputsHeight(custom, count);
            float inputsTop = sdkHeight - 5f - inputsHeight;

            string warningText = sdk.isExpanded ? InputWarning(sdk, custom, count) : null;
            float warningHeight = WarningHeight(warningText, sdkWidth);
            float warningTop = inputsTop - (blendshapeMode ? Step : 0f) - warningHeight;
            float extra = custom ? ExpressionHeight(sdk) - Line : 0f;
            float targetHeight = sdk.isExpanded ? Mathf.Max(0f, warningTop - headerHeight) : 0f;
            bool hideWeight = sdk.isExpanded && blendshapeMode && !PerBehavior;
            float hiddenHeight = hideWeight ? Step : 0f;
            float Shift(float vertical) => vertical - (targetHeight > 0f && vertical >= warningTop ? targetHeight : 0f)
                                      - (warningHeight > 0f && vertical >= warningTop + warningHeight ? warningHeight : 0f)
                                      - (hideWeight && vertical >= inputsTop ? hiddenHeight : 0f);
            var warningRow = new Rect(rect.x, rect.y + insertHeight + sdkHeight - 5f + extra - targetHeight - hiddenHeight - warningHeight,
                sdkWidth, warningHeight - EditorGUIUtility.standardVerticalSpacing);
            lastWidth = sdkWidth;

            Rect weightRow = default;
            float weightTop = -1f;
            if (sdk.isExpanded && blendshapeMode) {
                weightTop = inputsTop - Step;
                if (!hideWeight) {
                    weightRow = new Rect(rect.x, rect.y + insertHeight + Shift(weightTop), sdkWidth, Step);
                    DrawSetRow(rect.x, weightRow.y, sdkWidth, WeightSetLabel, sdk.FindPropertyRelative("weightBlendSetName"));
                }
            }

            Rect expressionRow = default;
            if (custom) {
                expressionRow = new Rect(rect.x + 15f, rect.y + insertHeight + Shift(bodyEnd), sdkWidth - 15f, ExpressionHeight(sdk));
                DrawExpression(expressionRow, sdk);
            }

            var owned = new List<Rect> { stripBox, rightBox };
            if (insertRect.HasValue && insertRect.Value.height > 0f) {
                owned.Add(insertRect.Value);
            }

            if (custom) {
                owned.Add(expressionRow);
            }

            if (weightTop > 0f && !hideWeight) {
                owned.Add(weightRow);
            }

            if (warningHeight > 0f) {
                owned.Add(warningRow);
            }

            if ((currentEvent.type == EventType.MouseDown || currentEvent.type == EventType.MouseUp || currentEvent.type == EventType.ContextClick)
                && owned.Any(ownedRect => ownedRect.Contains(currentEvent.mousePosition))) {
                currentEvent.Use();
            }

            int size = array?.arraySize ?? -1;
            bool Changed() {
                if (array == null || array.arraySize == size) {
                    return false;
                }

                array.serializedObject.ApplyModifiedProperties();
                GUIUtility.ExitGUI();
                return true;
            }

            Piece(new Rect(rect.x, rect.y, stripStart - rect.x, headerHeight), rect.position, sdk, headerWidth, sdkHeight);
            if (Changed()) {
                return;
            }

            Piece(new Rect(stripFinish, rect.y, rightEnd - stripFinish, headerHeight), rect.position, sdk, headerWidth, sdkHeight);
            if (Changed()) {
                return;
            }

            if (sdk.isExpanded && bodyEnd > headerHeight) {
                float top = rect.y + insertHeight;
                var cuts = new List<(float start, float end)>();
                if (weightTop > headerHeight) {
                    cuts.Add((weightTop, weightTop + Step));
                }

                if (warningHeight > 0f) {
                    cuts.Add((warningTop, warningTop + warningHeight));
                }

                if (targetHeight > 0f) {
                    cuts.Add((headerHeight, warningTop));
                }

                cuts.Sort((first, second) => first.start.CompareTo(second.start));
                float from = headerHeight;
                cuts.Add((bodyEnd, bodyEnd));
                foreach (var cut in cuts) {
                    float to = Mathf.Min(cut.start, bodyEnd);
                    if (to > from) {
                        float shift = Shift(from) - from;
                        Piece(new Rect(rect.x, top + from + shift, sdkWidth, to - from),
                            new Vector2(rect.x, top + shift), sdk, sdkWidth, sdkHeight);
                        if (Changed()) {
                            return;
                        }
                    }
                    from = Mathf.Max(from, cut.end);
                }
                if (warningHeight > 0f && currentEvent.type == EventType.Repaint) {
                    EditorGUI.HelpBox(warningRow, warningText, MessageType.Warning);
                }
            }
        }

        static void Piece(Rect clip, Vector2 origin, SerializedProperty sdk, float width, float height) {
            if (clip.width <= 0f || clip.height <= 0f) {
                return;
            }

            var currentEvent = Event.current;
            bool mouse = currentEvent.isMouse || currentEvent.type == EventType.ContextClick;
            var saved = currentEvent.mousePosition;
            if (mouse && !clip.Contains(saved)) {
                currentEvent.mousePosition = new Vector2(-100000f, -100000f);
            }

            GUI.BeginClip(clip);
            EditorGUI.PropertyField(new Rect(origin.x - clip.x, origin.y - clip.y, width, height), sdk, GUIContent.none, true);
            GUI.EndClip();
            if (mouse) {
                currentEvent.mousePosition = saved;
            }
        }

        static System.Reflection.MethodInfo inputWarningMethod;
        static bool inputWarningLooked;

        static string InputWarning(SerializedProperty sdk, bool custom, int count) {
            if (!inputWarningLooked) {
                inputWarningLooked = true;
                var type = typeof(FaceTrackingClipboard).Assembly.GetTypes()
                    .FirstOrDefault(candidate => candidate.Name == "FaceTrackingMappingValidator");
                inputWarningMethod = type?.GetMethod("GetParameterBehaviorInputWarning",
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
                    null, new[] { typeof(bool), typeof(string), typeof(int) }, null);
            }
            if (inputWarningMethod == null) {
                return null;
            }

            try {
                return inputWarningMethod.Invoke(null, new object[]
                    { custom || sdk.FindPropertyRelative("combineMode").intValue == CustomCombineMode,
                      sdk.FindPropertyRelative("customExpression").stringValue, count }) as string;
            } catch {
                return null;
            }
        }

        static float WarningHeight(string text, float width) => string.IsNullOrEmpty(text) ? 0f
            : Mathf.Max(38f, EditorStyles.helpBox.CalcHeight(new GUIContent(text), Mathf.Max(100f, width - 35f)))
              + EditorGUIUtility.standardVerticalSpacing;

        static void BoxPiece(Rect clip, Rect rect, float headerHeight) {
            if (clip.width <= 0f || clip.height <= 0f) {
                return;
            }

            GUI.BeginClip(clip);
            EditorStyles.helpBox.Draw(new Rect(rect.x - clip.x, rect.y - clip.y, rect.width, headerHeight), false, false, false, false);
            GUI.EndClip();
        }

        const int CustomCombineMode = 4;
        static readonly GUIContent ExpressionLabel = new GUIContent("Expression",
            "Use tracking key names, Voice (0-1) and viseme keys such as Viseme_aa (0-1).\n" +
            "Supported: + - * / abs() min() max() clamp(). Output is clamped between -1 and 1.");
        static GUIStyle wrapStyle;
        static GUIStyle WrapStyle => wrapStyle ??= new GUIStyle(EditorStyles.textArea) { wordWrap = true };
        float fieldWidth;

        static bool IsBlendshapeMode(SerializedProperty sdk) => System.Array.IndexOf(BlendshapeModes, ModeOf(sdk)) >= 0;

        static float InputsHeight(bool custom, int count) {
            if (custom) {
                return Step;
            } else if (count == 32) {
                return Step * (count + 2) + 40f;
            } else {
                return Step * (count + 2);
            }
        }

        static bool HasCustomExpression(SerializedProperty sdk) =>
            sdk.isExpanded && sdk.FindPropertyRelative("combineMode").intValue == CustomCombineMode;

        float ExpressionHeight(SerializedProperty sdk) {
            float width = fieldWidth > 50f ? fieldWidth : EditorGUIUtility.currentViewWidth - ItemLabelWidth - 90f;
            string text = sdk.FindPropertyRelative("customExpression").stringValue;
            return Mathf.Max(Line, WrapStyle.CalcHeight(new GUIContent(text), width));
        }

        float lastWidth;

        float ElementHeight(SerializedProperty sdk, float insertHeight) {
            float sdkHeight = EditorGUI.GetPropertyHeight(sdk, GUIContent.none, true);
            float height = sdkHeight + insertHeight;
            bool custom = HasCustomExpression(sdk);
            if (custom) {
                height += ExpressionHeight(sdk) - Line;
            }

            if (sdk.isExpanded) {
                bool blendshapeMode = IsBlendshapeMode(sdk);
                int count = sdk.FindPropertyRelative("inputTrackingKeys").arraySize;
                float inputsHeight = InputsHeight(custom, count);
                float width = lastWidth > 50f ? lastWidth : EditorGUIUtility.currentViewWidth - 60f;
                float warningHeight = WarningHeight(InputWarning(sdk, custom, count), width);
                height -= Mathf.Max(0f, sdkHeight - 5f - inputsHeight - (blendshapeMode ? Step : 0f) - warningHeight - HeaderHeight);
                if (blendshapeMode && !PerBehavior) {
                    height -= Step;
                }
            }
            return height;
        }

        void DrawExpression(Rect row, SerializedProperty sdk) {
            var labelRect = new Rect(row.x, row.y, ItemLabelWidth - 15f, Line);
            var fieldRect = new Rect(labelRect.xMax, row.y, row.xMax - labelRect.xMax, row.height);
            if (Event.current.type == EventType.Repaint && fieldRect.width > 50f) {
                fieldWidth = fieldRect.width;
            }

            var expression = sdk.FindPropertyRelative("customExpression");
            EditorGUI.LabelField(labelRect, ExpressionLabel);

            string controlName = "VAP.Expression." + expression.propertyPath;
            var currentEvent = Event.current;
            if (currentEvent.type == EventType.KeyDown && GUI.GetNameOfFocusedControl() == controlName
                && (currentEvent.keyCode == KeyCode.Return || currentEvent.keyCode == KeyCode.KeypadEnter || currentEvent.character == '\n' || currentEvent.character == '\r')) {
                currentEvent.Use();
                if (currentEvent.keyCode != KeyCode.None) {
                    GUI.FocusControl(null);
                }
            }

            EditorGUI.BeginChangeCheck();
            GUI.SetNextControlName(controlName);
            string value = EditorGUI.TextArea(fieldRect, expression.stringValue, WrapStyle);
            if (EditorGUI.EndChangeCheck()) {
                expression.stringValue = value.Replace("\n", " ").Replace("\r", "");
            }
        }

        void PasteBehaviors(SerializedProperty list) {
            if (!FaceTrackingClipboard.TryParseParameterBehaviors(EditorGUIUtility.systemCopyBuffer, out var parsed, out string error)) {
                EditorUtility.DisplayDialog("Paste Parameter Behaviors",
                    "The clipboard doesn't hold Parameter Behaviors.\n\n" + error, "OK");
                return;
            }
            int first = list.arraySize;
            list.arraySize += parsed.Count;
            for (int index = 0; index < parsed.Count; index++) {
                var element = list.GetArrayElementAtIndex(first + index);
                element.boxedValue = parsed[index];
                element.isExpanded = true;
            }
            list.isExpanded = true;
            list.serializedObject.ApplyModifiedProperties();
        }
    }
}
#endif
