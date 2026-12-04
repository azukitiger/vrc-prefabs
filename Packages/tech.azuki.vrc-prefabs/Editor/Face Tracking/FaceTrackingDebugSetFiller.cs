#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;

namespace VAP.Editor {
    public static class FaceTrackingDebugSetFiller {
        public const string DefaultSetName = "Debug";
        public static bool HasFormat(string format) => !string.IsNullOrWhiteSpace(format);

        public static string FormatName(string format, string key) {
            return Normalize(format).Replace("*", key);
        }

        public static string Normalize(string format) {
            if (!HasFormat(format)) {
                return "";
            }

            format = format.Trim();
            return format.Contains("*") ? format : "*" + format;
        }

        public static bool Matches(string format, string blendshape) {
            format = Normalize(format);
            if (format.Length == 0) {
                return false;
            }

            int star = format.IndexOf('*');
            string before = format.Substring(0, star);
            string after = format.Substring(star + 1).Replace("*", "");
            return blendshape.Length > before.Length + after.Length &&
                   blendshape.StartsWith(before, StringComparison.Ordinal) &&
                   blendshape.EndsWith(after, StringComparison.Ordinal);
        }

        const int MaxFaceTrackingMeshes = 16;

        public struct Result {
            public bool created;
            public int mapped;
            public int keyCount;
            public List<string> missing;
            public List<string> warnings;
        }

        public static HashSet<string> BlendshapeNames(IEnumerable<SkinnedMeshRenderer> meshes) {
            var names = new HashSet<string>(StringComparer.Ordinal);
            if (meshes == null) {
                return names;
            }

            foreach (var smr in meshes) {
                if (smr != null) {
                    names.UnionWith(Blendshapes.Names(smr.sharedMesh));
                }
            }

            return names;
        }

        public static void EnsureArrays(SerializedProperty set) {
            int keyCount = (int)VRCAvatarDescriptor.FaceTrackingKey.Max;
            int visemeCount = (int)VRC_AvatarDescriptor.Viseme.Count;
            Resize(set.FindPropertyRelative("faceTrackingBlendshapeNames"), keyCount, property => property.stringValue = "");
            Resize(set.FindPropertyRelative("faceTrackingBlendshapeMultipliers"), keyCount, property => property.floatValue = 1f);
            Resize(set.FindPropertyRelative("visemeBlendshapeNames"), visemeCount, property => property.stringValue = "");
            Resize(set.FindPropertyRelative("visemeBlendshapeMultipliers"), visemeCount, property => property.floatValue = 1f);
        }

        public static int AutoFill(SerializedProperty set, string format, HashSet<string> available, List<string> missing = null) {
            EnsureArrays(set);
            if (!HasFormat(format)) {
                return 0;
            }

            var names = set.FindPropertyRelative("faceTrackingBlendshapeNames");
            var mults = set.FindPropertyRelative("faceTrackingBlendshapeMultipliers");
            int filled = 0;
            for (int index = 0; index < names.arraySize; index++) {
                var name = names.GetArrayElementAtIndex(index);
                if (!string.IsNullOrEmpty(name.stringValue)) {
                    continue;
                }

                string shape = FormatName(format, ((VRCAvatarDescriptor.FaceTrackingKey)index).ToString());
                if (!available.Contains(shape)) {
                    missing?.Add(shape);
                    continue;
                }
                name.stringValue = shape;
                mults.GetArrayElementAtIndex(index).floatValue = 1f;
                filled++;
            }
            return filled;
        }

        public static int FillEmpty(SerializedProperty target, SerializedProperty source) {
            EnsureArrays(target);
            EnsureArrays(source);
            int filled = 0;
            foreach (var (namesPath, multsPath) in new[] {
                         ("faceTrackingBlendshapeNames", "faceTrackingBlendshapeMultipliers"),
                         ("visemeBlendshapeNames", "visemeBlendshapeMultipliers") }) {
                var tNames = target.FindPropertyRelative(namesPath);
                var tMults = target.FindPropertyRelative(multsPath);
                var sNames = source.FindPropertyRelative(namesPath);
                var sMults = source.FindPropertyRelative(multsPath);
                if (tNames == null || sNames == null) {
                    continue;
                }

                int count = Math.Min(tNames.arraySize, sNames.arraySize);
                for (int index = 0; index < count; index++) {
                    var property = tNames.GetArrayElementAtIndex(index);
                    string text = sNames.GetArrayElementAtIndex(index).stringValue;
                    if (!string.IsNullOrEmpty(property.stringValue) || string.IsNullOrEmpty(text)) {
                        continue;
                    }

                    property.stringValue = text;
                    if (tMults != null && sMults != null && index < tMults.arraySize && index < sMults.arraySize) {
                        tMults.GetArrayElementAtIndex(index).floatValue = sMults.GetArrayElementAtIndex(index).floatValue;
                    }

                    filled++;
                }
            }
            return filled;
        }

