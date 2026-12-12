#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace VAP.Editor {
    [InitializeOnLoad]
    internal static class FindPropertyAnimations {
        static readonly GUIContent MenuLabel = new GUIContent("Find Animations Using This Property");
        static readonly Dictionary<string, (long time, List<(AnimationClip clip, EditorCurveBinding[] bindings)> clips)> cache =
            new Dictionary<string, (long, List<(AnimationClip, EditorCurveBinding[])>)>();

        static FindPropertyAnimations() => EditorApplication.contextualPropertyMenu += OnMenu;

        static void OnMenu(GenericMenu menu, SerializedProperty property) {
            var target = property.serializedObject.targetObject;
            GameObject owner = target is Component component ? component.gameObject : target as GameObject;
            if (owner == null || EditorUtility.IsPersistent(target)) {
                return;
            }

            var type = target.GetType();
            string path = property.propertyPath;
            string label = property.displayName;
            const string Weights = "m_BlendShapeWeights.Array.data[";
            if (target is SkinnedMeshRenderer skinnedMeshRenderer && skinnedMeshRenderer.sharedMesh != null && path.StartsWith(Weights)
                && int.TryParse(path.Substring(Weights.Length).TrimEnd(']'), out int index) && index < skinnedMeshRenderer.sharedMesh.blendShapeCount) {
                label = skinnedMeshRenderer.sharedMesh.GetBlendShapeName(index);
                path = "blendShape." + label;
            }
            if (!Animatable(owner, type, path)) {
                return;
            }

            menu.AddItem(MenuLabel, false, () => Run(owner, type, path, label));
        }

        static GameObject bindingsOwner;
        static double bindingsTime;
        static EditorCurveBinding[] bindings;

        static EditorCurveBinding[] Bindings(GameObject owner) {
            if (owner != bindingsOwner || EditorApplication.timeSinceStartup - bindingsTime > 1.0) {
                var animator = owner.GetComponentInParent<Animator>(true);
                var root = animator != null ? animator.gameObject : owner.transform.root.gameObject;
                bindings = AnimationUtility.GetAnimatableBindings(owner, root);
                bindingsOwner = owner;
                bindingsTime = EditorApplication.timeSinceStartup;
            }
            return bindings;
        }

        static bool SameProperty(string first, string second) => first == second || first.StartsWith(second + ".") || second.StartsWith(first + ".");

        static bool Animatable(GameObject owner, Type type, string property) =>
            Bindings(owner).Any(binding => binding.type == type && SameProperty(binding.propertyName, property));

        [MenuItem("CONTEXT/Component/Find Animations Using This Component")]
        static void FromComponent(MenuCommand command) {
            if (command.context is Component component && !EditorUtility.IsPersistent(component)) {
                PropertyAnimationsWindow.Open(component);
            }
        }

        [MenuItem("CONTEXT/Component/Find Animations Using This Component", true)]
        static bool CanFromComponent(MenuCommand command) =>
            command.context is Component component && !EditorUtility.IsPersistent(component)
            && Bindings(component.gameObject).Any(binding => binding.type == component.GetType() && binding.propertyName != "m_Enabled");

        static void Run(GameObject owner, Type type, string path, string label) {
            var found = Find(owner, type, path);
            if (found != null) {
                PropertyAnimationsWindow.Open(owner.name, type.Name, label, found);
            }
        }

        internal static List<(AnimationClip clip, string path, string property)> Find(GameObject owner, Type type, string property) {
            bool isRoot = owner.GetComponent<Animator>() != null;
            var guids = AssetDatabase.FindAssets("t:AnimationClip");
            var assetPaths = guids.Select(AssetDatabase.GUIDToAssetPath).Distinct().Where(path => !IsBuildOutput(path)).ToList();
            var results = new List<(AnimationClip, string, string)>();
            try {
                for (int index = 0; index < assetPaths.Count; index++) {
                    if (index % 50 == 0 && EditorUtility.DisplayCancelableProgressBar("Find Animations Using This Property", assetPaths[index], (float)index / assetPaths.Count)) {
                        return null;
                    }

                    foreach (var (clip, bindings) in Clips(assetPaths[index])) {
                        foreach (var binding in bindings) {
                            if (Matches(binding, owner.name, isRoot, type, property)) {
                                results.Add((clip, binding.path, binding.propertyName));
                            }
                        }
                    }
                }
            } finally {
                EditorUtility.ClearProgressBar();
            }
            return results;
        }

        static bool IsBuildOutput(string assetPath) =>
            assetPath.StartsWith("Packages/nadena.dev.ndmf/__Generated/") || assetPath.StartsWith("Packages/com.vrcfury.temp/")
            || assetPath.StartsWith("Assets/_TrashTemp/") || assetPath.StartsWith("Assets/ZZZ_GeneratedAssets_");

        static List<(AnimationClip clip, EditorCurveBinding[] bindings)> Clips(string assetPath) {
            long time = File.Exists(assetPath) ? File.GetLastWriteTimeUtc(assetPath).Ticks : 0;
            if (cache.TryGetValue(assetPath, out var cached) && cached.time == time && cached.clips.All(item => item.clip != null)) {
                return cached.clips;
            }

            var clips = AssetDatabase.LoadAllAssetsAtPath(assetPath)
                .OfType<AnimationClip>()
                .Where(clip => !clip.name.StartsWith("__preview__"))
                .Select(clip => (clip, AnimationUtility.GetCurveBindings(clip).Concat(AnimationUtility.GetObjectReferenceCurveBindings(clip)).ToArray()))
                .ToList();
            cache[assetPath] = (time, clips);
            return clips;
        }

        static bool Matches(EditorCurveBinding binding, string name, bool isRoot, Type type, string property) {
            if (binding.type == null || !binding.type.IsAssignableFrom(type) || binding.type == typeof(Object)) {
                return false;
            }

            string last = binding.path.Substring(binding.path.LastIndexOf('/') + 1);
            if (binding.path.Length == 0 ? !isRoot : last != name) {
                return false;
            }

            return property == null || SameProperty(binding.propertyName, property);
        }
    }

    internal class PropertyAnimationsWindow : EditorWindow {
        string header;
        List<(AnimationClip clip, string path, string property)> results = new List<(AnimationClip, string, string)>();
        Vector2 scroll;
        bool single;

        internal static void Open(string objectName, string typeName, string label, List<(AnimationClip clip, string path, string property)> results) {
            var window = GetWindow<PropertyAnimationsWindow>();
            window.titleContent = new GUIContent("Property Animations");
            window.header = label == null ? $"{objectName} > {typeName}" : $"{objectName} > {typeName} > {label}";
            window.results = results;
            window.single = label != null;
            window.scroll = Vector2.zero;
            window.Show();
        }

        internal static void Open(Component component) {
            var found = FindPropertyAnimations.Find(component.gameObject, component.GetType(), null);
            if (found == null) {
                return;
            }

            var active = FindPropertyAnimations.Find(component.gameObject, typeof(GameObject), "m_IsActive");
            if (active == null) {
                return;
            }

            Open(component.gameObject.name, component.GetType().Name, null, active.Concat(found).ToList());
        }

        void OnGUI() {
            EditorGUILayout.LabelField(header ?? "", EditorStyles.boldLabel);
            results.RemoveAll(row => row.clip == null);
            var clips = results.GroupBy(row => row.clip).ToList();
            if (clips.Count == 0) {
                EditorGUILayout.LabelField("No animations found", EditorStyles.miniLabel);
                return;
            }
            var names = new HashSet<string>(clips.GroupBy(group => group.Key.name).Where(group => group.Count() > 1).Select(group => group.Key));
            EditorGUILayout.LabelField(clips.Count == 1 ? "1 animation" : $"{clips.Count} animations", EditorStyles.miniLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var group in clips) {
                var clip = group.Key;
                var properties = group.Select(row => row.property).Distinct().ToList();
                string list = string.Join("\n", group.Select(row => $"{row.path} : {row.property}").Distinct());
                string folder = names.Contains(clip.name) ? System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(clip))?.Replace('\\', '/') + "\n" : "";
                var rect = EditorGUILayout.GetControlRect();
                var currentEvent = Event.current;
                if (currentEvent.type == EventType.MouseDown && currentEvent.button == 0 && rect.Contains(currentEvent.mousePosition)) {
                    if (currentEvent.clickCount > 1) {
                        AssetDatabase.OpenAsset(clip);
                    } else {
                        Selection.activeObject = clip;
                        EditorGUIUtility.PingObject(clip);
                    }
                    currentEvent.Use();
                }
                float half = rect.width * 0.5f;
                var content = new GUIContent(EditorGUIUtility.ObjectContent(clip, typeof(AnimationClip))) { tooltip = folder + list };
                EditorGUI.LabelField(new Rect(rect.x, rect.y, half - 4f, rect.height), content);
                string right;
                if (single) {
                    right = string.Join(", ", properties);
                } else if (properties.Count == 1) {
                    right = "1 property";
                } else {
                    right = $"{properties.Count} properties";
                }
                EditorGUI.LabelField(new Rect(rect.x + half, rect.y, half, rect.height), new GUIContent(right, folder + list), EditorStyles.miniLabel);
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
