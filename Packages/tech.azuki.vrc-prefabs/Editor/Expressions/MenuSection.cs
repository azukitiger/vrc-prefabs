#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.ScriptableObjects;
using ControlType = VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control.ControlType;

namespace VAP.Editor {
    internal class MenuSection {
        static readonly string[] RadialParams = { "Rotation" };

        readonly VAPExpressions owner;
        readonly VRCExpressionsMenu subMenu;
        readonly List<Action> updates = new List<Action>();
        HashSet<string> unsynced = new HashSet<string>();
        VisualElement list;
        HelpBox warning;
        string key;
        internal Action RestoreSection;
        bool SectionRemoved => RestoreSection != null;

        internal VisualElement Root { get; } = new VisualElement();

        internal MenuSection(VAPExpressions owner, VRCExpressionsMenu subMenu = null) {
            this.owner = owner;
            this.subMenu = subMenu;
            list = VAPMenuUI.List();
            warning = new HelpBox($"VRChat menus show at most {VRCExpressionsMenu.MAX_CONTROLS} controls.", HelpBoxMessageType.Warning) { style = { display = DisplayStyle.None } };
            Root.Add(list);
            Root.Add(warning);
        }

        VRCExpressionsMenu Asset => !ReferenceEquals(subMenu, null) ? subMenu : owner.menuAsset;

        internal void Refresh() {
            var asset = Asset;
            if (asset == null || asset.controls == null) {
                Root.style.display = DisplayStyle.None;
                return;
            }
            Root.style.display = DisplayStyle.Flex;
            unsynced = owner.UnsyncedParameters();
            string next = string.Join(";", asset.controls.Select((c, i) => Signature(c, i))) + "|" + SectionRemoved;
            if (next != key) {
                key = next;
                Rebuild(asset);
            }
            foreach (var update in updates) {
                update();
            }
            warning.style.display = Kept(asset) > VRCExpressionsMenu.MAX_CONTROLS ? DisplayStyle.Flex : DisplayStyle.None;
        }

        string Signature(VRCExpressionsMenu.Control c, int i) {
            if (c == null) {
                return "null";
            }
            var related = Related(c);
            return c.name + "|" + (c.icon != null ? c.icon.GetInstanceID() : 0) + "|" + c.type + "|" + c.value + "|" +
                   string.Join(",", related.Select(n => Param(n) is VRCExpressionParameters.Parameter p ? p.name + p.valueType + p.networkSynced + unsynced.Contains(p.name) : n));
        }

        int Kept(VRCExpressionsMenu menu) {
            int n = 0;
            for (int i = 0; i < menu.controls.Count; i++) {
                if (!owner.IsRemoved(menu, i)) {
                    n++;
                }
            }

            return n;
        }

        static string[] SubParamNames(ControlType type) =>
            type == ControlType.RadialPuppet ? RadialParams : new string[0];

        static bool IsToggleLike(ControlType type) => type == ControlType.Toggle || type == ControlType.Button;

        VRCExpressionParameters.Parameter Param(string name) => owner.FindParameter(name);

        List<(string axis, VRCExpressionParameters.Parameter param)> Axes(VRCExpressionsMenu.Control control) {
            var result = new List<(string, VRCExpressionParameters.Parameter)>();
            var names = SubParamNames(control.type);
            for (int i = 0; i < names.Length && control.subParameters != null && i < control.subParameters.Length; i++) {
                var p = Param(control.subParameters[i]?.name);
                if (p != null) {
                    result.Add((names[i], p));
                }
            }
            return result;
        }

        List<string> Related(VRCExpressionsMenu.Control control) {
            var related = new List<string>();
            if (IsToggleLike(control.type) && Param(control.parameter?.name) != null) {
                related.Add(control.parameter.name);
            }
            foreach (var (_, p) in Axes(control)) {
                related.Add(p.name);
            }
            return related;
        }

        void Rebuild(VRCExpressionsMenu menu) {
            list.Clear();
            updates.Clear();
            for (int i = 0; i < menu.controls.Count; i++) {
                var control = menu.controls[i];
                if (control == null) {
                    continue;
                }
                list.Add(Control(menu, control, i, i < menu.controls.Count - 1));
            }
        }

