#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRC.SDKBase.Editor.BuildPipeline;

namespace VAP.Editor {
    [InitializeOnLoad]
    internal static class EyeLookOldPrefabSync {
        static bool pending;

        static EyeLookOldPrefabSync() {
            EditorApplication.hierarchyChanged += Queue;
            EditorSceneManager.sceneOpened += (scene, mode) => Queue();
            EditorApplication.playModeStateChanged += state => {
                if (state == PlayModeStateChange.ExitingEditMode) {
                    SyncAll(true);
                }
            };
            Queue();
        }

        static void Queue() {
            if (pending) {
                return;
            }
            pending = true;
            EditorApplication.delayCall += () => {
                pending = false;
                SyncAll();
            };
        }

        internal static void SyncAll(bool force = false) {
            if (!force && EditorApplication.isPlayingOrWillChangePlaymode) {
                return;
            }
            foreach (var c in Object.FindObjectsByType<VAPEyeLook>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
                Sync(c, force);
            }
        }

        internal static void Sync(VAPEyeLook c, bool force = false) {
            if (c == null || EditorUtility.IsPersistent(c) || !force && EditorApplication.isPlayingOrWillChangePlaymode) {
                return;
            }
            var descriptor = VAPAvatar.Descriptor(c);
            if (descriptor == null) {
                return;
            }
            var found = EyeLookBuild.OldPrefabs(descriptor.gameObject);
            bool blink = found.Any(o => o.kind == OldPrefab.BetterBlink);
            bool rotation = found.Any(o => o.kind == OldPrefab.EyeRotation);
            var paths = found.Select(o => AnimationUtility.CalculateTransformPath(o.go.transform, descriptor.transform)).Distinct().ToArray();
            if (c.oldBetterBlink == blink && c.oldEyeRotation == rotation && (c.oldPrefabPaths ?? new string[0]).SequenceEqual(paths)) {
                return;
            }
            c.oldBetterBlink = blink;
            c.oldEyeRotation = rotation;
            c.oldPrefabPaths = paths;
            EditorUtility.SetDirty(c);
            if (PrefabUtility.IsPartOfPrefabInstance(c)) {
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            }
        }
    }

    internal class EyeLookBuildRequested : IVRCSDKBuildRequestedCallback {
        public int callbackOrder => -1000;

        public bool OnBuildRequested(VRCSDKRequestedBuildType requestedBuildType) {
            EyeLookPreview.Stop();
            EyeLookOldPrefabSync.SyncAll();
            return true;
        }
    }
}
#endif
