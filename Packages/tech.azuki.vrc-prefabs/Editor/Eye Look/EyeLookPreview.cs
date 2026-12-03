#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

namespace VAP.Editor {
    [InitializeOnLoad]
    internal static class EyeLookPreview {
        static readonly string[] Rotation = { "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w" };

        static Animator animator;
        static GameObject skeleton;
        static HumanPoseHandler handler;
        static AnimationClip clip;
        static (Transform copy, string path)[] eyes;
        static bool ownsAnimationMode;
        static readonly List<Object> made = new List<Object>();
        static GameObject shapeRoot;
        static List<(string path, SkinnedMeshRenderer copy, SkinnedMeshRenderer target)> shapeMeshes = new List<(string, SkinnedMeshRenderer, SkinnedMeshRenderer)>();
        static PlayableGraph graph;
        static AnimatorControllerPlayable playable;
        static string[] looks;
        static string[] raw;
        static string[] fades;
        static string[] previewShapes = new string[0];
        static List<(string shape, float left, float right, bool all)> tests = new List<(string, float, float, bool)>();
        static List<(SkinnedMeshRenderer mesh, string[] shapes)> testMeshes = new List<(SkinnedMeshRenderer, string[])>();
        static Dictionary<string, Dictionary<string, float>> weights = new Dictionary<string, Dictionary<string, float>>();
        static AnimationClip shapeClip;
        static Dictionary<string, float> pupils = new Dictionary<string, float>();
        static float[] lastLook;
        static List<(string muscle, float value)> lastMuscles;

        internal static VAPEyeLook Owner { get; private set; }
        internal static bool Active => animator != null;

        static EyeLookPreview() {
            EditorApplication.playModeStateChanged += state => {
                if (state == PlayModeStateChange.ExitingEditMode) {
                    Stop();
                }
            };
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            EditorApplication.hierarchyChanged += () => {
                if (Active && (Owner == null || animator == null)) {
                    Stop();
                }
            };
        }

        internal static bool Start(VAPEyeLook owner, Animator target) {
            Stop();
            if (owner == null || target == null || target.avatar == null || !target.avatar.isHuman || AnimationMode.InAnimationMode()) {
                return false;
            }
            Owner = owner;
            animator = target;
            skeleton = Copy(target.transform, null);
            handler = new HumanPoseHandler(target.avatar, skeleton.transform);
            eyes = new[] { HumanBodyBones.LeftEye, HumanBodyBones.RightEye }
                .Select(bone => target.GetBoneTransform(bone))
                .Where(t => t != null)
                .Select(t => {
                    string path = AnimationUtility.CalculateTransformPath(t, target.transform);
                    return (skeleton.transform.Find(path), path);
                })
                .Where(e => e.Item1 != null)
                .ToArray();
            foreach (var (copy, path) in eyes) {
                restRotations[path] = copy.localRotation;
            }
            clip = new AnimationClip { name = "VAP Eye Look Preview", hideFlags = HideFlags.HideAndDontSave };
            StartShapes(target);
            AnimationMode.StartAnimationMode();
            ownsAnimationMode = true;
            return true;
        }

        static void StartShapes(Animator target) {
            var names = EyeLookBuild.ShapeNames(Owner);
            previewShapes = names.Values.Distinct().ToArray();
            var meshes = EyeLookBuild.ShapeMeshes(target.gameObject, names.Values);
            var controller = EyeLookBuild.PreviewShapes(made, meshes, names, out raw, out looks, out fades);
            foreach (var o in made) {
                o.hideFlags = HideFlags.HideAndDontSave;
            }
            shapeRoot = new GameObject("VAP Eye Look Preview") { hideFlags = HideFlags.HideAndDontSave };
            var shapeAnimator = shapeRoot.AddComponent<Animator>();
            shapeMeshes = new List<(string, SkinnedMeshRenderer, SkinnedMeshRenderer)>();
            foreach (var (path, mesh) in meshes) {
                var real = target.transform.Find(path);
                var renderer = real != null ? real.GetComponent<SkinnedMeshRenderer>() : null;
                if (renderer == null) {
                    continue;
                }
                var parent = shapeRoot.transform;
                foreach (var part in path.Split('/')) {
                    var next = parent.Find(part);
                    if (next == null) {
                        next = new GameObject(part) { hideFlags = HideFlags.HideAndDontSave }.transform;
                        next.SetParent(parent, false);
                    }
                    parent = next;
                }
                var copy = parent.gameObject.AddComponent<SkinnedMeshRenderer>();
                copy.sharedMesh = mesh;
                copy.enabled = false;
                shapeMeshes.Add((path, copy, renderer));
            }
            graph = PlayableGraph.Create("VAP Eye Look Preview");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            playable = AnimatorControllerPlayable.Create(graph, controller);
            AnimationPlayableOutput.Create(graph, "VAP Eye Look Preview", shapeAnimator).SetSourcePlayable(playable);
            shapeClip = new AnimationClip { name = "VAP Eye Look Preview Shapes", hideFlags = HideFlags.HideAndDontSave };
        }

