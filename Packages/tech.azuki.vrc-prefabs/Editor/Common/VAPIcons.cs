#if UNITY_EDITOR
using System;
using UnityEngine;

namespace VAP.Editor {
    internal static class VAPIcons {
        internal static Texture2D Make(Func<float, float, bool> inside) {
            const int size = 32;
            const int samples = 4;
            var icon = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    int hits = 0;
                    for (int sy = 0; sy < samples; sy++) {
                        for (int sx = 0; sx < samples; sx++) {
                            if (inside(x + (sx + 0.5f) / samples, y + (sy + 0.5f) / samples)) {
                                hits++;
                            }
                        }
                    }

                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(hits * 255 / (samples * samples)));
                }
            }

            icon.SetPixels32(pixels);
            icon.Apply();
            return icon;
        }

        internal static float Segment(Vector2 p, Vector2 a, Vector2 b) {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }
    }
}
#endif
