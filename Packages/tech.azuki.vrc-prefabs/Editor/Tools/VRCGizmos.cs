using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Overlays;
using UnityEditor.SceneManagement;
using UnityEditor.Toolbars;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using Object = UnityEngine.Object;

namespace VAP.Editor {
    [InitializeOnLoad]
    public static class VRCGizmos {
        const string Log = "[VAP VRC Gizmos] ";
        const string SelectedKey = "VAP.VRCGizmos.SelectedOnly";
        const string PinnedKey = "VAP.VRCGizmos.ShowPinned";
        const string AvatarCollidersKey = "VAP.VRCGizmos.AvatarColliders";
        static readonly Color AvatarColliderColor = new Color(1f, 0.6f, 0.2f, 0.9f);
        static bool avatarColliders;
        static Action avatarCollidersChanged;
        static VRCAvatarDescriptor[] descriptors = new VRCAvatarDescriptor[0];
        static readonly string PinsKey = "VAP.VRCGizmos.Pins." + Application.dataPath.GetHashCode();
        static readonly Type[] Types = { typeof(VRCPhysBone), typeof(VRCPhysBoneCollider), typeof(VRCContactReceiver), typeof(VRCContactSender) };

        static bool selectedOnly;
        static bool showPinned;
        static Action modeChanged;
        static Action pinsChanged;
        static Action targetsChanged;
        static readonly List<Component> targets = new List<Component>();
        static readonly HashSet<string> pins = new HashSet<string>();
        static Component[] cache = new Component[0];
        static readonly HashSet<Component> pinnedCache = new HashSet<Component>();
        static readonly HashSet<Component> selectedCache = new HashSet<Component>();
        static readonly Dictionary<Type, MethodInfo> sdkDrawMethods = new Dictionary<Type, MethodInfo>();
        static readonly Dictionary<Type, MethodInfo> selfDraw = new Dictionary<Type, MethodInfo>();

        static VRCGizmos() {
            selectedOnly = EditorPrefs.GetBool(SelectedKey, true);
            showPinned = EditorPrefs.GetBool(PinnedKey, true);
            avatarColliders = EditorPrefs.GetBool(AvatarCollidersKey, false);
            SceneView.duringSceneGui += DrawAvatarColliders;
            EditorApplication.update += InstallHeaderItem;
            EditorApplication.update += WatchSkin;
            LoadPins();
            RefreshCache();
            EditorApplication.hierarchyChanged += RefreshCache;
            Selection.selectionChanged += RefreshSelected;
            EditorSceneManager.sceneOpened += (scene, openMode) => RefreshCache();
            PrefabStage.prefabStageOpened += stage => RefreshCache();
            PrefabStage.prefabStageClosing += stage => EditorApplication.delayCall += RefreshCache;
            EditorApplication.delayCall += () => {
                FindSdkDraw();
                SceneView.RepaintAll();
            };
        }

        static void ClearPins() {
            pins.Clear();
            pinnedCache.Clear();
            AfterPinChange();
        }

        static void SetSelectedOnly(bool on) {
            selectedOnly = on;
            EditorPrefs.SetBool(SelectedKey, on);
            modeChanged?.Invoke();
            SceneView.RepaintAll();
        }

        static void SetShowPinned(bool on) {
            showPinned = on;
            EditorPrefs.SetBool(PinnedKey, on);
            modeChanged?.Invoke();
            SceneView.RepaintAll();
        }

        static IEnumerable<Component> Find(GameObject gameObject) =>
            Types.SelectMany(type => gameObject.GetComponentsInChildren(type, true));

        static string Path(Transform transform) {
            var label = transform.name;
            while (transform.parent != null) {
                transform = transform.parent;
                label = transform.name + "/" + label;
            }
            return label;
        }

        static string Id(Component component) {
            int index = Array.IndexOf(component.GetComponents(component.GetType()), component);
            string id = component.gameObject.scene.name + ":" + Path(component.transform) + "#" + index;
            return component is VRCPhysBone ? id : component.GetType().Name + "|" + id;
        }

        static Transform Root(Component component) {
            Transform root;
            if (component is VRCPhysBoneBase physBone) {
                root = physBone.rootTransform;
            } else if (component is VRCPhysBoneColliderBase collider) {
                root = collider.rootTransform;
            } else if (component is ContactBase contact) {
                root = contact.rootTransform;
            } else {
                root = null;
            }
            return root != null ? root : component.transform;
        }

