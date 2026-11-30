#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;
#if VAP_NDMF
using nadena.dev.ndmf;
#endif
using Object = UnityEngine.Object;

#if VAP_NDMF
[assembly: ExportsPlugin(typeof(VAP.Editor.EyeLookPlugin))]
#endif

namespace VAP.Editor {
    internal enum OldPrefab { BetterBlink, EyeRotation, }

    internal static class EyeLookBuild {
        const string Log = "[VAP VRC Eye Look] ";
        internal const float Open = 0.75f;
        internal const float Closed = 0f;
        internal static readonly string[] BlendShapes = {
            "EyeLookUpLeft", "EyeLookDownLeft", "EyeLookInLeft", "EyeLookOutLeft",
            "EyeLookUpRight", "EyeLookDownRight", "EyeLookInRight", "EyeLookOutRight",
            "EyeLookUpLeftRotate", "EyeLookDownLeftRotate", "EyeLookInLeftRotate", "EyeLookOutLeftRotate",
            "EyeLookUpRightRotate", "EyeLookDownRightRotate", "EyeLookInRightRotate", "EyeLookOutRightRotate",
        };
        const string Weight = "FXWeight";
        const string BlinkDouble = "Driver/BlinkDouble";
        const string BlinkWeight = "Proxy/BlinkWeight";
        const string SingleFramePath = "Packages/tech.azuki.vrc-prefabs/Assets/Common/Single Frame.anim";

        static readonly Dictionary<string, OldPrefab> OldControllers = new Dictionary<string, OldPrefab> {
            { "86724681e47323a4bba3b3b40065ff79", OldPrefab.BetterBlink },
            { "4ee91caa633529640bf0971e087d68d4", OldPrefab.EyeRotation },
            { "d6a52cd9c9e0546459ac30f22aea6637", OldPrefab.EyeRotation },
        };

        static readonly Dictionary<string, OldPrefab> OldPrefabAssets = new Dictionary<string, OldPrefab> {
            { "403e388ac974f8c49a7f6e20989139b4", OldPrefab.BetterBlink },
            { "e0d932ed363f7c846819c708794eda5c", OldPrefab.EyeRotation },
        };

        internal static readonly Dictionary<OldPrefab, string> OldChanges = new Dictionary<OldPrefab, string> {
            { OldPrefab.BetterBlink, "old blink names, adds VAP/BlinkLeft, VAP/BlinkRight, VAP/FT/EyeLidLeft and VAP/FT/EyeLidRight" },
            { OldPrefab.EyeRotation, "old eye rotation names, adds VAP/FT/EyeLeftX, EyeLeftY, EyeRightX and EyeRightY" },
        };

        const OldPrefab Blink = OldPrefab.BetterBlink;
        const OldPrefab Rotation = OldPrefab.EyeRotation;

        internal static readonly (string key, string name, string oldName, OldPrefab? owner, string group, string type, string range)[] Fields = {
            ("sens", "UserEyeTrackingSensitivity", "UserEyeTrackingSensitivity", null, "Expression Parameters Inputs", "Float", "0 to 1"),
            ("derp", "EyeLook/Derp", "Derp", Rotation, "Expression Parameters Inputs", "Float", "0 to 1"),
            ("blink", "EyeLook/Blinking", "BlinkActive", Blink, "Expression Parameters Inputs", "Bool", "Off or On"),
            ("overL", "VAP/EyeLook/ShutLidLeft", "VAP/BlinkLeftOverride", Blink, "Animator Parameters Inputs", "Float", "0 to 1"),
            ("overR", "VAP/EyeLook/ShutLidRight", "VAP/BlinkRightOverride", Blink, "Animator Parameters Inputs", "Float", "0 to 1"),
            ("easeL", "VAP/EyeLook/LeftEaseOut", "VAP/EyeLook/LeftEaseOut", null, "Animator Parameters Inputs", "Float", "0 to 1"),
            ("easeR", "VAP/EyeLook/RightEaseOut", "VAP/EyeLook/RightEaseOut", null, "Animator Parameters Inputs", "Float", "0 to 1"),
            ("vEaseL", "VAP/EyeLook/LeftVerticalEaseOut", "VAP/EyeLook/LeftVerticalEaseOut", null, "Animator Parameters Inputs", "Float", "0 to 1"),
            ("vEaseR", "VAP/EyeLook/RightVerticalEaseOut", "VAP/EyeLook/RightVerticalEaseOut", null, "Animator Parameters Inputs", "Float", "0 to 1"),
            ("oLX", "VAP/EyeLeftX", "VAP/EyeLeftX", null, "Animator Parameter Outputs", "Float", "-1 to 1"),
            ("oLY", "VAP/EyeLeftY", "VAP/EyeLeftY", null, "Animator Parameter Outputs", "Float", "-1 to 1"),
            ("oRX", "VAP/EyeRightX", "VAP/EyeRightX", null, "Animator Parameter Outputs", "Float", "-1 to 1"),
            ("oRY", "VAP/EyeRightY", "VAP/EyeRightY", null, "Animator Parameter Outputs", "Float", "-1 to 1"),
            ("oLidL", "VAP/EyeLidLeft", "VAP/EyeLidLeft", null, "Animator Parameter Outputs", "Float", "0 to 1"),
            ("oLidR", "VAP/EyeLidRight", "VAP/EyeLidRight", null, "Animator Parameter Outputs", "Float", "0 to 1"),
            ("blinkL", null, "VAP/BlinkLeft", Blink, "Animator Parameter Outputs", "Float", "0 to 1"),
            ("blinkR", null, "VAP/BlinkRight", Blink, "Animator Parameter Outputs", "Float", "0 to 1"),
            ("ftLidL", null, "VAP/FT/EyeLidLeft", Blink, "Animator Parameter Outputs", "Float", "0 to 1"),
            ("ftLidR", null, "VAP/FT/EyeLidRight", Blink, "Animator Parameter Outputs", "Float", "0 to 1"),
            ("ftLX", null, "VAP/FT/EyeLeftX", Rotation, "Animator Parameter Outputs", "Float", "-1 to 1"),
            ("ftLY", null, "VAP/FT/EyeLeftY", Rotation, "Animator Parameter Outputs", "Float", "-1 to 1"),
            ("ftRX", null, "VAP/FT/EyeRightX", Rotation, "Animator Parameter Outputs", "Float", "-1 to 1"),
            ("ftRY", null, "VAP/FT/EyeRightY", Rotation, "Animator Parameter Outputs", "Float", "-1 to 1"),
        };

