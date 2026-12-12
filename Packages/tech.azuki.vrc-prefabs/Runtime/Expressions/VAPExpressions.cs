using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using VRC.SDK3.Avatars.ScriptableObjects;
using VRC.SDKBase;

namespace VAP {
    [Icon(VAPFaceTrackingDebug.IconPath)]
    public abstract class VAPExpressions : MonoBehaviour, IEditorOnly {
        [Tooltip("The Expressions Menu asset. It is never changed; values set here are applied to a copy at build time.")]
        [NotKeyable]
        public VRCExpressionsMenu menuAsset;

        [Tooltip("The Expression Parameters asset. It is never changed; values set here are applied to a copy at build time.")]
        [NotKeyable]
        public VRCExpressionParameters parametersAsset;

        [NotKeyable]
        public List<DefaultOverride> defaultOverrides = new List<DefaultOverride>();
        [NotKeyable]
        public List<ControlOverride> controlOverrides = new List<ControlOverride>();

        [Tooltip("Add frame time to the avatar and make its parameters available to the animators.")]
        [NotKeyable]
        public bool frameTime = false;

        [Tooltip("Extra values added to the frame time for the animators.")]
        [NotKeyable]
        public List<VAPFrameTime.Factor> frameTimeFactors = new List<VAPFrameTime.Factor>();

        [Tooltip("Clips for the VRC Animator Play Audio behaviours in the animators, applied at build time.")]
        [NotKeyable]
        public List<VAPPlayAudioClips.Entry> audioClips = new List<VAPPlayAudioClips.Entry>();

        [Serializable]
        public class ParameterName {
            [NotKeyable]
            public string key = "";

            [NotKeyable]
            public string name = "";
        }

        [NotKeyable]
        public bool eyeLookParameters;

        [NotKeyable]
        public List<ParameterName> eyeLookNames = new List<ParameterName>();

        [Serializable]
        public class DefaultOverride {
            [NotKeyable]
            public string name = "";
            [NotKeyable]
            public float value;
        }

        [Serializable]
        public class ControlOverride {
            [NotKeyable]
            public VRCExpressionsMenu menu;
            [NotKeyable]
            public int control;
            [NotKeyable]
            public int label = -1;
            [NotKeyable]
            public bool removed;

            public bool IsEmpty => !removed;
        }

        public virtual List<VRCExpressionsMenu> RootMenus() =>
            menuAsset != null ? new List<VRCExpressionsMenu> { menuAsset } : new List<VRCExpressionsMenu>();

        public virtual List<VRCExpressionParameters> ParameterAssets() =>
            parametersAsset != null ? new List<VRCExpressionParameters> { parametersAsset } : new List<VRCExpressionParameters>();

        public virtual string RootPath(VRCExpressionsMenu root) => null;

        public VRCExpressionParameters.Parameter FindParameter(string name) {
            if (string.IsNullOrEmpty(name)) {
                return null;
            }

            foreach (var asset in ParameterAssets()) {
                if (asset.parameters != null) {
                    foreach (var parameter in asset.parameters) {
                        if (parameter != null && parameter.name == name) {
                            return parameter;
                        }
                    }
                }
            }

            return null;
        }

        public List<VRCExpressionsMenu> SubMenus() {
            var result = new List<VRCExpressionsMenu>();
            var roots = RootMenus();
            var seen = new HashSet<VRCExpressionsMenu>(roots);
            foreach (var root in roots) {
                Collect(root, seen, result, IsRemoved);
            }

            return result;
        }

        public List<VRCExpressionsMenu> AllMenus() {
            var roots = RootMenus();
            var result = new List<VRCExpressionsMenu>(roots);
            var seen = new HashSet<VRCExpressionsMenu>(roots);
            foreach (var root in roots) {
                Collect(root, seen, result, null);
            }

            return result;
        }

        public static IEnumerable<string> ControlParameters(VRCExpressionsMenu.Control control) {
            if (control == null) {
                yield break;
            }

            if (!string.IsNullOrEmpty(control.parameter?.name)) {
                yield return control.parameter.name;
            }

            if (control.subParameters != null) {
                foreach (var parameter in control.subParameters) {
                    if (!string.IsNullOrEmpty(parameter?.name)) {
                        yield return parameter.name;
                    }
                }
            }
        }

        void Collect(VRCExpressionsMenu menu, HashSet<VRCExpressionsMenu> seen, List<VRCExpressionsMenu> result, Func<VRCExpressionsMenu, int, bool> skip) {
            if (menu.controls == null) {
                return;
            }

            for (int index = 0; index < menu.controls.Count; index++) {
                var subMenu = menu.controls[index]?.subMenu;
                if (subMenu == null || (skip != null && skip(menu, index)) || !seen.Add(subMenu)) {
                    continue;
                }

                result.Add(subMenu);
                Collect(subMenu, seen, result, skip);
            }
        }

        public bool IsRemoved(VRCExpressionsMenu menu, int control) => FindControl(menu, control, -1)?.removed ?? false;

