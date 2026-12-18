using System;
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
            public float blinkDuration = 0.1f;
            public float blinkRepeatChance = 0.3f;
            public int blinkMaxRepeats = 1;
            public float blinkRepeatIntervalMin;
            public float blinkRepeatIntervalMax;
            public float simulatedBlinkIntervalMin = 4f;
            public float simulatedBlinkIntervalMax = 8f;
            public float simulatedBlinkDuration = 0.1f;
        }

        [Serializable]
        internal class Data {
            public SmoothingSpeed[] smoothingSpeeds = Array.Empty<SmoothingSpeed>();
            public EyeLook eyeLook = new EyeLook();
        }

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
            try {
                EditorJsonUtility.FromJsonOverwrite(section, component);
            } catch (Exception exception) {
                Debug.LogWarning($"[VAP] {Path} defaults for {component.GetType().Name} couldn't be read: {exception.Message}");
            }
        }

        static string SectionName(Type type) {
            string name = type.Name.StartsWith("VAP") ? type.Name.Substring(3) : type.Name;
            return name.Length == 0 ? name : char.ToLowerInvariant(name[0]) + name.Substring(1);
        }

        static string Section(string text, string name) {
            if (string.IsNullOrEmpty(text)) {
                return null;
            }
            int depth = 0;
            bool inString = false;
            int keyStart = -1;
            string lastKey = null;
            for (int index = 0; index < text.Length; index++) {
                char character = text[index];
                if (inString) {
                    if (character == '\\') {
                        index++;
                    } else if (character == '"') {
                        inString = false;
                        if (depth == 1) {
                            lastKey = text.Substring(keyStart, index - keyStart);
                        }
                    }
                    continue;
                }
                if (character == '"') {
                    inString = true;
                    keyStart = index + 1;
                } else if (character == '{' || character == '[') {
                    if (depth == 1 && character == '{' && lastKey == name) {
                        int end = Close(text, index);
                        return end < 0 ? null : text.Substring(index, end - index + 1);
                    }
                    depth++;
                } else if (character == '}' || character == ']') {
                    depth--;
                } else if (character == ',' && depth == 1) {
                    lastKey = null;
                }
            }
            return null;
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
                return loaded;
            }
        }
    }
}