        internal static string Used((string key, string name, string oldName, OldPrefab? owner, string group, string type, string range) f, ICollection<OldPrefab> found) =>
            f.owner.HasValue && found.Contains(f.owner.Value) ? f.oldName : f.name;

        static string Name(string key, ICollection<OldPrefab> found) => Used(Fields.First(f => f.key == key), found);

        class Names {
            internal string bLX, bRX, bY, bLidL, bLidR;
            internal string rLX, rLY, rRX, rRY;
            internal string track, sens, derp, blink, overL, overR, easeL, easeR, vEaseL, vEaseR;
            internal string oLX, oLY, oRX, oRY, oLidL, oLidR;
            internal string blinkL, blinkR;
            internal string ftLX, ftLY, ftRX, ftRY, ftLidL, ftLidR;
        }

        static Names Resolve(ICollection<OldPrefab> old) => new Names {
            bLX = "EyeLeftXForward",
            bRX = "EyeRightXForward",
            bY = "EyeYForward",
            rLX = "Driver/EyeLeftX",
            rLY = "Driver/EyeLeftY",
            rRX = "Driver/EyeRightX",
            rRY = "Driver/EyeRightY",
            bLidL = "EyeLidLeftForward",
            bLidR = "EyeLidRightForward",
            track = "UserEyeTracking",
            sens = Name("sens", old),
            derp = Name("derp", old),
            blink = Name("blink", old),
            overL = Name("overL", old),
            overR = Name("overR", old),
            easeL = Name("easeL", old),
            easeR = Name("easeR", old),
            vEaseL = Name("vEaseL", old),
            vEaseR = Name("vEaseR", old),
            oLX = Name("oLX", old),
            oLY = Name("oLY", old),
            oRX = Name("oRX", old),
            oRY = Name("oRY", old),
            oLidL = Name("oLidL", old),
            oLidR = Name("oLidR", old),
            blinkL = Name("blinkL", old),
            blinkR = Name("blinkR", old),
            ftLX = Name("ftLX", old),
            ftLY = Name("ftLY", old),
            ftRX = Name("ftRX", old),
            ftRY = Name("ftRY", old),
            ftLidL = Name("ftLidL", old),
            ftLidR = Name("ftLidR", old),
        };

        static IEnumerable<OldPrefab> OldVRCFury(Component vf) {
            foreach (var c in ControllerCopy.FullControllers(vf)) {
                if (OldControllers.TryGetValue(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(c)), out var kind)) {
                    yield return kind;
                }
            }
        }

        static bool IsOldVRCFury(Component vf) => OldVRCFury(vf).Any();

