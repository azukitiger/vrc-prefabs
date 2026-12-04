#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
#if VAP_NDMF
using nadena.dev.ndmf;
#endif
using Object = UnityEngine.Object;

#if VAP_NDMF
[assembly: ExportsPlugin(typeof(VAP.Editor.VRCFuryToggleDefaultsPlugin))]
#endif

namespace VAP.Editor {
    internal static class VRCFuryToggleDefaults {
        internal static void SetDefault(Component component, bool isOn, float sliderValue, bool record = false) {
            using var so = new SerializedObject(component);
            var content = so.FindProperty("content");
            var on = content.FindPropertyRelative("defaultOn");
            var value = content.FindPropertyRelative("defaultSliderValue");
            if (on != null) {
                on.boolValue = isOn;
            }

            if (value != null) {
                value.floatValue = Mathf.Clamp01(sliderValue);
            }

            if (record) {
                so.ApplyModifiedProperties();
            } else {
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        internal static string MenuName(Component component) {
            using var so = new SerializedObject(component);
            return so.FindProperty("content")?.FindPropertyRelative("name")?.stringValue ?? "";
        }

        internal static string MenuName(VAPToggle toggle) {
            string name = toggle.toggle != null ? MenuName(toggle.toggle) : "";
            return MenuPaths.ApplyFolder(name, toggle.menuPath);
        }

        internal static void WriteMenuPath(VAPToggle toggle, bool record) {
            if (toggle.toggle == null || MenuPaths.Clean(toggle.menuPath).Length == 0) {
                return;
            }

            using var so = new SerializedObject(toggle.toggle);
            var name = so.FindProperty("content")?.FindPropertyRelative("name");
            if (name == null) {
                return;
            }

            name.stringValue = MenuPaths.ApplyFolder(name.stringValue, toggle.menuPath);
            if (record) {
                so.ApplyModifiedProperties();
            } else {
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        internal static (bool slider, bool on, float value) GetDefault(Component component) {
            using var so = new SerializedObject(component);
            var content = so.FindProperty("content");
            if (content == null) {
                return (false, false, 0f);
            }

            return (content.FindPropertyRelative("slider")?.boolValue ?? false,
                content.FindPropertyRelative("defaultOn")?.boolValue ?? false,
                content.FindPropertyRelative("defaultSliderValue")?.floatValue ?? 0f);
        }

        internal static void ProcessVAPToggles(GameObject avatarRoot) {
            foreach (var toggle in avatarRoot.GetComponentsInChildren<VAPToggle>(true)) {
                if (toggle.overrideDefault && toggle.toggle != null) {
                    SetDefault(toggle.toggle, toggle.defaultOn, toggle.defaultValue);
                }

                WriteMenuPath(toggle, false);
                Object.DestroyImmediate(toggle);
            }
        }
    }

#if VAP_NDMF
    public class VRCFuryToggleDefaultsPlugin : Plugin<VRCFuryToggleDefaultsPlugin> {
        public override string QualifiedName => "tech.azuki.vrc-prefabs.vrcfury-toggle-defaults";
        public override string DisplayName => "VAP VRCFury Toggle";

        protected override void Configure() {
            InPhase(BuildPhase.Transforming)
                .Run("Set VRCFury Toggle defaults", ctx => VRCFuryToggleDefaults.ProcessVAPToggles(ctx.AvatarRootObject));
        }
    }
#endif
}
#endif
