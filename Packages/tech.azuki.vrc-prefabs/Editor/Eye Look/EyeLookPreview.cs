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
        static SkinnedMeshRenderer shapeMesh;
        static SkinnedMeshRenderer body;
        static PlayableGraph graph;
        static AnimatorControllerPlayable playable;
        static string[] looks;
        static string[] raw;
        static Dictionary<string, float> weights = new Dictionary<string, float>();
        static AnimationClip shapeClip;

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
            var bodyTransform = target.transform.Find(EyeLookBuild.MeshPath);
            body = bodyTransform != null ? bodyTransform.GetComponent<SkinnedMeshRenderer>() : null;
            if (body != null && body.sharedMesh == null) {
                body = null;
            }
            var controller = EyeLookBuild.PreviewShapes(made, out raw, out looks);
            foreach (var o in made) {
                o.hideFlags = HideFlags.HideAndDontSave;
            }
            shapeRoot = new GameObject("VAP Eye Look Preview") { hideFlags = HideFlags.HideAndDontSave };
            var shapeAnimator = shapeRoot.AddComponent<Animator>();
            if (body != null) {
                var mesh = new GameObject(EyeLookBuild.MeshPath) { hideFlags = HideFlags.HideAndDontSave };
                mesh.transform.SetParent(shapeRoot.transform, false);
                shapeMesh = mesh.AddComponent<SkinnedMeshRenderer>();
                shapeMesh.sharedMesh = body.sharedMesh;
                shapeMesh.enabled = false;
            }
            graph = PlayableGraph.Create("VAP Eye Look Preview");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            playable = AnimatorControllerPlayable.Create(graph, controller);
            AnimationPlayableOutput.Create(graph, "VAP Eye Look Preview", shapeAnimator).SetSourcePlayable(playable);
            shapeClip = new AnimationClip { name = "VAP Eye Look Preview Shapes", hideFlags = HideFlags.HideAndDontSave };
        }

        internal static float[] Evaluate(float[] look) {
            var limited = new float[look.Length];
            weights = new Dictionary<string, float>();
            if (!graph.IsValid()) {
                return limited;
            }
            for (int i = 0; i < raw.Length && i < look.Length; i++) {
                playable.SetFloat(raw[i], look[i]);
            }
            for (int i = 0; i < 3; i++) {
                graph.Evaluate(0f);
            }
            for (int i = 0; i < looks.Length && i < limited.Length; i++) {
                limited[i] = playable.GetFloat(looks[i]);
            }
            if (shapeMesh != null) {
                foreach (var shape in EyeLookBuild.BlendShapes) {
                    int index = shapeMesh.sharedMesh.GetBlendShapeIndex(shape);
                    if (index >= 0) {
                        weights[shape] = shapeMesh.GetBlendShapeWeight(index);
                    }
                }
            }
            return limited;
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
            if (body != null && weights.Count > 0) {
                shapeClip.ClearCurves();
                foreach (var pair in weights) {
                    AnimationUtility.SetEditorCurve(shapeClip, EditorCurveBinding.FloatCurve("", typeof(SkinnedMeshRenderer), "blendShape." + pair.Key), AnimationCurve.Constant(0f, 1f, pair.Value));
                }
                AnimationMode.SampleAnimationClip(body.gameObject, shapeClip, 0f);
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
            shapeMesh = null;
            body = null;
            looks = null;
            raw = null;
            weights = new Dictionary<string, float>();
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
            SceneView.RepaintAll();
        }
    }
}
#endif
