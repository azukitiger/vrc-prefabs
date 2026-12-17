using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    internal sealed class BlinkTreeGraph : VisualElement {
        const float NodeWidth = 178f;
        const float EditNodeWidth = 210f;
        const float FieldHeight = 20f;
        const float TitleHeight = 18f;
        const float SubtitleHeight = 15f;
        const float RowHeight = 15f;
        const float PaddingTop = 3f;
        const float PaddingBottom = 5f;
        const float ColumnGap = 76f;
        const float RowGap = 12f;
        const float CanvasPadding = 24f;
        const float ArrowLength = 7f;
        const float ArrowHalfWidth = 4f;
        const float GridStep = 10f;
        const int GridMajorEvery = 10;
        const float MinimumZoom = 0.2f;
        const float MaximumZoom = 2f;
        const float DragThreshold = 4f;
        const float PortRadius = 3f;

        internal sealed class GraphBox {
            internal string Key;
            internal int Tree = -1;
            internal int Side = -1;
            internal int ParentTree = -1;
            internal int ParentChild = -1;
            internal string Title;
            internal string Subtitle;
            internal List<string> Rows = new List<string>();
            internal List<Func<VisualElement>> Fields = new List<Func<VisualElement>>();
            internal Func<VisualElement> TitleField;
            internal List<Func<VisualElement>> RowFields = new List<Func<VisualElement>>();
            internal List<GraphBox> Kids = new List<GraphBox>();
            internal List<int> KidRows = new List<int>();
            internal Color Color;
            internal bool Changed;
            internal Rect Rect;
            internal float Block;
            internal VisualElement Element;

            internal bool Editing;

            bool UsesFields => Editing && Fields.Count > 0;

            bool UsesRowFields => Editing && RowFields.Count == Rows.Count && RowFields.Count > 0;

            float Top => PaddingTop + TitleHeight + Header;

            float Header {
                get {
                    if (UsesFields) {
                        return Fields.Count * FieldHeight;
                    }
                    return string.IsNullOrEmpty(Subtitle) ? 0f : SubtitleHeight;
                }
            }

            float Row => UsesRowFields ? FieldHeight : RowHeight;

            internal float Height => Top + Rows.Count * Row + PaddingBottom;

            internal float RowCenter(int row) => Rect.y + Top + (row + 0.5f) * Row;

            internal void Fill(VisualElement element) {
                if (UsesFields) {
                    foreach (var field in Fields) {
                        element.Add(Sized(field()));
                    }
                } else if (!string.IsNullOrEmpty(Subtitle)) {
                    element.Add(new Label(Subtitle) { pickingMode = PickingMode.Ignore, style = { height = SubtitleHeight, fontSize = 10f, color = BoxText, opacity = 0.75f, overflow = Overflow.Hidden, textOverflow = TextOverflow.Ellipsis, whiteSpace = WhiteSpace.NoWrap, unityTextAlign = TextAnchor.MiddleLeft } });
                }
                for (int index = 0; index < Rows.Count; index++) {
                    if (UsesRowFields) {
                        element.Add(Sized(RowFields[index]()));
                    } else {
                        element.Add(new Label(Rows[index]) { pickingMode = PickingMode.Ignore, style = { height = RowHeight, fontSize = 10f, color = BoxText, overflow = Overflow.Hidden, textOverflow = TextOverflow.Ellipsis, whiteSpace = WhiteSpace.NoWrap, unityTextAlign = TextAnchor.MiddleRight } });
                    }
                }
            }

            static VisualElement Sized(VisualElement field) {
                var holder = new VisualElement { style = { height = FieldHeight, flexDirection = FlexDirection.Row, alignItems = Align.Center } };
                holder.AddToClassList(FieldClass);
                field.style.flexGrow = 1f;
                field.style.marginTop = field.style.marginBottom = 0f;
                holder.Add(field);
                return holder;
            }
        }

        internal const string FieldClass = "vap-graph-field";

        static Color Ground => VAPUI.SkinColor(new Color(0.16f, 0.16f, 0.16f), new Color(0.62f, 0.62f, 0.62f));
        static Color GridMinor => VAPUI.SkinColor(new Color(0f, 0f, 0f, 0.18f), new Color(0f, 0f, 0f, 0.08f));
        static Color GridMajor => VAPUI.SkinColor(new Color(0f, 0f, 0f, 0.32f), new Color(0f, 0f, 0f, 0.18f));
        static readonly Color SelectedOutline = new Color(0.27f, 0.6f, 1f);
        static readonly Color DropOutline = new Color(0.35f, 0.9f, 0.45f);
        static Color BoxText => VAPUI.SkinColor(new Color(0.9f, 0.9f, 0.9f), new Color(0.08f, 0.08f, 0.08f));
        internal static readonly Color OneDimensionColor = new Color(0.25f, 0.45f, 0.75f);
        internal static readonly Color TwoDimensionColor = new Color(0.55f, 0.35f, 0.75f);
        internal static readonly Color DirectColor = new Color(0.75f, 0.45f, 0.2f);
        internal static readonly Color BlinkColor = new Color(0.45f, 0.45f, 0.45f);
        internal static readonly Color OutputColor = new Color(0.3f, 0.55f, 0.35f);
        internal static readonly Color EaseColor = new Color(0.78f, 0.35f, 0.6f);
        internal static readonly Color AddedColor = new Color(0.78f, 0.66f, 0.2f);

        readonly VisualElement content;
        readonly VisualElement wires;
        readonly List<GraphBox> roots = new List<GraphBox>();
        readonly List<GraphBox> all = new List<GraphBox>();
        Vector2 canvasSize;
        Vector2 pan;
        float zoom = 1f;
        bool framed;
        bool panning;
        Vector2 panOrigin;
        GraphBox pressed;
        Vector2 pressPosition;
        bool dragging;
        Vector2 dragPoint;
        GraphBox dropTarget;
        int dropIndex = -1;
        readonly VisualElement marker;
        string selected;

        internal Action<string> Picked;
        internal Action<string> Opened;
        internal Action<GraphBox, DropdownMenu> Populate;
        internal Action<int, int, int> Reordered;
        internal Action<int, int, int> Reparented;
        internal Action<int, int, int> Rooted;
        internal Func<bool> Editable;
        internal Action<GraphBox> Deleted;
        internal bool ReadOnly;

        internal BlinkTreeGraph() {
            style.flexGrow = 1f;
            style.overflow = Overflow.Hidden;
            style.backgroundColor = Ground;
            focusable = true;
            generateVisualContent += PaintGrid;
            content = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, left = 0f, top = 0f, transformOrigin = new TransformOrigin(0f, 0f) } };
            wires = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, left = 0f, top = 0f } };
            wires.generateVisualContent += PaintWires;
            content.Add(wires);
            marker = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, height = 3f, backgroundColor = SelectedOutline, borderTopLeftRadius = 1.5f, borderTopRightRadius = 1.5f, borderBottomLeftRadius = 1.5f, borderBottomRightRadius = 1.5f, display = DisplayStyle.None } };
            Add(content);
            RegisterCallback<WheelEvent>(OnWheel);
            RegisterCallback<PointerDownEvent>(OnPointerDown);
            RegisterCallback<PointerDownEvent>(SelectFromField, TrickleDown.TrickleDown);
            RegisterCallback<PointerMoveEvent>(OnPointerMove);
            RegisterCallback<PointerUpEvent>(OnPointerUp);
            RegisterCallback<KeyDownEvent>(OnKeyDown);
            RegisterCallback<GeometryChangedEvent>(_ => {
                if (!framed || ReadOnly) {
                    Frame();
                }
                MarkDirtyRepaint();
            });
            this.AddManipulator(new ContextualMenuManipulator(OnContextMenu));
        }

        internal string Selected => selected;

        internal void Select(string key) {
            selected = key;
            foreach (var box in all) {
                Outline(box);
            }
        }

        internal void Show(IEnumerable<GraphBox> boxes) {
            foreach (var box in all) {
                box.Element?.RemoveFromHierarchy();
            }
            roots.Clear();
            all.Clear();
            roots.AddRange(boxes);
            float top = CanvasPadding;
            float right = 0f;
            foreach (var box in Every(roots)) {
                box.Editing = !ReadOnly;
            }
            foreach (var root in roots) {
                Measure(root);
                right = Mathf.Max(right, Place(root, CanvasPadding, top));
                top += root.Block + RowGap * 3f;
            }
            canvasSize = new Vector2(right + CanvasPadding, top + CanvasPadding);
            wires.style.width = canvasSize.x;
            wires.style.height = canvasSize.y;
            foreach (var root in roots) {
                Collect(root);
            }
            foreach (var box in all) {
                box.Element = MakeBox(box);
                content.Add(box.Element);
            }
            content.Add(marker);
            wires.MarkDirtyRepaint();
            if (!framed && contentRect.width > 1f) {
                Frame();
            }
        }

        void Collect(GraphBox box) {
            all.Add(box);
            foreach (var kid in box.Kids) {
                Collect(kid);
            }
        }

        static IEnumerable<GraphBox> Every(IEnumerable<GraphBox> boxes) => boxes.SelectMany(box => new[] { box }.Concat(Every(box.Kids)));

        float Width => ReadOnly ? NodeWidth : EditNodeWidth;

        static float Stack(List<GraphBox> boxes) => boxes.Count == 0 ? 0f : boxes.Sum(box => box.Block) + (boxes.Count - 1) * RowGap;

        static void Measure(GraphBox box) {
            foreach (var kid in box.Kids) {
                Measure(kid);
            }
            box.Block = Mathf.Max(box.Height, Stack(box.Kids));
        }

        float Place(GraphBox box, float x, float top) {
            box.Rect = new Rect(x, top + (box.Block - box.Height) * 0.5f, Width, box.Height);
            float right = box.Rect.xMax;
            float y = top + (box.Block - Stack(box.Kids)) * 0.5f;
            foreach (var kid in box.Kids) {
                right = Mathf.Max(right, Place(kid, x + Width + ColumnGap, y));
                y += kid.Block + RowGap;
            }
            return right;
        }

        VisualElement MakeBox(GraphBox box) {
            var element = new VisualElement { userData = box };
            element.style.position = Position.Absolute;
            element.style.left = box.Rect.x;
            element.style.top = box.Rect.y;
            element.style.width = box.Rect.width;
            element.style.height = box.Rect.height;
            element.style.backgroundColor = Color.Lerp(Ground, box.Color, 0.55f);
            element.style.borderTopLeftRadius = element.style.borderTopRightRadius = element.style.borderBottomLeftRadius = element.style.borderBottomRightRadius = 4f;
            element.style.borderTopWidth = element.style.borderBottomWidth = element.style.borderLeftWidth = element.style.borderRightWidth = 1f;
            element.style.paddingTop = PaddingTop;
            element.style.paddingLeft = 6f;
            element.style.paddingRight = 10f;
            element.tooltip = box.Title;
            var title = new Label(box.Title) { pickingMode = PickingMode.Ignore, style = { height = TitleHeight, unityFontStyleAndWeight = FontStyle.Bold, color = BoxText, overflow = Overflow.Hidden, textOverflow = TextOverflow.Ellipsis, whiteSpace = WhiteSpace.NoWrap, unityTextAlign = TextAnchor.MiddleLeft } };
            if (box.Editing && box.TitleField != null) {
                title.style.flexGrow = 1f;
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, height = TitleHeight } };
                row.Add(title);
                var holder = new VisualElement { style = { flexShrink = 0f } };
                holder.AddToClassList(FieldClass);
                holder.Add(box.TitleField());
                row.Add(holder);
                element.Add(row);
            } else {
                element.Add(title);
            }
            box.Fill(element);
            VAPUI.ToggleOverrideBar(element, "vap-bar", box.Changed, 0f);
            Outline(box, element);
            return element;
        }

        void Outline(GraphBox box, VisualElement element = null) {
            element = element ?? box.Element;
            if (element == null) {
                return;
            }
            var color = Color.Lerp(Ground, box.Color, 0.9f);
            float width = 1f;
            if (box == dropTarget) {
                (color, width) = (DropOutline, 3f);
            } else if (box.Key == selected) {
                (color, width) = (SelectedOutline, 2f);
            }
            element.style.borderTopColor = element.style.borderBottomColor = element.style.borderLeftColor = element.style.borderRightColor = color;
            element.style.borderTopWidth = element.style.borderBottomWidth = element.style.borderLeftWidth = element.style.borderRightWidth = width;
        }

        void PaintGrid(MeshGenerationContext context) {
            var rect = contentRect;
            if (rect.width < 4f || rect.height < 4f) {
                return;
            }
            var painter = context.painter2D;
            painter.lineWidth = 1f;
            for (int pass = 0; pass < 2; pass++) {
                bool major = pass == 1;
                float step = (major ? GridStep * GridMajorEvery : GridStep) * zoom;
                if (step < 4f) {
                    continue;
                }
                painter.strokeColor = major ? GridMajor : GridMinor;
                painter.BeginPath();
                for (float x = Offset(pan.x, step); x <= rect.width; x += step) {
                    painter.MoveTo(new Vector2(x, 0f));
                    painter.LineTo(new Vector2(x, rect.height));
                }
                for (float y = Offset(pan.y, step); y <= rect.height; y += step) {
                    painter.MoveTo(new Vector2(0f, y));
                    painter.LineTo(new Vector2(rect.width, y));
                }
                painter.Stroke();
            }
        }

        static float Offset(float start, float step) => start - Mathf.Ceil(start / step) * step;

        void PaintWires(MeshGenerationContext context) {
            var painter = context.painter2D;
            foreach (var box in all) {
                for (int index = 0; index < box.Kids.Count; index++) {
                    var kid = box.Kids[index];
                    int row = box.KidRows[index];
                    bool moving = dragging && kid == pressed;
                    float start = row >= 0 ? box.RowCenter(row) : box.Rect.y + PaddingTop + TitleHeight * 0.5f;
                    var from = moving ? dragPoint : new Vector2(box.Rect.xMax, start);
                    var to = new Vector2(kid.Rect.xMin, kid.Rect.y + PaddingTop + TitleHeight * 0.5f);
                    var tip = new Vector2(to.x - ArrowLength, to.y);
                    float reach = moving ? Mathf.Max(40f, Mathf.Abs(tip.x - from.x) * 0.5f) : Mathf.Max(1f, (tip.x - from.x) * 0.5f);
                    var color = Color.Lerp(Ground, kid.Color, 0.95f);
                    if (moving) {
                        color = dropTarget != null ? DropOutline : SelectedOutline;
                    }
                    painter.lineWidth = 2.5f;
                    painter.strokeColor = color;
                    painter.BeginPath();
                    painter.MoveTo(from);
                    painter.BezierCurveTo(new Vector2(from.x + reach, from.y), new Vector2(tip.x - reach, tip.y), tip);
                    painter.Stroke();
                    painter.fillColor = color;
                    painter.BeginPath();
                    painter.MoveTo(to);
                    painter.LineTo(new Vector2(tip.x, tip.y - ArrowHalfWidth));
                    painter.LineTo(new Vector2(tip.x, tip.y + ArrowHalfWidth));
                    painter.ClosePath();
                    painter.Fill();
                    painter.BeginPath();
                    painter.Arc(from, PortRadius, Angle.Degrees(0f), Angle.Degrees(360f));
                    painter.Fill();
                }
            }
        }

        void ApplyView() {
            content.transform.position = new Vector3(pan.x, pan.y, 0f);
            content.transform.scale = new Vector3(zoom, zoom, 1f);
            MarkDirtyRepaint();
        }

        internal void Frame() {
            var rect = contentRect;
            if (rect.width < 1f || canvasSize.x < 1f) {
                return;
            }
            zoom = Mathf.Min(rect.width / canvasSize.x, rect.height / canvasSize.y, 1f);
            pan = new Vector2((rect.width - canvasSize.x * zoom) * 0.5f, (rect.height - canvasSize.y * zoom) * 0.5f);
            ApplyView();
        }

        internal void FitUntilMoved() {
            framed = false;
            Frame();
        }

        internal void FrameBox(string key) {
            var box = all.FirstOrDefault(candidate => candidate.Key == key);
            var rect = contentRect;
            if (box == null || rect.width < 1f) {
                return;
            }
            pan = rect.center - box.Rect.center * zoom;
            framed = true;
            ApplyView();
        }

        GraphBox BoxAt(Vector2 local) {
            var point = (local - pan) / zoom;
            return all.LastOrDefault(box => box.Rect.Contains(point));
        }

        GraphBox Parent(GraphBox box) => all.FirstOrDefault(candidate => candidate.Kids.Contains(box));

        void OnWheel(WheelEvent wheelEvent) {
            if (ReadOnly) {
                return;
            }
            if (wheelEvent.shiftKey) {
                pan -= (Vector2)wheelEvent.delta * 18f;
            } else {
                float target = Mathf.Clamp(zoom * Mathf.Exp(-wheelEvent.delta.y * 0.05f), Mathf.Min(MinimumZoom, zoom), MaximumZoom);
                var local = this.WorldToLocal(wheelEvent.mousePosition);
                pan = local - (local - pan) * (target / zoom);
                zoom = target;
            }
            framed = true;
            ApplyView();
            wheelEvent.StopPropagation();
        }

        bool InField(IEventHandler target) {
            for (var element = target as VisualElement; element != null && element != this; element = element.parent) {
                if (element.ClassListContains(FieldClass)) {
                    return true;
                }
            }
            return false;
        }

        void SelectFromField(PointerDownEvent pointerEvent) {
            if (ReadOnly || !InField(pointerEvent.target)) {
                return;
            }
            var owner = BoxAt((Vector2)pointerEvent.localPosition);
            if (owner != null && owner.Key != selected) {
                Select(owner.Key);
                Picked?.Invoke(owner.Key);
            }
        }

        void OnPointerDown(PointerDownEvent pointerEvent) {
            if (InField(pointerEvent.target)) {
                return;
            }
            Focus();
            var local = (Vector2)pointerEvent.localPosition;
            if (ReadOnly) {
                var picked = BoxAt(local);
                if (pointerEvent.button == 0 && picked != null && pointerEvent.clickCount == 2) {
                    Opened?.Invoke(picked.Key);
                    pointerEvent.StopPropagation();
                }
                return;
            }
            if (pointerEvent.button == 2 || (pointerEvent.button == 0 && pointerEvent.altKey)) {
                StartPan(local, pointerEvent.pointerId);
                pointerEvent.StopPropagation();
                return;
            }
            if (pointerEvent.button != 0) {
                return;
            }
            var box = BoxAt(local);
            if (box == null) {
                StartPan(local, pointerEvent.pointerId);
                return;
            }
            if (pointerEvent.clickCount == 2) {
                Opened?.Invoke(box.Key);
                return;
            }
            Select(box.Key);
            Picked?.Invoke(box.Key);
            pressed = box;
            pressPosition = local;
            dragging = false;
            this.CapturePointer(pointerEvent.pointerId);
        }

        void OnPointerMove(PointerMoveEvent pointerEvent) {
            var local = (Vector2)pointerEvent.localPosition;
            if (panning) {
                framed = true;
                pan = local - panOrigin;
                ApplyView();
                return;
            }
            if (ReadOnly || pressed == null || pressed.ParentTree < 0 || (Editable != null && !Editable())) {
                return;
            }
            if (!dragging && Vector2.Distance(local, pressPosition) < DragThreshold) {
                return;
            }
            if (!dragging) {
                dragging = true;
                pressed.Element.style.opacity = 0.6f;
            }
            dragPoint = (local - pan) / zoom;
            UpdateDrop(dragPoint);
            wires.MarkDirtyRepaint();
        }

        void UpdateDrop(Vector2 point) {
            var moving = new HashSet<GraphBox>(Every(new[] { pressed }));
            var parent = Parent(pressed);
            var target = all.LastOrDefault(box => (box.Tree >= 0 || (box.Side >= 0 && box.Kids.Count == 0)) && !moving.Contains(box) && box.Rect.Contains(point));
            var previous = dropTarget;
            dropTarget = target != null && target != parent ? target : null;
            if (previous != dropTarget) {
                if (previous != null) {
                    Outline(previous);
                }
                if (dropTarget != null) {
                    Outline(dropTarget);
                }
            }
            dropIndex = -1;
            marker.style.display = DisplayStyle.None;
            if (dropTarget != null || parent == null) {
                return;
            }
            var others = parent.Kids.Where(kid => kid != pressed).ToList();
            float center = dragPoint.y;
            int to = others.Count(kid => kid.Rect.center.y < center);
            if (to == parent.Kids.IndexOf(pressed)) {
                return;
            }
            dropIndex = to;
            float y = to < others.Count ? others[to].Rect.yMin - RowGap * 0.5f : others[others.Count - 1].Rect.yMax + RowGap * 0.5f;
            marker.style.left = pressed.Rect.x;
            marker.style.top = y - 1.5f;
            marker.style.width = pressed.Rect.width;
            marker.style.display = DisplayStyle.Flex;
            marker.BringToFront();
        }

        void OnPointerUp(PointerUpEvent pointerEvent) {
            if (this.HasPointerCapture(pointerEvent.pointerId)) {
                this.ReleasePointer(pointerEvent.pointerId);
            }
            panning = false;
            var box = pressed;
            pressed = null;
            if (box == null || !dragging) {
                return;
            }
            dragging = false;
            box.Element.style.opacity = 1f;
            wires.MarkDirtyRepaint();
            marker.style.display = DisplayStyle.None;
            int index = dropIndex;
            var target = TakeDrop();
            if (target != null) {
                if (target.Side >= 0) {
                    Rooted?.Invoke(box.ParentTree, box.ParentChild, target.Side);
                } else {
                    Reparented?.Invoke(box.ParentTree, box.ParentChild, target.Tree);
                }
                return;
            }
            var parent = Parent(box);
            if (parent != null && index >= 0) {
                Reordered?.Invoke(box.ParentTree, box.ParentChild, parent.Kids[index].ParentChild);
            }
        }

        void StartPan(Vector2 local, int pointerId) {
            panning = true;
            panOrigin = local - pan;
            this.CapturePointer(pointerId);
        }

        GraphBox TakeDrop() {
            var target = dropTarget;
            dropTarget = null;
            dropIndex = -1;
            if (target != null) {
                Outline(target);
            }
            return target;
        }

        void CancelDrag() {
            if (pressed != null) {
                pressed.Element.style.opacity = 1f;
            }
            dragging = false;
            pressed = null;
            TakeDrop();
            marker.style.display = DisplayStyle.None;
            wires.MarkDirtyRepaint();
        }

        void OnKeyDown(KeyDownEvent keyEvent) {
            if (ReadOnly || InField(keyEvent.target)) {
                return;
            }
            if (keyEvent.keyCode == KeyCode.Escape && dragging) {
                CancelDrag();
                keyEvent.StopPropagation();
                return;
            }
            if ((keyEvent.keyCode == KeyCode.Delete || keyEvent.keyCode == KeyCode.Backspace) && selected != null) {
                var box = all.FirstOrDefault(candidate => candidate.Key == selected);
                if (box != null) {
                    Deleted?.Invoke(box);
                }
                keyEvent.StopPropagation();
            } else if (keyEvent.keyCode == KeyCode.F) {
                if (selected != null) {
                    FrameBox(selected);
                } else {
                    Frame();
                }
                keyEvent.StopPropagation();
            } else if (keyEvent.keyCode == KeyCode.A) {
                Frame();
                keyEvent.StopPropagation();
            }
        }

        void OnContextMenu(ContextualMenuPopulateEvent menuEvent) {
            if (ReadOnly || InField(menuEvent.target)) {
                return;
            }
            menuEvent.menu.ClearItems();
            var box = BoxAt(this.WorldToLocal(menuEvent.mousePosition));
            if (box != null) {
                Select(box.Key);
                Picked?.Invoke(box.Key);
            }
            Populate?.Invoke(box, menuEvent.menu);
            menuEvent.StopPropagation();
        }
    }
}