        static void LoadPins() {
            pins.Clear();
            foreach (var label in EditorPrefs.GetString(PinsKey, "").Split('\n')) {
                if (!string.IsNullOrEmpty(label)) {
                    pins.Add(label);
                }
            }
        }

        static void AfterPinChange() {
            EditorPrefs.SetString(PinsKey, string.Join("\n", pins));
            pinsChanged?.Invoke();
            RefreshCache();
            SceneView.RepaintAll();
        }

        static void RefreshCache() {
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            bool inStage = stage != null && stage.prefabContentsRoot != null;
            cache = inStage
                ? Find(stage.prefabContentsRoot).ToArray()
                : Types.SelectMany(type => Object.FindObjectsByType(type, FindObjectsInactive.Include, FindObjectsSortMode.None)).Cast<Component>().ToArray();
            descriptors = inStage
                ? stage.prefabContentsRoot.GetComponentsInChildren<VRCAvatarDescriptor>(true)
                : Object.FindObjectsByType<VRCAvatarDescriptor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            RefreshSelected();
            pinnedCache.RemoveWhere(component => component == null);
            if (pins.Count == 0) {
                return;
            }

            foreach (var component in cache) {
                if (component != null && !pinnedCache.Contains(component) && pins.Contains(Id(component))) {
                    pinnedCache.Add(component);
                }
            }
        }

        static void RefreshSelected() {
            selectedCache.Clear();
            var selected = Selection.transforms;
            if (selected.Length > 0) {
                foreach (var component in cache) {
                    if (component == null) {
                        continue;
                    }

                    var root = Root(component);
                    if (selected.Any(transform => transform == component.transform || (component is VRCPhysBone ? transform.IsChildOf(root) : transform == root))) {
                        selectedCache.Add(component);
                    }
                }
            }

            targets.Clear();
            targets.AddRange(cache.Where(selectedCache.Contains).OrderBy(component => Array.IndexOf(Types, component.GetType())).ThenBy(component => component.name));
            targetsChanged?.Invoke();
            SceneView.RepaintAll();
        }

