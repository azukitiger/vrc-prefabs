#if UNITY_EDITOR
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
        Action<int> selectionChanged;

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
        internal int Selected => view.selectedIndex;

        internal Action<int> SelectionChanged {
            get => selectionChanged;
            set {
                selectionChanged = value;
                view.selectionType = value != null ? SelectionType.Single : SelectionType.None;
            }
        }

        internal void Select(int index) {
            if (view.selectedIndex == index) {
                return;
            }
            if (index < 0) {
                view.ClearSelection();
            } else {
                view.SetSelectionWithoutNotify(new[] { index });
            }
            Stripes();
        }

        internal void Header(VisualElement header) {
            header.style.paddingLeft = 20f;
            Root.Insert(0, header);
        }

        internal VAPList(SerializedObject serializedObject, string array, Func<VAPListRow> make, Action<VAPListRow, SerializedProperty, bool> bind,
            Action<SerializedProperty> fill, Action changed, bool canAdd = true) {
            this.serializedObject = serializedObject;
            this.array = array;
            this.make = make;
            this.bind = bind;
            this.changed = changed;
            this.fill = fill;
            view = new ListView(items) {
                makeItem = MakeItem,
                bindItem = BindItem,
                reorderable = true,
                reorderMode = ListViewReorderMode.Animated,
                selectionType = SelectionType.None,
                showBorder = true,
                virtualizationMethod = CollectionVirtualizationMethod.DynamicHeight,
            };
            view.selectedIndicesChanged += _ => {
                Stripes();
                selectionChanged?.Invoke(view.selectedIndex);
            };
            view.itemIndexChanged += (from, to) => {
                if (from < Pinned || to < Pinned) {
                    Sync(true);
                    return;
                }
                serializedObject.Update();
                serializedObject.FindProperty(array).MoveArrayElement(from, to);
                serializedObject.ApplyModifiedProperties();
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
            add = VAPUI.MiniButton("+", () => {
                if (Picker != null) {
                    Picker(add);
                    return;
                }
                serializedObject.Update();
                var list = serializedObject.FindProperty(array);
                list.arraySize++;
                fill?.Invoke(list.GetArrayElementAtIndex(list.arraySize - 1));
                serializedObject.ApplyModifiedProperties();
                changed?.Invoke();
            }, 28f);
            footer = VAPUI.Row(VAPUI.Grow(new VisualElement()), add);
            footer.style.marginTop = 2f;
            footer.style.minHeight = VAPUI.Line;
            this.canAdd = canAdd;
            Root.Add(footer);
            UpdateFooter();
        }

        internal void Append<T>(IEnumerable<T> values, Action<SerializedProperty, T> set) {
            serializedObject.Update();
            var list = serializedObject.FindProperty(array);
            foreach (var value in values) {
                list.arraySize++;
                var element = list.GetArrayElementAtIndex(list.arraySize - 1);
                fill?.Invoke(element);
                set(element, value);
            }
            serializedObject.ApplyModifiedProperties();
            changed?.Invoke();
        }

        internal void Footer(VisualElement left) {
            footer.Insert(footer.childCount - 2, left);
            UpdateFooter();
        }

        void UpdateFooter() {
            VAPUI.SetVisible(add, canAdd && editable);
            VAPUI.SetVisible(footer, canAdd || footer.childCount > 2);
        }

        internal void Delete(int index) {
            serializedObject.Update();
            var list = serializedObject.FindProperty(array);
            if (index < 0 || index >= list.arraySize) {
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
                serializedObject.Update();
                var list = serializedObject.FindProperty(array);
                if (row.Index < 0 || row.Index >= list.arraySize) {
                    return;
                }
                VAPUI.ApplyRevertItems(menu, new[] { list.GetArrayElementAtIndex(row.Index) }, AfterRevert, row.Index < VAPEditorGUI.SourceArraySize(list));
                ExtraMenu?.Invoke(menu, row.Index);
                int index = row.Index;
                bool can = deletable && (CanDelete == null || CanDelete()) && (CanDeleteAt == null || CanDeleteAt(index));
                menu.AppendAction("Delete", _ => Delete(index), can ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);
            }, false);
            return row.Root;
        }

        void BindItem(VisualElement element, int index) {
            var row = (VAPListRow)element.userData;
            row.Index = index;
            for (var parent = element.parent; parent != null && !(parent is ListView); parent = parent.parent) {
                parent.style.paddingLeft = 0f;
                parent.style.marginLeft = 0f;
            }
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
            } else if (row.Index % 2 == 1) {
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
            if (row.Index < 0 || row.Index >= list.arraySize) {
                return;
            }
            bool added = row.Index >= VAPEditorGUI.SourceArraySize(list);
            var element = list.GetArrayElementAtIndex(row.Index);
            VAPUI.SetBar(row.Root, added || element.prefabOverride);
            row.Editable = editable;
            bind(row, element, added);
        }

        internal void Sync(bool force) {
            var list = serializedObject.FindProperty(array);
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
#endif
