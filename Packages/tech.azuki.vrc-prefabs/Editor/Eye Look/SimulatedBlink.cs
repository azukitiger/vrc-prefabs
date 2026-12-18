using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Random = UnityEngine.Random;

namespace VAP.Editor {
    [InitializeOnLoad]
    static class SimulatedBlink {
        const string MenuPath = "Tools/VAP/Simulate VRChat Blink";
        const string PreferenceKey = "VAP.SimulateVRChatBlink";
        const float Open = 0.75f;
        const float Closed = 0f;

        static readonly Dictionary<GameObject, (double next, double start)> timers = new Dictionary<GameObject, (double, double)>();

        static SimulatedBlink() {
            EditorApplication.update += Update;
            EditorApplication.playModeStateChanged += state => {
                if (state == PlayModeStateChange.ExitingPlayMode) {
                    timers.Clear();
                }
            };
        }

        static bool Enabled {
            get => EditorPrefs.GetBool(PreferenceKey, true);
            set => EditorPrefs.SetBool(PreferenceKey, value);
        }

        [MenuItem(MenuPath)]
        static void Toggle() => Enabled = !Enabled;

        [MenuItem(MenuPath, true)]
        static bool ToggleValidate() {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }

        static Type controller;
        static bool searched;

        static Type Controller() {
            if (!searched) {
                searched = true;
                foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies()) {
                    controller = assembly.GetType("BlackStartX.GestureManager.GestureManager");
                    if (controller != null) {
                        break;
                    }
                }
            }
            return controller;
        }

        static void Update() {
            if (!EditorApplication.isPlaying || !Enabled) {
                return;
            }
            var avatars = Controller()?.GetField("ControlledAvatars", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as IDictionary;
            if (avatars == null || avatars.Count == 0) {
                return;
            }
            var settings = VAPConfiguration.Current.eyeLook;
            double now = EditorApplication.timeSinceStartup;
            float duration = Mathf.Max(0.01f, settings.simulatedBlinkDuration);
            foreach (DictionaryEntry entry in avatars) {
                var avatar = entry.Key as GameObject;
                if (avatar == null) {
                    continue;
                }
                var timer = timers.TryGetValue(avatar, out var running) ? running : (next: 0d, start: double.MinValue);
                if (now >= timer.next) {
                    float shortest = Mathf.Max(0.01f, Mathf.Min(settings.simulatedBlinkIntervalMin, settings.simulatedBlinkIntervalMax));
                    float longest = Mathf.Max(0.01f, Mathf.Max(settings.simulatedBlinkIntervalMin, settings.simulatedBlinkIntervalMax));
                    timer = (now + Random.Range(shortest, longest), now);
                    timers[avatar] = timer;
                }
                float elapsed = (float)(now - timer.start);
                float closed = elapsed < duration ? elapsed / duration : 2f - elapsed / duration;
                Set(entry.Value, Mathf.Lerp(Open, Closed, Mathf.Clamp01(closed)));
            }
        }

        static void Set(object module, float value) {
            if (module?.GetType().GetField("Params", BindingFlags.Public | BindingFlags.Instance)?.GetValue(module) is not IDictionary parameters) {
                return;
            }
            foreach (string name in EyeLookBuild.RawEyelids()) {
                var parameter = parameters.Contains(name) ? parameters[name] : null;
                var set = parameter?.GetType().GetMethod("Set", new[] { module.GetType(), typeof(float), typeof(object) });
                set?.Invoke(parameter, new[] { module, value, null });
            }
        }
    }
}