        static void FindSdkDraw() {
            sdkDrawMethods.Clear();
            selfDraw.Clear();
            var methods = TypeCache.GetMethodsWithAttribute<DrawGizmo>();
            foreach (var type in Types) {
                foreach (var method in methods) {
                    var parameters = method.GetParameters();
                    if (method.IsStatic && method.DeclaringType != typeof(VRCGizmos) && parameters.Length == 2 &&
                        parameters[0].ParameterType != typeof(Object) && parameters[0].ParameterType != typeof(Component) &&
                        parameters[0].ParameterType != typeof(Behaviour) && parameters[0].ParameterType != typeof(MonoBehaviour) &&
                        parameters[0].ParameterType.IsAssignableFrom(type)) {
                        sdkDrawMethods[type] = method;
                        break;
                    }
                }
                if (sdkDrawMethods.ContainsKey(type)) {
                    continue;
                }

                for (var currentType = type; currentType != null && currentType != typeof(MonoBehaviour); currentType = currentType.BaseType) {
                    var self = currentType.GetMethod("OnDrawGizmosSelected", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                    if (self != null) {
                        selfDraw[type] = self;
                        break;
                    }
                }
                if (!selfDraw.ContainsKey(type)) {
                    Debug.LogWarning(Log + $"VRChat SDK gizmos for {type.Name} not found.");
                }
            }
        }

        static void Draw(Component component) {
            if (!(component is Behaviour behaviour) || !behaviour.isActiveAndEnabled) {
                return;
            }

            bool isStatic = sdkDrawMethods.TryGetValue(component.GetType(), out var method);
            if (!isStatic && !selfDraw.TryGetValue(component.GetType(), out method)) {
                return;
            }

            if (selectedOnly && !selectedCache.Contains(component) && (!showPinned || !pinnedCache.Contains(component))) {
                return;
            }

            try {
                if (isStatic) {
                    method.Invoke(null, new object[] { component, GizmoType.Selected | GizmoType.Active });
                } else {
                    var matrix = Gizmos.matrix;
                    var color = Gizmos.color;
                    method.Invoke(component, null);
                    Gizmos.matrix = matrix;
                    Gizmos.color = color;
                }
            } catch (Exception exception) {
                sdkDrawMethods.Remove(component.GetType());
                selfDraw.Remove(component.GetType());
                Debug.LogWarning(Log + $"Couldn't draw the VRChat SDK gizmos for {component.GetType().Name}. " + (exception.InnerException ?? exception).Message);
            }
        }

        [DrawGizmo(GizmoType.NotInSelectionHierarchy)]
        static void DrawPhysBone(VRCPhysBone physBone, GizmoType type) => Draw(physBone);

        [DrawGizmo(GizmoType.NotInSelectionHierarchy)]
        static void DrawCollider(VRCPhysBoneCollider collider, GizmoType type) => Draw(collider);

        [DrawGizmo(GizmoType.NotInSelectionHierarchy)]
        static void DrawReceiver(VRCContactReceiver receiver, GizmoType type) => Draw(receiver);

        [DrawGizmo(GizmoType.NotInSelectionHierarchy)]
        static void DrawSender(VRCContactSender sender, GizmoType type) => Draw(sender);

        static void SetAvatarColliders(bool on) {
            avatarColliders = on;
            EditorPrefs.SetBool(AvatarCollidersKey, on);
            avatarCollidersChanged?.Invoke();
            SceneView.RepaintAll();
        }

        static void DrawAvatarColliders(SceneView view) {
            if (!avatarColliders || Event.current.type != EventType.Repaint) {
                return;
            }

            var matrix = Handles.matrix;
            var color = Handles.color;
            Handles.color = AvatarColliderColor;
            foreach (var descriptor in descriptors) {
                if (descriptor == null || !descriptor.isActiveAndEnabled) {
                    continue;
                }

                DrawAvatarCollider(descriptor.collider_head, false);
                DrawAvatarCollider(descriptor.collider_torso, false);
                DrawAvatarCollider(descriptor.collider_handL, false);
                DrawAvatarCollider(descriptor.collider_handR, false);
                DrawAvatarCollider(descriptor.collider_footL, false);
                DrawAvatarCollider(descriptor.collider_footR, false);
                DrawAvatarCollider(descriptor.collider_fingerIndexL, true);
                DrawAvatarCollider(descriptor.collider_fingerIndexR, true);
                DrawAvatarCollider(descriptor.collider_fingerMiddleL, true);
                DrawAvatarCollider(descriptor.collider_fingerMiddleR, true);
                DrawAvatarCollider(descriptor.collider_fingerRingL, true);
                DrawAvatarCollider(descriptor.collider_fingerRingR, true);
                DrawAvatarCollider(descriptor.collider_fingerLittleL, true);
                DrawAvatarCollider(descriptor.collider_fingerLittleR, true);
            }
            Handles.matrix = matrix;
            Handles.color = color;
        }

        static void DrawAvatarCollider(VRCAvatarDescriptor.ColliderConfig config, bool finger) {
            var transform = config.transform;
            if (transform == null || config.state.ToString() == "Disabled" || config.radius <= 0f) {
                return;
            }

            if (finger) {
                var start = transform.parent != null ? transform.parent.position : transform.position;
                var direction = transform.position - start;
                if (config.height <= config.radius * 2f || direction.sqrMagnitude < 1e-10f) {
                    Handles.matrix = Matrix4x4.TRS(transform.position, Quaternion.identity, Vector3.one);
                    WireCapsule(config.radius, 0f);
                    return;
                }
                direction.Normalize();
                Handles.matrix = Matrix4x4.TRS(start + direction * (config.height * 0.5f), Quaternion.FromToRotation(Vector3.up, direction), Vector3.one);
                WireCapsule(config.radius, config.height);
                return;
            }
            Handles.matrix = Matrix4x4.TRS(transform.position + transform.rotation * config.position, transform.rotation * config.rotation, Vector3.one);
            WireCapsule(config.radius, config.height);
        }

        static void WireCapsule(float radius, float height) {
            float half = Mathf.Max(0f, height * 0.5f - radius);
            var top = Vector3.up * half;
            var bottom = -top;
            if (half <= 0f) {
                Handles.DrawWireDisc(Vector3.zero, Vector3.up, radius);
                Handles.DrawWireDisc(Vector3.zero, Vector3.right, radius);
                Handles.DrawWireDisc(Vector3.zero, Vector3.forward, radius);
                return;
            }
            Handles.DrawWireDisc(top, Vector3.up, radius);
            Handles.DrawWireDisc(bottom, Vector3.up, radius);
            Handles.DrawLine(top + Vector3.right * radius, bottom + Vector3.right * radius);
            Handles.DrawLine(top - Vector3.right * radius, bottom - Vector3.right * radius);
            Handles.DrawLine(top + Vector3.forward * radius, bottom + Vector3.forward * radius);
            Handles.DrawLine(top - Vector3.forward * radius, bottom - Vector3.forward * radius);
            Handles.DrawWireArc(top, Vector3.forward, Vector3.right, 180f, radius);
            Handles.DrawWireArc(bottom, Vector3.forward, Vector3.left, 180f, radius);
            Handles.DrawWireArc(top, Vector3.right, Vector3.back, 180f, radius);
            Handles.DrawWireArc(bottom, Vector3.right, Vector3.forward, 180f, radius);
        }

        static string TypeLabel(Component component) {
            if (component is VRCPhysBone) {
                return "PhysBone";
            } else if (component is VRCPhysBoneCollider) {
                return "Collider";
            } else if (component is VRCContactReceiver) {
                return "Receiver";
            } else {
                return "Sender";
            }
        }

        static bool IsPinned(Component component) => pinnedCache.Contains(component);

        static readonly Dictionary<Type, Texture2D> typeIcons = new Dictionary<Type, Texture2D>();

        static Texture2D TypeIcon(Component component) {
            var type = component.GetType();
            if (typeIcons.TryGetValue(type, out var icon) && icon != null) {
                return icon;
            }

            if (component is VRCPhysBone) {
                icon = VAPIcons.Make(InBone);
            } else if (component is VRCPhysBoneCollider) {
                icon = VAPIcons.Make(InCollider);
            } else if (component is VRCContactReceiver) {
                icon = VAPIcons.Make(InReceiver);
            } else {
                icon = VAPIcons.Make(InSender);
            }
            typeIcons[type] = icon;
            return icon;
        }

        static bool InBone(float pointX, float pointY) {
            var point = new Vector2(pointX, pointY);
            var start = new Vector2(10f, 10f);
            var end = new Vector2(22f, 22f);
            var direction = (end - start).normalized;
            var normal = new Vector2(-direction.y, direction.x) * 3.2f;
            const float knob = 3.8f;
            return VAPIcons.Segment(point, start, end) <= 2.6f
                || Vector2.Distance(point, start - direction + normal) <= knob || Vector2.Distance(point, start - direction - normal) <= knob
                || Vector2.Distance(point, end + direction + normal) <= knob || Vector2.Distance(point, end + direction - normal) <= knob;
        }

        static bool InContact(float pointX, float pointY, float ringX, float gapAngle, float fromX, float toX) {
            const float lineWidth = 1.6f;
            var point = new Vector2(pointX, pointY);
            float radius = Vector2.Distance(point, new Vector2(ringX, 16f));
            float angle = Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(pointY - 16f, pointX - ringX) * Mathf.Rad2Deg, gapAngle));
            if (Mathf.Abs(radius - 11f) <= lineWidth && angle > 42f) {
                return true;
            }

