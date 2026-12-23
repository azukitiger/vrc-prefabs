using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Random = UnityEngine.Random;

namespace VAP.Editor {
    [InitializeOnLoad]
    static class SimulatedBlink {
        const string MenuPath = "Tools/VAP/Simulate VRChat Blink";
        const string PreferenceKey = "VAP.SimulateVRChatBlink";

        static readonly Dictionary<GameObject, (double next, double start)> timers = new Dictionary<GameObject, (double, double)>();

        static SimulatedBlink() {
            EditorPrefs.DeleteKey(PreferenceKey + ".IntervalMin");
            EditorPrefs.DeleteKey(PreferenceKey + ".IntervalMax");
            EditorApplication.playModeStateChanged += state => {
                if (state == PlayModeStateChange.EnteredPlayMode || state == PlayModeStateChange.ExitingPlayMode) {
                    timers.Clear();
                    playEnabled = null;
                    intervalMin = null;
                    intervalMax = null;
                    Changed?.Invoke();
                }
            };
        }

        internal static event Action Changed;

        static bool? playEnabled;
        static float? intervalMin;
        static float? intervalMax;

        internal static bool Enabled {
            get => playEnabled ?? EditorPrefs.GetBool(PreferenceKey, true);
            set {
                if (EditorApplication.isPlayingOrWillChangePlaymode) {
                    playEnabled = value;
                } else {
                    EditorPrefs.SetBool(PreferenceKey, value);
                }
                Changed?.Invoke();
            }
        }

        internal static float IntervalMin {
            get => intervalMin ?? VAPConfiguration.Current.eyeLook.simulatedBlinkIntervalMin;
            set => intervalMin = value;
        }

        internal static float IntervalMax {
            get => intervalMax ?? VAPConfiguration.Current.eyeLook.simulatedBlinkIntervalMax;
            set => intervalMax = value;
        }

        [MenuItem(MenuPath)]
        static void Toggle() => Enabled = !Enabled;

        [MenuItem(MenuPath, true)]
        static bool ToggleValidate() {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }

        internal static float Closed(GameObject avatar, double now) {
            float duration = Mathf.Max(0.01f, VAPConfiguration.Current.eyeLook.simulatedBlinkDuration);
            var timer = timers.TryGetValue(avatar, out var running) ? running : (next: 0d, start: double.MinValue);
            if (now >= timer.next) {
                float shortest = Mathf.Max(0.01f, Mathf.Min(IntervalMin, IntervalMax));
                float longest = Mathf.Max(0.01f, Mathf.Max(IntervalMin, IntervalMax));
                timer = (now + Random.Range(shortest, longest), now);
                timers[avatar] = timer;
            }
            float elapsed = (float)(now - timer.start);
            float closed = elapsed < duration ? elapsed / duration : 2f - elapsed / duration;
            return Mathf.Clamp01(closed);
        }
    }
}
