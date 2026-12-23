using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Overlays;
using UnityEditor.Toolbars;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Key = VRC.SDK3.Avatars.Components.VRCAvatarDescriptor.FaceTrackingKey;

namespace VAP.Editor {
    [Overlay(typeof(SceneView), "vap-simulated-blink", "Simulate", true, defaultLayout = Layout.VerticalToolbar)]
    internal class SimulatedBlinkOverlay : ToolbarOverlay {
        const string ToolbarId = "VAP/Simulate/";

        SimulatedBlinkOverlay() : base(ToolbarId + "Blink", ToolbarId + "Eye", ToolbarId + "Face") { }

        public override void OnCreated() {
            displayed = EditorApplication.isPlaying;
            EditorApplication.playModeStateChanged += PlayModeChanged;
        }

        public override void OnWillBeDestroyed() {
            EditorApplication.playModeStateChanged -= PlayModeChanged;
        }

        void PlayModeChanged(PlayModeStateChange state) {
            if (state == PlayModeStateChange.EnteredPlayMode) {
                displayed = true;
            } else if (state == PlayModeStateChange.ExitingPlayMode) {
                displayed = false;
            }
        }

        abstract class SimulateToggle : EditorToolbarToggle {
            readonly Func<bool> get;
            readonly bool arrowNeedsOn;
            readonly VisualElement arrow;

            protected SimulateToggle(string iconName, string tip, Func<bool> get, Action<bool> set, Func<PopupWindowContent> popup, bool arrowNeedsOn = false) {
                this.get = get;
                this.arrowNeedsOn = arrowNeedsOn;
                icon = VAPUI.PackageIcon(iconName);
                tooltip = tip;
                style.width = 37f;
                this.RegisterValueChangedCallback(change => set(change.newValue));
                arrow = VRCGizmos.AddArrow(this, () => UnityEditor.PopupWindow.Show(worldBound, popup()));
                RegisterCallback<AttachToPanelEvent>(_ => {
                    SimulatedBlink.Changed += Refresh;
                    TrackingSimulation.Changed += Refresh;
                    Refresh();
                    for (var element = parent; element != null; element = element.parent) {
                        if (element.ClassListContains("unity-overlay")) {
                            element.Query<Label>(className: "overlay-header__title").ForEach(label => label.style.display = DisplayStyle.None);
                            break;
                        }
                    }
                });
                RegisterCallback<DetachFromPanelEvent>(_ => {
                    SimulatedBlink.Changed -= Refresh;
                    TrackingSimulation.Changed -= Refresh;
                });
                Refresh();
            }

            void Refresh() {
                bool on = get();
                SetValueWithoutNotify(on);
                VRCGizmos.StyleIcon(this, on);
                arrow.SetEnabled(on || !arrowNeedsOn);
            }
        }

        [EditorToolbarElement(ToolbarId + "Blink", typeof(SceneView))]
        class BlinkToggle : SimulateToggle {
            public BlinkToggle() : base("VAP Blink Icon", "Simulate Blink", () => SimulatedBlink.Enabled, on => SimulatedBlink.Enabled = on, () => new IntervalPopup()) { }
        }

        [EditorToolbarElement(ToolbarId + "Eye", typeof(SceneView))]
        class EyeToggle : SimulateToggle {
            public EyeToggle() : base("VAP Eye Tracking Icon", "Eye Tracking", () => TrackingSimulation.EyeTracking, on => TrackingSimulation.EyeTracking = on, () => new EyesPopup()) { }
        }

        [EditorToolbarElement(ToolbarId + "Face", typeof(SceneView))]
        class FaceToggle : SimulateToggle {
            public FaceToggle() : base("VAP Face Tracking Icon", "Face Tracking", () => TrackingSimulation.FaceTracking, on => TrackingSimulation.FaceTracking = on, () => new FacePopup(), true) { }
        }

        class IntervalPopup : PopupWindowContent {
            const float Lowest = 1f;
            const float Highest = 15f;

            public override Vector2 GetWindowSize() => new Vector2(240f, 50f);