            var tip = new Vector2(toX, 16f);
            float back = toX > fromX ? -5.5f : 5.5f;
            return VAPIcons.Segment(point, new Vector2(fromX, 16f), tip) <= lineWidth
                || VAPIcons.Segment(point, tip, new Vector2(toX + back, 10.5f)) <= lineWidth
                || VAPIcons.Segment(point, tip, new Vector2(toX + back, 21.5f)) <= lineWidth;
        }

        static bool InSender(float pointX, float pointY) => InContact(pointX, pointY, 14f, 0f, 13f, 29f);

        static bool InReceiver(float pointX, float pointY) => InContact(pointX, pointY, 18f, 180f, 3f, 19f);

        static void InstallHeaderItem() {
            try {
                var field = typeof(EditorGUIUtility).GetField("s_EditorHeaderItemsMethods", BindingFlags.NonPublic | BindingFlags.Static);
                var type = typeof(EditorGUIUtility).GetNestedType("HeaderItemDelegate", BindingFlags.NonPublic);
                if (field != null && type != null && !(field.GetValue(null) is System.Collections.IList)) {
                    return;
                }

                EditorApplication.update -= InstallHeaderItem;
                if (field == null || type == null) {
                    return;
                }

                var method = typeof(VRCGizmos).GetMethod(nameof(DrawHeaderPin), BindingFlags.NonPublic | BindingFlags.Static);
                ((System.Collections.IList)field.GetValue(null)).Insert(0, Delegate.CreateDelegate(type, method));
            } catch {
                EditorApplication.update -= InstallHeaderItem;
            }
        }

