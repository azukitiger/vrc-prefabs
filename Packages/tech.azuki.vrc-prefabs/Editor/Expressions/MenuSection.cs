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
            list.style.backgroundColor = Color.clear;
            warning = new HelpBox($"VRChat menus show at most {VRCExpressionsMenu.MAX_CONTROLS} controls.", HelpBoxMessageType.Warning) { style = { display = DisplayStyle.None } };
            Root.Add(list);
            Root.Add(warning);
        }

        internal void SetFrame(bool on) {
            float width = on ? 1f : 0f;
            float radius = on ? 3f : 0f;
            var style = list.style;
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = width;
            style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = radius;
            style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = VAPFoldout.Border;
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
            string next = string.Join(";", asset.controls.Select((control, index) => Signature(control, index))) + "|" + SectionRemoved;
            if (next != key) {
                key = next;
                Rebuild(asset);
            }
            foreach (var update in updates) {
                update();
            }
            VAPUI.SetVisible(warning, Kept(asset) > VRCExpressionsMenu.MAX_CONTROLS);
        }

        string Signature(VRCExpressionsMenu.Control control, int index) {
            if (control == null) {
                return "null";
            }
            var related = Related(control);
            return control.name + "|" + (control.icon != null ? control.icon.GetInstanceID() : 0) + "|" + control.type + "|" + control.value + "|" +
                   string.Join(",", related.Select(name => Param(name) is VRCExpressionParameters.Parameter parameter ? parameter.name + parameter.valueType + parameter.networkSynced + unsynced.Contains(parameter.name) : name));
        }

        int Kept(VRCExpressionsMenu menu) {
            int count = 0;
            for (int index = 0; index < menu.controls.Count; index++) {
                if (!owner.IsRemoved(menu, index)) {
                    count++;
                }
            }

            return count;
        }

        static string[] SubParamNames(ControlType type) =>
            type == ControlType.RadialPuppet ? RadialParams : new string[0];

        static bool IsToggleLike(ControlType type) => type == ControlType.Toggle || type == ControlType.Button;

        VRCExpressionParameters.Parameter Param(string name) => owner.FindParameter(name);

        List<(string axis, VRCExpressionParameters.Parameter parameter)> Axes(VRCExpressionsMenu.Control control) {
            var result = new List<(string, VRCExpressionParameters.Parameter)>();
            var names = SubParamNames(control.type);
            for (int index = 0; index < names.Length && control.subParameters != null && index < control.subParameters.Length; index++) {
                var parameter = Param(control.subParameters[index]?.name);
                if (parameter != null) {
                    result.Add((names[index], parameter));
                }
            }
            return result;
        }

        List<string> Related(VRCExpressionsMenu.Control control) {
            var related = new List<string>();
            if (IsToggleLike(control.type) && Param(control.parameter?.name) != null) {
                related.Add(control.parameter.name);
            }
            foreach (var (_, parameter) in Axes(control)) {
                related.Add(parameter.name);
            }
            return related;
        }

        void Rebuild(VRCExpressionsMenu menu) {
            list.Clear();
            updates.Clear();
            for (int index = 0; index < menu.controls.Count; index++) {
                var control = menu.controls[index];
                if (control == null) {
                    continue;
                }
                list.Add(Control(menu, control, index, index < menu.controls.Count - 1));
            }
        }

        VisualElement Control(VRCExpressionsMenu menu, VRCExpressionsMenu.Control control, int index, bool divider) {
            var row = VAPMenuUI.Row(index, divider);
            row.style.backgroundColor = Color.clear;
            row.style.borderBottomColor = VAPFoldout.Border;
            var type = control.type;
            var axes = Axes(control);
            var related = Related(control);
            bool hasValue = IsToggleLike(type) && Param(control.parameter?.name) != null;
            bool inline = axes.Count == 1;
            var main = VAPUI.Row();
            main.style.height = VAPMenuUI.RowHeight;
            string tooltip = string.Join("\n", related.ConvertAll(itemName => ParamInfo(Param(itemName), hasValue && itemName == control.parameter.name ? control : null)));
            var name = VAPMenuUI.Name(control.icon, CleanName(control.name), tooltip);
            name.style.marginRight = 8f;
            main.Add(name);
            VisualElement check = null;
            if (type == ControlType.SubMenu) {
                check = VAPMenuUI.SubMenuIcon();
                main.Add(check);
            }
            if (IsToggleLike(type) && Param(control.parameter?.name) is VRCExpressionParameters.Parameter toggleParameter) {
                var toggle = new Toggle { tooltip = "Whether this item starts on.", style = { width = VAPMenuUI.CheckWidth, marginLeft = 0f, marginRight = 0f } };
                toggle.RegisterValueChangedCallback(change => {
                    bool isBool = toggleParameter.valueType == VRCExpressionParameters.ValueType.Bool;
                    float value;
                    if (!change.newValue) {
                        value = 0f;
                    } else if (isBool) {
                        value = 1f;
                    } else {
                        value = control.value;
                    }
                    ExpressionsOverrides.SetDefault(owner, toggleParameter.name, value, toggleParameter.defaultValue);
                });
                main.Add(toggle);
                updates.Add(() => {
                    float current = owner.FindDefault(toggleParameter.name)?.value ?? toggleParameter.defaultValue;
                    bool on = toggleParameter.valueType == VRCExpressionParameters.ValueType.Bool ? current != 0f : Mathf.Approximately(current, control.value);
                    toggle.SetValueWithoutNotify(on);
                });
            }
            if (inline) {
                var slider = Default(axes[0].parameter, type == ControlType.RadialPuppet);
                slider.style.width = VAPMenuUI.DefaultWidth;
                main.Add(slider);
            }
            row.Add(main);
            if (!inline) {
                foreach (var (axis, parameter) in axes) {
                    var line = VAPUI.Row();
                    line.style.height = VAPUI.Line;
                    line.style.marginTop = 2f;
                    var label = new Label(axis) { tooltip = ParamInfo(parameter), style = { fontSize = 10f, marginLeft = VAPMenuUI.Indent } };
                    VAPUI.Grow(label);
                    line.Add(label);
                    var slider = Default(parameter, type == ControlType.RadialPuppet);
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
                VAPMenuUI.SetEdge(row, related.Exists(itemName => ExpressionsOverrides.DefaultChanged(owner, itemName)), ExpressionsOverrides.Bar, true);
            });
            VAPUI.ContextMenu(row, context => {
                bool removed = owner.IsRemoved(menu, index);
                if (!removed && SectionRemoved) {
                    context.AppendAction("Restore Sub Menu", _ => RestoreSection());
                } else {
                    ExpressionsOverrides.AddRemoveActions(context, owner, menu, index, type == ControlType.SubMenu);
                }
                if (related.Exists(itemName => ExpressionsOverrides.DefaultChanged(owner, itemName))) {
                    context.AppendSeparator();
                    context.AppendAction("Revert Menu Item Default Value", _ => {
                        foreach (var itemName in related) {
                            ExpressionsOverrides.RevertDefault(owner, itemName);
                        }
                    });
                }
            });
            return row;
        }

        VisualElement Default(VRCExpressionParameters.Parameter parameter, bool radial) {
            VAPExpressions.Range(parameter, out float min, out float max);
            float Current() => owner.FindDefault(parameter.name)?.value ?? parameter.defaultValue;
            void Set(float value) => ExpressionsOverrides.SetDefault(owner, parameter.name, value, parameter.defaultValue);
            if (parameter.valueType == VRCExpressionParameters.ValueType.Int) {
                var slider = new SliderInt((int)min, (int)max) { showInputField = true };
                slider.RegisterValueChangedCallback(change => Set(change.newValue));
                updates.Add(() => VAPUI.Set(slider, Mathf.RoundToInt(Current())));
                return slider;
            }
            if (parameter.valueType == VRCExpressionParameters.ValueType.Bool) {
                var toggle = new Toggle { tooltip = "The value this parameter starts at." };
                toggle.RegisterValueChangedCallback(change => Set(change.newValue ? 1f : 0f));
                updates.Add(() => toggle.SetValueWithoutNotify(Current() != 0f));
                return toggle;
            }
            var floatSlider = new Slider(radial ? Mathf.Max(min, 0f) : min, max) { showInputField = true };
            floatSlider.RegisterValueChangedCallback(change => Set(change.newValue));
            updates.Add(() => VAPUI.Set(floatSlider, Current()));
            return floatSlider;
        }

        internal static string CleanName(string name) =>
            Regex.Replace(Regex.Replace(name ?? "", "<[^>]*>", ""), @"\s+", " ").Trim();

        string ParamInfo(VRCExpressionParameters.Parameter parameter, VRCExpressionsMenu.Control control = null) {
            bool synced = parameter.networkSynced && !unsynced.Contains(parameter.name);
            string name = parameter.name;
            if (control != null && parameter.valueType != VRCExpressionParameters.ValueType.Bool) {
                float value = control.value;
                name += " = " + (parameter.valueType == VRCExpressionParameters.ValueType.Int ? Mathf.RoundToInt(value).ToString() : value.ToString("0.###", CultureInfo.InvariantCulture));
            }
            return ParamInfo(name, parameter.valueType.ToString(), synced ? VAPExpressions.SyncedBits(parameter) : 0, synced);
        }

        internal static string ParamInfo(string name, string type, int bits, bool synced) =>
            $"{name} | {type} | {bits} {(bits == 1 ? "bit" : "bits")} | {(synced ? "Synced" : "Unsynced")}";
    }
}
