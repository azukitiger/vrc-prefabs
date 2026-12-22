using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    [CustomEditor(typeof(VAPToggle))]
    public class VAPToggleEditor : UnityEditor.Editor {
        internal const string FeatureType = "VF.Model.Feature.Toggle";
        readonly WrappedEditor wrap = new WrappedEditor(FeatureType, "VRCFury Toggle", "VAP.Toggle.Open.");

        VAPToggle Owner => (VAPToggle)wrap.Owner;
        Component Wrapped => wrap.Wrapped;

        void OnEnable() => wrap.Enable(this);

        void OnDisable() => wrap.Disable();

        (string path, Texture2D icon, string parameter) Info() {
            using var wrappedObject = new SerializedObject(Wrapped);
            var content = VRCFuryWrap.Content(wrappedObject);
            string path = Owner != null ? VRCFuryToggleDefaults.MenuName(Owner) : content?.FindPropertyRelative("name")?.stringValue ?? "";
            var icon = (content?.FindPropertyRelative("enableIcon")?.boolValue ?? false)
                ? content.FindPropertyRelative("icon.objRef")?.objectReferenceValue as Texture2D : null;
            string parameter = (content?.FindPropertyRelative("useGlobalParam")?.boolValue ?? false)
                ? content.FindPropertyRelative("globalParam")?.stringValue : null;
            return (path, icon, parameter);
        }

        bool Changed(VAPToggle source) => source == null
            ? Owner.overrideDefault
            : Owner.overrideDefault != source.overrideDefault ||
              (Owner.overrideDefault && (Owner.defaultOn != source.defaultOn || !Mathf.Approximately(Owner.defaultValue, source.defaultValue)));

        VisualElement Top() {
            var menu = VAPBox.Flat("Customize Menu");
            var root = menu.Root;
            var path = VAPMenuUI.PathField(() => serializedObject, "menuPath", () => Wrapped != null ? MenuPaths.Folder(VRCFuryToggleDefaults.MenuName(Wrapped)) : "", true);
            path.style.marginBottom = 2f;
            menu.Body.Add(path);
            var holder = new VisualElement();
            menu.Body.Add(holder);
            menu.Body.Add(VAPMenuUI.Hint("Right-click the item to revert it"));
            var list = VAPMenuUI.List();
            var row = VAPMenuUI.Row(false);
            list.Add(row);
            var line = VAPUI.Row();
            line.style.height = VAPMenuUI.RowHeight;
            row.Add(line);
            var toggle = new Toggle { tooltip = "Whether the toggle starts on.", style = { width = VAPMenuUI.CheckWidth, marginLeft = 0f, marginRight = 0f } };
            var slider = new Slider(0f, 100f) { showInputField = true, style = { width = VAPMenuUI.DefaultWidth } };
            toggle.RegisterValueChangedCallback(change => SetValue(true, change.newValue, 0f));
            slider.RegisterValueChangedCallback(change => SetValue(false, false, change.newValue / 100f));
            VisualElement name = null;
            string key = null;
            VAPUI.ContextMenu(row, menu => {
                if (Owner == null || Wrapped == null) {
                    return;
                }
                var source = PrefabUtility.GetCorrespondingObjectFromSource(Owner);
                if (!Changed(source)) {
                    return;
                }
                var (_, ownOn, ownValue) = VRCFuryToggleDefaults.GetDefault(Wrapped);
                menu.AppendAction("Revert Default", _ => {
                    if (source == null) {
                        SetOverride(false, ownOn, ownValue);
                    } else {
                        SetOverride(source.overrideDefault, source.defaultOn, source.defaultValue);
                    }
                });
            });
            void Refresh() {
                if (Owner == null || Wrapped == null) {
                    return;
                }
                var (isSlider, ownOn, ownValue) = VRCFuryToggleDefaults.GetDefault(Wrapped);
                bool on = Owner.overrideDefault ? Owner.defaultOn : ownOn;
                float value = Owner.overrideDefault ? Owner.defaultValue : ownValue;
                var (fullPath, icon, parameter) = Info();
                var steps = MenuSection.CleanName(fullPath).Split('/').Select(itemName => itemName.Trim()).Where(itemName => itemName.Length > 0).ToList();
                if (steps.Count > 0) {
                    steps.RemoveAt(steps.Count - 1);
                }
                if (steps.Count == 0) {
                    steps.Add("Main Menu");
                }
                string full = MenuSection.CleanName(fullPath);
                string shortName = full.Substring(full.LastIndexOf('/') + 1).Trim();
                string parameterInfo = MenuSection.ParamInfo(string.IsNullOrEmpty(parameter) ? "VRCFury parameter" : parameter, isSlider ? "Float" : "Bool", SyncedBits(isSlider), true);
                string next = string.Join("/", steps) + "|" + SyncedBits(isSlider) + "|" + full + "|" + (icon != null ? icon.GetInstanceID() : 0) + "|" + parameterInfo + "|" + isSlider;
                if (next != key) {
                    key = next;
                    holder.Clear();
                    var box = new VisualElement();
                    VAPMenuUI.MenuFoldout(box, steps, "VAP.Toggle.Menu", true, true).Add(list);
                    holder.Add(box);
                    menu.SetHeader("Customize Menu", SyncedBits(isSlider) + " synced bits", false);
                    line.Clear();
                    name = VAPMenuUI.Name(icon, shortName.Length == 0 ? "No menu path" : shortName, full.Length == 0 ? parameterInfo : full + "\n" + parameterInfo);
                    name.style.marginRight = 8f;
                    line.Add(name);
                    line.Add(isSlider ? (VisualElement)slider : toggle);
                }
                if (isSlider) {
                    VAPUI.Set(slider, Mathf.Round(value * 100f));
                } else {
                    toggle.SetValueWithoutNotify(on);
                }
                VAPMenuUI.SetEdge(row, Changed(PrefabUtility.GetCorrespondingObjectFromSource(Owner)), ExpressionsOverrides.Bar, false);
            }
            Refresh();
            VAPUI.Every(root, 250, Refresh);
            return root;
        }

        void SetValue(bool isToggle, bool on, float value) {
            if (Owner == null || Wrapped == null) {
                return;
            }
            var (isSlider, ownOn, ownValue) = VRCFuryToggleDefaults.GetDefault(Wrapped);
            if (isToggle) {
                value = Owner.overrideDefault ? Owner.defaultValue : ownValue;
            } else {
                on = Owner.overrideDefault ? Owner.defaultOn : ownOn;
            }
            bool same = isSlider ? Mathf.Approximately(value, ownValue) : on == ownOn;
            SetOverride(!same, on, value);
        }

        int SyncedBits(bool slider) {
            if (!slider) {
                return 1;
            }

            using var wrappedObject = new SerializedObject(Wrapped);
            int bits = VRCFuryWrap.Content(wrappedObject)?.FindPropertyRelative("sliderBitWidthOverride")?.intValue ?? 0;
            return bits == 0 ? 7 : Mathf.Clamp(bits, 1, 8);
        }

        void SetOverride(bool enabled, bool on, float value) {
            Undo.RecordObject(Owner, enabled ? "Change Default" : "Revert Default");
            Owner.overrideDefault = enabled;
            Owner.defaultOn = on;
            Owner.defaultValue = Mathf.Clamp01(value);
            EditorUtility.SetDirty(Owner);
            PrefabUtility.RecordPrefabInstancePropertyModifications(Owner);
        }

        (string, string, bool) WrappedInfo() {
            var (_, _, parameter) = Info();
            using var wrappedObject = new SerializedObject(Wrapped);
            return ("Toggle", parameter, VRCFuryWrap.Changed(VRCFuryWrap.Content(wrappedObject)));
        }

        internal static bool IsWrappable(Component component) => VRCFuryWrap.HasFeature(component, FeatureType);

        public override VisualElement CreateInspectorGUI() => wrap.Build(this, Wrapped != null && Owner != null ? Top() : new VisualElement(), WrappedInfo);
    }
}