        static GUIContent headerPin;
        static GUIStyle iconButton;

        static bool DrawHeaderPin(Rect rect, Object[] targets) {
            if (targets == null || targets.Length == 0 || !(targets[0] is Component first) || !Types.Contains(first.GetType())) {
                return false;
            }

            bool pinned = IsPinned(first);
            headerPin ??= new GUIContent();
            headerPin.image = PinIcon();
            headerPin.tooltip = pinned ? "Unpin from VRC Gizmos" : "Pin to VRC Gizmos";
            var color = GUI.color;
            GUI.color = pinned ? PinnedColor : UnpinnedColor;
            iconButton ??= GUI.skin.FindStyle("IconButton") ?? GUIStyle.none;
            if (GUI.Button(rect, headerPin, iconButton)) {
                foreach (var asset in targets) {
                    if (asset is Component component && IsPinned(component) == pinned) {
                        TogglePin(component);
                    }
                }

                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            }
            GUI.color = color;
            return true;
        }

        static void TogglePin(Component component) {
            if (component == null) {
                return;
            }

            if (pinnedCache.Remove(component)) {
                pins.Remove(Id(component));
            } else {
                pinnedCache.Add(component);
                pins.Add(Id(component));
            }
            AfterPinChange();
        }

        static Texture2D Icon(string name) {
            var icon = EditorGUIUtility.isProSkin ? EditorGUIUtility.FindTexture("d_" + name) : null;
            return icon != null ? icon : EditorGUIUtility.FindTexture(name);
        }

        static readonly Color LightIcon = new Color(0.333f, 0.333f, 0.333f);
        static Color IconOn => VAPUI.SkinColor(Color.white, LightIcon);
        static Color IconOff => VAPUI.SkinColor(new Color(0.77f, 0.77f, 0.77f), LightIcon);

        static bool darkSkin = EditorGUIUtility.isProSkin;

        static void WatchSkin() {
            if (darkSkin == EditorGUIUtility.isProSkin) {
                return;
            }

            darkSkin = EditorGUIUtility.isProSkin;
            modeChanged?.Invoke();
        }

        internal static void StyleIcon(VisualElement element, bool on) {
            element.Query<Image>().ForEach(image => {
                image.tintColor = on ? IconOn : IconOff;
            });
        }

        static Button IconButton(Texture2D icon, string fallback, string tip, Action action, Color? tint = null) {
            var button = new Button(action) { tooltip = tip, style = { width = 22, height = 18, paddingLeft = 1, paddingRight = 1 } };
            if (icon != null) {
                button.Add(new Image { image = icon, scaleMode = ScaleMode.ScaleToFit, tintColor = tint ?? Color.white, style = { flexGrow = 1 } });
            } else {
                button.text = fallback;
            }

            return button;
        }

        static readonly Color PinnedColor = new Color(0.3f, 0.6f, 1f);
        static readonly Color UnpinnedColor = new Color(0.55f, 0.55f, 0.55f);
        static Texture2D pinIcon;

        static Texture2D cursorIcon, avatarIcon;

        static Texture2D PinIcon() => pinIcon != null ? pinIcon : pinIcon = VAPIcons.Make(InPin);

        static Texture2D CursorIcon() => cursorIcon != null ? cursorIcon : cursorIcon = VAPIcons.Make(WithCollider(InCursor, -2f, 2f));

        static Texture2D AvatarIcon() => avatarIcon != null ? avatarIcon : avatarIcon = VAPIcons.Make(WithCollider(InAvatar, -3f, 2f));

        static readonly Vector2[] CursorShape =
        {
            new Vector2(9f, 3f), new Vector2(9f, 26f), new Vector2(14.5f, 20.5f), new Vector2(18.5f, 29f),
            new Vector2(22f, 27.5f), new Vector2(18f, 19.5f), new Vector2(25f, 19.5f),
        };

