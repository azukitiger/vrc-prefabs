#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    internal class CartesianGraph : VisualElement {
        static readonly Color BackgroundColor = new Color(0.16f, 0.16f, 0.16f);
        static readonly Color GridColor = new Color(1f, 1f, 1f, 0.06f);
        static readonly Color AxisColor = new Color(1f, 1f, 1f, 0.25f);
        static readonly Color PointColor = new Color(0.55f, 0.75f, 1f);
        static readonly Color SelectedColor = new Color(1f, 0.6f, 0.2f);
        static readonly Color ValueColor = new Color(0.85f, 0.85f, 0.85f);
        static readonly Color LabelColor = new Color(0.6f, 0.6f, 0.6f);
        const float PointSize = 9f;
        const float Padding = 14f;

        readonly VisualElement layer = new VisualElement { pickingMode = PickingMode.Ignore };
        readonly Label xLabel = new Label(), yLabel = new Label();
        List<(Vector2 position, float value)> points = new List<(Vector2, float)>();
        Rect bounds = new Rect(0f, 0f, 1f, 1f);
        Rect dragBounds;
        int dragging = -1;
        string key;

        internal int Selected { get; private set; } = -1;
        internal Action<int, Vector2> Moved { get; set; }
        internal Action<int> Picked { get; set; }

        internal CartesianGraph() {
            style.height = 180f;
            style.backgroundColor = BackgroundColor;
            style.overflow = Overflow.Hidden;
            layer.style.position = Position.Absolute;
            layer.style.left = layer.style.top = layer.style.right = layer.style.bottom = 0f;
            Add(layer);
            foreach (var label in new[] { xLabel, yLabel }) {
                label.pickingMode = PickingMode.Ignore;
                label.style.position = Position.Absolute;
                label.style.fontSize = 10f;
                label.style.color = LabelColor;
                Add(label);
            }
            xLabel.style.right = 4f;
            xLabel.style.bottom = 0f;
            yLabel.style.left = 4f;
            yLabel.style.top = 0f;
            RegisterCallback<GeometryChangedEvent>(_ => Paint(true));
            RegisterCallback<PointerDownEvent>(Down);
            RegisterCallback<PointerMoveEvent>(MoveTo);
            RegisterCallback<PointerUpEvent>(Up);
        }

        Rect Area => new Rect(Padding, Padding, Mathf.Max(1f, layout.width - Padding * 2f), Mathf.Max(1f, layout.height - Padding * 2f));

        Vector2 ToScreen(Vector2 p) {
            var area = Area;
            var b = dragging >= 0 ? dragBounds : bounds;
            return new Vector2(area.x + (p.x - b.xMin) / b.width * area.width, area.yMax - (p.y - b.yMin) / b.height * area.height);
        }

        Vector2 ToGraph(Vector2 s) {
            var area = Area;
            var b = dragging >= 0 ? dragBounds : bounds;
            return new Vector2(b.xMin + (s.x - area.x) / area.width * b.width, b.yMin + (area.yMax - s.y) / area.height * b.height);
        }

        internal void Set(List<(Vector2 position, float value)> values, int selected, string x, string y) {
            points = values;
            Selected = selected;
            xLabel.text = "X: " + x;
            yLabel.text = "Y: " + y;
            if (dragging < 0) {
                bounds = Bounds(points);
            }
            Paint(false);
        }

        void Down(PointerDownEvent e) {
            if (e.button != 0 || !enabledInHierarchy) {
                return;
            }
            int best = -1;
            float distance = PointSize * 1.5f;
            for (int i = 0; i < points.Count; i++) {
                float d = Vector2.Distance(ToScreen(points[i].position), (Vector2)e.localPosition);
                if (d < distance) {
                    best = i;
                    distance = d;
                }
            }
            Selected = best;
            Picked?.Invoke(best);
            if (best >= 0) {
                dragging = best;
                dragBounds = bounds;
                this.CapturePointer(e.pointerId);
            }
            Paint(true);
            e.StopPropagation();
        }

        void MoveTo(PointerMoveEvent e) {
            if (dragging < 0 || dragging >= points.Count) {
                return;
            }
            var p = ToGraph(e.localPosition);
            if (!e.shiftKey) {
                p = new Vector2(Mathf.Round(p.x * 20f) / 20f, Mathf.Round(p.y * 20f) / 20f);
            }
            points[dragging] = (p, points[dragging].value);
            Moved?.Invoke(dragging, p);
            Paint(true);
        }

        void Up(PointerUpEvent e) {
            if (dragging >= 0) {
                dragging = -1;
                this.ReleasePointer(e.pointerId);
                bounds = Bounds(points);
                Paint(true);
            }
        }

        void Paint(bool force) {
            var b = dragging >= 0 ? dragBounds : bounds;
            string next = layout.width + "|" + layout.height + "|" + b + "|" + Selected + "|" + string.Join(";", points);
            if (!force && next == key) {
                return;
            }
            key = next;
            layer.Clear();
            if (float.IsNaN(layout.width) || layout.width <= 0f) {
                return;
            }
            var area = Area;
            float step = GridStep(Mathf.Max(b.width, b.height));
            for (float x = Mathf.Ceil(b.xMin / step) * step; x <= b.xMax; x += step) {
                layer.Add(Box(ToScreen(new Vector2(x, 0f)).x, area.y, 1f, area.height, Mathf.Abs(x) < step * 0.01f ? AxisColor : GridColor));
            }
            for (float y = Mathf.Ceil(b.yMin / step) * step; y <= b.yMax; y += step) {
                layer.Add(Box(area.x, ToScreen(new Vector2(0f, y)).y, area.width, 1f, Mathf.Abs(y) < step * 0.01f ? AxisColor : GridColor));
            }
            for (int i = 0; i < points.Count; i++) {
                var s = ToScreen(points[i].position);
                layer.Add(Box(s.x - PointSize / 2f, s.y - PointSize / 2f, PointSize, PointSize, i == Selected ? SelectedColor : PointColor));
                var value = new Label(points[i].value.ToString("0.###", CultureInfo.InvariantCulture)) { pickingMode = PickingMode.Ignore };
                value.style.position = Position.Absolute;
                value.style.left = s.x + PointSize / 2f + 2f;
                value.style.top = s.y - 8f;
                value.style.fontSize = 10f;
                value.style.color = ValueColor;
                layer.Add(value);
            }
        }

        static VisualElement Box(float x, float y, float w, float h, Color color) => new VisualElement {
            pickingMode = PickingMode.Ignore,
            style = { position = Position.Absolute, left = x, top = y, width = w, height = h, backgroundColor = color },
        };

        static Rect Bounds(List<(Vector2 position, float value)> points) {
            var min = Vector2.zero;
            var max = Vector2.one;
            foreach (var (p, _) in points) {
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            var size = max - min;
            float pad = Mathf.Max(size.x, size.y) * 0.1f;
            return Rect.MinMaxRect(min.x - pad, min.y - pad, max.x + pad, max.y + pad);
        }

        static float GridStep(float span) {
            float step = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(span)));
            if (span / step < 4f) {
                step /= 2f;
            }

            return step / 2f;
        }
    }
}
#endif
