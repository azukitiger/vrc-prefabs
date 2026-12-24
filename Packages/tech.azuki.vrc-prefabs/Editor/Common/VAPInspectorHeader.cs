using System.Linq;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    public static class VAPInspectorHeader {
        const float IconSize = 16f;

        static readonly ConditionalWeakTable<VisualElement, Object> IconSources = new ConditionalWeakTable<VisualElement, Object>();

        static Texture2D fallbackIcon;

        static Texture Icon(VisualElement root) {
            if (IconSources.TryGetValue(root, out var source) && source != null) {
                var icon = AssetPreview.GetMiniThumbnail(source);
                if (icon != null) {
                    return icon;
                }
            }
            if (fallbackIcon == null) {
                fallbackIcon = AssetDatabase.LoadAssetAtPath<Texture2D>(VAPFaceTrackingDebug.IconPath);
            }

            return fallbackIcon;
        }

        static bool Added(VisualElement root) =>
            IconSources.TryGetValue(root, out var source) && source is Component component && component != null && PrefabUtility.IsAddedComponentOverride(component);

        static VisualElement EditorElement(VisualElement root) {
            var element = root;
            while (element != null && element.GetType().Name != "EditorElement") {
                element = element.parent;
            }

            return element;
        }

        static void AddedBar(VisualElement root) {
            var editorElement = EditorElement(root);
            if (editorElement == null) {
                return;
            }

            bool added = Added(root);
            VAPUI.ToggleOverrideBar(editorElement, "vap-added-bar", added, 0f);
        }

        static readonly ConditionalWeakTable<IMGUIContainer, System.Action> Wrapped = new ConditionalWeakTable<IMGUIContainer, System.Action>();

        static readonly ConditionalWeakTable<VisualElement, UnityEditor.Editor> EditButtons = new ConditionalWeakTable<VisualElement, UnityEditor.Editor>();
        static readonly GUIContent EditLabel = new GUIContent("", "Edit in Prefab");
        static GUIStyle editStyle;

        internal static void AddEditButton(VisualElement root, UnityEditor.Editor editor) {
            EditButtons.Remove(root);
            EditButtons.Add(root, editor);
        }

        static UnityEditor.Editor EditFor(VisualElement root) =>
            root != null && EditButtons.TryGetValue(root, out var editor) && editor != null && editor.targets.Any(VAPPrefabLock.IsFromPrefab) ? editor : null;

        static Rect EditRect(Rect area) => new Rect(area.xMax - IconSize - 2f, Mathf.Round(area.y + (area.height - IconSize) / 2), IconSize, IconSize);

        static void DrawEdit(Rect rect) {
            if (editStyle == null) {
                editStyle = new GUIStyle("IconButton");
            }
            if (EditLabel.image == null) {
                EditLabel.image = EditorGUIUtility.IconContent("Prefab Icon").image;
            }
            if (rect.Contains(Event.current.mousePosition)) {
                var hover = new Rect(rect.x - 2f, rect.y - 2f, rect.width + 4f, rect.height + 4f);
                var tint = EditorGUIUtility.isProSkin ? new Color(1f, 1f, 1f, 0.12f) : new Color(0f, 0f, 0f, 0.12f);
                GUI.DrawTexture(hover, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, tint, 0f, 3f);
            }
            editStyle.Draw(rect, EditLabel, false, false, false, false);
            GUI.Label(rect, new GUIContent("", EditLabel.tooltip), GUIStyle.none);
        }

        static bool HandleEdit(Rect area, VisualElement root) {
            var currentEvent = Event.current;
            if (currentEvent.type != EventType.MouseDown || currentEvent.button != 0) {
                return false;
            }

            var editor = EditFor(root);
            if (editor == null || !EditRect(area).Contains(currentEvent.mousePosition)) {
                return false;
            }

            var target = editor.targets.FirstOrDefault(VAPPrefabLock.IsFromPrefab);
            currentEvent.Use();
            if (target != null) {
                EditorApplication.delayCall += () => VAPPrefabLock.Open(target);
            }

            return true;
        }


        public class Toggle {
            public System.Func<bool> Get;
            public System.Action<bool> Set;
            public string Tooltip;
        }

        static void RepaintOnHover(VisualElement root) {
            root.RegisterCallback<MouseMoveEvent>(mouseMove => RepaintContainer(mouseMove.target), TrickleDown.TrickleDown);
            root.RegisterCallback<MouseOutEvent>(mouseOut => RepaintContainer(mouseOut.target), TrickleDown.TrickleDown);
            root.RegisterCallback<MouseLeaveEvent>(mouseLeave => root.Query<IMGUIContainer>().ForEach(container => container.MarkDirtyRepaint()));
        }

        static void RepaintContainer(IEventHandler target) {
            for (var element = target as VisualElement; element != null; element = element.parent) {
                if (element is IMGUIContainer container) {
                    container.MarkDirtyRepaint();
                    return;
                }
            }
        }

        public static void Attach(VisualElement inspectorRoot, string title, UnityEditor.Editor editor = null, Toggle toggle = null, Object iconSource = null, bool warnInPrefabs = false) {
            Object source;
            if (iconSource != null) {
                source = iconSource;
            } else if (editor != null) {
                source = editor.target;
            } else {
                source = null;
            }
            IconSources.Remove(inspectorRoot);
            if (source != null) {
                IconSources.Add(inspectorRoot, source);
            }
#if !VAP_NDMF
            inspectorRoot.Clear();
            inspectorRoot.Add(new HelpBox("NDMF is not installed, so this component does nothing when the avatar is built. " +
                "Install NDMF (nadena.dev.ndmf) from the VRChat Creator Companion.", HelpBoxMessageType.Error));
#endif
            if (editor != null) {
                inspectorRoot.Add(NotInAvatarWarning(editor, warnInPrefabs));
            }

            RepaintOnHover(inspectorRoot);
            Object[] Targets() {
                if (editor != null) {
                    return editor.targets;
                } else if (source != null) {
                    return new[] { source };
                } else {
                    return System.Array.Empty<Object>();
                }
            }
            VAPUI.HideNonPrefabOverrides(inspectorRoot, Targets);
            IVisualElementScheduledItem watch = null;
            inspectorRoot.RegisterCallback<AttachToPanelEvent>(_ => {
                inspectorRoot.schedule.Execute(() => {
                    if (!WrapTitlebar(inspectorRoot, title, toggle)) {
                        AddFallback(inspectorRoot, title, toggle);
                    }
                });
                watch?.Pause();
                watch = inspectorRoot.schedule.Execute(() => {
                    WrapTitlebar(inspectorRoot, title, toggle);
                    AddedBar(inspectorRoot);
                }).Every(150);
            });
            inspectorRoot.RegisterCallback<DetachFromPanelEvent>(_ => watch?.Pause());
        }

        static bool InScene(Component component) =>
            !EditorUtility.IsPersistent(component) && UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(component.gameObject) == null;

        static VisualElement NotInAvatarWarning(UnityEditor.Editor editor, bool warnInPrefabs) {
            var box = VAPUI.ErrorBox(VAPEditorGUI.NotInAvatar);
            box.style.marginTop = 8f;
            void Refresh() => VAPUI.SetVisible(box, editor.targets.Any(asset => asset is Component component && VAPAvatar.Descriptor(component) == null && (warnInPrefabs || InScene(component))));
            Refresh();
            VAPUI.Every(box, 500, Refresh);
            return box;
        }

        static bool WrapTitlebar(VisualElement root, string title, Toggle toggle) {
            var editorElement = EditorElement(root);
            if (editorElement == null) {
                return false;
            }

            IMGUIContainer titlebar = null;
            foreach (var child in editorElement.Children()) {
                if (child is IMGUIContainer container && container.name != null && container.name.EndsWith("Header")) {
                    titlebar = container;
                    break;
                }
            }
            if (titlebar == null) {
                return false;
            }

            if (Wrapped.TryGetValue(titlebar, out var ours)) {
                if (titlebar.onGUIHandler == ours) {
                    return true;
                }

                Wrapped.Remove(titlebar);
            }

            var original = titlebar.onGUIHandler;
            System.Action handler = () => {
                var rect = titlebar.contentRect;
                float left = rect.height > 30f ? 0f : 18f;
                var area = new Rect(left, 1, Mathf.Max(0, rect.width - left - 64), Mathf.Max(0, rect.height - 2));
                if (HandleToggle(area, toggle) || HandleEdit(area, root)) {
                    titlebar.MarkDirtyRepaint();
                    return;
                }
                if (OnNativeToggle(area)) {
                    Event.current.mousePosition = new Vector2(NativeToggleRect(area).xMax + 4f, Event.current.mousePosition.y);
                }
                original?.Invoke();
                if (Event.current.type != EventType.Repaint) {
                    return;
                }

                EditorGUI.DrawRect(area, EditorGUIUtility.isProSkin ? new Color32(62, 62, 62, 255) : new Color32(203, 203, 203, 255));
                Draw(area, title, toggle, root);
            };
            Wrapped.Add(titlebar, handler);
            titlebar.onGUIHandler = handler;
            titlebar.MarkDirtyRepaint();
            return true;
        }

        static void AddFallback(VisualElement root, string title, Toggle toggle) {
            if (root.Q<IMGUIContainer>("VAPHeaderFallback") != null) {
                return;
            }

            var bar = new IMGUIContainer(() => {
                var rect = GUILayoutUtility.GetRect(0, 20, GUILayout.ExpandWidth(true));
                if (HandleToggle(rect, toggle) || HandleEdit(rect, root)) {
                    return;
                }

                if (Event.current.type == EventType.Repaint) {
                    Draw(rect, title, toggle, root);
                }
            }) { name = "VAPHeaderFallback" };
            bar.style.marginBottom = 4;
            root.Insert(0, bar);
        }

        const float ToggleSize = 14f;

        static Rect IconRect(Rect area) => new Rect(area.x + 2, Mathf.Round(area.y + (area.height - IconSize) / 2), IconSize, IconSize);

        static Rect ToggleRect(Rect area) {
            var box = IconRect(area);
            return new Rect(box.xMax + 6, Mathf.Round(area.y + (area.height - ToggleSize) / 2), ToggleSize, ToggleSize);
        }

        static bool OnNativeToggle(Rect area) {
            var currentEvent = Event.current;
            if (currentEvent.button != 0 || (currentEvent.type != EventType.MouseDown && currentEvent.type != EventType.MouseUp)) {
                return false;
            }
            return NativeToggleRect(area).Contains(currentEvent.mousePosition);
        }

        static Rect NativeToggleRect(Rect area) => new Rect(IconRect(area).xMax, area.y, 24f, area.height);

        static bool HandleToggle(Rect area, Toggle toggle) {
            var currentEvent = Event.current;
            if (toggle == null || currentEvent.type != EventType.MouseDown || currentEvent.button != 0 || !ToggleRect(area).Contains(currentEvent.mousePosition)) {
                return false;
            }

            toggle.Set(!toggle.Get());
            currentEvent.Use();
            return true;
        }

        static void Draw(Rect area, string title, Toggle toggle, VisualElement root) {
            float height = area.height;
            var box = IconRect(area);
            var icon = Icon(root);
            if (icon != null) {
                GUI.DrawTexture(box, icon, ScaleMode.ScaleToFit, true);
            }
            if (Added(root)) {
                var badge = EditorGUIUtility.IconContent("PrefabOverlayAdded Icon").image;
                if (badge != null) {
                    GUI.DrawTexture(box, badge, ScaleMode.ScaleToFit, true);
                }
            }

            float labelX = box.xMax + 6;
            if (toggle != null) {
                var rect = ToggleRect(area);
                EditorStyles.toggle.Draw(rect, GUIContent.none, false, false, toggle.Get(), false);
                if (!string.IsNullOrEmpty(toggle.Tooltip)) {
                    GUI.Label(rect, new GUIContent("", toggle.Tooltip), GUIStyle.none);
                }
                labelX = rect.xMax + 6;
            }
            float labelEnd = area.xMax;
            if (EditFor(root) != null) {
                var edit = EditRect(area);
                DrawEdit(edit);
                labelEnd = edit.x - 4f;
            }
            var labelRect = new Rect(labelX, area.y, Mathf.Max(0, labelEnd - labelX), height);
            GUI.Label(labelRect, title, new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleLeft });
        }
    }
}
