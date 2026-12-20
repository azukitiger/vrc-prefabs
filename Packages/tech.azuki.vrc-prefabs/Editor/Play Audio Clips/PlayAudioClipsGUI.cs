using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using AnimatorController = UnityEditor.Animations.AnimatorController;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace VAP.Editor {
    internal class PlayAudioClipsGUI {
        readonly SerializedObject serializedObject;
        readonly string property;
        readonly Dictionary<StateMachineBehaviour, string> names = new Dictionary<StateMachineBehaviour, string>();
        readonly Dictionary<AnimatorController, (double at, List<PlayAudioClipsBuild.Found> found)> cache =
            new Dictionary<AnimatorController, (double, List<PlayAudioClipsBuild.Found>)>();

        internal PlayAudioClipsGUI(SerializedObject serializedObject, string property) {
            this.serializedObject = serializedObject;
            this.property = property;
        }

        SerializedProperty Entries => serializedObject.FindProperty(property);

        internal List<PlayAudioClipsBuild.Found> Found(AnimatorController controller) {
            if (controller == null) {
                return new List<PlayAudioClipsBuild.Found>();
            }

            double now = EditorApplication.timeSinceStartup;
            if (!cache.TryGetValue(controller, out var hit) || now - hit.at >= 1.0) {
                hit = (now, PlayAudioClipsBuild.Find(controller));
                cache[controller] = hit;
                names.Clear();
            }
            return hit.found;
        }

        internal void Clear() {
            cache.Clear();
        }

        internal VisualElement Build(Func<IEnumerable<(AnimatorController controller, bool title)>> controllers) {
            var root = new VisualElement();
            string key = null;
            var updates = new List<Action>();
            void Refresh() {
                serializedObject.Update();
                var items = controllers().ToList();
                var parts = new List<string>();
                foreach (var (controller, title) in items) {
                    string prefix = PlayAudioClipsBuild.Prefix(controller);
                    foreach (var item in Found(controller)) {
                        string fullKey = prefix + item.key;
                        var clips = Clips(fullKey);
                        parts.Add(controller.GetInstanceID() + ":" + title + ":" + fullKey + ":" + (clips != null ? clips.propertyPath + "#" + clips.arraySize : "unstored#" + PlayAudioClipsBuild.Clips(item.behaviour).Count));
                    }
                }
                string next = string.Join(";", parts);
                if (next != key) {
                    key = next;
                    root.Clear();
                    updates.Clear();
                    foreach (var (itemController, title) in items) {
                        if (title) {
                            root.Add(VAPUI.Space(4f));
                            root.Add(VAPUI.Text(itemController.name, true));
                        }
                        string prefix = PlayAudioClipsBuild.Prefix(itemController);
                        foreach (var item in Found(itemController)) {
                            root.Add(VAPUI.Space(4f));
                            root.Add(Item(item, prefix, updates));
                        }
                    }
                }
                foreach (var update in updates) {
                    update();
                }
            }
            Refresh();
            VAPUI.Every(root, 300, Refresh);
            return root;
        }

        VisualElement Item(PlayAudioClipsBuild.Found item, string prefix, List<Action> updates) {
            string key = prefix + item.key;
            string title = Title(item.behaviour);
            int max = item.max;
            var behaviour = item.behaviour;
            var root = new VisualElement();
            var path = new Label(item.path) { tooltip = "Clips for the VRC Animator Play Audio on " + item.path + ".", style = { unityFontStyleAndWeight = FontStyle.Bold } };
            VAPUI.Grow(path);
            var side = new Label { tooltip = max == int.MaxValue ? "Clips set." : "Clips set, out of what the parameter driver allows.", style = { fontSize = 10f } };
            var header = VAPUI.Row(path, side);
            header.style.height = VAPUI.Line;
            var clips = Clips(key);
            if (clips == null) {
                var values = PlayAudioClipsBuild.Clips(behaviour);
                var box = new ListView(values) {
                    reorderable = true,
                    reorderMode = ListViewReorderMode.Animated,
                    selectionType = SelectionType.None,
                    showBorder = true,
                    virtualizationMethod = CollectionVirtualizationMethod.DynamicHeight,
                    makeItem = () => {
                        var field = new ObjectField { objectType = typeof(AudioClip), allowSceneObjects = false };
                        field.style.marginTop = field.style.marginBottom = 1f;
                        field.RegisterValueChangedCallback(change => {
                            values[(int)field.userData] = (AudioClip)change.newValue;
                            Store(key, values);
                            serializedObject.ApplyModifiedProperties();
                        });
                        return field;
                    },
                    bindItem = (element, index) => {
                        var field = (ObjectField)element;
                        field.userData = index;
                        for (var parent = element.parent; parent != null && !(parent is ListView); parent = parent.parent) {
                            parent.style.paddingLeft = 0f;
                            parent.style.marginLeft = 0f;
                        }
                        field.SetValueWithoutNotify(values[index]);
                    },
                };
                box.itemIndexChanged += (from, to) => {
                    Store(key, values);
                    serializedObject.ApplyModifiedProperties();
                };
                var add = VAPUI.MiniButton("+", () => {
                    values.Add(null);
                    Store(key, values);
                    serializedObject.ApplyModifiedProperties();
                }, 28f);
                add.SetEnabled(values.Count < max);
                root.Add(header);
                root.Add(box);
                root.Add(VAPUI.Row(VAPUI.Grow(new VisualElement()), add));
                side.text = title + "  " + (max == int.MaxValue ? values.Count.ToString() : values.Count + "/" + max);
                return root;
            }
            string arrayPath = clips.propertyPath;
            var list = new VAPList(serializedObject, arrayPath, () => {
                var row = new VAPListRow();
                var field = new ObjectField { objectType = typeof(AudioClip), allowSceneObjects = false };
                VAPUI.Grow(field);
                field.style.marginTop = field.style.marginBottom = 1f;
                var warning = VAPUI.StatusIcon();
                field.RegisterValueChangedCallback(change => {
                    var array = VAPEditorGUI.Fresh(serializedObject, arrayPath);
                    if (array != null && row.Index < array.arraySize) {
                        array.GetArrayElementAtIndex(row.Index).objectReferenceValue = change.newValue;
                        serializedObject.ApplyModifiedProperties();
                        Schedule(key, behaviour);
                    }
                });
                row.Root.Add(VAPUI.Row(field, warning));
                return row;
            }, (row, element, added) => {
                var field = row.Root.Q<ObjectField>();
                if (field.value != element.objectReferenceValue && !VAPUI.Focused(field)) {
                    field.SetValueWithoutNotify(element.objectReferenceValue);
                }
                VAPUI.SetOverride(field, !added && element.prefabOverride);
                string status;
                if (row.Index >= max) {
                    string clips = max == 1 ? " clip" : " clips";
                    status = "The parameter driver only allows " + max + clips + "; this one is left out.";
                } else {
                    status = null;
                }
                VAPUI.SetStatus(row.Root.Q<Image>(VAPUI.StatusIconName), status);
            }, element => element.objectReferenceValue = null, () => Schedule(key, behaviour));
            list.Header(header);
            root.Add(list.Root);
            updates.Add(() => {
                var current = Clips(key);
                int count = current != null ? current.arraySize : 0;
                side.text = title + "  " + (max == int.MaxValue ? count.ToString() : count + "/" + max);
                VAPUI.SetBar(header, ChangedFromSource(key, behaviour));
                list.Refresh(count < max);
            });
            return root;
        }

        SerializedProperty Clips(string key) {
            var entries = Entries;
            for (int index = 0; index < entries.arraySize; index++) {
                var entry = entries.GetArrayElementAtIndex(index);
                if (entry.FindPropertyRelative(nameof(VAPPlayAudioClips.Entry.key)).stringValue == key) {
                    return entry.FindPropertyRelative(nameof(VAPPlayAudioClips.Entry.clips));
                }
            }
            return null;
        }

        void Store(string key, List<AudioClip> values) {
            var entries = Entries;
            entries.arraySize++;
            var added = entries.GetArrayElementAtIndex(entries.arraySize - 1);
            added.FindPropertyRelative(nameof(VAPPlayAudioClips.Entry.key)).stringValue = key;
            var clips = added.FindPropertyRelative(nameof(VAPPlayAudioClips.Entry.clips));
            clips.arraySize = values.Count;
            for (int index = 0; index < values.Count; index++) {
                clips.GetArrayElementAtIndex(index).objectReferenceValue = values[index];
            }

        }

        string Title(StateMachineBehaviour behaviour) {
            if (!names.TryGetValue(behaviour, out var name)) {
                names[behaviour] = name = PlayAudioClipsBuild.SourceName(behaviour);
            }

            return name;
        }

        void Schedule(string key, StateMachineBehaviour behaviour) =>
            EditorApplication.delayCall += () => Normalize(key, behaviour);

        void Normalize(string key, StateMachineBehaviour behaviour) {
            if (serializedObject == null || serializedObject.targetObject == null || behaviour == null) {
                return;
            }

            serializedObject.ApplyModifiedProperties();
            serializedObject.Update();
            var source = PrefabUtility.GetCorrespondingObjectFromSource(serializedObject.targetObject);
            List<(string key, List<Object> clips)> sourceEntries = null;
            if (source != null) {
                using var sourceObject = new SerializedObject(source);
                sourceEntries = Read(sourceObject.FindProperty(property));
            }
            bool sourceHas = sourceEntries != null && sourceEntries.Exists(entry => entry.key == key);
            var entries = Entries;
            var defaults = PlayAudioClipsBuild.Clips(behaviour).ConvertAll(clip => (Object)clip);
            for (int index = 0; index < entries.arraySize; index++) {
                var entry = entries.GetArrayElementAtIndex(index);
                if (entry.FindPropertyRelative(nameof(VAPPlayAudioClips.Entry.key)).stringValue != key) {
                    continue;
                }

                if (!sourceHas && Same(ReadClips(entry.FindPropertyRelative(nameof(VAPPlayAudioClips.Entry.clips))), defaults)) {
                    entries.DeleteArrayElementAtIndex(index);
                    serializedObject.ApplyModifiedProperties();
                }
                break;
            }
            serializedObject.Update();
            entries = Entries;
            if (sourceEntries != null && entries.prefabOverride && Equal(Read(entries), sourceEntries)) {
                WrappedToggles.KeepHidden(new[] { entries }, () => PrefabUtility.RevertPropertyOverride(entries, InteractionMode.UserAction));
                serializedObject.Update();
            }
        }

        static List<Object> ReadClips(SerializedProperty clips) {
            var result = new List<Object>();
            for (int index = 0; clips != null && index < clips.arraySize; index++) {
                result.Add(clips.GetArrayElementAtIndex(index).objectReferenceValue);
            }

            return result;
        }

        static List<(string key, List<Object> clips)> Read(SerializedProperty entries) {
            var result = new List<(string, List<Object>)>();
            for (int index = 0; entries != null && index < entries.arraySize; index++) {
                var entry = entries.GetArrayElementAtIndex(index);
                result.Add((entry.FindPropertyRelative(nameof(VAPPlayAudioClips.Entry.key)).stringValue,
                    ReadClips(entry.FindPropertyRelative(nameof(VAPPlayAudioClips.Entry.clips)))));
            }
            return result;
        }

        static bool Same(List<Object> first, List<Object> second) {
            if (first.Count != second.Count) {
                return false;
            }

            for (int index = 0; index < first.Count; index++) {
                if (first[index] != second[index]) {
                    return false;
                }
            }

            return true;
        }

        static bool Equal(List<(string key, List<Object> clips)> first, List<(string key, List<Object> clips)> second) {
            if (first.Count != second.Count) {
                return false;
            }

            for (int index = 0; index < first.Count; index++) {
                if (first[index].key != second[index].key || !Same(first[index].clips, second[index].clips)) {
                    return false;
                }
            }

            return true;
        }

        internal bool AnyChanged(AnimatorController controller, string prefix) {
            foreach (var item in Found(controller)) {
                if (ChangedFromSource(prefix + item.key, item.behaviour)) {
                    return true;
                }
            }

            return false;
        }

        bool ChangedFromSource(string key, StateMachineBehaviour behaviour) {
            if (serializedObject == null || serializedObject.targetObject == null) {
                return false;
            }

            var clips = Clips(key);
            if (clips == null) {
                return false;
            }

            var current = ReadClips(clips);
            var source = PrefabUtility.GetCorrespondingObjectFromSource(serializedObject.targetObject);
            if (source != null) {
                using var sourceObject = new SerializedObject(source);
                var entry = sourceObject.FindProperty(property);
                for (int index = 0; entry != null && index < entry.arraySize; index++) {
                    var property = entry.GetArrayElementAtIndex(index);
                    if (property.FindPropertyRelative(nameof(VAPPlayAudioClips.Entry.key)).stringValue == key) {
                        return !Same(current, ReadClips(property.FindPropertyRelative(nameof(VAPPlayAudioClips.Entry.clips))));
                    }
                }
            }
            return behaviour != null && !Same(current, PlayAudioClipsBuild.Clips(behaviour).ConvertAll(clip => (Object)clip));
        }
    }
}