        internal static float[] Evaluate(float[] look) {
            var limited = new float[look.Length];
            lastLook = (float[])look.Clone();
            weights = new Dictionary<string, Dictionary<string, float>>();
            if (!graph.IsValid()) {
                return limited;
            }
            for (int i = 0; i < raw.Length && i < look.Length; i++) {
                playable.SetFloat(raw[i], look[i]);
            }
            playable.SetFloat(fades[0], Mathf.Clamp01(tests.Where(t => !t.all).Sum(t => t.left)));
            playable.SetFloat(fades[1], Mathf.Clamp01(tests.Where(t => !t.all).Sum(t => t.right)));
            playable.SetFloat(fades[2], Mathf.Clamp01(tests.Where(t => t.all).Sum(t => t.left)));
            playable.SetFloat(fades[3], Mathf.Clamp01(tests.Where(t => t.all).Sum(t => t.right)));
            for (int i = 0; i < 3; i++) {
                graph.Evaluate(0f);
            }
            for (int i = 0; i < looks.Length && i < limited.Length; i++) {
                limited[i] = playable.GetFloat(looks[i]);
            }
            foreach (var (path, copy, _) in shapeMeshes) {
                var values = new Dictionary<string, float>();
                foreach (var shape in previewShapes) {
                    int index = copy.sharedMesh.GetBlendShapeIndex(shape);
                    if (index >= 0) {
                        values[shape] = copy.GetBlendShapeWeight(index);
                    }
                }
                weights[path] = values;
            }
            return limited;
        }

        internal static string TestKey => string.Join("|", tests.Select(t => $"{t.shape}:{t.left}:{t.right}:{t.all}"));

        internal static void Test(IEnumerable<(string shape, float left, float right, bool all)> next) {
            if (!Active) {
                return;
            }
            bool had = tests.Count > 0;
            tests = next.Where(t => !string.IsNullOrEmpty(t.shape)).Select(t => (t.shape, Mathf.Clamp01(t.left), Mathf.Clamp01(t.right), t.all)).ToList();
            var shapes = tests.Select(t => t.shape).Distinct().ToList();
            testMeshes = shapes.Count == 0 ? new List<(SkinnedMeshRenderer, string[])>() : animator.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Where(r => r.sharedMesh != null)
                .Select(r => (r, shapes.Where(x => r.sharedMesh.GetBlendShapeIndex(x) >= 0).ToArray()))
                .Where(x => x.Item2.Length > 0).ToList();
            if (had) {
                StopAnimationModeSamples();
            }
            if (lastLook != null && lastMuscles != null) {
                Evaluate(lastLook);
                Apply(lastMuscles);
            }
        }

        internal static void Pupils(Dictionary<string, float> weights) {
            if (!Active) {
                return;
            }
            weights = weights ?? new Dictionary<string, float>();
            if (pupils.Keys.Any(k => !weights.ContainsKey(k))) {
                StopAnimationModeSamples();
            }
            pupils = weights;
        }

        static void StopAnimationModeSamples() {
            if (ownsAnimationMode && AnimationMode.InAnimationMode()) {
                AnimationMode.StopAnimationMode();
                AnimationMode.StartAnimationMode();
            }
        }

        static GameObject Copy(Transform source, Transform parent) {
            var go = new GameObject(source.name) { hideFlags = HideFlags.HideAndDontSave };
            var t = go.transform;
            if (parent != null) {
                t.SetParent(parent, false);
            }
            t.localPosition = source.localPosition;
            t.localRotation = source.localRotation;
            t.localScale = source.localScale;
            foreach (Transform child in source) {
                Copy(child, t);
            }
            return go;
        }