        public static void Clear(SerializedProperty set) {
            EnsureArrays(set);
            foreach (var prop in new[] { "faceTrackingBlendshapeNames", "visemeBlendshapeNames" }) {
                var names = set.FindPropertyRelative(prop);
                for (int index = 0; index < names.arraySize; index++) {
                    names.GetArrayElementAtIndex(index).stringValue = "";
                }
            }
        }

        public static Result Apply(VRCAvatarDescriptor descriptor, IEnumerable<SkinnedMeshRenderer> addMeshes,
            VRCAvatarDescriptor.FaceTrackingBlendshapesSet template, string format, bool recordUndo) {
            var result = new Result { missing = new List<string>(), warnings = new List<string>() };
            var so = new SerializedObject(descriptor);

            var meshList = so.FindProperty("faceTrackingMeshes");
            var allMeshes = new List<SkinnedMeshRenderer>();
            if (meshList != null) {
                var present = new HashSet<UnityEngine.Object>();
                for (int index = 0; index < meshList.arraySize; index++) {
                    var obj = meshList.GetArrayElementAtIndex(index).objectReferenceValue;
                    present.Add(obj);
                    if (obj is SkinnedMeshRenderer existing) {
                        allMeshes.Add(existing);
                    }
                }
                foreach (var smr in addMeshes ?? Array.Empty<SkinnedMeshRenderer>()) {
                    if (smr == null || present.Contains(smr)) {
                        continue;
                    }

                    if (meshList.arraySize >= MaxFaceTrackingMeshes) {
                        result.warnings.Add($"Face Tracking Meshes is full ({MaxFaceTrackingMeshes}); {smr.name} was not added.");
                        continue;
                    }
                    int at = meshList.arraySize++;
                    meshList.GetArrayElementAtIndex(at).objectReferenceValue = smr;
                    present.Add(smr);
                    allMeshes.Add(smr);
                }
            }

            var sets = so.FindProperty("faceTrackingBlendshapesSetList");
            if (sets == null) {
                result.warnings.Add("This VRChat SDK has no Blendshapes Sets on the avatar descriptor.");
                return result;
            }

            string setName = template.setName ?? "";
            SerializedProperty set = null;
            for (int index = 0; index < sets.arraySize; index++) {
                var property = sets.GetArrayElementAtIndex(index);
                if (property.FindPropertyRelative("setName").stringValue == setName) {
                    set = property;
                    break;
                }
            }
            var copy = JsonUtility.FromJson<VRCAvatarDescriptor.FaceTrackingBlendshapesSet>(JsonUtility.ToJson(template));
            if (set == null) {
                set = sets.GetArrayElementAtIndex(sets.arraySize++);
                set.boxedValue = copy;
                result.created = true;
            } else {
                set.boxedValue = copy;
            }

            AutoFill(set, format, BlendshapeNames(allMeshes), result.missing);
            var names = set.FindPropertyRelative("faceTrackingBlendshapeNames");
            result.keyCount = names.arraySize;
            for (int index = 0; index < names.arraySize; index++) {
                if (!string.IsNullOrEmpty(names.GetArrayElementAtIndex(index).stringValue)) {
                    result.mapped++;
                }
            }

            var ftEnabled = so.FindProperty("enableFaceTracking");
            var allKeys = so.FindProperty("useAllTrackingKeys");
            if (ftEnabled != null && !ftEnabled.boolValue) {
                result.warnings.Add("Face Tracking is off on the avatar descriptor, so the set has no effect.");
            } else if (allKeys != null && !allKeys.boolValue) {
                result.warnings.Add("\"Use All Tracking Keys\" is off, so only the basic keys are used in game.");
            }

            if (recordUndo) {
                so.ApplyModifiedProperties();
            } else {
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            return result;
        }

        public static string Describe(Result result, string setName, string format, string avatarName) {
            string msg = (result.created ? $"Created Blendshapes Set \"{setName}\" on {avatarName}: "
                             : $"Replaced the existing Blendshapes Set \"{setName}\" on {avatarName}: ") +
                         $"{result.mapped} of {result.keyCount} tracking keys mapped.";
            if (result.mapped == 0 && !HasFormat(format)) {
                msg += "\n\nThe set has no mappings and no Auto-Fill Format is set.";
            } else if (result.mapped == 0) {
                msg += $"\n\nNo mappings, and no {Normalize(format)} blendshapes were found on the Face Tracking Meshes.";
            } else if (result.missing.Count > 0) {
                msg += $"\n\nLeft empty, not found on any face tracking mesh ({result.missing.Count}): " +
                       string.Join(", ", result.missing.Take(10)) + (result.missing.Count > 10 ? ", ..." : "");
            }

            foreach (var warning in result.warnings) {
                msg += "\n\n" + warning;
            }

            return msg;
        }

        static void Resize(SerializedProperty array, int size, Action<SerializedProperty> init) {
            if (array == null) {
                return;
            }

            int old = array.arraySize;
            if (old != size) {
                array.arraySize = size;
            }

            for (int index = old; index < size; index++) {
                init(array.GetArrayElementAtIndex(index));
            }
        }
    }
}
#endif
