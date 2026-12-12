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
            for (int row = 0; row < size; row++) {
                for (int column = 0; column < size; column++) {
                    int hits = 0;
                    for (int sampleY = 0; sampleY < samples; sampleY++) {
                        for (int sampleX = 0; sampleX < samples; sampleX++) {
                            if (inside(column + (sampleX + 0.5f) / samples, row + (sampleY + 0.5f) / samples)) {
                                hits++;
                            }
                        }
                    }

                    pixels[row * size + column] = new Color32(255, 255, 255, (byte)(hits * 255 / (samples * samples)));
                }
            }

            icon.SetPixels32(pixels);
            icon.Apply();
            return icon;
        }

        internal static float Segment(Vector2 point, Vector2 start, Vector2 end) {
            var segment = end - start;
            float fraction = Mathf.Clamp01(Vector2.Dot(point - start, segment) / segment.sqrMagnitude);
            return (point - (start + segment * fraction)).magnitude;
        }
    }
}
#endif
