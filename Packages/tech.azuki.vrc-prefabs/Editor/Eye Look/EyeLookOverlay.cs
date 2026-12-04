#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Overlays;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    [Overlay(typeof(SceneView), "vap-eye-look", "VAP Eye Look", true)]
    internal class EyeLookOverlay : Overlay {
        const float Size = 72f;
        const float Dot = 12f;

        Button link;
        VisualElement leftDot, rightDot;
        Slider leftPupil, rightPupil;

        static VAPEyeLookEditor Editor => VAPEyeLookEditor.PreviewEditor != null && VAPEyeLookEditor.PreviewEditor.IsPreviewing ? VAPEyeLookEditor.PreviewEditor : null;

        public override void OnCreated() {
            EditorApplication.update += Sync;
            displayed = Editor != null;
        }

        public override void OnWillBeDestroyed() {
            EditorApplication.update -= Sync;
        }

        public override VisualElement CreatePanelContent() {
            var root = new VisualElement { style = { paddingLeft = 4f, paddingRight = 4f, paddingTop = 4f, paddingBottom = 4f } };
            var labels = VAPUI.Row();
            labels.style.marginBottom = 2f;
            foreach (var title in new[] { "Left Eye", "Right Eye" }) {
                labels.Add(new Label(title) { style = { width = Size, marginLeft = 2f, marginRight = 2f, fontSize = 10f, unityTextAlign = TextAnchor.MiddleCenter } });
            }
            link = VAPUI.LinkButton(() => {
                Linked = !Linked;
                VAPUI.SetLink(link, Linked);
            });
            link.style.position = Position.Absolute;
            link.style.left = Size + 4f - 9f;
            labels.RegisterCallback<GeometryChangedEvent>(_ => link.style.top = Mathf.Floor((labels.layout.height - link.layout.height) / 2f));
            VAPUI.SetLink(link, Linked);
            labels.Add(link);
            root.Add(labels);
            var pads = VAPUI.Row();
            pads.Add(Pad(true, out leftDot, out leftPupil));
            pads.Add(Pad(false, out rightDot, out rightPupil));
            root.Add(pads);
            return root;
        }

        static bool Linked {
            get => SessionState.GetBool("VAP.EyeLookOverlay.Linked", true);
            set => SessionState.SetBool("VAP.EyeLookOverlay.Linked", value);
        }

        VisualElement Pad(bool left, out VisualElement dot, out Slider pupil) {
            var column = new VisualElement { style = { alignItems = Align.Center, marginLeft = 2f, marginRight = 2f } };
            var pad = new VisualElement {
                style = {
                    width = Size, height = Size, backgroundColor = new Color(0f, 0f, 0f, 0.25f),
                    borderTopLeftRadius = Size / 2f, borderTopRightRadius = Size / 2f, borderBottomLeftRadius = Size / 2f, borderBottomRightRadius = Size / 2f,
                    borderTopWidth = 1f, borderBottomWidth = 1f, borderLeftWidth = 1f, borderRightWidth = 1f,
                    borderTopColor = VAPUI.Separator, borderBottomColor = VAPUI.Separator, borderLeftColor = VAPUI.Separator, borderRightColor = VAPUI.Separator,
                },
            };
            var cross = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, left = Size / 2f - 1f, top = 4f, bottom = 4f, width = 1f, backgroundColor = VAPUI.Separator } };
            var across = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, top = Size / 2f - 1f, left = 4f, right = 4f, height = 1f, backgroundColor = VAPUI.Separator } };
            dot = new VisualElement {
                pickingMode = PickingMode.Ignore,
                style = {
                    position = Position.Absolute, width = Dot, height = Dot, backgroundColor = VAPUI.Selected,
                    borderTopLeftRadius = Dot / 2f, borderTopRightRadius = Dot / 2f, borderBottomLeftRadius = Dot / 2f, borderBottomRightRadius = Dot / 2f,
                },
            };
            pad.Add(cross);
            pad.Add(across);
            pad.Add(dot);
            void Move(Vector2 local) {
                var point = new Vector2(local.x / (Size / 2f) - 1f, 1f - local.y / (Size / 2f));
                if (point.magnitude > 1f) {
                    point.Normalize();
                }
                Set(left, point);
            }
            pad.RegisterCallback<PointerDownEvent>(pointerDown => {
                if (pointerDown.button != 0) {
                    return;
                }
                if (pointerDown.clickCount == 2) {
                    Set(left, Vector2.zero);
                } else {
                    pad.CapturePointer(pointerDown.pointerId);
                    Move(pointerDown.localPosition);
                }
                pointerDown.StopPropagation();
            });
            pad.RegisterCallback<PointerMoveEvent>(pointerMove => {
                if (pad.HasPointerCapture(pointerMove.pointerId)) {
                    Move(pointerMove.localPosition);
                    pointerMove.StopPropagation();
                }
            });
            pad.RegisterCallback<PointerUpEvent>(pointerUp => {
                if (pad.HasPointerCapture(pointerUp.pointerId)) {
                    pad.ReleasePointer(pointerUp.pointerId);
                    pointerUp.StopPropagation();
                }
            });
            column.Add(pad);
            pupil = new Slider(0f, 1f) { value = PupilDilationBuild.Neutral, style = { width = Size, marginLeft = 0f, marginRight = 0f, marginTop = 2f } };
            pupil.RegisterValueChangedCallback(change => {
                var editor = Editor;
                if (editor != null) {
                    editor.SetPupil(left, change.newValue, Linked);
                }
                Sync();
            });
            column.Add(pupil);
            return column;
        }

        void Set(bool left, Vector2 point) {
            var editor = Editor;
            if (editor == null) {
                return;
            }
            bool both = Linked;
            if (left || both) {
                editor.SetPreview(("Left Eye In-Out", point.x), ("Left Eye Down-Up", point.y));
            }
            if (!left || both) {
                editor.SetPreview(("Right Eye In-Out", -point.x), ("Right Eye Down-Up", point.y));
            }
            Sync();
        }

        void Place(VisualElement dot, Vector2 point, float dilation) {
            if (dot == null) {
                return;
            }
            float size = Dot * Mathf.Lerp(0.6f, 1.4f, dilation);
            dot.style.width = dot.style.height = size;
            dot.style.borderTopLeftRadius = dot.style.borderTopRightRadius = dot.style.borderBottomLeftRadius = dot.style.borderBottomRightRadius = size / 2f;
            dot.style.left = (point.x + 1f) * Size / 2f - size / 2f;
            dot.style.top = (1f - point.y) * Size / 2f - size / 2f;
        }

        static void Show(Slider slider, bool enabled, float value) {
            if (slider == null) {
                return;
            }
            if (slider.enabledSelf != enabled) {
                slider.SetEnabled(enabled);
            }
            if (!Mathf.Approximately(slider.value, value)) {
                slider.SetValueWithoutNotify(value);
            }
        }

        void Sync() {
            var editor = Editor;
            bool on = editor != null;
            if (displayed != on) {
                displayed = on;
            }
            if (!on) {
                return;
            }
            float left = editor.PupilValue(true);
            float right = editor.PupilValue(false);
            bool pupils = editor.HasPupils;
            Show(leftPupil, pupils, left);
            Show(rightPupil, pupils, right);
            Place(leftDot, new Vector2(editor.PreviewValue("Left Eye In-Out"), editor.PreviewValue("Left Eye Down-Up")), left);
            Place(rightDot, new Vector2(-editor.PreviewValue("Right Eye In-Out"), editor.PreviewValue("Right Eye Down-Up")), right);
        }
    }
}
#endif
