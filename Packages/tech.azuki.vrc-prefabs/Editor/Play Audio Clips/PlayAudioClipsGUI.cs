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

        internal VAPAudioPreview Preview { get; private set; } = new VAPAudioPreview();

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
            Preview = new VAPAudioPreview();
            var group = VAPBox.Group("VAP.PlayAudio", "Animator Play Audio", "VAP Audio Icon", true);
            var root = group.Body;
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
                    bool single = parts.Count == 1;
                    var all = new List<(string key, StateMachineBehaviour behaviour)>();
                    foreach (var (itemController, title) in items) {
                        if (title) {
                            root.Add(VAPUI.Space(4f));
                            root.Add(VAPUI.Text(itemController.name, true));
                        }
                        string prefix = PlayAudioClipsBuild.Prefix(itemController);
                        foreach (var item in Found(itemController)) {
                            root.Add(Item(item, prefix, updates, single));
                            all.Add((prefix + item.key, item.behaviour));
                        }
                    }
                    updates.Add(() => group.SetHeader("Animator Play Audio", VAPUI.Count(all.Count, "Play Audio", "Play Audios"), all.Any(entry => ChangedFromSource(entry.key, entry.behaviour))));
                }
                foreach (var update in updates) {
                    update();
                }
            }
            Refresh();
            VAPUI.Every(group.Root, 300, Refresh);
            return group.Root;
        }

        VisualElement Item(PlayAudioClipsBuild.Found item, string prefix, List<Action> updates, bool single) {
            string key = prefix + item.key;
            string title = Title(item.behaviour);
            int max = item.max;
            var behaviour = item.behaviour;
            var box = new VAPBox("VAP.PlayAudio." + key, item.path, false, single);
            box.FillTitle();
            box.Steps(item.path.Split('/').ToList());
            box.AddRight(new Image { image = VAPUI.PackageIcon("VAP Animator State Icon"), pickingMode = PickingMode.Ignore, style = { width = 16f, height = 16f, flexShrink = 0f } });
            string Side(int count) => title + "  " + (max == int.MaxValue ? count.ToString() : count + "/" + max);
            var clips = Clips(key);
            if (clips == null) {
                var values = PlayAudioClipsBuild.Clips(behaviour);
                var view = VAPList.View(values, () => {
                    var field = ClipField();
                    var preview = PreviewButton(field);
                    var row = VAPUI.Row(VAPUI.Grow(field), preview);
                    field.RegisterValueChangedCallback(change => {
                        values[(int)field.userData] = (AudioClip)change.newValue;
                        Store(key, values);
                        serializedObject.ApplyModifiedProperties();
                        SyncPreview(preview, field);
                    });
                    VAPUI.ContextMenu(row, menu => menu.AppendAction("Delete", _ => {
                        values.RemoveAt((int)field.userData);
                        Store(key, values);
                        serializedObject.ApplyModifiedProperties();
                    }), false);
                    return row;
                }, (element, index) => {
                    var field = element.Q<ObjectField>();
                    field.userData = index;
                    field.SetValueWithoutNotify(values[index]);
                    SyncPreview(element.Q<Button>(), field);
                });
                view.itemIndexChanged += (from, to) => {
                    Store(key, values);
                    serializedObject.ApplyModifiedProperties();
                };
                var add = VAPList.AddButton(() => {
                    values.Add(null);
                    Store(key, values);
                    serializedObject.ApplyModifiedProperties();
                });
                add.SetEnabled(values.Count < max);
                VAPList.FillBox(box, view, view, VAPList.FooterRow(add));
                box.SetHeader(item.path, Side(values.Count), false);
                return box.Root;
            }
            string arrayPath = clips.propertyPath;
            var list = new VAPList(serializedObject, arrayPath, () => {
                var row = new VAPListRow();
                var field = ClipField();
                VAPUI.Grow(field);
                var warning = VAPUI.StatusIcon();
                field.RegisterValueChangedCallback(change => {
                    var array = VAPEditorGUI.Fresh(serializedObject, arrayPath);
                    if (array != null && row.Index < array.arraySize) {
                        array.GetArrayElementAtIndex(row.Index).objectReferenceValue = change.newValue;
                        serializedObject.ApplyModifiedProperties();
                        Schedule(key, behaviour);
                    }
                });
                var preview = PreviewButton(field);
                field.RegisterValueChangedCallback(_ => SyncPreview(preview, field));
                row.Root.Add(VAPUI.Row(field, warning, preview));
                return row;
            }, (row, element, added) => {
                var field = row.Root.Q<ObjectField>();
                if (field.value != element.objectReferenceValue && !VAPUI.Focused(field)) {
                    field.SetValueWithoutNotify(element.objectReferenceValue);
                }
                VAPUI.SetOverride(field, false);
                SyncPreview(row.Root.Q<Button>(), field);
                string status;
                if (row.Index >= max) {
                    string clips = max == 1 ? " clip" : " clips";
                    status = "The parameter driver only allows " + max + clips + "; this one is left out.";
                } else {
                    status = null;
                }
                VAPUI.SetStatus(row.Root.Q<Image>(VAPUI.StatusIconName), status);
            }, element => element.objectReferenceValue = null, () => Schedule(key, behaviour));
            list.Changed = (index, element) => {
                var baseline = Baseline(key, behaviour);
                return index >= baseline.Count || baseline[index] != element.objectReferenceValue;
            };
            list.Revert = index => {
                var baseline = Baseline(key, behaviour);
                if (index >= baseline.Count) {
                    list.Delete(index);
                } else {
                    var array = VAPEditorGUI.Fresh(serializedObject, arrayPath);
                    array.GetArrayElementAtIndex(index).objectReferenceValue = baseline[index];
                    serializedObject.ApplyModifiedProperties();
                }
                Schedule(key, behaviour);
            };
            list.FillBox(box);
            box.Menu = menu => {
                if (ChangedFromSource(key, behaviour)) {
                    menu.AppendAction("Revert", _ => RevertAll(key, behaviour), box.Root.enabledInHierarchy ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled);
                }
            };
            updates.Add(() => {
                var current = Clips(key);
                int count = current != null ? current.arraySize : 0;
                box.SetHeader(item.path, Side(count), ChangedFromSource(key, behaviour));
                list.Refresh(count < max);
            });
            return box.Root;
        }

        Button PreviewButton(ObjectField field) {
            var preview = Preview;
            var button = VAPAudioPreview.Button(() => field.value as AudioClip, preview);
            button.style.flexShrink = 0f;
            return button;
        }

        static void SyncPreview(Button button, ObjectField field) {
            if (button != null) {
                button.SetEnabled(VAPAudioPreview.Available && field.value != null);
            }
        }

        static ObjectField ClipField() {
            var field = new ObjectField { objectType = typeof(AudioClip), allowSceneObjects = false };
            field.style.marginLeft = field.style.marginRight = 0f;
            return field;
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

        void RevertAll(string key, StateMachineBehaviour behaviour) {
            serializedObject.Update();
            var clips = Clips(key);
            if (clips == null) {
                return;
            }
            var baseline = Baseline(key, behaviour);
            clips.arraySize = baseline.Count;
            for (int index = 0; index < baseline.Count; index++) {
                clips.GetArrayElementAtIndex(index).objectReferenceValue = baseline[index];
            }
            serializedObject.ApplyModifiedProperties();
            Normalize(key, behaviour);
        }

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

        bool ChangedFromSource(string key, StateMachineBehaviour behaviour) {
            if (serializedObject == null || serializedObject.targetObject == null) {
                return false;
            }

            var clips = Clips(key);
            if (clips == null) {
                return false;
            }

            return !Same(ReadClips(clips), Baseline(key, behaviour));
        }

        List<Object> Baseline(string key, StateMachineBehaviour behaviour) {
            var source = serializedObject != null && serializedObject.targetObject != null ? PrefabUtility.GetCorrespondingObjectFromSource(serializedObject.targetObject) : null;
            if (source != null) {
                using var sourceObject = new SerializedObject(source);
                var entry = sourceObject.FindProperty(property);
                for (int index = 0; entry != null && index < entry.arraySize; index++) {
                    var property = entry.GetArrayElementAtIndex(index);
                    if (property.FindPropertyRelative(nameof(VAPPlayAudioClips.Entry.key)).stringValue == key) {
                        return ReadClips(property.FindPropertyRelative(nameof(VAPPlayAudioClips.Entry.clips)));
                    }
                }
            }
            return behaviour != null ? PlayAudioClipsBuild.Clips(behaviour).ConvertAll(clip => (Object)clip) : new List<Object>();
        }
    }
}
