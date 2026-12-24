using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    internal class VAPListRow {
        internal VisualElement Root = new VisualElement();
        internal int Index = -1;
        internal bool Editable = true;
    }

    internal class VAPList {
        const float RowPadding = 3f;
        const float HandleWidth = 15f;

        readonly SerializedObject serializedObject;
        readonly string array;
        readonly Func<VAPListRow> make;
        readonly Action<VAPListRow, SerializedProperty, bool> bind;
        readonly Action changed;
        readonly Action<SerializedProperty> fill;
        readonly ListView view;
        readonly List<int> items = new List<int>();
        readonly List<VAPListRow> rows = new List<VAPListRow>();
        readonly Button add;
        readonly VisualElement footer;
        readonly bool canAdd;
        bool editable = true, deletable = true;
        int fixedCount;
        Label empty;

        internal Func<int, SerializedProperty, bool> Changed { get; set; }

        internal Action<int> Revert { get; set; }

        internal VisualElement Root { get; } = new VisualElement();
        internal Action Moved { get; set; }
        internal Action<int> Deleted { get; set; }
        internal Action AfterRevert { get; set; }
        internal Func<bool> CanDelete { get; set; }
        internal Func<int, bool> CanDeleteAt { get; set; }
        internal Action<Button> Picker { get; set; }
        internal int Pinned { get; set; }
        internal bool Reorderable {
            set => view.reorderable = value;
        }
        internal Action<DropdownMenu, int> ExtraMenu { get; set; }

        internal void Header(VisualElement header) {
            header.style.paddingLeft = 1f + HandleWidth + RowPadding;
            header.style.paddingRight = 1f + RowPadding;
            Root.Insert(0, header);
        }

        internal static ListView View(System.Collections.IList items, Func<VisualElement> make, Action<VisualElement, int> bind) => new ListView(items) {
            makeItem = () => {
                var root = make();
                root.style.paddingLeft = root.style.paddingRight = RowPadding;
                root.Query(className: BaseField<string>.ussClassName).ForEach(field => field.style.marginTop = field.style.marginBottom = 0f);
                return root;
            },
            bindItem = (element, index) => {
                for (var parent = element.parent; parent != null && !(parent is ListView); parent = parent.parent) {
                    parent.style.paddingLeft = parent.style.paddingRight = 0f;
                    parent.style.marginLeft = 0f;
                }
                bind(element, index);
            },
            reorderable = true,
            reorderMode = ListViewReorderMode.Animated,
            selectionType = SelectionType.None,
            showBorder = true,
            virtualizationMethod = CollectionVirtualizationMethod.DynamicHeight,
        };

        internal static Button AddButton(Action click) => VAPUI.MiniButton("+", click, 28f);

        internal static VisualElement FooterRow(Button add) {
            var footer = VAPUI.Row(VAPUI.Grow(new VisualElement()), add);
            footer.style.minHeight = VAPUI.Line;
            return footer;
        }

        internal VAPList(SerializedObject serializedObject, string array, Func<VAPListRow> make, Action<VAPListRow, SerializedProperty, bool> bind,
            Action<SerializedProperty> fill, Action changed, bool canAdd = true) {
            this.serializedObject = serializedObject;
            this.array = array;
            this.make = make;
            this.bind = bind;
            this.changed = changed;
            this.fill = fill;
            view = View(items, MakeItem, BindItem);
            view.selectedIndicesChanged += _ => Stripes();
            view.itemIndexChanged += (from, to) => {
                if (from < Pinned || to < Pinned) {
                    Sync(true);
                    return;
                }
                VAPEditorGUI.Store(serializedObject, array, property => property.MoveArrayElement(from, to));
                Moved?.Invoke();
                Sync(true);
                changed?.Invoke();
            };
            view.RegisterCallback<PointerDownEvent>(pointerDown => {
                if (view.reorderable && view.enabledInHierarchy) {
                    return;
                }
                if (pointerDown.target is VisualElement element && element.GetFirstOfType<Button>() is Button button && button.enabledInHierarchy) {
                    return;
                }
                pointerDown.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
            Root.Add(view);
            add = AddButton(() => {
                if (Picker != null) {
                    Picker(add);
                    return;
                }
                var list = VAPEditorGUI.Fresh(serializedObject, array);
                list.arraySize++;
                fill?.Invoke(list.GetArrayElementAtIndex(list.arraySize - 1));
                serializedObject.ApplyModifiedProperties();
                changed?.Invoke();
            });
            footer = FooterRow(add);
            this.canAdd = canAdd;
            Root.Add(footer);
            UpdateFooter();
        }

        internal void Append<T>(IEnumerable<T> values, Action<SerializedProperty, T> set) {
            var list = VAPEditorGUI.Fresh(serializedObject, array);
            foreach (var value in values) {
                list.arraySize++;
                var element = list.GetArrayElementAtIndex(list.arraySize - 1);
                fill?.Invoke(element);
                set(element, value);
            }
            serializedObject.ApplyModifiedProperties();
            changed?.Invoke();
        }

        internal void Empty(string text) {
            empty = new Label(text) { style = { minHeight = VAPUI.Line + 4f, paddingLeft = HandleWidth + RowPadding + 2f, paddingRight = RowPadding, unityTextAlign = TextAnchor.MiddleLeft, whiteSpace = WhiteSpace.Normal } };
            empty.AddToClassList(BaseVerticalCollectionView.borderUssClassName);
            Root.Insert(Root.IndexOf(view), empty);
            Sync(false);
        }

        internal void AddHint() {
            footer.Insert(0, VAPUI.FooterHint());
        }

        internal void AddFixed(VisualElement content) {
            var row = new VisualElement { style = { paddingLeft = HandleWidth + RowPadding, paddingRight = RowPadding, paddingTop = 1f, paddingBottom = 1f } };
            if (fixedCount % 2 == 1) {
                row.style.backgroundColor = VAPUI.Stripe;
            }
            row.Add(content);
            Root.Insert(Root.IndexOf(view), row);
            fixedCount++;
        }

        internal void FillBox(VAPBox box) {
            FillBox(box, view, Root, footer);
            UpdateFooter();
        }

        internal static void FillBox(VAPBox box, ListView view, VisualElement content, VisualElement footer) {
            view.showBorder = false;
            VAPUI.Padding(box.Body.style, 0f);
            box.Body.Add(content);
            footer.Insert(0, VAPUI.FooterHint());
            box.Footer().Add(VAPUI.Grow(footer));
        }

        internal void FooterButtons(VisualElement buttons) {
            buttons.style.marginRight = 4f;
            footer.Insert(footer.IndexOf(add), buttons);
            UpdateFooter();
        }

        void UpdateFooter() {
            VAPUI.SetVisible(add, canAdd);
            add.SetEnabled(editable);
            VAPUI.SetVisible(footer, canAdd || footer.childCount > 2);
        }

        internal void Delete(int index) {
            var list = VAPEditorGUI.Fresh(serializedObject, array);
            if (list == null || index < 0 || index >= list.arraySize) {
                return;
            }
            Deleted?.Invoke(index);
            list.DeleteArrayElementAtIndex(index);
            serializedObject.ApplyModifiedProperties();
            ExpressionsOverrides.ClearUnchanged(serializedObject.targetObject, array);
            serializedObject.Update();
            view.ClearSelection();
            changed?.Invoke();
        }

        VisualElement MakeItem() {
            var row = make();
            row.Root.userData = row;
            rows.Add(row);
            VAPUI.ContextMenu(row.Root, menu => {
                var list = VAPEditorGUI.Fresh(serializedObject, array);
                if (list == null || row.Index < 0 || row.Index >= list.arraySize) {
                    return;
                }
                int index = row.Index;
                if (Changed != null) {
                    if (Revert != null && Changed(index, list.GetArrayElementAtIndex(index))) {
                        menu.AppendAction("Revert", _ => Revert(index), editable ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);
                    }
                } else {
                    VAPUI.ApplyRevertItems(menu, new[] { list.GetArrayElementAtIndex(index) }, AfterRevert, index < VAPEditorGUI.SourceArraySize(list));
                }
                ExtraMenu?.Invoke(menu, index);
                bool can = deletable && (CanDelete == null || CanDelete()) && (CanDeleteAt == null || CanDeleteAt(index));
                menu.AppendAction("Delete", _ => Delete(index), can ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);
            }, false);
            return row.Root;
        }

        void BindItem(VisualElement element, int index) {
            var row = (VAPListRow)element.userData;
            row.Index = index;
            Update(row);
            Stripe(row);
        }

        void Stripe(VAPListRow row) {
            var item = row.Root;
            while (item != null && !item.ClassListContains(BaseVerticalCollectionView.itemUssClassName)) {
                item = item.parent;
            }
            if (item == null) {
                return;
            }
            bool selected = view.selectedIndices.Contains(row.Index);
            if (selected) {
                item.style.backgroundColor = StyleKeyword.Null;
            } else if ((row.Index + fixedCount) % 2 == 1) {
                item.style.backgroundColor = VAPUI.Stripe;
            } else {
                item.style.backgroundColor = Color.clear;
            }
        }

        void Stripes() {
            foreach (var row in rows) {
                if (row.Root.panel != null) {
                    Stripe(row);
                }
            }
        }

        void Update(VAPListRow row) {
            var list = serializedObject.FindProperty(array);
            if (list == null || row.Index < 0 || row.Index >= list.arraySize) {
                return;
            }
            var element = list.GetArrayElementAtIndex(row.Index);
            bool added;
            bool changed;
            if (Changed != null) {
                added = false;
                changed = Changed(row.Index, element);
            } else {
                added = row.Index >= VAPEditorGUI.SourceArraySize(list);
                changed = added || element.prefabOverride;
            }
            VAPUI.SetBar(row.Root, changed);
            row.Editable = editable;
            bind(row, element, added);
        }

        internal void Sync(bool force) {
            var list = serializedObject.FindProperty(array);
            VAPUI.SetVisible(view, list != null && list.arraySize > 0);
            if (empty != null) {
                VAPUI.SetVisible(empty, list == null || list.arraySize == 0);
            }
            if (list == null || !force && items.Count == list.arraySize) {
                return;
            }
            items.Clear();
            items.AddRange(Enumerable.Range(0, list.arraySize));
            view.Rebuild();
        }

        internal void Refresh(bool canAdd, bool canDelete = true) {
            bool editChanged = canAdd != editable;
            editable = canAdd;
            deletable = canDelete;
            UpdateFooter();
            Sync(editChanged);
            foreach (var row in rows) {
                if (row.Root.panel != null) {
                    Update(row);
                }
            }
        }
    }
}
