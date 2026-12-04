#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3A.Editor;

namespace VAP.Editor {
    [CustomEditor(typeof(VAPFaceTrackingDebug))]
    [CanEditMultipleObjects]
    public class VAPFaceTrackingDebugEditor : UnityEditor.Editor {
        const string Title = "VRC Face Tracking BlendShape Set";
        const string LogName = "VAP Face Tracking BlendShape Set";
        static float Line => VAPEditorGUI.Line;
        static float Step => Line + EditorGUIUtility.standardVerticalSpacing;
        static float HiddenTop => Step * 4f + 10f;

        static readonly GUIContent CopyContent = new GUIContent("Copy", "Copy this Blendshapes Set, to paste into the avatar descriptor or another component.");
        static readonly GUIContent PasteContent = new GUIContent("Paste", "Replace this set with one copied from the avatar descriptor or another component.");
        static readonly GUIContent NameLabel = new GUIContent("Blendshapes Set Name", "Name of the set added to the avatar descriptor. It must not match another Blendshapes Set on this avatar.");
        static readonly GUIContent WeightLabel = new GUIContent("Default Weight", "Initial weight for this set at avatar load.");
        static readonly GUIContent FormatLabel = new GUIContent("Auto-Fill Format",
            "Optional. How blendshapes are named. * is the tracking key name: *Debug finds JawOpenDebug, Debug* finds DebugJawOpen. " +
            "Empty mappings are also auto-filled this way when the avatar is built. Leave empty to turn auto-fill off.");
        static readonly GUIContent MeshesLabel = new GUIContent("Face Tracking Meshes",
            "Added to the avatar's Face Tracking Meshes at build time. Leave empty to use meshes under this object " +
            "that have blendshapes used by this set or matching the auto-fill format.");
        static readonly string[] Tabs = { "All", "Eyes", "Brows", "Nose", "Cheek", "Jaw", "Lip", "Mouth", "Tongue", "Throat", "Visemes" };