        internal static List<(GameObject go, OldPrefab kind)> OldPrefabs(GameObject avatarRoot) {
            var vfType = VRCFuryWrap.FindType(VRCFuryWrap.VRCFuryType);
            var found = new List<(GameObject, OldPrefab)>();
            foreach (var t in avatarRoot.GetComponentsInChildren<Transform>(true)) {
                var go = t.gameObject;
                var kinds = new HashSet<OldPrefab>();
                if (PrefabUtility.IsAnyPrefabInstanceRoot(go)) {
                    var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
                    if (source != null && OldPrefabAssets.TryGetValue(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source)), out var kind)) {
                        kinds.Add(kind);
                    }
                }
                if (vfType != null) {
                    foreach (var vf in go.GetComponents(vfType)) {
                        kinds.UnionWith(OldVRCFury(vf));
                    }
                }
                foreach (var kind in kinds.OrderBy(k => k)) {
                    found.Add((go, kind));
                }
            }
            return found;
        }

        internal static void Process(GameObject avatarRoot, Action<Object> saveAsset) {
            var all = VAPAvatar.RootFirst(avatarRoot.GetComponentsInChildren<VAPEyeLook>(true)).ToList();
            if (all.Count == 0) {
                return;
            }
            var c = all[0];
            EyeLookPreview.RestoreInto(avatarRoot);
            foreach (var other in all.Skip(1)) {
                Debug.LogWarning(Log + $"{other.name}: only one VRC Eye Look is used per avatar; skipped.", other);
            }

            var oldPrefabs = OldPrefabs(avatarRoot);
            var oldKinds = new HashSet<OldPrefab>(oldPrefabs.Select(o => o.kind));
            if (all.Any(x => x.oldBetterBlink)) {
                oldKinds.Add(OldPrefab.BetterBlink);
            }
            if (all.Any(x => x.oldEyeRotation)) {
                oldKinds.Add(OldPrefab.EyeRotation);
            }
            var oldObjects = oldPrefabs.Select(o => o.go).ToList();
            foreach (var path in all.SelectMany(x => x.oldPrefabPaths ?? new string[0])) {
                var t = avatarRoot.transform.Find(path);
                if (t != null && t != avatarRoot.transform) {
                    oldObjects.Add(t.gameObject);
                }
            }
            var oldType = VRCFuryWrap.FindType(VRCFuryWrap.VRCFuryType);
            foreach (var go in oldObjects.Distinct().ToList()) {
                Debug.Log(Log + $"Removed the old \"{go.name}\" prefab; VRC Eye Look replaces it.", c);
                var oldVFs = oldType == null ? new Component[0] : go.GetComponents(oldType).Where(IsOldVRCFury).ToArray();
                if (oldVFs.Length > 0) {
                    foreach (var x in go.GetComponents<Component>()) {
                        if (x is VAPFullController || x is VAPParameterBehaviors) {
                            Object.DestroyImmediate(x);
                        }
                    }
                }
                foreach (var vf in oldVFs) {
                    Object.DestroyImmediate(vf);
                }
                if (go.transform.childCount == 0 && go.GetComponents<Component>().Length == 1 && go != avatarRoot) {
                    Object.DestroyImmediate(go);
                }
            }

            var vfType = VRCFuryWrap.FindType(VRCFuryWrap.VRCFuryType);
            var feature = VRCFuryWrap.FindType(FullControllerSource.FeatureType);
            if (vfType == null || feature == null) {
                Debug.LogWarning(Log + "VRCFury is not installed; skipped.", c);
                foreach (var x in all) {
                    Object.DestroyImmediate(x);
                }
                return;
            }

            var n = Resolve(oldKinds);
            foreach (var kind in oldKinds.OrderBy(k => k)) {
                Debug.Log(Log + $"Old {kind} prefab found: {OldChanges[kind]}.", c);
            }
            var root = avatarRoot.transform;
            var descriptor = avatarRoot.GetComponent<VRCAvatarDescriptor>();
            var settings = descriptor != null ? descriptor.customEyeLookSettings : default;
            (string muscle, float min, float max)[] limits = null;
            if (descriptor != null) {
                var animator = avatarRoot.GetComponent<Animator>();
                if (VAPEyeLook.UsesDescriptor(descriptor)) {
                    limits = DescriptorLimits(settings);
                }
                var zero = new VRCAvatarDescriptor.CustomEyeLookSettings.EyeRotations { linked = true, left = Quaternion.identity, right = Quaternion.identity };
                descriptor.enableEyeLook = true;
                descriptor.enableFaceTracking = true;
                settings.leftEye = null;
                settings.rightEye = null;
                settings.eyeGazeMode = VRCAvatarDescriptor.CustomEyeLookSettings.EyeGazeMode.FaceTracking;
                settings.eyelidType = VRCAvatarDescriptor.EyelidType.FaceTracking;
                settings.eyesLookingStraight = zero;
                settings.eyesLookingUp = zero;
                settings.eyesLookingDown = zero;
                settings.eyesLookingLeft = zero;
                settings.eyesLookingRight = zero;
                descriptor.customEyeLookSettings = settings;
            }

            var meshes = ShapeMeshes(avatarRoot);

            var behaviors = c.gameObject.AddComponent<VAPParameterBehaviors>();
            behaviors.generateCorrectives = false;
            behaviors.parameterBehaviors = new List<VRCAvatarDescriptor.FaceTrackingParameterBehavior> {
                Behavior(n.bLX, "EyeLookInLeft - EyeLookOutLeft"),
                Behavior(n.bRX, "EyeLookOutRight - EyeLookInRight"),
                Behavior(n.bY, "(EyeLookUpLeft + EyeLookUpRight - EyeLookDownLeft - EyeLookDownRight) / 2"),
                Behavior(n.bLidL, "(1 - EyeClosedLeft) * 0.75 + EyeWideLeft * 0.25"),
                Behavior(n.bLidR, "(1 - EyeClosedRight) * 0.75 + EyeWideRight * 0.25"),
            };

            var made = new List<Object>();
            var builder = new Builder(n, meshes, made);
            if (limits != null) {
                ApplyLimits(avatarRoot, limits, saveAsset, c);
            }
            var fx = builder.Fx();
            var additive = builder.Additive();
            foreach (var o in made) {
                saveAsset?.Invoke(o);
            }

            var globals = new List<string> { n.bLX, n.bRX, n.bY, n.bLidL, n.bLidR, n.track, n.sens, n.derp, n.blink, n.overL, n.overR, n.easeL, n.easeR, n.vEaseL, n.vEaseR, n.oLX, n.oLY, n.oRX, n.oRY, n.oLidL, n.oLidR };
            if (n.blinkL != null) {
                globals.Add(n.blinkL);
                globals.Add(n.blinkR);
            }
            if (n.ftLX != null) {
                globals.AddRange(new[] { n.ftLX, n.ftLY, n.ftRX, n.ftRY });
            }
            if (n.ftLidL != null) {
                globals.AddRange(new[] { n.ftLidL, n.ftLidR });
            }
            AddFullController(c.gameObject, vfType, feature, globals.Distinct().ToList(),
                (fx, VRCAvatarDescriptor.AnimLayerType.FX), (additive, VRCAvatarDescriptor.AnimLayerType.Additive));
            if (descriptor != null) {
                Debug.Log(Log + "Turned on the descriptor's Eye Look and Face Tracking.", c);
            }
            Debug.Log(Log + $"Built eye look and blinking from \"{n.bLX}\", \"{n.bRX}\", \"{n.bY}\", \"{n.bLidL}\" and \"{n.bLidR}\" into \"{n.oLX}\", \"{n.oLY}\", \"{n.oRX}\", \"{n.oRY}\", \"{n.oLidL}\" and \"{n.oLidR}\".", c);

            foreach (var x in all) {
                Object.DestroyImmediate(x);
            }
        }

        internal static (string muscle, float min, float max)[] DescriptorLimits(VRCAvatarDescriptor.CustomEyeLookSettings s) {
            Quaternion Left(VRCAvatarDescriptor.CustomEyeLookSettings.EyeRotations r) => r.left;
            Quaternion Right(VRCAvatarDescriptor.CustomEyeLookSettings.EyeRotations r) => r.linked ? r.left : r.right;
            float Turn(Func<VRCAvatarDescriptor.CustomEyeLookSettings.EyeRotations, Quaternion> eye, VRCAvatarDescriptor.CustomEyeLookSettings.EyeRotations r) =>
                Quaternion.Angle(eye(s.eyesLookingStraight), eye(r));
            return new[] {
                ("Left Eye In-Out", -Turn(Left, s.eyesLookingRight), Turn(Left, s.eyesLookingLeft)),
                ("Left Eye Down-Up", -Turn(Left, s.eyesLookingDown), Turn(Left, s.eyesLookingUp)),
                ("Right Eye In-Out", -Turn(Right, s.eyesLookingLeft), Turn(Right, s.eyesLookingRight)),
                ("Right Eye Down-Up", -Turn(Right, s.eyesLookingDown), Turn(Right, s.eyesLookingUp)),
            };
        }

        static void ApplyLimits(GameObject avatarRoot, (string muscle, float min, float max)[] limits, Action<Object> saveAsset, Component c) {
            if (limits.All(l => Mathf.Abs(l.min) < 0.01f && Mathf.Abs(l.max) < 0.01f)) {
                Debug.LogWarning(Log + $"{c.name}: the descriptor's Rotation States are all 0, so the rig's eye limits are kept.", c);
                return;
            }
            var root = avatarRoot.transform;
            var animator = avatarRoot.GetComponent<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman) {
                Debug.LogWarning(Log + $"{c.name}: the avatar has no humanoid rig, so the eye limits weren't changed.", c);
                return;
            }
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var armature = hips != null ? hips.parent : null;
            if (armature == null || armature == root) {
                Debug.LogWarning(Log + $"{c.name}: the hips need a parent object under the avatar root, so the eye limits weren't changed.", c);
                return;
            }
            var old = animator.avatar;
            var human = old.humanDescription;
            var bones = human.human;
            foreach (var bone in new[] { HumanBodyBones.LeftEye, HumanBodyBones.RightEye }) {
                string humanName = HumanTrait.BoneName[(int)bone];
                int index = Array.FindIndex(bones, h => h.humanName == humanName);
                if (index < 0) {
                    continue;
                }
                var limit = bones[index].limit;
                var min = limit.useDefaultValues ? Vector3.zero : limit.min;
                var max = limit.useDefaultValues ? Vector3.zero : limit.max;
                for (int dof = 0; dof < 3; dof++) {
                    int muscle = HumanTrait.MuscleFromBone((int)bone, dof);
                    if (muscle < 0) {
                        continue;
                    }
                    string name = HumanTrait.MuscleName[muscle];
                    var match = limits.FirstOrDefault(l => l.muscle == name);
                    if (match.muscle == null) {
                        if (limit.useDefaultValues) {
                            min[dof] = HumanTrait.GetMuscleDefaultMin(muscle);
                            max[dof] = HumanTrait.GetMuscleDefaultMax(muscle);
                        }
                        continue;
                    }
                    min[dof] = match.min;
                    max[dof] = match.max;
                }
                limit.useDefaultValues = false;
                limit.min = min;
                limit.max = max;
                bones[index].limit = limit;
            }
            human.human = bones;
            var position = armature.localPosition;
            var rebuilt = FloorAdjusterBuild.BuildOnCleanCopy(root, armature, human, out string problem);
            armature.localPosition = position;
            if (rebuilt == null || !rebuilt.isValid || !rebuilt.isHuman) {
                Debug.LogError(Log + $"{c.name}: couldn't rebuild the humanoid rig, so the eye limits weren't changed" + (problem != null ? $" ({problem})" : "") + ".", c);
                return;
            }
            rebuilt.name = old.name + " (Eye Look)";
            saveAsset?.Invoke(rebuilt);
            animator.avatar = rebuilt;
            Debug.Log(Log + "Set the rig's eye limits from the descriptor's Rotation States: " +
                      string.Join(", ", limits.Select(l => $"{l.muscle} {l.min:0.#} to {l.max:0.#}")) + ".", c);
        }

        internal static List<(string path, Mesh mesh)> ShapeMeshes(GameObject root) =>
            root.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Where(r => r.sharedMesh != null && BlendShapes.Any(b => r.sharedMesh.GetBlendShapeIndex(b) >= 0))
                .Select(r => (AnimationUtility.CalculateTransformPath(r.transform, root.transform), r.sharedMesh))
                .ToList();

        internal static AnimatorController PreviewShapes(List<Object> made, List<(string path, Mesh mesh)> meshes, out string[] raw, out string[] looks) {
            var n = Resolve(new OldPrefab[0]);
            raw = new[] { n.rLX, n.rLY, n.rRX, n.rRY };
            looks = new[] { n.oLX, n.oLY, n.oRX, n.oRY };
            return new Builder(n, meshes, made).PreviewShapes();
        }

        static VRCAvatarDescriptor.FaceTrackingParameterBehavior Behavior(string output, string expression) => new VRCAvatarDescriptor.FaceTrackingParameterBehavior {
            targetMode = VRCAvatarDescriptor.ParameterBehaviorTargetMode.ForwardToAnimator,
            outputParameterName = output,
            combineMode = VRCAvatarDescriptor.ParameterBehaviorCombineMode.Custom,
            customExpression = expression,
            targetBlendSetName = "",
            targetBlendshapeName = "",
            weightBlendSetName = "",
            inputTrackingKeys = new int[0],
            inputTrackingKeyNames = new string[0],
            inputInverted = new bool[0],
        };

        static void AddFullController(GameObject owner, Type vfType, Type feature, List<string> globals, params (AnimatorController controller, VRCAvatarDescriptor.AnimLayerType type)[] controllers) {
            var list = controllers.Where(x => x.controller != null).ToList();
            var vf = owner.AddComponent(vfType);
            using var so = new SerializedObject(vf);
            so.FindProperty("content").managedReferenceValue = Activator.CreateInstance(feature, true);
            so.ApplyModifiedPropertiesWithoutUndo();
            so.Update();
            var content = so.FindProperty("content");
            var array = content.FindPropertyRelative("controllers");
            array.arraySize = list.Count;
            for (int i = 0; i < list.Count; i++) {
                var entry = array.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("controller.objRef").objectReferenceValue = list[i].controller;
                entry.FindPropertyRelative("type").intValue = (int)list[i].type;
            }
            var globalParams = content.FindPropertyRelative("globalParams");
            globalParams.arraySize = globals.Count;
            for (int i = 0; i < globals.Count; i++) {
                globalParams.GetArrayElementAtIndex(i).stringValue = globals[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        class Builder {
            readonly Names n;
            readonly List<(string path, Mesh mesh)> meshes;
            readonly List<Object> made;
            readonly Motion none;

            internal Builder(Names n, List<(string path, Mesh mesh)> meshes, List<Object> made) {
                this.n = n;
                this.meshes = meshes;
                this.made = made;
                none = AssetDatabase.LoadAssetAtPath<AnimationClip>(SingleFramePath);
            }

            T Made<T>(T o) where T : Object {
                o.hideFlags = HideFlags.HideInHierarchy;
                made.Add(o);
                return o;
            }

            AnimationClip Clip(string name, params (string path, Type type, string property, float value)[] curves) {
                var clip = Made(new AnimationClip { name = name });
                foreach (var (path, type, property, value) in curves) {
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, type, property), new AnimationCurve(new Keyframe(0f, value)));
                }
                return clip;
            }

            AnimationClip Aap(params (string parameter, float value)[] values) {
                var copies = new Dictionary<string, string>();
                if (n.ftLX != null) {
                    copies[n.oLX] = n.ftLX;
                    copies[n.oLY] = n.ftLY;
                    copies[n.oRX] = n.ftRX;
                    copies[n.oRY] = n.ftRY;
                }
                if (n.ftLidL != null) {
                    copies[n.oLidL] = n.ftLidL;
                    copies[n.oLidR] = n.ftLidR;
                }
                if (copies.Count > 0) {
                    values = values.Concat(values.Where(v => copies.ContainsKey(v.parameter)).Select(v => (copies[v.parameter], v.value))).ToArray();
                }
                return Clip("AAP " + string.Join(", ", values.Select(v => v.parameter + " " + v.value)), values.Select(v => ("", typeof(Animator), v.parameter, v.value)).ToArray());
            }

            AnimationClip Shape(params (string shape, float value)[] values) =>
                Clip(string.Join(" + ", values.Select(v => v.shape)), values.SelectMany(v => meshes.Where(m => m.mesh.GetBlendShapeIndex(v.shape) >= 0).Select(m => (m.path, typeof(SkinnedMeshRenderer), "blendShape." + v.shape, v.value))).ToArray());

            AnimationClip Muscle(params (string muscle, float value)[] values) =>
                Clip(string.Join(" + ", values.Select(v => v.muscle + " " + v.value)), values.Select(v => ("", typeof(Animator), v.muscle, v.value)).ToArray());

            BlendTree Tree(string name, BlendTreeType type, string x, string y = null) {
                var tree = Made(new BlendTree { name = name, blendType = type, useAutomaticThresholds = false });
                if (x != null) {
                    tree.blendParameter = x;
                }
                if (y != null) {
                    tree.blendParameterY = y;
                }
                return tree;
            }

            BlendTree Line(string name, string parameter, params (float threshold, Motion motion)[] children) {
                var tree = Tree(name, BlendTreeType.Simple1D, parameter);
                tree.children = children.Select(c => new ChildMotion { threshold = c.threshold, motion = c.motion ?? none, timeScale = 1f, directBlendParameter = Weight }).ToArray();
                return tree;
            }

            BlendTree Plane(string name, string x, string y, params (float x, float y, Motion motion)[] children) {
                var tree = Tree(name, BlendTreeType.FreeformCartesian2D, x, y);
                tree.children = children.Select(c => new ChildMotion { position = new Vector2(c.x, c.y), motion = c.motion ?? none, timeScale = 1f, directBlendParameter = Weight }).ToArray();
                return tree;
            }

            BlendTree Direct(string name, params Motion[] children) {
                var tree = Tree(name, BlendTreeType.Direct, null);
                tree.children = children.Select(m => new ChildMotion { motion = m ?? none, timeScale = 1f, directBlendParameter = Weight }).ToArray();
                return tree;
            }

            Motion[] LookMotions() {
                var leftX = Line("Eye Left X", n.bLX, (-1f, Aap((n.rLX, -1f))), (1f, Aap((n.rLX, 1f))));
                var rightX = Line("Eye Right X", n.track,
                    (0f, Line("Eye Right X Copy", n.bLX, (-1f, Aap((n.rRX, -1f))), (1f, Aap((n.rRX, 1f))))),
                    (1f, Line("Eye Right X Tracked", n.bRX, (-1f, Aap((n.rRX, -1f))), (1f, Aap((n.rRX, 1f))))));
                var y = Line("Eye Y", n.bY, (-1f, Aap((n.rLY, -1f), (n.rRY, -1f))), (1f, Aap((n.rLY, 1f), (n.rRY, 1f))));
                return new Motion[] { leftX, rightX, y };
            }

            BlendTree DerpTree() {
                var normal = Direct("Eye Rotation", LookMotions().Append(
                    Plane("Double Sensitivity", n.track, n.sens, (0f, 0f, null), (1f, 0f, null), (0f, 1f, null), (1f, 1f, Direct("Double", LookMotions())))).ToArray());
                var derp = Direct("Derp",
                    Line("Eye Left X", n.bLX, (-1f, Aap((n.rLX, -1f))), (4f, Aap((n.rLX, 1f)))),
                    Line("Eye Right X", n.bRX, (-4f, Aap((n.rRX, -1f))), (1f, Aap((n.rRX, 1f)))),
                    Line("Eye Left Y", n.bY, (-1.25f, Aap((n.rLY, -1f))), (1f, Aap((n.rLY, 1f)))),
                    Line("Eye Right Y", n.bY, (-1f, Aap((n.rRY, -1f))), (1.25f, Aap((n.rRY, 1f)))));
                return Line("Derp Rotation", n.derp, (0f, normal), (1f, derp));
            }

            internal const int LimitDirections = 16;

            Motion[] LimitTrees() => new Motion[] { LimitTree("Eye Left Limit", n.rLX, n.rLY, n.oLX, n.oLY), LimitTree("Eye Right Limit", n.rRX, n.rRY, n.oRX, n.oRY) };

            BlendTree LimitTree(string name, string x, string y, string outX, string outY) {
                var tree = Tree(name, BlendTreeType.SimpleDirectional2D, x, y);
                var children = new List<ChildMotion> { new ChildMotion { position = Vector2.zero, motion = Aap((outX, 0f), (outY, 0f)), timeScale = 1f, directBlendParameter = Weight } };
                for (int i = 0; i < LimitDirections; i++) {
                    float angle = i * Mathf.PI * 2f / LimitDirections;
                    var point = new Vector2(Round(Mathf.Cos(angle)), Round(Mathf.Sin(angle)));
                    children.Add(new ChildMotion { position = point, motion = Aap((outX, point.x), (outY, point.y)), timeScale = 1f, directBlendParameter = Weight });
                }
                tree.children = children.ToArray();
                return tree;
            }

            static float Round(float v) => Mathf.Round(v * 10000f) / 10000f;

            AnimationClip Reset() => Aap((n.rLX, 0f), (n.rRX, 0f), (n.rLY, 0f), (n.rRY, 0f));

            AnimatorController Controller(string name, params (string parameter, AnimatorControllerParameterType type, float value)[] parameters) {
                var controller = Made(new AnimatorController { name = name });
                foreach (var (parameter, type, value) in parameters.GroupBy(p => p.parameter).Select(g => g.First())) {
                    controller.AddParameter(new AnimatorControllerParameter {
                        name = parameter,
                        type = type,
                        defaultFloat = value,
                        defaultInt = (int)value,
                        defaultBool = value > 0f,
                    });
                }
                return controller;
            }

            (string, AnimatorControllerParameterType, float) F(string p, float v = 0f) => (p, AnimatorControllerParameterType.Float, v);

            AnimatorStateMachine Machine(string name) => Made(new AnimatorStateMachine { name = name, hideFlags = HideFlags.HideInHierarchy });

            AnimatorState State(AnimatorStateMachine machine, string name, Motion motion, Vector3 position) {
                var state = machine.AddState(name, position);
                state.motion = motion;
                state.writeDefaultValues = true;
                made.Add(state);
                return state;
            }

            void Transition(AnimatorState from, AnimatorState to, float? exitTime, params (AnimatorConditionMode mode, float threshold, string parameter)[] conditions) {
                var t = from.AddTransition(to);
                t.duration = 0f;
                t.hasFixedDuration = true;
                t.hasExitTime = exitTime.HasValue;
                t.exitTime = exitTime ?? 0f;
                foreach (var (mode, threshold, parameter) in conditions) {
                    t.AddCondition(mode, threshold, parameter);
                }
                made.Add(t);
            }

            void Driver(AnimatorState state, VRC_AvatarParameterDriver.ChangeType type, float value, float chance = 0f, float min = 0f, float max = 0f) {
                var driver = ScriptableObject.CreateInstance<VRCAvatarParameterDriver>();
                driver.hideFlags = HideFlags.HideInHierarchy;
                state.behaviours = new StateMachineBehaviour[] { driver };
                driver.parameters = new List<VRC_AvatarParameterDriver.Parameter> {
                    new VRC_AvatarParameterDriver.Parameter { type = type, name = BlinkDouble, value = value, chance = chance, valueMin = min, valueMax = max },
                };
                made.Add(driver);
            }

            AnimationClip Lid(float? left, float? right) {
                var values = new List<(string, float)>();
                if (left.HasValue) {
                    values.Add((n.oLidL, left.Value));
                    if (n.blinkL != null) {
                        values.Add((n.blinkL, Inverted(left.Value)));
                    }
                }
                if (right.HasValue) {
                    values.Add((n.oLidR, right.Value));
                    if (n.blinkR != null) {
                        values.Add((n.blinkR, Inverted(right.Value)));
                    }
                }
                return Aap(values.ToArray());
            }

            static float Inverted(float lid) => Mathf.Clamp01(1f - lid / Open);

            AnimatorControllerLayer BlinkLayer() {
                var machine = Machine("VAP Eye Look Blink");
                BlendTree Control() => Direct("Blink Control",
                    Line("Left Blink", n.overL, (0f, Lid(Open, null)), (1f, Lid(Closed, null))),
                    Line("Right Blink", n.overR, (0f, Lid(null, Open)), (1f, Lid(null, Closed))));
                var curve = Made(new AnimationClip { name = "Blink Curve" });
                AnimationUtility.SetEditorCurve(curve, EditorCurveBinding.FloatCurve("", typeof(Animator), BlinkWeight),
                    new AnimationCurve(new Keyframe(0f, 0f, 30f, 30f), new Keyframe(0.1f, 1f, 0f, -30f), new Keyframe(0.2f, 0f, 0f, 0f)));

                var idle = State(machine, "Idle", Control(), new Vector3(300f, 0f));
                var twice = State(machine, "Double Blink", Control(), new Vector3(300f, 200f));
                var blink = State(machine, "Start Blink", Direct("Blink", curve,
                    Line("Blink Weight", BlinkWeight, (0f, Control()), (1f, Lid(Closed, Closed)))), new Vector3(550f, 100f));
                var tracked = State(machine, "Eye Tracking", Direct("Eye Tracking",
                    Line("Left Eyelid", n.bLidL, (0f, Lid(0f, null)), (Open, Lid(Open, null)), (1f, Lid(1f, null))),
                    Line("Right Eyelid", n.bLidR, (0f, Lid(null, 0f)), (Open, Lid(null, Open)), (1f, Lid(null, 1f)))), new Vector3(50f, 100f));
                machine.defaultState = idle;
                Driver(idle, VRC_AvatarParameterDriver.ChangeType.Random, 0f, 0.25f, 0.5f, 1f);
                Driver(twice, VRC_AvatarParameterDriver.ChangeType.Set, 0f);
                Transition(idle, blink, null, (AnimatorConditionMode.If, 0f, n.blink), (AnimatorConditionMode.Less, 0.5f, n.bLidL), (AnimatorConditionMode.Less, 0.5f, n.bLidR));
                Transition(idle, tracked, null, (AnimatorConditionMode.Greater, 0.5f, n.track));
                Transition(twice, blink, null, (AnimatorConditionMode.Greater, 0f, Weight));
                Transition(blink, twice, 1f, (AnimatorConditionMode.If, 0f, BlinkDouble));
                Transition(blink, idle, 1f, (AnimatorConditionMode.IfNot, 0f, BlinkDouble), (AnimatorConditionMode.Greater, 0.5f, n.bLidL), (AnimatorConditionMode.Greater, 0.5f, n.bLidR));
                Transition(tracked, idle, null, (AnimatorConditionMode.Less, 0.5f, n.track));
                return new AnimatorControllerLayer { name = "VAP Eye Look Blink", defaultWeight = 0f, stateMachine = machine };
            }

            AnimatorControllerLayer Layer(string name, Motion motion) {
                var machine = Machine(name);
                machine.defaultState = State(machine, name, motion, new Vector3(300f, 0f));
                return new AnimatorControllerLayer { name = name, defaultWeight = 1f, stateMachine = machine };
            }

            BlendTree EaseOut(string name, string ease, string verticalEase, string x, string y, string down, string up, string minus, string plus) =>
                Line(name, ease,
                    (0f, Direct(name + " Shapes",
                        Line(name + " Vertical Ease Out", verticalEase,
                            (0f, Line(name + " Vertical", y, (-1f, Shape((down, 100f))), (0f, null), (1f, Shape((up, 100f))))),
                            (1f, null)),
                        Line(name + " Horizontal", x, (-1f, Shape((minus, 100f))), (0f, null), (1f, Shape((plus, 100f)))))),
                    (1f, null));

            Motion[] ShapeTrees() => new Motion[] {
                Direct("Left Eye Rotate",
                    Line("Left Eye Rotate Horizontal", n.oLX, (-1f, Shape(("EyeLookOutLeftRotate", 100f))), (0f, null), (1f, Shape(("EyeLookInLeftRotate", 100f)))),
                    Line("Left Eye Rotate Vertical", n.oLY, (-1f, Shape(("EyeLookDownLeftRotate", 100f))), (0f, null), (1f, Shape(("EyeLookUpLeftRotate", 100f))))),
                Direct("Right Eye Rotate",
                    Line("Right Eye Rotate Horizontal", n.oRX, (-1f, Shape(("EyeLookInRightRotate", 100f))), (0f, null), (1f, Shape(("EyeLookOutRightRotate", 100f)))),
                    Line("Right Eye Rotate Vertical", n.oRY, (-1f, Shape(("EyeLookDownRightRotate", 100f))), (0f, null), (1f, Shape(("EyeLookUpRightRotate", 100f))))),
                EaseOut("Eye Look Left", n.easeL, n.vEaseL, n.oLX, n.oLY, "EyeLookDownLeft", "EyeLookUpLeft", "EyeLookOutLeft", "EyeLookInLeft"),
                EaseOut("Eye Look Right", n.easeR, n.vEaseR, n.oRX, n.oRY, "EyeLookDownRight", "EyeLookUpRight", "EyeLookInRight", "EyeLookOutRight"),
            };

            internal AnimatorController Fx() {
                var trees = new List<Motion> { Reset(), DerpTree() };
                trees.AddRange(LimitTrees());
                trees.AddRange(ShapeTrees());
                var controller = Controller("VAP Eye Look FX", Parameters(true));
                controller.layers = new[] { BlinkLayer(), Layer("VAP Eye Look", Direct("VAP Eye Look", trees.ToArray())) };
                return controller;
            }

            internal AnimatorController PreviewShapes() {
                var controller = Controller("VAP Eye Look Preview",
                    F(Weight, 1f), F(n.rLX), F(n.rLY), F(n.rRX), F(n.rRY), F(n.oLX), F(n.oLY), F(n.oRX), F(n.oRY), F(n.easeL), F(n.easeR), F(n.vEaseL), F(n.vEaseR));
                controller.layers = new[] { Layer("VAP Eye Look Preview", Direct("VAP Eye Look Preview", LimitTrees().Concat(ShapeTrees()).ToArray())) };
                return controller;
            }

            internal AnimatorController Additive() {
                var controller = Controller("VAP Eye Look Additive", Parameters(false));
                var limits = LimitTrees();
                controller.layers = new[] {
                    Layer("VAP Eye Look Additive", Direct("VAP Eye Look Additive", Reset(), DerpTree(), limits[0], limits[1],
                        Plane("Eye Left Rotation", n.oLX, n.oLY,
                            (0f, 0f, Muscle(("Left Eye In-Out", 0f), ("Left Eye Down-Up", 0f))), (-1f, 0f, Muscle(("Left Eye In-Out", 1f))), (1f, 0f, Muscle(("Left Eye In-Out", -1f))),
                            (0f, 1f, Muscle(("Left Eye Down-Up", 1f))), (0f, -1f, Muscle(("Left Eye Down-Up", -1f))),
                            (-1f, 1f, Muscle(("Left Eye In-Out", 1f), ("Left Eye Down-Up", 1f))), (-1f, -1f, Muscle(("Left Eye In-Out", 1f), ("Left Eye Down-Up", -1f))),
                            (1f, -1f, Muscle(("Left Eye In-Out", -1f), ("Left Eye Down-Up", -1f))), (1f, 1f, Muscle(("Left Eye In-Out", -1f), ("Left Eye Down-Up", 1f)))),
                        Plane("Eye Right Rotation", n.oRX, n.oRY,
                            (0f, 0f, Muscle(("Right Eye In-Out", 0f), ("Right Eye Down-Up", 0f))), (1f, 0f, Muscle(("Right Eye In-Out", 1f))), (-1f, 0f, Muscle(("Right Eye In-Out", -1f))),
                            (0f, 1f, Muscle(("Right Eye Down-Up", 1f))), (0f, -1f, Muscle(("Right Eye Down-Up", -1f))),
                            (1f, -1f, Muscle(("Right Eye In-Out", 1f), ("Right Eye Down-Up", -1f))), (1f, 1f, Muscle(("Right Eye In-Out", 1f), ("Right Eye Down-Up", 1f))),
                            (-1f, -1f, Muscle(("Right Eye In-Out", -1f), ("Right Eye Down-Up", -1f))), (-1f, 1f, Muscle(("Right Eye In-Out", -1f), ("Right Eye Down-Up", 1f)))))),
                };
                return controller;
            }

            (string, AnimatorControllerParameterType, float)[] Parameters(bool fx) {
                var list = new List<(string, AnimatorControllerParameterType, float)> {
                    F(Weight, 1f), F(n.track), F(n.sens, 0.6f), F(n.derp), F(n.bLX), F(n.bRX), F(n.bY),
                    F(n.rLX), F(n.rLY), F(n.rRX), F(n.rRY), F(n.oLX), F(n.oLY), F(n.oRX), F(n.oRY),
                };
                if (n.ftLX != null) {
                    list.AddRange(new[] { F(n.ftLX), F(n.ftLY), F(n.ftRX), F(n.ftRY) });
                }
                if (fx) {
                    list.AddRange(new[] {
                        F(n.bLidL), F(n.bLidR), F(n.overL), F(n.overR), F(n.easeL), F(n.easeR), F(n.vEaseL), F(n.vEaseR),
                        F(n.oLidL, Open), F(n.oLidR, Open), F(BlinkWeight),
                        (n.blink, AnimatorControllerParameterType.Bool, 1f), (BlinkDouble, AnimatorControllerParameterType.Bool, 0f),
                    });
                }
                if (fx && n.blinkL != null) {
                    list.Add(F(n.blinkL));
                    list.Add(F(n.blinkR));
                }
                if (fx && n.ftLidL != null) {
                    list.Add(F(n.ftLidL, Open));
                    list.Add(F(n.ftLidR, Open));
                }
                return list.ToArray();
            }
        }
    }

#if VAP_NDMF
    public class EyeLookPlugin : Plugin<EyeLookPlugin> {
        public override string QualifiedName => "tech.azuki.vrc-prefabs.eye-look";
        public override string DisplayName => "VAP VRC Eye Look";

        protected override void Configure() {
            InPhase(BuildPhase.Transforming)
                .BeforePlugin("nadena.dev.modular-avatar")
                .BeforePlugin("tech.azuki.vrc-prefabs.play-audio-clips")
                .BeforePlugin("tech.azuki.vrc-prefabs.parameter-behaviors")
                .BeforePlugin("tech.azuki.vrc-prefabs.expressions")
                .Run("Build eye look and blinking", ctx =>
                    EyeLookBuild.Process(ctx.AvatarRootObject, o => ctx.AssetSaver.SaveAsset(o)));
        }
    }
#endif
}
#endif
