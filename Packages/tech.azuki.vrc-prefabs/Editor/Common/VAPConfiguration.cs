using System;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace VAP.Editor {
    internal static class VAPConfiguration {
        const string Path = "Packages/tech.azuki.vrc-prefabs/Editor/Configuration.json";

        [Serializable]
        internal class SmoothingSpeed {
            public string name;
            public string parameter;
            public float speed;
        }

        [Serializable]
        internal class EyeLook {
            public float blinkDurationMin;
            public float blinkDurationMax;
            public float blinkPhaseUpEnd;
            public float blinkPhaseStayEnd;
            public float blinkRepeatChance;
            public int blinkMaxRepeats;
            public float blinkRepeatIntervalMin;
            public float blinkRepeatIntervalMax;
            public float simulatedBlinkIntervalMin = 4f;
            public float simulatedBlinkIntervalMax = 8f;
            public float simulatedBlinkDuration = 0.1f;
        }

        [Serializable]
        internal class RendererSettings {
            public bool receiveShadows = true;
            public string lightProbeUsage = "BlendProbes";
            public string reflectionProbeUsage = "BlendProbes";
            public string quality = "Auto";
            public bool updateWhenOffscreen;
            public bool skinnedMotionVectors;
            public bool dynamicOcclusion = true;
        }

        [Serializable]
        internal class Data {
            public SmoothingSpeed[] smoothingSpeeds = Array.Empty<SmoothingSpeed>();
            public EyeLook eyeLook = new EyeLook();
            public RendererSettings rendererSettings = new RendererSettings();
        }

        internal static EyeLook Blinking(VAPEyeLook eyeLook) {
            var recommended = Current.eyeLook;
            if (eyeLook == null) {
                return recommended;
            }
            float Pick(float value, float fallback) => float.IsNaN(value) ? fallback : value;
            return new EyeLook {
                blinkDurationMin = Pick(eyeLook.blinkDurationMin, recommended.blinkDurationMin),
                blinkDurationMax = Pick(eyeLook.blinkDurationMax, recommended.blinkDurationMax),
                blinkPhaseUpEnd = Pick(eyeLook.blinkPhaseUpEnd, recommended.blinkPhaseUpEnd),
                blinkPhaseStayEnd = Pick(eyeLook.blinkPhaseStayEnd, recommended.blinkPhaseStayEnd),
                blinkRepeatChance = Pick(eyeLook.blinkRepeatChance, recommended.blinkRepeatChance),
                blinkMaxRepeats = eyeLook.blinkMaxRepeats < 0 ? recommended.blinkMaxRepeats : eyeLook.blinkMaxRepeats,
                blinkRepeatIntervalMin = Pick(eyeLook.blinkRepeatIntervalMin, recommended.blinkRepeatIntervalMin),
                blinkRepeatIntervalMax = Pick(eyeLook.blinkRepeatIntervalMax, recommended.blinkRepeatIntervalMax),
            };
        }

        internal static bool Unset(object value) => value is float number && float.IsNaN(number) || value is int whole && whole == -1;

        [InitializeOnLoadMethod]
        static void Register() => VAPComponentDefaults.Apply = ApplyDefaults;

        internal static void ApplyDefaults(MonoBehaviour component) {
            if (component == null) {
                return;
            }
            _ = Current;
            string section = Section(loadedText, SectionName(component.GetType()));
            if (section == null) {
                return;
            }
            foreach (var field in component.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance)) {
                if (!field.FieldType.IsEnum) {
                    continue;
                }
                section = Regex.Replace(section, "\"" + field.Name + "\"\\s*:\\s*\"(\\w+)\"", match => {
                    bool known = Enum.IsDefined(field.FieldType, match.Groups[1].Value);
                    int value = known ? (int)Enum.Parse(field.FieldType, match.Groups[1].Value) : Convert.ToInt32(field.GetValue(component));
                    return "\"" + field.Name + "\": " + value;
                });
            }
            var unset = component.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance).Where(field => Unset(field.GetValue(component))).ToList();
            try {
                EditorJsonUtility.FromJsonOverwrite("{\"MonoBehaviour\":" + section + "}", component);
                foreach (var field in unset) {
                    field.SetValue(component, field.FieldType == typeof(int) ? (object)(-1) : float.NaN);
                }
            } catch (Exception exception) {
                Debug.LogWarning($"[VAP] {Path} defaults for {component.GetType().Name} couldn't be read: {exception.Message}");
            }
        }

        static string SectionName(Type type) {
            string name = type.Name.StartsWith("VAP") ? type.Name.Substring(3) : type.Name;
            return name.Length == 0 ? name : char.ToLowerInvariant(name[0]) + name.Substring(1);
        }

        static string Section(string text, string name) {
            var match = string.IsNullOrEmpty(text) ? Match.Empty : Regex.Match(text, "\"" + Regex.Escape(name) + "\"\\s*:\\s*\\{");
            if (!match.Success) {
                return null;
            }
            int start = match.Index + match.Length - 1;
            int end = Close(text, start);
            return end < 0 ? null : text.Substring(start, end - start + 1);
        }

        static int Close(string text, int start) {
            int depth = 0;
            bool inString = false;
            for (int index = start; index < text.Length; index++) {
                char character = text[index];
                if (inString) {
                    if (character == '\\') {
                        index++;
                    } else if (character == '"') {
                        inString = false;
                    }
                    continue;
                }
                if (character == '"') {
                    inString = true;
                } else if (character == '{' || character == '[') {
                    depth++;
                } else if (character == '}' || character == ']') {
                    depth--;
                    if (depth == 0) {
                        return index;
                    }
                }
            }
            return -1;
        }

        static string loadedText;
        static Data loaded = new Data();

        internal static Data Current {
            get {
                string text = AssetDatabase.LoadAssetAtPath<TextAsset>(Path)?.text;
                if (text == loadedText) {
                    return loaded;
                }
                loadedText = text;
                loaded = new Data();
                if (string.IsNullOrEmpty(text)) {
                    Debug.LogWarning($"[VAP] {Path} is missing.");
                    return loaded;
                }
                try {
                    loaded = JsonUtility.FromJson<Data>(text) ?? new Data();
                } catch (Exception exception) {
                    Debug.LogWarning($"[VAP] {Path} couldn't be read: {exception.Message}");
                }
                loaded.smoothingSpeeds ??= Array.Empty<SmoothingSpeed>();
                loaded.eyeLook ??= new EyeLook();
                loaded.rendererSettings ??= new RendererSettings();
                return loaded;
            }
        }
    }
}
