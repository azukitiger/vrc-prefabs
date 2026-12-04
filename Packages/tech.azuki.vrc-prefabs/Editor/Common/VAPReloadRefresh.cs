#if UNITY_EDITOR
using UnityEditor;

namespace VAP.Editor {
    [InitializeOnLoad]
    static class VAPReloadRefresh {
        const double Delay = 0.5;
        const double Cooldown = 1.0;
        const int MaxRebuilds = 3;
        static readonly double until;
        static double last = -10;
        static bool queued;
        static int rebuilds;

        static VAPReloadRefresh() {
            until = EditorApplication.timeSinceStartup + Delay;
            EditorApplication.update += Wait;
        }

        static void Wait() {
            if (EditorApplication.timeSinceStartup < until) {
                return;
            }
            EditorApplication.update -= Wait;
            foreach (var editor in ActiveEditorTracker.sharedTracker.activeEditors) {
                if (editor != null && editor.GetType().Namespace == "VAP.Editor") {
                    Rebuild();
                    return;
                }
            }
        }

        internal static void Rebuild() {
            if (queued || rebuilds >= MaxRebuilds || EditorApplication.timeSinceStartup - last < Cooldown) {
                return;
            }
            queued = true;
            rebuilds++;
            EditorApplication.delayCall += () => {
                queued = false;
                last = EditorApplication.timeSinceStartup;
                ActiveEditorTracker.sharedTracker.ForceRebuild();
            };
        }
    }
}
#endif