        HashSet<string> UsedParameters(Func<VRCExpressionsMenu, int, bool> skip) {
            var result = new HashSet<string>();
            var roots = RootMenus();
            var menus = new List<VRCExpressionsMenu>(roots);
            var seen = new HashSet<VRCExpressionsMenu>(roots);
            foreach (var root in roots) {
                Collect(root, seen, menus, skip);
            }

            foreach (var menu in menus) {
                if (menu.controls == null) {
                    continue;
                }

                for (int index = 0; index < menu.controls.Count; index++) {
                    var control = menu.controls[index];
                    if (control == null || (skip != null && skip(menu, index))) {
                        continue;
                    }

                    if (!string.IsNullOrEmpty(control.parameter?.name)) {
                        result.Add(control.parameter.name);
                    }

                    if (control.subParameters != null) {
                        foreach (var parameter in control.subParameters) {
                            if (!string.IsNullOrEmpty(parameter?.name)) {
                                result.Add(parameter.name);
                            }
                        }
                    }
                }
            }
            return result;
        }

        public HashSet<string> UnsyncedParameters() {
            var before = UsedParameters(null);
            before.ExceptWith(UsedParameters(IsRemoved));
            return before;
        }


        public DefaultOverride FindDefault(string name) =>
            defaultOverrides.FirstOrDefault(defaultOverride => defaultOverride != null && defaultOverride.name == name);

        public ControlOverride FindControl(VRCExpressionsMenu menu, int control, int label) =>
            controlOverrides.FirstOrDefault(controlOverride => controlOverride != null && controlOverride.menu == menu && controlOverride.control == control && controlOverride.label == label);

        public VRCExpressionParameters.Parameter[] BuildParameters(VRCExpressionParameters asset) {
            var source = asset != null && asset.parameters != null
                ? asset.parameters : new VRCExpressionParameters.Parameter[0];
            var unsynced = UnsyncedParameters();
            return source.Where(parameter => parameter != null).Select(parameter => {
                var copy = Copy(parameter);
                if (unsynced.Contains(parameter.name)) {
                    copy.networkSynced = false;
                    copy.saved = false;
                }
                var defaultOverride = FindDefault(parameter.name);
                if (defaultOverride != null) {
                    Range(parameter, out float min, out float max);
                    copy.defaultValue = Mathf.Clamp(defaultOverride.value, min, max);
                }
                return copy;
            }).ToArray();
        }

        public static VRCExpressionParameters.Parameter Copy(VRCExpressionParameters.Parameter parameter) =>
            JsonUtility.FromJson<VRCExpressionParameters.Parameter>(JsonUtility.ToJson(parameter));

        public static int SyncedBits(VRCExpressionParameters.Parameter parameter) =>
            parameter != null && parameter.networkSynced ? parameter.GetBitWidthByType() : 0;

        public static bool IsSigned(VRCExpressionParameters.Parameter parameter) =>
            parameter.GetRepresentationByType() == VRCExpressionParameters.Parameter.ValueRepresentation.Signed;

        public static void Range(VRCExpressionParameters.Parameter parameter, out float min, out float max) {
            bool signed = IsSigned(parameter);
            switch (parameter.valueType) {
                case VRCExpressionParameters.ValueType.Bool:
                    min = 0f;
                    max = 1f;
                    break;
                case VRCExpressionParameters.ValueType.Int:
                    int bits = parameter.GetBitWidthByType();
                    min = signed ? -(1 << (bits - 1)) : 0;
                    max = signed ? (1 << (bits - 1)) - 1 : (1 << bits) - 1;
                    break;
                default:
                    min = signed ? -1f : 0f;
                    max = 1f;
                    break;
            }
        }

        public List<VRCExpressionsMenu.Control> BuildControls(VRCExpressionsMenu menu) {
            var result = new List<VRCExpressionsMenu.Control>();
            if (menu == null || menu.controls == null) {
                return result;
            }

            for (int index = 0; index < menu.controls.Count; index++) {
                if (IsRemoved(menu, index)) {
                    continue;
                }

                result.Add(Copy(menu.controls[index]));
            }
            return result;
        }

        public static VRCExpressionsMenu.Control Copy(VRCExpressionsMenu.Control control) {
            if (control == null) {
                return new VRCExpressionsMenu.Control {
                    parameter = new VRCExpressionsMenu.Control.Parameter { name = "" },
                    subParameters = new VRCExpressionsMenu.Control.Parameter[0],
                    labels = new VRCExpressionsMenu.Control.Label[0],
                };
            }

            return new VRCExpressionsMenu.Control {
                name = control.name,
                icon = control.icon,
                type = control.type,
                parameter = new VRCExpressionsMenu.Control.Parameter { name = control.parameter?.name ?? "" },
                value = control.value,
                style = control.style,
                subMenu = control.subMenu,
                subParameters = (control.subParameters ?? new VRCExpressionsMenu.Control.Parameter[0])
                    .Select(parameter => new VRCExpressionsMenu.Control.Parameter { name = parameter?.name ?? "" }).ToArray(),
                labels = (control.labels ?? new VRCExpressionsMenu.Control.Label[0])
                    .Select(label => new VRCExpressionsMenu.Control.Label { name = label.name, icon = label.icon }).ToArray(),
            };
        }
    }
}