        List<SkinnedMeshRenderer> catalogMeshes = new List<SkinnedMeshRenderer>();
        readonly FaceTrackingBlendshapesSetDrawer drawer = new FaceTrackingBlendshapesSetDrawer();
        static readonly System.Reflection.FieldInfo StatesField = typeof(FaceTrackingBlendshapesSetDrawer).GetField(
            "_states", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        static readonly System.Reflection.MethodInfo InvalidateBindings = typeof(FaceTrackingEditorContext).GetMethod(
            "InvalidateBindings", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);

        VisualElement single, fields;
        PropertyField meshes;
        HelpBox multi, hint, error;
        Button paste, autoFill;
        Cached<string> conflict;
        string lastError;

        bool Locked => targets.Any(VAPPrefabLock.IsFromPrefab);

        public override VisualElement CreateInspectorGUI() {
            var root = new VisualElement();
            root.Add(VAPUI.Status(1000, () => targets.Length == 1 && target != null ? (Conflict(), MessageType.Error) : (null, MessageType.None)));
            multi = new HelpBox("Select one component to edit its Blendshapes Set.", HelpBoxMessageType.None);
            root.Add(multi);
            single = new VisualElement();
            root.Add(single);
            meshes = new PropertyField(serializedObject.FindProperty("meshes"), MeshesLabel.text) { tooltip = MeshesLabel.tooltip };
            single.Add(meshes);
            single.Add(VAPUI.Space(4f));

            var box = new VisualElement();
            box.AddToClassList("unity-box");
            box.style.paddingLeft = box.style.paddingRight = box.style.paddingTop = box.style.paddingBottom = 10f;
            var copy = new Button(() => EditorGUIUtility.systemCopyBuffer = FaceTrackingClipboard.SerializeBlendshapesSets(new[] { ((VAPBlendshapeSetBase)target).blendshapesSet })) {
                text = CopyContent.text,
                tooltip = CopyContent.tooltip,
                style = { width = 64f, marginRight = 0f },
            };
            paste = new Button(() => {
                serializedObject.Update();
                PasteSet(serializedObject.FindProperty("blendshapesSet"));
            }) { text = PasteContent.text, tooltip = PasteContent.tooltip, style = { width = 64f, marginLeft = 6f, marginRight = 0f } };
            box.Add(VAPUI.Header("Blendshapes Set", VAPUI.Row(copy, paste)));
            fields = new VisualElement();
            var name = new TextField(NameLabel.text) { bindingPath = "blendshapesSet.setName", tooltip = NameLabel.tooltip, maxLength = 100 };
            name.AddToClassList(TextField.alignedFieldUssClassName);
            fields.Add(name);
            var weight = new Slider(WeightLabel.text, 0f, 1f) { bindingPath = "blendshapesSet.setWeight", tooltip = WeightLabel.tooltip, showInputField = true };
            weight.AddToClassList(Slider.alignedFieldUssClassName);
            fields.Add(weight);
            var format = new TextField(FormatLabel.text) { bindingPath = "nameFormat", tooltip = FormatLabel.tooltip };
            format.AddToClassList(TextField.alignedFieldUssClassName);
            format.style.marginTop = 5f;
            fields.Add(format);
            hint = new HelpBox("", HelpBoxMessageType.Info);
            fields.Add(hint);
            autoFill = new Button(() => {
                serializedObject.Update();
                AutoFill(serializedObject.FindProperty("blendshapesSet"), serializedObject.FindProperty("nameFormat").stringValue);
            }) { text = "Auto-Fill Blendshapes" };
            var clear = new Button(() => {
                if (!EditorUtility.DisplayDialog("Clear Blendshapes", "Clear every blendshape mapping in this set?", "Clear", "Cancel")) {
                    return;
                }
                serializedObject.Update();
                Undo.SetCurrentGroupName("Clear Blendshapes");
                FaceTrackingDebugSetFiller.Clear(serializedObject.FindProperty("blendshapesSet"));
                serializedObject.ApplyModifiedProperties();
                RefreshDrawer();
            }) { text = "Clear Blendshapes" };
            var buttons = VAPUI.Row(VAPUI.Grow(autoFill), VAPUI.Grow(clear));
            buttons.style.marginTop = 5f;
            fields.Add(buttons);
            box.Add(fields);
            box.Add(new IMGUIContainer(SafeDrawSdk));
            single.Add(box);
            error = new HelpBox("", HelpBoxMessageType.Error) { style = { display = DisplayStyle.None } };
            root.Add(error);
            Refresh();
            VAPUI.Every(root, 200, Refresh);
            VAPInspectorHeader.Attach(root, Title, this);
            return VAPPrefabLock.AddEditButton(root, this);
        }

        string Conflict() {
            conflict ??= new Cached<string>(1.0, () => {
                var debug = (VAPFaceTrackingDebug)target;
                return BlendshapeSetNameCheck.Conflict(debug, VAPAvatar.Descriptor(debug));
            });
            return conflict.Value is string text ? text + " Use a different name. The avatar won't build until this is fixed." : null;
        }

        void Refresh() {
            if (target == null) {
                return;
            }
            bool one = targets.Length == 1;
            multi.style.display = one ? DisplayStyle.None : DisplayStyle.Flex;
            single.style.display = one ? DisplayStyle.Flex : DisplayStyle.None;
            if (!one) {
                return;
            }
            serializedObject.Update();
            bool locked = Locked;
            fields.SetEnabled(!locked);
            paste.SetEnabled(!locked);
            meshes.SetEnabled(!locked);
            string format = serializedObject.FindProperty("nameFormat").stringValue;
            bool formatHint = FaceTrackingDebugSetFiller.HasFormat(format) && !format.Contains("*");
            hint.style.display = formatHint ? DisplayStyle.Flex : DisplayStyle.None;
            if (formatHint) {
                hint.text = $"Use * for the tracking key name, like *Debug, Debug* or Debug*Debug. Without *, this is read as {FaceTrackingDebugSetFiller.Normalize(format)}.";
            }
            autoFill.SetEnabled(catalogMeshes.Count > 0 && FaceTrackingDebugSetFiller.HasFormat(format));
            error.style.display = lastError != null ? DisplayStyle.Flex : DisplayStyle.None;
            error.text = lastError != null ? "Couldn't draw this component:\n" + lastError : "";
        }

        void SafeDrawSdk() {
            try {
                DrawSdk();
                lastError = null;
            } catch (ExitGUIException) {
                throw;
            } catch (System.Exception exception) {
                if (lastError != exception.Message) {
                    Debug.LogException(exception, target);
                }

                lastError = exception.Message;
            }
        }

        void DrawSdk() {
            if (target == null || targets.Length != 1) {
                return;
            }

            serializedObject.Update();
            bool locked = Locked;
            var component = (VAPBlendshapeSetBase)target;
            var set = serializedObject.FindProperty("blendshapesSet");
            FaceTrackingDebugSetFiller.EnsureArrays(set);
            UpdateCatalog(component, set);
            float sdkHeight = drawer.GetPropertyHeight(set, GUIContent.none);
            var clip = GUILayoutUtility.GetRect(0f, sdkHeight - HiddenTop, GUILayout.ExpandWidth(true));
            using (new EditorGUI.DisabledScope(locked)) {
                HandleScrollWheel(clip);
                GUI.BeginClip(clip);
                drawer.OnGUI(new Rect(0f, -HiddenTop, clip.width, sdkHeight), set, GUIContent.none);
                GUI.EndClip();
            }
            if (locked) {
                DrawViewControls(clip);
            }

            serializedObject.ApplyModifiedProperties();
        }

        object ViewState() {
            if (StatesField == null || !(StatesField.GetValue(drawer) is System.Collections.IDictionary states)) {
                return null;
            }

            return states[(target.GetInstanceID(), "$inspector")];
        }

        void DrawViewControls(Rect area) {
            object state = ViewState();
            if (state == null) {
                return;
            }

            var type = state.GetType();
            var tabField = type.GetField("tab");
            var searchField = type.GetField("search");
            if (tabField == null || searchField == null) {
                return;
            }

            var tabs = new Rect(area.x, area.y, area.width, Line);
            var search = new Rect(area.x, area.y + Step, area.width, Line);
            tabField.SetValue(state, GUI.Toolbar(tabs, (int)tabField.GetValue(state), Tabs, EditorStyles.toolbarButton));
            searchField.SetValue(state, EditorGUI.TextField(search, (string)searchField.GetValue(state) ?? "",
                GUI.skin.FindStyle("ToolbarSearchTextField") ?? EditorStyles.toolbarTextField));

            if (!Scrollable(state, out var scrollField, out float content, out float view)) {
                return;
            }

            float barWidth = GUI.skin.verticalScrollbar.fixedWidth;
            var bar = new Rect(area.xMax - barWidth, area.y + Step * 4f, barWidth, view);
            var scroll = (Vector2)scrollField.GetValue(state);
            scroll.y = GUI.VerticalScrollbar(bar, scroll.y, view, 0f, content);
            scrollField.SetValue(state, scroll);
        }

        void HandleScrollWheel(Rect clip) {
            var currentEvent = Event.current;
            if (currentEvent.type != EventType.ScrollWheel) {
                return;
            }

            object state = ViewState();
            if (!Scrollable(state, out var scrollField, out float content, out float view)) {
                return;
            }

            var viewport = new Rect(clip.x, clip.y + Step * 4f, clip.width, view);
            if (!viewport.Contains(currentEvent.mousePosition)) {
                return;
            }

            var scroll = (Vector2)scrollField.GetValue(state);
            scroll.y = Mathf.Clamp(scroll.y + currentEvent.delta.y * 20f, 0f, content - view);
            scrollField.SetValue(state, scroll);
            currentEvent.Use();
        }

        static bool Scrollable(object state, out System.Reflection.FieldInfo scrollField, out float content, out float view) {
            scrollField = state?.GetType().GetField("scroll");
            var heightField = state?.GetType().GetField("contentHeight");
            content = heightField != null ? (float)heightField.GetValue(state) : 0f;
            view = Mathf.Min(280f, content);
            return scrollField != null && heightField != null && content > view;
        }

        void UpdateCatalog(VAPBlendshapeSetBase component, SerializedProperty set) {
            var list = new List<SkinnedMeshRenderer>();
            var descriptor = VAPAvatar.Descriptor(component);
            if (descriptor != null && descriptor.faceTrackingMeshes != null) {
                list.AddRange(descriptor.faceTrackingMeshes.Where(renderer => renderer != null));
            }

            string format = FaceTrackingDebugSetFiller.Normalize(component.nameFormat);
            foreach (var smr in FaceTrackingDebugBuild.MeshesFor(component, format)) {
                if (smr != null && !list.Contains(smr)) {
                    list.Add(smr);
                }
            }

            if (list.Count > 16) {
                list.RemoveRange(16, list.Count - 16);
            }

            var context = FaceTrackingEditorContext.ForProperty(set);
            if (context.SourceAvatar != null) {
                context.SourceAvatar = null;
            }

            if (!list.SequenceEqual(catalogMeshes)) {
                catalogMeshes = list;
                context.SetMeshes(list);
            }
        }

        void AutoFill(SerializedProperty set, string format) {
            Undo.SetCurrentGroupName("Auto-Fill Blendshapes");
            var missing = new List<string>();
            int filled = FaceTrackingDebugSetFiller.AutoFill(set, format, FaceTrackingDebugSetFiller.BlendshapeNames(catalogMeshes), missing);
            set.serializedObject.ApplyModifiedProperties();
            RefreshDrawer();
            string notFound;
            if (missing.Count > 0) {
                string more = missing.Count > 10 ? ", ..." : "";
                notFound = $" Not found ({missing.Count}): {string.Join(", ", missing.Take(10))}{more}";
            } else {
                notFound = "";
            }
            Debug.Log($"[{LogName}] Auto-filled {filled} keys with {FaceTrackingDebugSetFiller.Normalize(format)}." + notFound, target);
        }

        static void RefreshDrawer() => InvalidateBindings?.Invoke(null, null);

        static void PasteSet(SerializedProperty set) {
            if (!FaceTrackingClipboard.TryParseBlendshapesSets(EditorGUIUtility.systemCopyBuffer, out var parsed, out string error) || parsed.Count == 0) {
                EditorUtility.DisplayDialog("Paste Blendshapes Set", "The clipboard doesn't hold a Blendshapes Set.\n\n" + error, "OK");
                return;
            }
            Undo.SetCurrentGroupName("Paste Blendshapes Set");
            set.boxedValue = parsed[0];
            FaceTrackingDebugSetFiller.EnsureArrays(set);
            set.serializedObject.ApplyModifiedProperties();
            RefreshDrawer();
        }
    }
}
#endif
