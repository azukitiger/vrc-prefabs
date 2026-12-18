using System;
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
        }

        [Serializable]
        internal class Data {
            public SmoothingSpeed[] smoothingSpeeds = Array.Empty<SmoothingSpeed>();
            public EyeLook eyeLook = new EyeLook();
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