        static bool InCursor(float pointX, float pointY) {
            float horizontal = pointX, vertical = 32f - pointY;
            bool inside = false;
            for (int index = 0, inner = CursorShape.Length - 1; index < CursorShape.Length; inner = index++) {
                var point = CursorShape[index];
                var corner = CursorShape[inner];
                if ((point.y > vertical) != (corner.y > vertical) && horizontal < (corner.x - point.x) * (vertical - point.y) / (corner.y - point.y) + point.x) {
                    inside = !inside;
                }
            }
            return inside;
        }

        static bool InAvatar(float pointX, float pointY) {
            var point = new Vector2(pointX, 32f - pointY);
            const float lineWidth = 1.25f;
            return (point - new Vector2(16f, 6.5f)).sqrMagnitude <= 3.6f * 3.6f
                || VAPIcons.Segment(point, new Vector2(16f, 11f), new Vector2(16f, 20f)) <= lineWidth
                || VAPIcons.Segment(point, new Vector2(16f, 13.5f), new Vector2(8.5f, 18f)) <= lineWidth
                || VAPIcons.Segment(point, new Vector2(16f, 13.5f), new Vector2(23.5f, 18f)) <= lineWidth
                || VAPIcons.Segment(point, new Vector2(16f, 20f), new Vector2(10f, 29.5f)) <= lineWidth
                || VAPIcons.Segment(point, new Vector2(16f, 20f), new Vector2(22f, 29.5f)) <= lineWidth;
        }

        static bool InCollider(float pointX, float pointY) {
            const float lineWidth = 1.3f, widthSquared = 144f, heightSquared = 20f;
            float deltaX = pointX - 16f, deltaY = pointY - 16f;
            float radius = Mathf.Sqrt(deltaX * deltaX + deltaY * deltaY);
            if (Mathf.Abs(radius - 12f) <= lineWidth) {
                return true;
            }

            if (radius > 12f || Mathf.Abs(deltaX) <= lineWidth) {
                return radius <= 12f;
            }

            float ellipse = Mathf.Sqrt(deltaX * deltaX / widthSquared + deltaY * deltaY / heightSquared);
            float gradient = Mathf.Sqrt(deltaX * deltaX / (widthSquared * widthSquared) + deltaY * deltaY / (heightSquared * heightSquared)) / Mathf.Max(ellipse, 0.0001f);
            return Mathf.Abs(ellipse - 1f) / gradient <= lineWidth;
        }

        static Func<float, float, bool> WithCollider(Func<float, float, bool> main, float shiftX, float shiftY) {
            const float badgeX = 23.5f, badgeY = 8.5f, badgeRadius = 8.5f;
            return (pointX, pointY) => {
                float distance = Mathf.Sqrt((pointX - badgeX) * (pointX - badgeX) + (pointY - badgeY) * (pointY - badgeY));
                if (distance <= badgeRadius) {
                    float scale = badgeRadius / 13.6f;
                    return InCollider(16f + (pointX - badgeX) / scale, 16f + (pointY - badgeY) / scale);
                }
                return distance > badgeRadius + 2f && main(pointX - shiftX, pointY - shiftY);
            };
        }

        static bool InPin(float pointX, float pointY) {
            const float diagonal = 0.7071f;
            float deltaX = pointX - 16f, deltaY = pointY - 16f;
            float horizontal = 16f + deltaX * diagonal + deltaY * diagonal;
            float vertical = 16f - deltaX * diagonal + deltaY * diagonal;
            if ((horizontal - 16f) * (horizontal - 16f) + (vertical - 23f) * (vertical - 23f) <= 6f * 6f) {
                return true;
            }

            if (horizontal >= 12.5f && horizontal <= 19.5f && vertical >= 14f && vertical <= 23f) {
                return true;
            }

            if (horizontal >= 9f && horizontal <= 23f && vertical >= 12f && vertical <= 15f) {
                return true;
            }

            return Mathf.Abs(horizontal - 16f) <= 1f && vertical >= 2f && vertical <= 12f;
        }

        const string ToolbarId = "VAP/VRCGizmos/";

        static List<Component> Listed() {
            targets.RemoveAll(component => component == null);
            var items = new List<Component>(targets);
            items.AddRange(pinnedCache.Where(component => component != null && !targets.Contains(component))
                .OrderBy(component => Array.IndexOf(Types, component.GetType())).ThenBy(component => component.name));
            return items;
        }

