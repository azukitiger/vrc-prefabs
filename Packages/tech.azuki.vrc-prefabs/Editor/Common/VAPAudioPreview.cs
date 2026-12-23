using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAP.Editor {
    internal class VAPAudioPreview {
        static readonly Type Util = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
        static readonly Dictionary<string, MethodInfo> methods = new Dictionary<string, MethodInfo>();

        readonly Button play;
        readonly Label clipName;
        readonly Label time;
        readonly Slider slider;
        readonly IVisualElementScheduledItem tick;
        readonly VisualElement bar;
        ScrollView scroll;
        AudioClip clip;
        bool playing;
        bool paused;

        internal VisualElement Root { get; }

        static MethodInfo Method(string name, int count) {
            string key = name + count;
            if (!methods.TryGetValue(key, out var method)) {
                method = Util?.GetMethods(BindingFlags.Static | BindingFlags.Public).FirstOrDefault(candidate => candidate.Name == name && candidate.GetParameters().Length == count);
                methods[key] = method;
            }
            return method;
        }

        static object Call(string name, params object[] arguments) => Method(name, arguments.Length)?.Invoke(null, arguments);

        internal static bool Available => Method("PlayPreviewClip", 3) != null && Method("StopAllPreviewClips", 0) != null;

        static Texture Icon(string name) => EditorGUIUtility.IconContent(EditorGUIUtility.isProSkin ? "d_" + name : name).image;

        internal static Button Button(Func<AudioClip> clip, VAPAudioPreview preview) {
            var button = VAPUI.IconButton(Icon("PlayButton"), "Preview", () => preview.Play(clip()));
            button.SetEnabled(Available);
            return button;
        }

        internal VAPAudioPreview() {
            Root = new VisualElement();
            bar = new VisualElement { style = { position = Position.Absolute, left = 0f, right = 0f, bottom = 0f, paddingLeft = 8f, paddingRight = 8f, paddingTop = 8f, paddingBottom = 8f, borderTopWidth = 1f, backgroundColor = VAPUI.SkinColor(new Color(0.2f, 0.2f, 0.2f), new Color(0.8f, 0.8f, 0.8f)) } };
            bar.style.borderTopColor = VAPUI.SkinColor(new Color(0.1f, 0.1f, 0.1f), new Color(0.6f, 0.6f, 0.6f));
            play = VAPUI.IconButton(Icon("PlayButton"), "Play", Toggle);
            play.style.marginLeft = 0f;
            var stop = VAPUI.IconButton(Icon("PreMatQuad"), "Stop", Stop);
            var close = VAPUI.IconButton(EditorGUIUtility.IconContent("CrossIcon").image, "Close", Close);
            clipName = new Label { style = { unityFontStyleAndWeight = FontStyle.Bold, overflow = Overflow.Hidden, textOverflow = TextOverflow.Ellipsis } };
            time = new Label { style = { fontSize = 10f, flexShrink = 0f, marginLeft = 4f } };
            var top = VAPUI.Row(play, stop, VAPUI.Grow(clipName), time, close);
            top.style.height = VAPUI.Line;
            clipName.style.marginLeft = 4f;
            slider = new Slider(0f, 1f) { style = { marginLeft = 0f, marginRight = 0f, marginTop = 6f, marginBottom = 0f } };
            slider.RegisterValueChangedCallback(change => Seek(change.newValue));
            bar.Add(top);
            bar.Add(slider);
            tick = bar.schedule.Execute(Update).Every(50);
            tick.Pause();
            Root.RegisterCallback<DetachFromPanelEvent>(_ => Close());
            Selection.selectionChanged += Close;
            AssemblyReloadEvents.beforeAssemblyReload += Close;
        }

        internal void Play(AudioClip next) {
            if (next == null) {
                return;
            }
            Stop();
            clip = next;
            clipName.text = clip.name;
            slider.highValue = Mathf.Max(clip.length, 0.01f);
            slider.SetValueWithoutNotify(0f);
            Attach();
            Start(0);
        }

        void Start(int sample) {
            Call("PlayPreviewClip", clip, sample, false);
            playing = true;
            paused = false;
            tick.Resume();
            Show();
        }

        void Toggle() {
            if (clip == null) {
                return;
            }
            if (playing) {
                Call("PausePreviewClip");
                playing = false;
                paused = true;
                tick.Pause();
            } else if (paused) {
                Call("SetPreviewClipSamplePosition", clip, Sample(slider.value));
                Call("ResumePreviewClip");
                playing = true;
                paused = false;
                tick.Resume();
            } else {
                Start(Sample(slider.value));
            }
            Show();
        }

        void Stop() {
            if (playing || paused) {
                Call("StopAllPreviewClips");
            }
            playing = false;
            paused = false;
            tick?.Pause();
            if (slider != null) {
                slider.SetValueWithoutNotify(0f);
            }
            Show();
        }

        void Attach() {
            if (bar.parent != null) {
                return;
            }
            scroll = Root.GetFirstAncestorOfType<ScrollView>();
            if (scroll == null || scroll.parent == null) {
                bar.style.position = Position.Relative;
                bar.style.left = bar.style.right = bar.style.bottom = 0f;
                bar.style.marginTop = 6f;
                Root.Add(bar);
                return;
            }
            scroll.parent.Add(bar);
            scroll.contentContainer.style.paddingBottom = 62f;
        }

        void Close() {
            Stop();
            clip = null;
            if (scroll != null) {
                scroll.contentContainer.style.paddingBottom = StyleKeyword.Null;
                scroll = null;
            }
            bar.RemoveFromHierarchy();
            if (Root.panel == null) {
                Selection.selectionChanged -= Close;
                AssemblyReloadEvents.beforeAssemblyReload -= Close;
            }
        }

        void Seek(float seconds) {
            if (clip != null && (playing || paused)) {
                Call("SetPreviewClipSamplePosition", clip, Sample(seconds));
            }
            Show();
        }

        int Sample(float seconds) => clip != null ? Mathf.Clamp(Mathf.RoundToInt(seconds * clip.frequency), 0, Mathf.Max(0, clip.samples - 1)) : 0;

        void Update() {
            if (clip == null || !(Call("IsPreviewClipPlaying") is bool active) || !active) {
                Stop();
                return;
            }
            if (Call("GetPreviewClipSamplePosition") is int sample && clip.frequency > 0) {
                slider.SetValueWithoutNotify((float)sample / clip.frequency);
            }
            Show();
        }

        void Show() {
            if (play == null || clip == null) {
                return;
            }
            play.Q<Image>().image = Icon(playing ? "PauseButton" : "PlayButton");
            play.tooltip = playing ? "Pause" : "Play";
            time.text = Format(slider.value) + " / " + Format(clip.length);
        }

        static string Format(float seconds) {
            int minutes = Mathf.FloorToInt(seconds / 60f);
            return minutes + ":" + (seconds - minutes * 60f).ToString("00.0", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
