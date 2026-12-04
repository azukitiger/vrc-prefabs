#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace VAP.Editor {
    internal static class SmoothingSpeeds {
        const string Path = "Packages/tech.azuki.vrc-prefabs/Editor/Smoothing/SmoothingSpeeds.json";

        [Serializable]
        internal class Entry {
            public string name;
            public string parameter;
            public float speed;
        }

        [Serializable]
        class File {
            public Entry[] speeds = Array.Empty<Entry>();
        }

        static string loadedText;
        static Entry[] loaded = Array.Empty<Entry>();

        internal static Entry[] Entries {
            get {
                string text = AssetDatabase.LoadAssetAtPath<TextAsset>(Path)?.text;
                if (text == loadedText) {
                    return loaded;
                }

                loadedText = text;
                loaded = Array.Empty<Entry>();
                if (string.IsNullOrEmpty(text)) {
                    Debug.LogWarning($"[VAP Contact Smoothing] {Path} is missing.");
                    return loaded;
                }
                try {
                    loaded = (JsonUtility.FromJson<File>(text)?.speeds ?? Array.Empty<Entry>())
                        .Where(entry => entry != null && !string.IsNullOrEmpty(entry.name) && !string.IsNullOrEmpty(entry.parameter) && entry.speed > 0f)
                        .ToArray();
                } catch (Exception exception) {
                    Debug.LogWarning($"[VAP Contact Smoothing] {Path} couldn't be read: {exception.Message}");
                }
                return loaded;
            }
        }

        internal static Entry Find(string name) => Entries.FirstOrDefault(entry => entry.name == name);
    }
}
#endif