        static VisualElement ListView() {
            var list = new VisualElement { style = { marginTop = 4 } };

            void Rebuild() {
                list.Clear();
                var properties = Icon("UnityEditor.InspectorWindow");
                var items = Listed();
                if (items.Count == 0) {
                    list.Add(new Label("Nothing selected or pinned") { style = { marginLeft = 4, marginTop = 2 } });
                }

                foreach (var item in items) {
                    var component = item;
                    bool isPinned = IsPinned(item);
                    var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
                    var pin = IconButton(PinIcon(), "Pin", isPinned ? "Unpin" : "Pin", () => TogglePin(component),
                        isPinned ? Color.white : UnpinnedColor);
                    if (isPinned) {
                        pin.style.backgroundColor = PinnedColor;
                    }

                    row.Add(pin);
                    row.Add(new Image {
                        image = TypeIcon(item),
                        scaleMode = ScaleMode.ScaleToFit,
                        tintColor = IconOn,
                        tooltip = TypeLabel(item),
                        style = { width = 16, height = 16, marginLeft = 4, flexShrink = 0 },
                    });
                    row.Add(new Label(item.name) {
                        tooltip = $"{TypeLabel(item)}: {Path(item.transform)}",
                        style =
                        {
                            flexGrow = 1, height = 18, marginLeft = 4, marginTop = 0, marginBottom = 0,
                            paddingTop = 0, paddingBottom = 0, unityTextAlign = TextAnchor.MiddleLeft,
                        },
                    });
                    row.Add(IconButton(properties, "...", "Open in a Properties window", () => EditorUtility.OpenPropertyEditor(component)));
                    list.Add(row);
                }
                var clear = new Button(ClearPins) { text = "Clear Pins", tooltip = "Unpin everything", style = { marginTop = 4, height = 20 } };
                clear.SetEnabled(pinnedCache.Any(component => component != null));
                list.Add(clear);
            }

            list.RegisterCallback<AttachToPanelEvent>(_ => {
                targetsChanged += Rebuild;
                pinsChanged += Rebuild;
                modeChanged += Rebuild;
                Rebuild();
            });
            list.RegisterCallback<DetachFromPanelEvent>(_ => {
                targetsChanged -= Rebuild;
                pinsChanged -= Rebuild;
                modeChanged -= Rebuild;
            });
            return list;
        }

        class ListPopup : PopupWindowContent {
            public override Vector2 GetWindowSize() {
                var items = Listed();
                float label = items.Count == 0 ? 180f : items.Max(component => EditorStyles.label.CalcSize(new GUIContent(component.name)).x + 20f);
                return new Vector2(Mathf.Clamp(label + 90f, 240f, 700f), Mathf.Clamp(items.Count, 1, 20) * 20f + 38f);
            }

            public override void OnGUI(Rect rect) { }

            public override void OnOpen() {
                var root = editorWindow.rootVisualElement;
                root.style.paddingLeft = 4f;
                root.style.paddingRight = 4f;
                root.style.paddingTop = 4f;
                root.style.paddingBottom = 4f;
                var scroll = new ScrollView(ScrollViewMode.Vertical);
                scroll.Add(ListView());
                root.Add(scroll);
            }
        }

        [Overlay(typeof(SceneView), "VAP VRC Gizmos", "VRC Gizmos", true, defaultLayout = Layout.VerticalToolbar)]
        class GizmosOverlay : ToolbarOverlay {
            GizmosOverlay() : base(ToolbarId + "Buttons") { }
        }

        const float ButtonWidth = 37f;

        [EditorToolbarElement(ToolbarId + "Buttons", typeof(SceneView))]
        class GizmoButtons : VisualElement {
            public GizmoButtons() {
                foreach (var button in new VisualElement[] { new SelectedToggle(), new PinnedToggle(), new AvatarCollidersToggle() }) {
                    button.style.width = ButtonWidth;
                    Add(button);
                }
                EditorToolbarUtility.SetupChildrenAsButtonStrip(this);
                RegisterCallback<AttachToPanelEvent>(_ => {
                    for (var element = parent; element != null; element = element.parent) {
                        if (element.ClassListContains("unity-overlay")) {
                            element.Query<Label>(className: "overlay-header__title").ForEach(label => label.style.display = DisplayStyle.None);
                            break;
                        }
                    }
                });
            }
        }