        internal static void Apply(IList<(string muscle, float value)> muscles) {
            if (!Active) {
                return;
            }
            lastMuscles = muscles.ToList();
            var pose = new HumanPose();
            handler.GetHumanPose(ref pose);
            foreach (var (muscle, value) in muscles) {
                int index = Array.IndexOf(HumanTrait.MuscleName, muscle);
                if (index >= 0) {
                    pose.muscles[index] = value;
                }
            }
            handler.SetHumanPose(ref pose);
            AnimationMode.BeginSampling();
            foreach (var (copy, path) in eyes) {
                var eye = animator.transform.Find(path);
                if (eye == null) {
                    continue;
                }
                var q = copy.localRotation;
                float[] values = { q.x, q.y, q.z, q.w };
                clip.ClearCurves();
                for (int i = 0; i < Rotation.Length; i++) {
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), Rotation[i]), AnimationCurve.Constant(0f, 1f, values[i]));
                }
                AnimationMode.SampleAnimationClip(eye.gameObject, clip, 0f);
            }
            foreach (var (path, _, target) in shapeMeshes) {
                if (target == null || !weights.TryGetValue(path, out var values) || values.Count == 0) {
                    continue;
                }
                shapeClip.ClearCurves();
                foreach (var pair in values) {
                    AnimationUtility.SetEditorCurve(shapeClip, EditorCurveBinding.FloatCurve("", typeof(SkinnedMeshRenderer), "blendShape." + pair.Key), AnimationCurve.Constant(0f, 1f, pair.Value));
                }
                AnimationMode.SampleAnimationClip(target.gameObject, shapeClip, 0f);
            }
            foreach (var (target, testing) in testMeshes) {
                if (target == null) {
                    continue;
                }
                shapeClip.ClearCurves();
                foreach (string shape in testing) {
                    AnimationUtility.SetEditorCurve(shapeClip, EditorCurveBinding.FloatCurve("", typeof(SkinnedMeshRenderer), "blendShape." + shape), AnimationCurve.Constant(0f, 1f, 100f));
                }
                foreach (var (path, _, mesh) in shapeMeshes) {
                    if (mesh == target && weights.TryGetValue(path, out var values)) {
                        foreach (var pair in values) {
                            if (!testing.Contains(pair.Key)) {
                                AnimationUtility.SetEditorCurve(shapeClip, EditorCurveBinding.FloatCurve("", typeof(SkinnedMeshRenderer), "blendShape." + pair.Key), AnimationCurve.Constant(0f, 1f, pair.Value));
                            }
                        }
                    }
                }
                AnimationMode.SampleAnimationClip(target.gameObject, shapeClip, 0f);
            }
            if (pupils.Count > 0) {
                foreach (var target in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true)) {
                    if (target.sharedMesh == null) {
                        continue;
                    }
                    shapeClip.ClearCurves();
                    bool any = false;
                    foreach (var pair in pupils) {
                        if (target.sharedMesh.GetBlendShapeIndex(pair.Key) >= 0) {
                            AnimationUtility.SetEditorCurve(shapeClip, EditorCurveBinding.FloatCurve("", typeof(SkinnedMeshRenderer), "blendShape." + pair.Key), AnimationCurve.Constant(0f, 1f, pair.Value));
                            any = true;
                        }
                    }
                    if (any) {
                        AnimationMode.SampleAnimationClip(target.gameObject, shapeClip, 0f);
                    }
                }
            }
            AnimationMode.EndSampling();
            SceneView.RepaintAll();
        }

        internal static void RestoreInto(GameObject copy) {
            if (!Active || copy == null) {
                return;
            }
            foreach (var pair in restRotations) {
                var target = copy.transform.Find(pair.Key);
                if (target != null) {
                    target.localRotation = pair.Value;
                }
            }
        }

        static readonly Dictionary<string, Quaternion> restRotations = new Dictionary<string, Quaternion>();

        internal static void Stop() {
            if (ownsAnimationMode && AnimationMode.InAnimationMode()) {
                AnimationMode.StopAnimationMode();
            }
            ownsAnimationMode = false;
            handler?.Dispose();
            handler = null;
            if (skeleton != null) {
                Object.DestroyImmediate(skeleton);
            }
            skeleton = null;
            if (clip != null) {
                Object.DestroyImmediate(clip);
            }
            clip = null;
            if (graph.IsValid()) {
                graph.Destroy();
            }
            if (shapeRoot != null) {
                Object.DestroyImmediate(shapeRoot);
            }
            shapeRoot = null;
            shapeMeshes = new List<(string, SkinnedMeshRenderer, SkinnedMeshRenderer)>();
            looks = null;
            raw = null;
            weights = new Dictionary<string, Dictionary<string, float>>();
            if (shapeClip != null) {
                Object.DestroyImmediate(shapeClip);
            }
            shapeClip = null;
            foreach (var o in made) {
                if (o != null) {
                    Object.DestroyImmediate(o, true);
                }
            }
            made.Clear();
            eyes = null;
            animator = null;
            Owner = null;
            restRotations.Clear();
            tests = new List<(string, float, float, bool)>();
            testMeshes = new List<(SkinnedMeshRenderer, string[])>();
            pupils = new Dictionary<string, float>();
            fades = null;
            lastLook = null;
            lastMuscles = null;
            SceneView.RepaintAll();
        }
    }

    internal class EyeLookBuildRequested : VRC.SDKBase.Editor.BuildPipeline.IVRCSDKBuildRequestedCallback {
        public int callbackOrder => -1000;

        public bool OnBuildRequested(VRC.SDKBase.Editor.BuildPipeline.VRCSDKRequestedBuildType requestedBuildType) {
            EyeLookPreview.Stop();
            return true;
        }
    }
}
#endif
