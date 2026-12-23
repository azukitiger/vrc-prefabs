using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace VAP.Editor {
    internal static class TrackingExpression {
        static readonly Dictionary<string, Func<float[], float>> compiled = new Dictionary<string, Func<float[], float>>();
        static Dictionary<string, int> keyIndices;

        internal static int KeyIndex(string name) {
            if (keyIndices == null) {
                keyIndices = new Dictionary<string, int>(StringComparer.Ordinal);
                for (int index = 0; index < (int)VRCAvatarDescriptor.FaceTrackingKey.Max; index++) {
                    keyIndices[((VRCAvatarDescriptor.FaceTrackingKey)index).ToString()] = index;
                }
            }
            return name != null && keyIndices.TryGetValue(name, out int found) ? found : -1;
        }

        internal static float Evaluate(string expression, float[] keys) {
            if (string.IsNullOrEmpty(expression)) {
                return 0f;
            }
            if (!compiled.TryGetValue(expression, out var function)) {
                try {
                    function = new Parser(expression).Parse();
                } catch (FormatException) {
                    function = _ => 0f;
                }
                compiled[expression] = function;
            }
            return Mathf.Clamp(function(keys), -1f, 1f);
        }

        class Parser {
            readonly string text;
            int position;

            internal Parser(string text) {
                this.text = text;
            }

            internal Func<float[], float> Parse() {
                var result = Sum();
                Skip();
                if (position < text.Length) {
                    throw new FormatException();
                }
                return result;
            }

            void Skip() {
                while (position < text.Length && char.IsWhiteSpace(text[position])) {
                    position++;
                }
            }

            bool Take(char character) {
                Skip();
                if (position < text.Length && text[position] == character) {
                    position++;
                    return true;
                }
                return false;
            }

            Func<float[], float> Sum() {
                var left = Product();
                while (true) {
                    if (Take('+')) {
                        var first = left;
                        var second = Product();
                        left = keys => first(keys) + second(keys);
                    } else if (Take('-')) {
                        var first = left;
                        var second = Product();
                        left = keys => first(keys) - second(keys);
                    } else {
                        return left;
                    }
                }
            }

            Func<float[], float> Product() {
                var left = Unary();
                while (true) {
                    if (Take('*')) {
                        var first = left;
                        var second = Unary();
                        left = keys => first(keys) * second(keys);
                    } else if (Take('/')) {
                        var first = left;
                        var second = Unary();
                        left = keys => {
                            float divisor = second(keys);
                            return Mathf.Approximately(divisor, 0f) ? 0f : first(keys) / divisor;
                        };
                    } else {
                        return left;
                    }
                }
            }

            Func<float[], float> Unary() {
                if (Take('-')) {
                    var inner = Unary();
                    return keys => -inner(keys);
                }
                if (Take('+')) {
                    return Unary();
                }
                return Atom();
            }

            Func<float[], float> Atom() {
                Skip();
                if (Take('(')) {
                    var inner = Sum();
                    if (!Take(')')) {
                        throw new FormatException();
                    }
                    return inner;
                }
                if (position >= text.Length) {
                    throw new FormatException();
                }
                int start = position;
                if (char.IsDigit(text[position]) || text[position] == '.') {
                    while (position < text.Length && (char.IsDigit(text[position]) || text[position] == '.')) {
                        position++;
                    }
                    float number = float.Parse(text.Substring(start, position - start), NumberStyles.Float, CultureInfo.InvariantCulture);
                    return _ => number;
                }
                while (position < text.Length && (char.IsLetterOrDigit(text[position]) || text[position] == '_')) {
                    position++;
                }
                if (position == start) {
                    throw new FormatException();
                }
                string name = text.Substring(start, position - start);
                if (Take('(')) {
                    var arguments = new List<Func<float[], float>>();
                    if (!Take(')')) {
                        do {
                            arguments.Add(Sum());
                        } while (Take(','));
                        if (!Take(')')) {
                            throw new FormatException();
                        }
                    }
                    return Function(name, arguments);
                }
                int index = KeyIndex(name);
                if (index < 0) {
                    return _ => 0f;
                }
                return keys => keys[index];
            }

            static Func<float[], float> Function(string name, List<Func<float[], float>> arguments) {
                if (name == "abs" && arguments.Count == 1) {
                    return keys => Mathf.Abs(arguments[0](keys));
                }
                if (name == "min" && arguments.Count == 2) {
                    return keys => Mathf.Min(arguments[0](keys), arguments[1](keys));
                }
                if (name == "max" && arguments.Count == 2) {
                    return keys => Mathf.Max(arguments[0](keys), arguments[1](keys));
                }
                if (name == "clamp" && arguments.Count == 3) {
                    return keys => Mathf.Clamp(arguments[0](keys), arguments[1](keys), arguments[2](keys));
                }
                throw new FormatException();
            }
        }
    }
}
