using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    [CustomEditor(typeof(VAPSkinnedMeshRenderer))]
    public class VAPSkinnedMeshRendererEditor : UnityEditor.Editor {
        const string Title = "Skinned Mesh Renderer";

        static readonly GUIContent MeshLabel = new GUIContent("Mesh");
        static readonly GUIContent RootBoneLabel = new GUIContent("Root Bone", "The bone the bounds follow.");
        static readonly GUIContent CenterLabel = new GUIContent("Center");
        static readonly GUIContent ExtentLabel = new GUIContent("Extent");
        static readonly GUIContent BoundsLabel = new GUIContent("Bounds", "Relative to the Root Bone. The mesh is hidden when this box is off screen, so it should fit the mesh in every pose.");
        static readonly GUIContent CastShadowsLabel = new GUIContent("Cast Shadows");
        static readonly GUIContent AnchorLabel = new GUIContent("Anchor Override", "Where light and reflection probes are sampled. Use the same transform on every mesh of the avatar so they are lit the same.");
        static readonly string[] ShadowNames = { "Off", "On", "Two Sided", "Shadows Only" };

        const float ButtonWidth = 110f;
        const float MaxListHeight = 300f;
        const float Step = 20f;
        static readonly Color SelectedColor = new Color(0.17f, 0.36f, 0.53f, 0.9f);
        const string HeightPref = "VAP.SkinnedMeshRenderer.BlendShapesHeight";
        static readonly GUIContent ShowActiveLabel = new GUIContent("Show Active", "List the blendshapes above 0.");
        static readonly GUIContent BackLabel = new GUIContent("Back to Search");
        static readonly UnityEditor.IMGUI.Controls.BoxBoundsHandle boundsHandle = new UnityEditor.IMGUI.Controls.BoxBoundsHandle();
        static readonly GUIContent NormalsLabel = new GUIContent("Calculate Blendshape Normals", "Recalculates the normals and tangents of the listed blendshapes at build time the way Blender shades them.");
        static readonly GUIContent CopyLabel = new GUIContent("Copy", "Copy the list as text, one blendshape per line.");
        static readonly GUIContent PasteLabel = new GUIContent("Paste", "Add blendshapes from copied text, one per line. Names already in the list are skipped.");

        SerializedObject rendererObject;
        string search = "";
        List<int> active;
        Vector2 scroll;
        string selectedShape;

        VAPBox boundsBox, lightingBox, materialsBox, shapesBox, normalsBox;
        VisualElement rendererPanel;
        Button editBounds;
        VAPList materials, normals;
        ToolbarSearchField shapeSearch;
        Label activeCount, emptyLabel;
        Button activeButton, copyButton, pasteButton;
        ScrollView shapeScroll;
        VisualElement shapeRows, resizer;
        System.Action normalsEnabled;
        string rowsKey;
        readonly List<System.Action> settingRefreshers = new List<System.Action>();
        readonly List<(int index, VisualElement row, Slider slider)> shapeSliders = new List<(int, VisualElement, Slider)>();

        VAPSkinnedMeshRenderer Owner => target as VAPSkinnedMeshRenderer;

        static readonly Dictionary<int, (string search, List<int> active, Vector2 scroll, string selected)> kept =
            new Dictionary<int, (string, List<int>, Vector2, string)>();

        void OnEnable() {
            active = null;
            search = "";
            if (target != null && kept.TryGetValue(target.GetInstanceID(), out var state)) {
                kept.Remove(target.GetInstanceID());
                (search, active, scroll, selectedShape) = state;
            }
        }

        void OnDisable() {
            if (Owner != null && Selection.gameObjects.Contains(Owner.gameObject)) {
                kept[target.GetInstanceID()] = (search, active, shapeScroll != null ? shapeScroll.scrollOffset : scroll, selectedShape);
            }
        }

        public override VisualElement CreateInspectorGUI() {
            var root = new VisualElement();
            rendererPanel = new VisualElement();
            rendererPanel.Add(Field("m_Mesh", MeshLabel));
            rendererPanel.Add(Field("m_RootBone", RootBoneLabel));
            settingRefreshers.Clear();
            foreach (var setting in SkinnedMeshRendererBuild.Settings.Where(setting => !LightingSetting(setting.name))) {
                rendererPanel.Add(Setting(setting));
            }

            boundsBox = Box("Bounds", false, "The box the mesh is drawn in. The mesh is hidden when this box is off screen.", "m_AABB");
            editBounds = VAPUI.IconButton(EditorGUIUtility.IconContent("EditCollider").image, "Edit the bounds in the Scene view.", ToggleBounds);
            editBounds.style.width = 28f;
            boundsBox.AddRight(editBounds);
            boundsBox.Body.Add(WideVectorField("m_AABB.m_Center", CenterLabel));
            boundsBox.Body.Add(WideVectorField("m_AABB.m_Extent", ExtentLabel));
            rendererPanel.Add(boundsBox.Root);

            lightingBox = Box("Lighting", false, "Whether the mesh casts shadows, and where it samples light and reflection probes.", "m_CastShadows", "m_ProbeAnchor");
            var rendererOverrides = lightingBox.Overrides;
            lightingBox.Overrides = () => {
                var found = rendererOverrides();
                if (found == null || NormalsLocked) {
                    return found;
                }
                serializedObject.Update();
                return found.Concat(SkinnedMeshRendererBuild.Settings.Where(setting => LightingSetting(setting.name)).Select(setting => serializedObject.FindProperty(setting.name))).ToArray();
            };
            lightingBox.AfterRevert = EnforceSettings;
            lightingBox.Body.Add(Field("m_CastShadows", CastShadowsLabel));
            foreach (var setting in SkinnedMeshRendererBuild.Settings.Where(setting => LightingSetting(setting.name))) {
                if (setting.name == nameof(VAPSkinnedMeshRenderer.dynamicOcclusion)) {
                    lightingBox.Body.Add(Field("m_ProbeAnchor", AnchorLabel));
                }
                lightingBox.Body.Add(Setting(setting));
            }
            rendererPanel.Add(lightingBox.Root);

            materialsBox = Box("Materials", true, "The material of each part of the mesh.", "m_Materials");
            rendererPanel.Add(materialsBox.Root);

            shapesBox = Box("BlendShapes", true, "Every blendshape of the mesh and its weight.", "m_BlendShapeWeights");
            BuildShapes(shapesBox.Body);
            rendererPanel.Add(shapesBox.Root);
            root.Add(rendererPanel);

            normalsBox = new VAPBox("VAP.SkinnedMeshRenderer.BlendshapeNormals", NormalsLabel.text) {
                Description = "Recalculates the normals of the listed blendshapes at build time, the way Blender shades them.",
                Overrides = () => {
                    if (NormalsLocked) {
                        return new SerializedProperty[0];
                    }
                    serializedObject.Update();
                    return new[] {
                        serializedObject.FindProperty(nameof(VAPSkinnedMeshRenderer.blendShapeNormals)),
                        serializedObject.FindProperty(nameof(VAPSkinnedMeshRenderer.normalBlendShapes)),
                    };
                },
            };
            normalsEnabled = normalsBox.AddEnabled(() => Owner != null && Owner.blendShapeNormals, SetNormals, () => NormalsLocked, null, "Recalculates the normals of the listed blendshapes at build time.");
            BuildNormals(normalsBox.Body);
            root.Add(normalsBox.Root);

            rendererPanel.RegisterCallback<AttachToPanelEvent>(_ => rendererPanel.schedule.Execute(Bind));
            VAPUI.Every(root, 200, Refresh);
            VAPInspectorHeader.Attach(root, Title, null, new VAPInspectorHeader.Toggle {
                Get = () => Owner != null && Owner.wrapped != null && Owner.wrapped.enabled,
                Set = SetEnabled,
                Tooltip = "Turns the renderer on or off.",
            }, target);
            return VAPPrefabLock.AddEditButton(root, this);
        }

        static PropertyField Field(string path, GUIContent label) {
            var field = new PropertyField { bindingPath = path, label = label.text, tooltip = label.tooltip };
            field.AddToClassList(BaseField<int>.alignedFieldUssClassName);
            return field;
        }

        static Vector3Field WideVectorField(string path, GUIContent label) {
            var field = new Vector3Field(label.text) { bindingPath = path, tooltip = label.tooltip };
            field.labelElement.style.minWidth = 0f;
            field.labelElement.style.width = 48f;
            field.Query(className: BaseCompositeField<Vector3, FloatField, float>.fieldUssClassName).ForEach(axis => {
                axis.style.minWidth = 0f;
                axis.style.flexBasis = 0f;
                axis.style.flexGrow = 1f;
            });
            return field;
        }

        VAPBox Box(string name, bool openByDefault, string description, params string[] paths) => new VAPBox("VAP.SkinnedMeshRenderer." + name, name, true, openByDefault) {
            Description = description,
            Overrides = () => {
                if (!Prepare()) {
                    return null;
                }
                rendererObject.Update();
                return paths.Select(rendererObject.FindProperty).ToArray();
            },
        };

        void Bind() {
            if (Prepare()) {
                rendererPanel.Bind(rendererObject);
            }
        }

        void Refresh() {
            if (!Prepare()) {
                return;
            }
            rendererObject.Update();
            if (rendererPanel.userData != rendererObject) {
                rendererPanel.userData = rendererObject;
                Bind();
            }
            var skinnedMeshRenderer = Owner.wrapped;
            boundsBox.SetHeader("Bounds", "", Changed("m_AABB"));
            VAPUI.Toggled(editBounds, EditingBounds);
            serializedObject.Update();
            foreach (var refresh in settingRefreshers) {
                refresh();
            }
            string shadows = ShadowNames[Mathf.Clamp(rendererObject.FindProperty("m_CastShadows").intValue, 0, ShadowNames.Length - 1)];
            bool settingsChanged = SkinnedMeshRendererBuild.Settings.Any(setting => LightingSetting(setting.name) && serializedObject.FindProperty(setting.name).prefabOverride);
            lightingBox.SetHeader("Lighting", "Shadows " + shadows, Changed("m_CastShadows") || Changed("m_ProbeAnchor") || settingsChanged);
            int count = rendererObject.FindProperty("m_Materials").arraySize;
            materialsBox.SetHeader("Materials", VAPUI.Count(count, "Material", "Materials"), Changed("m_Materials"));
            if (materials == null) {
                BuildMaterials(materialsBox.Body);
            }
            materials.Refresh(true);
            RefreshShapes(skinnedMeshRenderer);
            RefreshNormals();
        }

        void OnSceneGUI() {
            var skinnedMeshRenderer = Owner != null ? Owner.wrapped : null;
            if (skinnedMeshRenderer == null || !skinnedMeshRenderer.enabled || !skinnedMeshRenderer.gameObject.activeInHierarchy) {
                return;
            }

            var bounds = skinnedMeshRenderer.localBounds;
            var space = skinnedMeshRenderer.rootBone != null ? skinnedMeshRenderer.rootBone : skinnedMeshRenderer.transform;
            using (new Handles.DrawingScope(Handles.color, space.localToWorldMatrix)) {
                if (!EditingBounds) {
                    Handles.DrawWireCube(bounds.center, bounds.size);
                    return;
                }
                boundsHandle.center = bounds.center;
                boundsHandle.size = bounds.size;
                EditorGUI.BeginChangeCheck();
                boundsHandle.DrawHandle();
                if (EditorGUI.EndChangeCheck()) {
                    Undo.RecordObject(skinnedMeshRenderer, "Resize Bounds");
                    skinnedMeshRenderer.localBounds = new Bounds(boundsHandle.center, boundsHandle.size);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(skinnedMeshRenderer);
                    Repaint();
                }
            }
        }

        VisualElement Setting((string name, string label, System.Type type) setting) {
            BindableElement field;
            Label label;
            System.Action<int> show;
            if (setting.type == typeof(bool)) {
                var toggle = new Toggle(setting.label);
                toggle.RegisterValueChangedCallback(change => StoreSetting(setting.name, change.newValue ? 1 : 0));
                show = value => toggle.SetValueWithoutNotify(value == 1);
                field = toggle;
                label = toggle.labelElement;
            } else {
                var choice = new EnumField(setting.label, (System.Enum)System.Enum.ToObject(setting.type, 0));
                choice.RegisterValueChangedCallback(change => StoreSetting(setting.name, System.Convert.ToInt32(change.newValue)));
                show = value => choice.SetValueWithoutNotify((System.Enum)System.Enum.ToObject(setting.type, value));
                field = choice;
                label = choice.labelElement;
            }
            field.AddToClassList(BaseField<int>.alignedFieldUssClassName);
            var button = VAPUI.LabelLockButton(label, () => {
                serializedObject.Update();
                var property = serializedObject.FindProperty(setting.name);
                property.intValue = property.intValue < 0 ? SkinnedMeshRendererBuild.Recommended(setting.name, setting.type) : -1;
                serializedObject.ApplyModifiedProperties();
                EnforceSettings();
            });
            VAPUI.ContextMenu(field, menu => VAPUI.ApplyRevertItems(menu, new[] { serializedObject.FindProperty(setting.name) }, EnforceSettings));
            settingRefreshers.Add(() => {
                var property = serializedObject.FindProperty(setting.name);
                bool unlocked = property.intValue >= 0;
                bool locked = NormalsLocked;
                show(SkinnedMeshRendererBuild.Value(Owner, setting.name, setting.type));
                VAPUI.SetLock(button, !unlocked, unlocked ? "Use Custom" : "Use Recommended");
                VAPUI.SetOverride(label, property.prefabOverride);
                button.SetEnabled(!locked);
                label.SetEnabled(!locked);
                foreach (var child in field.Children()) {
                    if (child != label && child != button) {
                        child.SetEnabled(unlocked && !locked);
                    }
                }
            });
            return field;
        }

        static bool LightingSetting(string name) => name != nameof(VAPSkinnedMeshRenderer.quality) && name != nameof(VAPSkinnedMeshRenderer.updateWhenOffscreen) && name != nameof(VAPSkinnedMeshRenderer.skinnedMotionVectors);

        void StoreSetting(string name, int value) {
            serializedObject.Update();
            serializedObject.FindProperty(name).intValue = value;
            serializedObject.ApplyModifiedProperties();
            EnforceSettings();
        }

        void EnforceSettings() {
            var skinnedMeshRenderer = Prepare() ? Owner.wrapped : null;
            if (skinnedMeshRenderer != null) {
                Undo.RecordObject(skinnedMeshRenderer, "Renderer Settings");
                SkinnedMeshRendererBuild.Enforce(skinnedMeshRenderer, Owner);
                PrefabUtility.RecordPrefabInstancePropertyModifications(skinnedMeshRenderer);
            }
            Refresh();
        }

        bool EditingBounds => EditMode.editMode == EditMode.SceneViewEditMode.Collider && EditMode.IsOwner(this);

        void ToggleBounds() {
            var skinnedMeshRenderer = Prepare() ? Owner.wrapped : null;
            if (skinnedMeshRenderer == null) {
                return;
            }
            if (EditingBounds) {
                EditMode.QuitEditMode();
            } else {
                EditMode.ChangeEditMode(EditMode.SceneViewEditMode.Collider, skinnedMeshRenderer.bounds, this);
            }
            SceneView.RepaintAll();
            VAPUI.Toggled(editBounds, EditingBounds);
        }

        void SetEnabled(bool on) {
            var skinnedMeshRenderer = Owner != null ? Owner.wrapped : null;
            if (skinnedMeshRenderer == null) {
                return;
            }

            using (var rendererObject = new SerializedObject(skinnedMeshRenderer)) {
                rendererObject.FindProperty("m_Enabled").boolValue = on;
                rendererObject.ApplyModifiedProperties();
            }
            Repaint();
        }

        bool Prepare() {
            var owner = Owner;
            if (owner == null) {
                return false;
            }

            if (owner.wrapped == null) {
                owner.wrapped = owner.GetComponent<SkinnedMeshRenderer>();
                if (owner.wrapped == null) {
                    return false;
                }

                EditorUtility.SetDirty(owner);
            }
            if (rendererObject == null || rendererObject.targetObject != owner.wrapped) {
                rendererObject = new SerializedObject(owner.wrapped);
            }

            return true;
        }

        bool Changed(string path) {
            if (!Prepare() || !PrefabUtility.IsPartOfPrefabInstance(Owner.wrapped)) {
                return false;
            }

            return VRCFuryWrap.Changed(rendererObject.FindProperty(path));
        }

        void BuildMaterials(VisualElement body) {
            materials = new VAPList(rendererObject, "m_Materials", () => {
                var row = new VAPListRow();
                var field = new ObjectField { objectType = typeof(Material), allowSceneObjects = false };
                field.AddToClassList(BaseField<Object>.alignedFieldUssClassName);
                field.style.marginTop = 1f;
                field.style.marginBottom = 1f;
                field.RegisterValueChangedCallback(change => {
                    var element = VAPEditorGUI.Fresh(rendererObject, "m_Materials").GetArrayElementAtIndex(row.Index);
                    element.objectReferenceValue = change.newValue;
                    rendererObject.ApplyModifiedProperties();
                });
                row.Root.Add(field);
                return row;
            }, (row, element, added) => {
                var field = row.Root.Q<ObjectField>();
                field.label = "Element " + row.Index;
                if (field.value != element.objectReferenceValue && !VAPUI.Focused(field)) {
                    field.SetValueWithoutNotify(element.objectReferenceValue);
                }
                VAPUI.SetOverride(field, !added && element.prefabOverride);
            }, element => element.objectReferenceValue = null, Refresh) {
                ExtraMenu = (menu, index) => {
                    if (AnimationMode.InAnimationMode() || !Prepare()) {
                        return;
                    }
                    rendererObject.Update();
                    MaterialMenu(menu, rendererObject.FindProperty("m_Materials").GetArrayElementAtIndex(index));
                },
            };
            body.Add(materials.Root);
            var hint = new Label("Right-click for more options") { style = { fontSize = 10f, opacity = 0.7f, marginLeft = 2f, height = 18f, unityTextAlign = TextAnchor.MiddleLeft } };
            hint.pickingMode = PickingMode.Ignore;
            materials.Footer(hint);
        }

        void Duplicate(SerializedProperty element) {
            var material = element.objectReferenceValue as Material;
            var skinnedMeshRenderer = Owner != null ? Owner.wrapped : null;
            if (material == null || skinnedMeshRenderer == null) {
                return;
            }

            var descriptor = VAPAvatar.Descriptor(skinnedMeshRenderer);
            string owner = descriptor != null ? descriptor.gameObject.name : skinnedMeshRenderer.gameObject.name;
            string name = string.Join("_", (owner + " " + material.name).Split(System.IO.Path.GetInvalidFileNameChars()));
            string scene = skinnedMeshRenderer.gameObject.scene.path;
            var stage = UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(skinnedMeshRenderer.gameObject);
            if (string.IsNullOrEmpty(scene) && stage != null) {
                scene = stage.assetPath;
            }

            string folder = string.IsNullOrEmpty(scene) ? "Assets" : System.IO.Path.GetDirectoryName(scene).Replace('\\', '/');
            string path = EditorUtility.SaveFilePanelInProject("Duplicate & Save Material", name, "mat", "Where to save the copy of " + material.name + ".", folder);
            if (!string.IsNullOrEmpty(path)) {
                var copy = new Material(material);
                AssetDatabase.CreateAsset(copy, path);
                AssetDatabase.SaveAssets();
                element.objectReferenceValue = copy;
                element.serializedObject.ApplyModifiedProperties();
            }
        }

        void MaterialMenu(DropdownMenu menu, SerializedProperty element) {
            var material = element.objectReferenceValue as Material;
            var copy = element.Copy();
            var status = material != null ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled;
            menu.AppendAction("Show in Project", _ => EditorGUIUtility.PingObject(material), status);
            menu.AppendAction(Application.platform == RuntimePlatform.WindowsEditor ? "Duplicate, Save && Replace" : "Duplicate, Save & Replace", _ => {
                copy.serializedObject.Update();
                Duplicate(copy);
            }, status);
        }

        void BuildShapes(VisualElement body) {
            if (shapeScroll != null) {
                scroll = shapeScroll.scrollOffset;
            }
            restoreScroll = scroll != Vector2.zero;
            shapeSearch = VAPUI.Search(value => {
                string before = search;
                search = value;
                if (!string.IsNullOrEmpty(before) && search.Length == 0) {
                    RevealSelected();
                }
                rowsKey = null;
            });
            shapeSearch.SetValueWithoutNotify(search);
            activeCount = new Label { style = { fontSize = 10f, flexGrow = 1f, unityTextAlign = TextAnchor.MiddleLeft } };
            activeButton = new Button(ToggleActive) { style = { width = ButtonWidth, marginRight = 0f } };
            body.Add(VAPUI.Row(shapeSearch, activeCount, activeButton));
            shapeScroll = VAPUI.Box(new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden }, 6f);
            shapeScroll.style.marginTop = 2f;
            shapeRows = shapeScroll.contentContainer;
            emptyLabel = new Label { style = { fontSize = 10f } };
            body.Add(shapeScroll);
            resizer = VAPUI.Resizer(() => shapeScroll.resolvedStyle.height, height => {
                EditorPrefs.SetFloat(HeightPref, Mathf.Clamp(height, MaxListHeight, Mathf.Clamp(ContentHeight(), MaxListHeight, MaxListHeight * 2f)));
                UpdateHeight();
            });
            body.Add(resizer);
        }

        void ToggleActive() {
            var skinnedMeshRenderer = Prepare() ? Owner.wrapped : null;
            var mesh = skinnedMeshRenderer != null ? skinnedMeshRenderer.sharedMesh : null;
            if (active == null && mesh != null) {
                var headers = EmptyShapes(mesh);
                active = Enumerable.Range(0, mesh.blendShapeCount).Where(index => !headers[index] && skinnedMeshRenderer.GetBlendShapeWeight(index) > 0f).ToList();
            } else {
                active = null;
                RevealSelected();
            }
            shapeScroll.scrollOffset = Vector2.zero;
            rowsKey = null;
            Refresh();
        }

        bool reveal;
        bool restoreScroll;

        void RestoreScroll() {
            restoreScroll = false;
            var offset = scroll;
            var list = shapeScroll;
            int tries = 0;
            list.schedule.Execute(() => {
                list.scrollOffset = offset;
                tries++;
            }).Every(16).Until(() => tries > 30 || tries > 0 && Mathf.Abs(list.scrollOffset.y - offset.y) < 0.5f);
        }

        void RevealSelected() => reveal = true;

        float ContentHeight() {
            var mesh = Owner != null && Owner.wrapped != null ? Owner.wrapped.sharedMesh : null;
            return (mesh != null ? mesh.blendShapeCount : 0) * Step + 14f;
        }

        void UpdateHeight() {
            float listHeight = Mathf.Clamp(EditorPrefs.GetFloat(HeightPref, MaxListHeight), MaxListHeight, MaxListHeight * 2f);
            float content = ContentHeight();
            shapeScroll.style.height = Mathf.Min(content, listHeight);
            VAPUI.SetVisible(resizer, content > MaxListHeight);
        }

        void RefreshShapes(SkinnedMeshRenderer skinnedMeshRenderer) {
            var mesh = skinnedMeshRenderer.sharedMesh;
            int count = mesh != null ? mesh.blendShapeCount : 0;
            var headers = count > 0 ? EmptyShapes(mesh) : new bool[0];
            int on = 0, shapes = 0;
            for (int position = 0; position < count; position++) {
                if (headers[position]) {
                    continue;
                }
                shapes++;
                if (skinnedMeshRenderer.GetBlendShapeWeight(position) > 0f) {
                    on++;
                }
            }
            shapesBox.SetHeader("BlendShapes", $"{on} of {shapes} Active", Changed("m_BlendShapeWeights"));
            bool any = count > 0;
            foreach (var element in new VisualElement[] { shapeSearch.parent, shapeScroll }) {
                VAPUI.SetVisible(element, any);
            }
            if (!any) {
                resizer.style.display = DisplayStyle.None;
                return;
            }
            VAPUI.SetVisible(shapeSearch, active == null);
            VAPUI.SetVisible(activeCount, active != null);
            activeCount.text = active != null ? $"{active.Count} active" : "";
            activeButton.text = active == null ? ShowActiveLabel.text : BackLabel.text;
            activeButton.tooltip = active == null ? ShowActiveLabel.tooltip : "";
            UpdateHeight();

            var rows = Rows(mesh, headers);
            string key = mesh.GetInstanceID() + "|" + string.Join(",", rows) + "|" + (active != null);
            if (key != rowsKey) {
                rowsKey = key;
                BuildRows(skinnedMeshRenderer, mesh, headers, rows);
            }
            var weights = rendererObject.FindProperty("m_BlendShapeWeights");
            foreach (var (index, row, slider) in shapeSliders) {
                VAPUI.Set(slider, skinnedMeshRenderer.GetBlendShapeWeight(index));
                VAPUI.MarkOverride(slider, index < weights.arraySize && weights.GetArrayElementAtIndex(index).prefabOverride);
                string name = mesh.GetBlendShapeName(index);
                bool selected = name == selectedShape;
                int position = rows.IndexOf(index);
                if (selected) {
                    row.style.backgroundColor = SelectedColor;
                } else if (position % 2 == 1) {
                    row.style.backgroundColor = VAPUI.Stripe;
                } else {
                    row.style.backgroundColor = Color.clear;
                }
            }
            if (restoreScroll && !reveal) {
                RestoreScroll();
            }
            if (reveal) {
                reveal = false;
                int at = rows.FindIndex(position => mesh.GetBlendShapeName(position) == selectedShape);
                if (at >= 0) {
                    float height = shapeScroll.resolvedStyle.height;
                    shapeScroll.schedule.Execute(() => shapeScroll.scrollOffset = new Vector2(0f, Mathf.Max(0f, at * Step - (height - Step) * 0.5f)));
                }
            }
        }

        List<int> Rows(Mesh mesh, bool[] headers) {
            var rows = new List<int>();
            bool filtered = active != null || !string.IsNullOrEmpty(search);
            bool Matches(int index) => active != null
                ? active.Contains(index)
                : string.IsNullOrEmpty(search) || mesh.GetBlendShapeName(index).IndexOf(search, System.StringComparison.OrdinalIgnoreCase) >= 0;
            int group = -1;
            var members = new List<int>();
            void Flush() {
                if (group < 0) {
                    rows.AddRange(members.Where(Matches));
                } else if (!filtered) {
                    rows.Add(group);
                    if (GroupOpen(mesh, group)) {
                        rows.AddRange(members);
                    }
                } else {
                    bool groupMatch = active == null && Matches(group);
                    var shown = groupMatch ? members : members.Where(Matches).ToList();
                    if (shown.Count > 0 || groupMatch) {
                        rows.Add(group);
                        rows.AddRange(shown);
                    }
                }
                members.Clear();
            }
            for (int index = 0; index < headers.Length; index++) {
                if (headers[index]) {
                    Flush();
                    group = index;
                } else {
                    members.Add(index);
                }
            }
            Flush();
            return rows;
        }

        void BuildRows(SkinnedMeshRenderer skinnedMeshRenderer, Mesh mesh, bool[] headers, List<int> rows) {
            shapeRows.Clear();
            shapeSliders.Clear();
            bool filtered = active != null || !string.IsNullOrEmpty(search);
            if (rows.Count == 0) {
                emptyLabel.text = active != null ? "No active blendshapes" : "No matching blendshapes";
                shapeRows.Add(emptyLabel);
            }
            for (int rowIndex = 0; rowIndex < rows.Count; rowIndex++) {
                int position = rows[rowIndex];
                string name = mesh.GetBlendShapeName(position);
                var row = new VisualElement { style = { height = Step, justifyContent = Justify.Center, marginLeft = -4f, marginRight = -4f, paddingLeft = 4f, paddingRight = 4f } };
                if (rowIndex % 2 == 1) {
                    row.style.backgroundColor = VAPUI.Stripe;
                }
                if (headers[position]) {
                    var group = new Foldout { text = name, value = filtered || GroupOpen(mesh, position) };
                    group.contentContainer.style.display = DisplayStyle.None;
                    group.Q<Toggle>().style.marginLeft = 0f;
                    int index = position;
                    group.RegisterValueChangedCallback(change => {
                        if (change.target != group || filtered) {
                            return;
                        }
                        SessionState.SetBool(GroupKey(mesh, index), change.newValue);
                        rowsKey = null;
                        Refresh();
                    });
                    VAPUI.ContextMenu(row, menu => GroupMenu(menu, mesh, headers, index));
                    row.Add(group);
                    shapeRows.Add(row);
                    continue;
                }
                var slider = new Slider(name, 0f, 100f) { showInputField = true, tooltip = name };
                slider.labelElement.style.minWidth = 80f;
                slider.labelElement.style.width = Length.Percent(50f);
                slider.style.marginLeft = slider.style.marginRight = 0f;
                int shape = position;
                slider.labelElement.RegisterCallback<PointerDownEvent>(pointerDown => {
                    if (pointerDown.button != 0) {
                        return;
                    }
                    selectedShape = selectedShape == name ? null : name;
                    slider.Blur();
                    Refresh();
                    pointerDown.StopPropagation();
                });
                slider.RegisterValueChangedCallback(change => SetWeight(shape, change.newValue));
                VAPUI.ContextMenu(row, menu => {
                    var weights = VAPEditorGUI.Fresh(rendererObject, "m_BlendShapeWeights");
                    if (shape < weights.arraySize) {
                        VAPUI.ApplyRevertItems(menu, new[] { weights.GetArrayElementAtIndex(shape) }, null);
                    }
                });
                row.Add(slider);
                shapeRows.Add(row);
                shapeSliders.Add((position, row, slider));
            }
        }

        void SetWeight(int index, float value) {
            if (!Prepare()) {
                return;
            }
            var skinnedMeshRenderer = Owner.wrapped;
            var weights = VAPEditorGUI.Fresh(rendererObject, "m_BlendShapeWeights");
            if (index >= weights.arraySize) {
                int size = weights.arraySize;
                weights.arraySize = index + 1;
                for (int keyIndex = size; keyIndex < index; keyIndex++) {
                    weights.GetArrayElementAtIndex(keyIndex).floatValue = skinnedMeshRenderer.GetBlendShapeWeight(keyIndex);
                }
            }
            weights.GetArrayElementAtIndex(index).floatValue = value;
            rendererObject.ApplyModifiedProperties();
        }

        void GroupMenu(DropdownMenu menu, Mesh mesh, bool[] headers, int index) {
            var groups = Enumerable.Range(0, headers.Length).Where(keyIndex => headers[keyIndex]).ToList();
            bool open = GroupOpen(mesh, index);
            void Item(string label, bool enabled, System.Func<int, bool?> state) {
                if (!enabled) {
                    return;
                }
                menu.AppendAction(label, _ => {
                    foreach (int group in groups) {
                        var value = state(group);
                        if (value.HasValue) {
                            SessionState.SetBool(GroupKey(mesh, group), value.Value);
                        }
                    }
                    rowsKey = null;
                    Refresh();
                });
            }
            bool anyOpen = groups.Any(group => GroupOpen(mesh, group));
            bool anyClosed = groups.Any(group => !GroupOpen(mesh, group));
            bool others = groups.Any(group => GroupOpen(mesh, group) != (group == index));
            Item(open ? "Collapse" : "Expand", true, group => group == index ? !open : (bool?)null);
            if (anyOpen || anyClosed || others) {
                menu.AppendSeparator();
            }
            Item("Collapse All", anyOpen, group => false);
            Item("Expand All", anyClosed, group => true);
            Item("Collapse All But This One", others, group => group == index);
        }

        bool ShowNormals() {
            var mesh = Owner != null && Owner.wrapped != null ? Owner.wrapped.sharedMesh : null;
            if (mesh == null) {
                return false;
            }

            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(mesh)) as ModelImporter;
            return importer == null || importer.importBlendShapeNormals == ModelImporterNormals.None;
        }

        bool NormalsLocked => VAPPrefabLock.IsFromPrefab(Owner);

        void SetNormals(bool on) {
            VAPEditorGUI.Store(serializedObject, nameof(VAPSkinnedMeshRenderer.blendShapeNormals), property => property.boolValue = on);
            Refresh();
        }

        SerializedProperty NormalNames() {
            return VAPEditorGUI.Fresh(serializedObject, nameof(VAPSkinnedMeshRenderer.normalBlendShapes));
        }

        void BuildNormals(VisualElement body) {
            normals = new VAPList(serializedObject, nameof(VAPSkinnedMeshRenderer.normalBlendShapes), () => {
                var row = new VAPListRow();
                var field = new TextField();
                VAPUI.Grow(field);
                field.style.marginTop = field.style.marginBottom = 1f;
                field.style.marginLeft = 0f;
                field.RegisterValueChangedCallback(change => SetName(row.Index, change.newValue));
                VAPUI.FieldStatus(field);
                var search = VAPUI.SearchButton("Pick a blendshape from the avatar", "Blendshape", "No blendshapes on this avatar", MeshBlendshapes, value => SetName(row.Index, value));
                row.Root.Add(VAPUI.Row(field, search));
                return row;
            }, (row, element, added) => {
                var field = row.Root.Q<TextField>();
                var icon = row.Root.Q<Image>(VAPUI.StatusIconName);
                VAPUI.Set(field, element.stringValue);
                VAPUI.SetOverride(field, !added && element.prefabOverride);
                row.Root.SetEnabled(!NormalsLocked);
                var available = Owner != null && Owner.wrapped != null ? Blendshapes.Names(Owner.wrapped.sharedMesh) : new string[0];
                string value = element.stringValue;
                string status;
                if (string.IsNullOrEmpty(value)) {
                    status = "Empty; type a name or pick one with the search button.";
                } else if (!available.Contains(value)) {
                    status = "The mesh doesn't have this blendshape.";
                } else {
                    status = null;
                }
                VAPUI.SetStatus(icon, status);
            }, element => element.stringValue = "", RefreshNormals);
            normals.Picker = button => MultiPick.Show(button, "Blendshapes", "No blendshapes on this mesh", MeshBlendshapes(), Added(),
                picked => normals.Append(picked, (element, name) => element.stringValue = name));
            body.Add(normals.Root);
            copyButton = new Button(() => {
                var list = NormalNames();
                EditorGUIUtility.systemCopyBuffer = string.Join("\n", Enumerable.Range(0, list.arraySize).Select(index => list.GetArrayElementAtIndex(index).stringValue).Where(name => !string.IsNullOrEmpty(name)));
            }) { text = CopyLabel.text, tooltip = CopyLabel.tooltip, style = { width = 50f, marginLeft = 0f, marginRight = 0f, borderTopRightRadius = 0f, borderBottomRightRadius = 0f } };
            pasteButton = new Button(() => {
                var added = Added();
                foreach (var line in (EditorGUIUtility.systemCopyBuffer ?? "").Split('\n')) {
                    string name = line.Trim();
                    if (name.Length > 0 && added.Add(name)) {
                        Add(name);
                    }
                }
            }) { text = PasteLabel.text, tooltip = PasteLabel.tooltip, style = { width = 50f, marginLeft = 0f, borderTopLeftRadius = 0f, borderBottomLeftRadius = 0f, borderLeftWidth = 0f } };
            normals.Footer(VAPUI.Row(copyButton, pasteButton));
        }

        List<(string group, string[] names)> MeshBlendshapes() {
            var skinnedMeshRenderer = Owner != null ? Owner.wrapped : null;
            var names = skinnedMeshRenderer != null ? Blendshapes.Names(skinnedMeshRenderer.sharedMesh) : new string[0];
            return names.Length > 0 ? new List<(string, string[])> { (skinnedMeshRenderer.name, names) } : new List<(string, string[])>();
        }

        void SetName(int index, string value) {
            var list = NormalNames();
            if (index < 0 || index >= list.arraySize) {
                return;
            }
            list.GetArrayElementAtIndex(index).stringValue = value;
            serializedObject.ApplyModifiedProperties();
        }

        HashSet<string> Added() {
            var list = NormalNames();
            var added = new HashSet<string>();
            for (int index = 0; index < list.arraySize; index++) {
                added.Add(list.GetArrayElementAtIndex(index).stringValue);
            }
            return added;
        }

        void Add(string name) {
            var property = NormalNames();
            int index = property.arraySize;
            property.arraySize = index + 1;
            property.GetArrayElementAtIndex(index).stringValue = name;
            property.serializedObject.ApplyModifiedProperties();
            RefreshNormals();
        }

        void RefreshNormals() {
            if (normalsBox == null || Owner == null) {
                return;
            }
            bool show = ShowNormals();
            VAPUI.SetVisible(normalsBox.Root, show);
            if (!show) {
                return;
            }
            serializedObject.Update();
            normalsBox.SetAllowed(Owner.blendShapeNormals);
            normalsEnabled();
            var enabledProperty = serializedObject.FindProperty(nameof(VAPSkinnedMeshRenderer.blendShapeNormals));
            var list = NormalNames();
            normalsBox.SetHeader(NormalsLabel.text, null, VRCFuryWrap.Changed(enabledProperty) || VRCFuryWrap.Changed(list));
            bool locked = NormalsLocked;
            copyButton.SetEnabled(list.arraySize > 0);
            pasteButton.SetEnabled(!locked);
            normals.Refresh(!locked, !locked);
        }

        static readonly Dictionary<Mesh, (int dirty, bool[] empty)> emptyShapes = new Dictionary<Mesh, (int, bool[])>();

        internal static void ClearEmptyShapes() => emptyShapes.Clear();

        internal static bool[] EmptyShapes(Mesh mesh) {
            int dirty = EditorUtility.GetDirtyCount(mesh);
            if (emptyShapes.TryGetValue(mesh, out var cached) && cached.dirty == dirty && cached.empty.Length == mesh.blendShapeCount) {
                return cached.empty;
            }

            var empty = new bool[mesh.blendShapeCount];
            var buffer = new BlendShapeFrame(mesh.vertexCount);
            for (int index = 0; index < empty.Length; index++) {
                string name = mesh.GetBlendShapeName(index);
                if (IsSilence(name) || !StartsWithSymbol(name)) {
                    continue;
                }

                int frames = mesh.GetBlendShapeFrameCount(index);
                bool moves = false;
                for (int frame = 0; frame < frames && !moves; frame++) {
                    moves = buffer.Read(mesh, index, frame).Moves;
                }
                empty[index] = !moves;
            }
            emptyShapes[mesh] = (dirty, empty);
            return empty;
        }

        static bool StartsWithSymbol(string name) {
            string trimmed = name.TrimStart();
            return trimmed.Length > 0 && trimmed[0] < 128 && (char.IsPunctuation(trimmed[0]) || char.IsSymbol(trimmed[0]));
        }

        static bool IsSilence(string name) {
            string lower = name.ToLowerInvariant();
            return lower == "sil" || lower.EndsWith("v_sil");
        }

        static string GroupKey(Mesh mesh, int index) => $"VAP.SkinnedMeshRenderer.Group.{mesh.GetInstanceID()}.{mesh.GetBlendShapeName(index)}";

        static bool GroupOpen(Mesh mesh, int index) => SessionState.GetBool(GroupKey(mesh, index), true);

        [MenuItem("CONTEXT/SkinnedMeshRenderer/Wrap with VAP", true)]
        static bool ValidateWrap(MenuCommand command) =>
            command.context is SkinnedMeshRenderer skinnedMeshRenderer && skinnedMeshRenderer.GetComponent<VAPSkinnedMeshRenderer>() == null;

        [MenuItem("CONTEXT/SkinnedMeshRenderer/Wrap with VAP")]
        static void Wrap(MenuCommand command) {
            var skinnedMeshRenderer = (SkinnedMeshRenderer)command.context;
            Undo.SetCurrentGroupName("Wrap with VAP");
            int group = Undo.GetCurrentGroup();
            var skinnedMesh = Undo.AddComponent<VAPSkinnedMeshRenderer>(skinnedMeshRenderer.gameObject);
            skinnedMesh.wrapped = skinnedMeshRenderer;
            var components = skinnedMeshRenderer.GetComponents<Component>();
            int index = System.Array.IndexOf(components, skinnedMeshRenderer);
            for (int position = components.Length - 1; position > index; position--) {
                if (!ComponentUtility.MoveComponentUp(skinnedMesh)) {
                    break;
                }
            }

            Undo.RecordObject(skinnedMeshRenderer, "Wrap with VAP");
            SkinnedMeshRendererBuild.Enforce(skinnedMeshRenderer, skinnedMesh);
            PrefabUtility.RecordPrefabInstancePropertyModifications(skinnedMeshRenderer);
            EditorUtility.SetDirty(skinnedMesh);
            WrappedToggles.Set(skinnedMeshRenderer, true);
            Undo.CollapseUndoOperations(group);
            ActiveEditorTracker.sharedTracker.ForceRebuild();
        }

        [MenuItem("CONTEXT/VAPSkinnedMeshRenderer/Unwrap", true)]
        static bool ValidateUnwrap(MenuCommand command) => WrappedToggles.CanUnwrap(command.context);

        [MenuItem("CONTEXT/VAPSkinnedMeshRenderer/Unwrap")]
        static void Unwrap(MenuCommand command) {
            var skinnedMesh = (VAPSkinnedMeshRenderer)command.context;
            Undo.SetCurrentGroupName("Unwrap Skinned Mesh Renderer");
            int group = Undo.GetCurrentGroup();
            WrappedToggles.Release(skinnedMesh, skinnedMesh.wrapped);
            Undo.CollapseUndoOperations(group);
        }
    }
}

namespace VAP.Editor {
    internal class EmptyBlendShapesReset : AssetPostprocessor {
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom) =>
            VAPSkinnedMeshRendererEditor.ClearEmptyShapes();
    }
}