            public override void OnGUI(Rect rect) {
                float minimum = SimulatedBlink.IntervalMin;
                float maximum = SimulatedBlink.IntervalMax;
                GUILayout.Label("Blink Every " + minimum.ToString("0.0") + " - " + maximum.ToString("0.0") + " s", EditorStyles.boldLabel);
                EditorGUI.BeginChangeCheck();
                EditorGUILayout.MinMaxSlider(ref minimum, ref maximum, Lowest, Highest);
                if (EditorGUI.EndChangeCheck()) {
                    SimulatedBlink.IntervalMin = Mathf.Round(minimum * 10f) / 10f;
                    SimulatedBlink.IntervalMax = Mathf.Round(maximum * 10f) / 10f;
                }
            }
        }

        class EyesPopup : PopupWindowContent {
            VisualElement leftDot, rightDot;
            VisualElement sliders;

            public override Vector2 GetWindowSize() => new Vector2(380f, 370f);

            public override void OnGUI(Rect rect) { }

            public override void OnOpen() {
                var root = editorWindow.rootVisualElement;
                VAPUI.Padding(root.style, 4f);
                var eyes = new VisualElement { style = { alignSelf = Align.Center } };
                root.Add(eyes);
                eyes.Add(EyeLookOverlay.Labels(() => TrackingSimulation.Linked, value => TrackingSimulation.Linked = value));
                var pads = VAPUI.Row();
                pads.Add(EyeLookOverlay.Pad(point => Look(true, point), out leftDot));
                pads.Add(EyeLookOverlay.Pad(point => Look(false, point), out rightDot));
                eyes.Add(pads);
                var eyeKeys = new List<int>();
                for (int index = TrackingSimulation.PadKeyCount; index < TrackingSimulation.EyeKeyCount; index++) {
                    if (index == (int)Key.EyeSquintRight) {
                        eyeKeys.Add((int)Key.EyeClosedRight);
                        eyeKeys.Add((int)Key.EyeClosedLeft);
                    }
                    eyeKeys.Add(index);
                }
                sliders = Sliders(eyeKeys, false);
                root.Add(sliders);
                TrackingSimulation.Changed += Refresh;
                Refresh();
                Sync();
            }

            public override void OnClose() => TrackingSimulation.Changed -= Refresh;

            void Refresh() {
                sliders.SetEnabled(TrackingSimulation.EyeTracking);
            }

            void Look(bool left, Vector2 point) {
                TrackingSimulation.SetLook(left, point);
                if (TrackingSimulation.Linked) {
                    TrackingSimulation.SetLook(!left, point);
                }
                Sync();
            }

            void Sync() {
                EyeLookOverlay.Place(leftDot, TrackingSimulation.Look(true));
                EyeLookOverlay.Place(rightDot, TrackingSimulation.Look(false));
            }
        }

        static readonly (string group, string[] prefixes)[] Groups = {
            ("Pupils", new[] { "EyeDilation", "EyeConstrict" }), ("Eyes", new[] { "Eye" }), ("Brows", new[] { "Brow" }), ("Nose", new[] { "Nasal", "Nose" }),
            ("Cheek", new[] { "Cheek" }), ("Jaw", new[] { "Jaw" }), ("Lip", new[] { "Lip" }), ("Mouth", new[] { "Mouth" }), ("Tongue", new[] { "Tongue" }),
        };

        static string Group(string key) {
            foreach (var (group, prefixes) in Groups) {
                if (prefixes.Any(prefix => key.StartsWith(prefix, StringComparison.Ordinal))) {
                    return group;
                }
            }
            return "Throat";
        }

        static string Spaced(string key) => Regex.Replace(key, "(?<!^)(?=[A-Z])", " ");