        abstract class IconToggle : EditorToolbarToggle {
            readonly Func<bool> get;

            protected IconToggle(Texture2D image, string tip, Func<bool> get, Action<bool> set) {
                this.get = get;
                icon = image;
                tooltip = tip;
                this.RegisterValueChangedCallback(change => set(change.newValue));
                RegisterCallback<AttachToPanelEvent>(_ => {
                    modeChanged += Refresh;
                    avatarCollidersChanged += Refresh;
                    Refresh();
                });
                RegisterCallback<DetachFromPanelEvent>(_ => {
                    modeChanged -= Refresh;
                    avatarCollidersChanged -= Refresh;
                });
                Refresh();
            }

            protected virtual void Refresh() {
                bool on = get();
                SetValueWithoutNotify(on);
                StyleIcon(this, on);
            }
        }

        [EditorToolbarElement(ToolbarId + "Selected", typeof(SceneView))]
        class SelectedToggle : IconToggle {
            public SelectedToggle() : base(CursorIcon(),
                "Only draw what is selected: PhysBones whose root or bones are selected, and components on or targeting the selection. Off draws every PhysBone, collider and contact",
                () => selectedOnly, SetSelectedOnly) { }
        }

        [EditorToolbarElement(ToolbarId + "Pinned", typeof(SceneView))]
        class PinnedToggle : IconToggle {
            public PinnedToggle() : base(PinIcon(), "Also draw pinned PhysBones, colliders and contacts. The arrow lists the selected and pinned ones",
                () => showPinned, on => {
                    if (selectedOnly) {
                        SetShowPinned(on);
                    } else {
                        modeChanged?.Invoke();
                    }
                }) {
                AddArrow(this, () => UnityEditor.PopupWindow.Show(worldBound, new ListPopup()));
            }

            protected override void Refresh() {
                base.Refresh();
                if (!selectedOnly) {
                    this.Query<Image>().ForEach(image => image.tintColor = new Color(IconOff.r, IconOff.g, IconOff.b, 0.4f));
                }
            }
        }

        internal static VisualElement AddArrow(VisualElement toggle, Action open) {
            const float ArrowWidth = 14f;
            toggle.style.paddingRight = ArrowWidth;
            var arrow = new VisualElement {
                pickingMode = PickingMode.Ignore,
                style =
                {
                    position = Position.Absolute, right = 0, top = 0, bottom = 0, width = ArrowWidth,
                    borderLeftWidth = 1f, borderLeftColor = new Color(0f, 0f, 0f, 0.3f),
                    justifyContent = Justify.Center, alignItems = Align.Center,
                },
            };
            arrow.Add(new Image { image = ArrowIcon(), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore, style = { width = ArrowWidth, height = ArrowWidth } });
            toggle.Add(arrow);
            toggle.RegisterCallback<PointerDownEvent>(pointerDown => {
                if (pointerDown.button != 0 || pointerDown.localPosition.x < toggle.layout.width - ArrowWidth) {
                    return;
                }

                pointerDown.StopImmediatePropagation();
#if !UNITY_2023_2_OR_NEWER
                pointerDown.PreventDefault();
#endif
                if (arrow.enabledSelf) {
                    open();
                }
            }, TrickleDown.TrickleDown);
            toggle.RegisterCallback<MouseDownEvent>(mouseDown => {
                if (mouseDown.button == 0 && mouseDown.localMousePosition.x >= toggle.layout.width - ArrowWidth) {
                    mouseDown.StopImmediatePropagation();
                }
            }, TrickleDown.TrickleDown);
            return arrow;
        }

        static Texture2D arrowIcon;

        static Texture2D ArrowIcon() => arrowIcon != null ? arrowIcon : arrowIcon = VAPIcons.Make((pointX, pointY) => {
            float vertical = 32f - pointY;
            return vertical >= 12f && vertical <= 20f && Mathf.Abs(pointX - 16f) <= 20f - vertical;
        });

        [EditorToolbarElement(ToolbarId + "AvatarColliders", typeof(SceneView))]
        class AvatarCollidersToggle : IconToggle {
            public AvatarCollidersToggle() : base(AvatarIcon(), "Also draw the colliders set on the avatar descriptor", () => avatarColliders, SetAvatarColliders) { }
        }
    }
}
