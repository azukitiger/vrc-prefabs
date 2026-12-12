#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace VAP.Editor {
    internal class BlendShapeRemap : AssetPostprocessor {
        const string WeightsPath = "m_BlendShapeWeights";
        const string SizePath = "m_BlendShapeWeights.Array.size";

        static readonly Dictionary<string, Dictionary<string, string[]>> before = new Dictionary<string, Dictionary<string, string[]>>();

        void OnPreprocessModel() {
            var names = new Dictionary<string, string[]>();
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(assetPath)) {
                if (asset is Mesh mesh && mesh.blendShapeCount > 0 && !names.ContainsKey(mesh.name)) {
                    names[mesh.name] = Blendshapes.Names(mesh);
                }
            }

            if (names.Count > 0) {
                before[assetPath] = names;
            }
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom) {
            var jobs = new Dictionary<string, Dictionary<string, string[]>>();
            foreach (var path in imported) {
                if (before.TryGetValue(path, out var names)) {
                    jobs[path] = names;
                    before.Remove(path);
                }
            }

            if (jobs.Count > 0) {
                EditorApplication.delayCall += () => Apply(jobs);
            }
        }

        static void Apply(Dictionary<string, Dictionary<string, string[]>> jobs) {
            if (!jobs.Keys.Any(path => Changed(path, jobs[path]))) {
                return;
            }

            var prefabs = AssetDatabase.FindAssets("t:Prefab")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => AssetDatabase.GetDependencies(path, true).Any(jobs.ContainsKey))
                .ToList();
            foreach (var path in prefabs) {
                var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (root != null) {
                    root.GetComponentsInChildren<VAPSkinnedMeshRenderer>(true);
                }
            }

            var targets = Resources.FindObjectsOfTypeAll<VAPSkinnedMeshRenderer>()
                .Where(skinnedMesh => skinnedMesh != null && skinnedMesh.wrapped != null && skinnedMesh.wrapped.sharedMesh != null)
                .OrderBy(skinnedMesh => Depth(skinnedMesh.wrapped))
                .ToList();
            var dirtyAssets = new HashSet<string>();
            int fixedCount = 0;
            foreach (var skinnedMesh in targets) {
                var skinnedMeshRenderer = skinnedMesh.wrapped;
                string path = AssetDatabase.GetAssetPath(skinnedMeshRenderer.sharedMesh);
                if (!jobs.TryGetValue(path, out var meshes) || !meshes.TryGetValue(skinnedMeshRenderer.sharedMesh.name, out var old)) {
                    continue;
                }

                if (!Remap(skinnedMeshRenderer, old)) {
                    continue;
                }

                fixedCount++;
                if (EditorUtility.IsPersistent(skinnedMeshRenderer)) {
                    dirtyAssets.Add(AssetDatabase.GetAssetPath(skinnedMeshRenderer));
                }
            }
            foreach (var path in dirtyAssets) {
                AssetDatabase.SaveAssetIfDirty(AssetDatabase.GUIDFromAssetPath(path));
            }

            if (fixedCount > 0) {
                Debug.Log($"[VAP Skinned Mesh Renderer] Kept blendshape values by name on {fixedCount} renderer(s) after the mesh changed.");
            }
        }

        static bool Changed(string path, Dictionary<string, string[]> old) {
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path)) {
                if (asset is Mesh mesh && old.TryGetValue(mesh.name, out var names) && !names.SequenceEqual(Blendshapes.Names(mesh))) {
                    return true;
                }
            }

            return false;
        }

        static int Depth(Object asset) {
            int depth = 0;
            for (var source = PrefabUtility.GetCorrespondingObjectFromSource(asset); source != null; source = PrefabUtility.GetCorrespondingObjectFromSource(source)) {
                depth++;
            }

            return depth;
        }

        static bool Remap(SkinnedMeshRenderer skinnedMeshRenderer, string[] old) {
            var current = Blendshapes.Names(skinnedMeshRenderer.sharedMesh);
            if (old.SequenceEqual(current)) {
                return false;
            }

            var oldIndex = new Dictionary<string, int>();
            for (int index = 0; index < old.Length; index++) {
                if (!oldIndex.ContainsKey(old[index])) {
                    oldIndex[old[index]] = index;
                }
            }

            using var serializedObject = new SerializedObject(skinnedMeshRenderer);
            var weights = serializedObject.FindProperty(WeightsPath);
            bool instance = PrefabUtility.IsPartOfPrefabInstance(skinnedMeshRenderer);
            bool sizeOverridden = instance && serializedObject.FindProperty(SizePath).prefabOverride;
            int size = weights.arraySize;
            var values = new float[size];
            var overridden = new bool[size];
            for (int index = 0; index < size; index++) {
                var property = weights.GetArrayElementAtIndex(index);
                values[index] = property.floatValue;
                overridden[index] = instance && property.prefabOverride;
            }

            if (!EditorUtility.IsPersistent(skinnedMeshRenderer)) {
                Undo.RecordObject(skinnedMeshRenderer, "Keep BlendShape Values");
            }

            weights.arraySize = Mathf.Max(size, current.Length);
            var revert = new List<int>();
            for (int inner = 0; inner < current.Length; inner++) {
                bool had = oldIndex.TryGetValue(current[inner], out int index) && index < size;
                if (instance && !(had && overridden[index])) {
                    revert.Add(inner);
                    continue;
                }
                weights.GetArrayElementAtIndex(inner).floatValue = had ? values[index] : 0f;
            }
            if (instance) {
                for (int inner = current.Length; inner < weights.arraySize; inner++) {
                    revert.Add(inner);
                }
            }

            if (EditorUtility.IsPersistent(skinnedMeshRenderer)) {
                serializedObject.ApplyModifiedPropertiesWithoutUndo();
            } else {
                serializedObject.ApplyModifiedProperties();
            }

            if (instance) {
                serializedObject.Update();
                foreach (int inner in revert) {
                    var property = serializedObject.FindProperty(WeightsPath).GetArrayElementAtIndex(inner);
                    if (property.prefabOverride) {
                        WrappedToggles.KeepHidden(new[] { property }, () => PrefabUtility.RevertPropertyOverride(property, InteractionMode.AutomatedAction));
                    }
                }
                var sizeProperty = serializedObject.FindProperty(SizePath);
                if (!sizeOverridden && sizeProperty.prefabOverride) {
                    WrappedToggles.KeepHidden(new[] { sizeProperty }, () => PrefabUtility.RevertPropertyOverride(sizeProperty, InteractionMode.AutomatedAction));
                }
            }
            EditorUtility.SetDirty(skinnedMeshRenderer);
            return true;
        }
    }
}
#endif