        static VisualElement Sliders(List<int> indices, bool search) {
            var root = new VisualElement { style = { flexGrow = 1f } };
            var field = new ToolbarSearchField { style = { flexGrow = 1f, width = StyleKeyword.Auto, marginLeft = 0f } };
            var reset = new Button(() => {
                indices.ForEach(index => TrackingSimulation.SetFace(index, 0f));
                root.Query<Slider>().ForEach(slider => slider.SetValueWithoutNotify(0f));
            }) { text = "Reset" };
            if (search) {
                root.Add(VAPUI.Row(field, reset));
            }
            var scroll = new ScrollView(ScrollViewMode.Vertical) { style = { flexGrow = 1f, marginTop = 4f } };
            root.Add(scroll);
            var rows = new List<(string key, VisualElement row, Label title)>();
            Label current = null;
            string currentGroup = null;
            for (int position = 0; position < indices.Count; position++) {
                int index = indices[position];
                string key = ((Key)index).ToString();
                string group = Group(key);
                if (group != currentGroup) {
                    currentGroup = group;
                    current = new Label(group) { style = { unityFontStyleAndWeight = FontStyle.Bold, marginTop = 4f } };
                    scroll.Add(current);
                }
                string partner = key.EndsWith("Right", StringComparison.Ordinal) && position + 1 < indices.Count ? key.Substring(0, key.Length - 5) + "Left" : null;
                if (partner != null && ((Key)indices[position + 1]).ToString() == partner) {
                    var pair = Pair(index, indices[position + 1], key.Substring(0, key.Length - 5));
                    scroll.Add(pair);
                    rows.Add((key + partner, pair, current));
                    position++;
                } else {
                    var slider = KeySlider(Spaced(key), null, index);
                    scroll.Add(slider);
                    rows.Add((key, slider, current));
                }
            }
            if (!search) {
                var bottom = VAPUI.Row(new VisualElement { style = { flexGrow = 1f } }, reset);
                bottom.style.marginTop = 4f;
                root.Add(bottom);
            }
            field.RegisterValueChangedCallback(change => {
                string text = change.newValue.Replace(" ", "");
                foreach (var (key, row, _) in rows) {
                    VAPUI.SetVisible(row, text.Length == 0 || key.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0);
                }
                foreach (var title in rows.Select(entry => entry.title).Distinct()) {
                    VAPUI.SetVisible(title, rows.Any(entry => entry.title == title && entry.row.style.display != DisplayStyle.None));
                }
            });
            return root;
        }

        static Slider KeySlider(string label, VisualElement lead, params int[] indices) {
            var slider = new Slider(label, 0f, 1f) { value = TrackingSimulation.Face(indices[0]), showInputField = true, style = { flexGrow = 1f } };
            slider.labelElement.style.minWidth = 180f;
            slider.labelElement.style.width = 180f;
            lead ??= new VisualElement();
            lead.style.width = 18f;
            lead.style.flexShrink = 0f;
            lead.style.alignSelf = Align.Center;
            lead.style.marginRight = 4f;
            slider.Insert(1, lead);
            slider.RegisterValueChangedCallback(change => {
                foreach (int index in indices) {
                    TrackingSimulation.SetFace(index, change.newValue);
                }
            });
            return slider;
        }

        static VisualElement Pair(int right, int left, string name) {
            var sliders = new VisualElement();
            Button link = null;
            void Build() {
                bool linked = TrackingSimulation.PairLinked(name);
                sliders.Clear();
                if (linked) {
                    sliders.Add(KeySlider(Spaced(name), link, left, right));
                } else {
                    sliders.Add(KeySlider(Spaced(name) + " Left", link, left));
                    sliders.Add(KeySlider(Spaced(name) + " Right", null, right));
                }
                VAPUI.SetLink(link, linked);
            }
            link = VAPUI.LinkButton(() => {
                bool linked = !TrackingSimulation.PairLinked(name);
                TrackingSimulation.SetPairLinked(name, linked);
                if (linked) {
                    TrackingSimulation.SetFace(right, TrackingSimulation.Face(left));
                }
                Build();
            });
            Build();
            return sliders;
        }

        class FacePopup : PopupWindowContent {
            public override Vector2 GetWindowSize() => new Vector2(380f, 420f);

            public override void OnGUI(Rect rect) { }

            public override void OnOpen() {
                var root = editorWindow.rootVisualElement;
                VAPUI.Padding(root.style, 4f);
                root.Add(Sliders(Enumerable.Range(TrackingSimulation.EyeKeyCount, TrackingSimulation.KeyCount - TrackingSimulation.EyeKeyCount).ToList(), true));
                TrackingSimulation.Changed += CloseWhenOff;
            }

            public override void OnClose() => TrackingSimulation.Changed -= CloseWhenOff;

            void CloseWhenOff() {
                if (!TrackingSimulation.FaceTracking && editorWindow != null) {
                    editorWindow.Close();
                }
            }
        }
    }
}