        VisualElement Control(VRCExpressionsMenu menu, VRCExpressionsMenu.Control control, int index, bool divider) {
            var row = VAPMenuUI.Row(index, divider);
            var type = control.type;
            var axes = Axes(control);
            var related = Related(control);
            bool hasValue = IsToggleLike(type) && Param(control.parameter?.name) != null;
            bool inline = axes.Count == 1;
            var main = VAPUI.Row();
            main.style.height = VAPMenuUI.RowHeight;
            string tooltip = string.Join("\n", related.ConvertAll(n => ParamInfo(Param(n), hasValue && n == control.parameter.name ? control : null)));
            var name = VAPMenuUI.Name(control.icon, CleanName(control.name), tooltip);
            name.style.marginRight = 8f;
            main.Add(name);
            VisualElement check = null;
            if (type == ControlType.SubMenu) {
                check = VAPMenuUI.SubMenuIcon();
                main.Add(check);
            }
            if (IsToggleLike(type) && Param(control.parameter?.name) is VRCExpressionParameters.Parameter p0) {
                var toggle = new Toggle { tooltip = "Whether this item starts on.", style = { width = VAPMenuUI.CheckWidth, marginLeft = 0f, marginRight = 0f } };
                toggle.RegisterValueChangedCallback(e => {
                    bool isBool = p0.valueType == VRCExpressionParameters.ValueType.Bool;
                    float v = isBool ? (e.newValue ? 1f : 0f) : (e.newValue ? control.value : 0f);
                    ExpressionsOverrides.SetDefault(owner, p0.name, v, p0.defaultValue);
                });
                main.Add(toggle);
                updates.Add(() => {
                    float current = owner.FindDefault(p0.name)?.value ?? p0.defaultValue;
                    bool on = p0.valueType == VRCExpressionParameters.ValueType.Bool ? current != 0f : Mathf.Approximately(current, control.value);
                    toggle.SetValueWithoutNotify(on);
                });
            }
            if (inline) {
                var slider = Default(axes[0].param, type == ControlType.RadialPuppet);
                slider.style.width = VAPMenuUI.DefaultWidth;
                main.Add(slider);
            }
            row.Add(main);
            if (!inline) {
                foreach (var (axis, p) in axes) {
                    var line = VAPUI.Row();
                    line.style.height = VAPUI.Line;
                    line.style.marginTop = 2f;
                    var label = new Label(axis) { tooltip = ParamInfo(p), style = { fontSize = 10f, marginLeft = VAPMenuUI.Indent } };
                    VAPUI.Grow(label);
                    line.Add(label);
                    var slider = Default(p, type == ControlType.RadialPuppet);
                    slider.style.width = VAPMenuUI.DefaultWidth;
                    line.Add(slider);
                    row.Add(line);
                }
            }
            updates.Add(() => {
                bool removed = owner.IsRemoved(menu, index);
                name.SetEnabled(!removed && !SectionRemoved);
                check?.SetEnabled(!removed && !SectionRemoved);
                VAPMenuUI.SetEdge(row, ExpressionsOverrides.RemovedChanged(owner, menu, index), removed ? VAPMenuUI.RemovedBar : ExpressionsOverrides.Bar, false);
                VAPMenuUI.SetEdge(row, related.Exists(n => ExpressionsOverrides.DefaultChanged(owner, n)), ExpressionsOverrides.Bar, true);
            });
            VAPUI.ContextMenu(row, context => {
                bool removed = owner.IsRemoved(menu, index);
                if (!removed && SectionRemoved) {
                    context.AppendAction("Restore Sub Menu", _ => RestoreSection());
                } else {
                    ExpressionsOverrides.AddRemoveActions(context, owner, menu, index, type == ControlType.SubMenu);
                }
                if (related.Exists(n => ExpressionsOverrides.DefaultChanged(owner, n))) {
                    context.AppendSeparator();
                    context.AppendAction("Revert Menu Item Default Value", _ => {
                        foreach (var n in related) {
                            ExpressionsOverrides.RevertDefault(owner, n);
                        }
                    });
                }
            });
            return row;
        }

        VisualElement Default(VRCExpressionParameters.Parameter p, bool radial) {
            VAPExpressions.Range(p, out float min, out float max);
            float Current() => owner.FindDefault(p.name)?.value ?? p.defaultValue;
            void Set(float v) => ExpressionsOverrides.SetDefault(owner, p.name, v, p.defaultValue);
            if (p.valueType == VRCExpressionParameters.ValueType.Int) {
                var slider = new SliderInt((int)min, (int)max) { showInputField = true };
                slider.RegisterValueChangedCallback(e => Set(e.newValue));
                updates.Add(() => VAPUI.Set(slider, Mathf.RoundToInt(Current())));
                return slider;
            }
            if (p.valueType == VRCExpressionParameters.ValueType.Bool) {
                var toggle = new Toggle { tooltip = "The value this parameter starts at." };
                toggle.RegisterValueChangedCallback(e => Set(e.newValue ? 1f : 0f));
                updates.Add(() => toggle.SetValueWithoutNotify(Current() != 0f));
                return toggle;
            }
            var floatSlider = new Slider(radial ? Mathf.Max(min, 0f) : min, max) { showInputField = true };
            floatSlider.RegisterValueChangedCallback(e => Set(e.newValue));
            updates.Add(() => VAPUI.Set(floatSlider, Current()));
            return floatSlider;
        }

        internal static string CleanName(string name) =>
            Regex.Replace(Regex.Replace(name ?? "", "<[^>]*>", ""), @"\s+", " ").Trim();

        string ParamInfo(VRCExpressionParameters.Parameter p, VRCExpressionsMenu.Control control = null) {
            bool synced = p.networkSynced && !unsynced.Contains(p.name);
            string name = p.name;
            if (control != null && p.valueType != VRCExpressionParameters.ValueType.Bool) {
                float v = control.value;
                name += " = " + (p.valueType == VRCExpressionParameters.ValueType.Int ? Mathf.RoundToInt(v).ToString() : v.ToString("0.###", CultureInfo.InvariantCulture));
            }
            return ParamInfo(name, p.valueType.ToString(), synced ? VAPExpressions.SyncedBits(p) : 0, synced);
        }

        internal static string ParamInfo(string name, string type, int bits, bool synced) =>
            $"{name} | {type} | {bits} {(bits == 1 ? "bit" : "bits")} | {(synced ? "Synced" : "Unsynced")}";
    }
}
#endif
