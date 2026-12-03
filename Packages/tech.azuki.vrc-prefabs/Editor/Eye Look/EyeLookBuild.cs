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
[assembly: ExportsPlugin(typeof(VAP.Editor.EyeLookFadePlugin))]
#endif

namespace VAP.Editor {
    internal enum OldPrefab { BetterBlink, EyeRotation, }

    internal static class EyeLookBuild {
        const string Log = "[VAP VRC Eye Look] ";
        const string FxName = "VAP Eye Look FX";
        internal const float Open = 0.75f;
        internal const float Closed = 0f;
        internal static readonly string[] ShapeFields = {
            nameof(VAPEyeLook.lookUpLeft), nameof(VAPEyeLook.lookDownLeft), nameof(VAPEyeLook.lookInLeft), nameof(VAPEyeLook.lookOutLeft),
            nameof(VAPEyeLook.lookUpRight), nameof(VAPEyeLook.lookDownRight), nameof(VAPEyeLook.lookInRight), nameof(VAPEyeLook.lookOutRight),
            nameof(VAPEyeLook.rotateUpLeft), nameof(VAPEyeLook.rotateDownLeft), nameof(VAPEyeLook.rotateInLeft), nameof(VAPEyeLook.rotateOutLeft),
            nameof(VAPEyeLook.rotateUpRight), nameof(VAPEyeLook.rotateDownRight), nameof(VAPEyeLook.rotateInRight), nameof(VAPEyeLook.rotateOutRight),
        };

        internal static Dictionary<string, string> ShapeNames(VAPEyeLook c) {
            var names = new Dictionary<string, string>();
            for (int i = 0; i < BlendShapes.Length; i++) {
                string custom = c != null ? typeof(VAPEyeLook).GetField(ShapeFields[i]).GetValue(c) as string : null;
                names[BlendShapes[i]] = string.IsNullOrEmpty(custom) ? BlendShapes[i] : custom;
            }
            return names;
        }

        internal static readonly string[] BlendShapes = {
            "EyeLookUpLeft", "EyeLookDownLeft", "EyeLookInLeft", "EyeLookOutLeft",
            "EyeLookUpRight", "EyeLookDownRight", "EyeLookInRight", "EyeLookOutRight",
            "EyeRotateUpLeft", "EyeRotateDownLeft", "EyeRotateInLeft", "EyeRotateOutLeft",
            "EyeRotateUpRight", "EyeRotateDownRight", "EyeRotateInRight", "EyeRotateOutRight",
        };
        internal const string Weight = ControllerCopy.DirectWeight;
        const string BlinkDouble = "Driver/BlinkDouble";
        const string BlinkWeight = "Proxy/BlinkWeight";
        const string SingleFramePath = "Packages/tech.azuki.vrc-prefabs/Assets/Common/Single Frame.anim";

        static readonly Dictionary<string, OldPrefab> OldControllers = new Dictionary<string, OldPrefab> {
            { "86724681e47323a4bba3b3b40065ff79", OldPrefab.BetterBlink },
            { "4ee91caa633529640bf0971e087d68d4", OldPrefab.EyeRotation },
            { "d6a52cd9c9e0546459ac30f22aea6637", OldPrefab.EyeRotation },
        };

        const OldPrefab Blink = OldPrefab.BetterBlink;
        const OldPrefab Rotation = OldPrefab.EyeRotation;

        internal static readonly (string key, string name, string oldName, OldPrefab? owner, string group, string type, string range)[] Fields = {
            ("sens", "UserEyeTrackingSensitivity", "UserEyeTrackingSensitivity", null, "Expression Parameters Inputs", "Float", "0 to 1"),
            ("derp", "EyeLook/Derp", "Derp", Rotation, "Expression Parameters Inputs", "Float", "0 to 1"),
            ("blink", "EyeLook/Blinking", "BlinkActive", Blink, "Expression Parameters Inputs", "Bool", "Off or On"),
            ("overL", "VAP/EyeLook/ShutLidLeft", "VAP/BlinkLeftOverride", Blink, "Animator Parameters Inputs", "Float", "0 to 1"),
            ("overR", "VAP/EyeLook/ShutLidRight", "VAP/BlinkRightOverride", Blink, "Animator Parameters Inputs", "Float", "0 to 1"),
            ("fadeL", "VAP/EyeLook/LeftFade", "VAP/EyeLook/LeftEaseOut", Rotation, "Animator Parameters Inputs", "Float", "0 to 1"),
            ("fadeR", "VAP/EyeLook/RightFade", "VAP/EyeLook/RightEaseOut", Rotation, "Animator Parameters Inputs", "Float", "0 to 1"),
            ("vFadeL", "VAP/EyeLook/LeftVerticalFade", "VAP/EyeLook/LeftVerticalEaseOut", Rotation, "Animator Parameters Inputs", "Float", "0 to 1"),
            ("vFadeR", "VAP/EyeLook/RightVerticalFade", "VAP/EyeLook/RightVerticalEaseOut", Rotation, "Animator Parameters Inputs", "Float", "0 to 1"),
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

        static readonly Dictionary<string, OldPrefab> CompatInputs = new Dictionary<string, OldPrefab> {
            { "overL", OldPrefab.BetterBlink }, { "overR", OldPrefab.BetterBlink },
            { "fadeL", OldPrefab.EyeRotation }, { "fadeR", OldPrefab.EyeRotation }, { "vFadeL", OldPrefab.EyeRotation }, { "vFadeR", OldPrefab.EyeRotation },
        };

        internal static List<(string key, string name, string group, string type, string range, bool renamed)> Shown(ICollection<OldPrefab> kinds) =>
            Fields.Where(f => !CompatInputs.TryGetValue(f.key, out var needed) || kinds.Contains(needed))
                .Select(f => (f.key, name: Used(f, kinds), f.group, f.type, f.range, renamed: Used(f, kinds) != f.name))
                .Where(f => f.name != null).ToList();

        internal static readonly Dictionary<Component, Dictionary<string, string>> PendingNames = new Dictionary<Component, Dictionary<string, string>>();

        internal static void AddPendingNames(Component c, IReadOnlyDictionary<string, string> names) {
            if (!PendingNames.TryGetValue(c, out var pending)) {
                PendingNames[c] = pending = new Dictionary<string, string>();
            }
            foreach (var pair in names) {
                pending[pair.Key] = pair.Value;
            }
        }

        internal static string NameProblem(VAPExpressions d, string key, ICollection<OldPrefab> kinds) {
            var entry = d.eyeLookNames.FirstOrDefault(e => e != null && e.key == key);
            string name = entry?.name;
            if (string.IsNullOrEmpty(name)) {
                return null;
            }
            if (name.Any(char.IsControl)) {
                return "Has a character that can't be used.";
            }
            var shown = Shown(kinds);
            if (shown.Any(f => f.key != key && f.name == name)) {
                return $"\"{name}\" is already an Eye Look parameter.";
            }
            if (d.eyeLookNames.Count(e => e != null && e.name == name && shown.Any(f => f.key == e.key)) > 1) {
                return $"\"{name}\" is listed more than once.";
            }
            return null;
        }

        internal static Dictionary<string, string> Renames(VAPExpressions d, ICollection<OldPrefab> kinds) {
            var names = new Dictionary<string, string>();
            foreach (var f in Shown(kinds)) {
                var entry = d.eyeLookNames.FirstOrDefault(e => e != null && e.key == f.key);
                if (entry == null || string.IsNullOrEmpty(entry.name) || entry.name == f.name) {
                    continue;
                }
                if (NameProblem(d, f.key, kinds) is string problem) {
                    Debug.LogWarning(Log + $"{d.name}: {problem} Skipped.", d);
                    continue;
                }
                names[entry.name] = f.name;
            }
            return names;
        }

        internal static IEnumerable<AnimatorController> Controllers(VAPExpressions c) =>
            c is VAPFullController f ? ControllerCopy.FullControllers(f.wrapped)
            : c is VAPDescriptorExpressions d ? ControllerCopy.DescriptorControllers(d.Descriptor)
            : Enumerable.Empty<AnimatorController>();

        static void RenameDescriptorParameters(GameObject avatarRoot, ICollection<OldPrefab> kinds, Action<Object> saveAsset) {
            foreach (var c in avatarRoot.GetComponentsInChildren<VAPExpressions>(true).Where(c => c.eyeLookParameters && !(c is VAPDescriptorExpressions d && d.Other() != null))) {
                var names = Renames(c, kinds);
                if (names.Count == 0) {
                    continue;
                }
                AnimatorController Renamed(AnimatorController controller) => ControllerCopy.Rename(controller, names, saveAsset);
                if (c is VAPFullController f && f.wrapped != null) {
                    ControllerCopy.SwapFullController(f.wrapped, Renamed);
                    ControllerCopy.AddGlobals(f.wrapped, names.Values);
                } else if (c is VAPDescriptorExpressions d && d.Descriptor != null) {
                    ControllerCopy.SwapDescriptor(d.Descriptor, Renamed);
                } else {
                    continue;
                }
                AddPendingNames(c, names);
                Debug.Log(Log + $"{c.name}: renamed " + string.Join(", ", names.Select(p => $"\"{p.Key}\" to \"{p.Value}\"")) + ".", c);
            }
        }

        class Names {
            internal string bLX, bRX, bY, bLidL, bLidR;
            internal string rLX, rLY, rRX, rRY;
            internal string track, sens, derp, blink, overL, overR, fadeL, fadeR, vFadeL, vFadeR;
            internal string oLX, oLY, oRX, oRY, oLidL, oLidR;
            internal string blinkL, blinkR;
            internal string ftLX, ftLY, ftRX, ftRY, ftLidL, ftLidR;
        }

        static Names Resolve(ICollection<OldPrefab> old) => new Names {
            bLX = "VAP/EyeLeftXRaw",
            bRX = "VAP/EyeRightXRaw",
            bY = "VAP/EyeYRaw",
            rLX = "Driver/EyeLeftX",
            rLY = "Driver/EyeLeftY",
            rRX = "Driver/EyeRightX",
            rRY = "Driver/EyeRightY",
            bLidL = "VAP/EyeLidLeftRaw",
            bLidR = "VAP/EyeLidRightRaw",
            track = "UserEyeTracking",
            sens = Name("sens", old),
            derp = Name("derp", old),
            blink = Name("blink", old),
            overL = Name("overL", old),
            overR = Name("overR", old),
            fadeL = Name("fadeL", old),
            fadeR = Name("fadeR", old),
            vFadeL = Name("vFadeL", old),
            vFadeR = Name("vFadeR", old),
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

        internal static string Label(OldPrefab kind) => kind == OldPrefab.BetterBlink ? "VAP Better Blink" : "VAP Eye Rotation";

        internal static HashSet<OldPrefab> Compatible(GameObject avatarRoot) {
            var kinds = new HashSet<OldPrefab>();
            if (avatarRoot == null) {
                return kinds;
            }
            foreach (var x in avatarRoot.GetComponentsInChildren<VAPEyeLookDeprecatedCompatibility>(true)) {
                if (x.betterBlink) {
                    kinds.Add(OldPrefab.BetterBlink);
                }
                if (x.eyeRotation) {
                    kinds.Add(OldPrefab.EyeRotation);
                }
            }
            return kinds;
        }

        internal static void Process(GameObject avatarRoot, Action<Object> saveAsset) {
            var oldKinds = Compatible(avatarRoot);
            foreach (var x in avatarRoot.GetComponentsInChildren<VAPEyeLookDeprecatedCompatibility>(true)) {
                Object.DestroyImmediate(x);
            }
            var all = VAPAvatar.RootFirst(avatarRoot.GetComponentsInChildren<VAPEyeLook>(true)).ToList();
            if (all.Count == 0) {
                return;
            }
            var c = all[0];
            EyeLookPreview.RestoreInto(avatarRoot);
            foreach (var other in all.Skip(1)) {
                Debug.LogWarning(Log + $"{other.name}: only one VRC Eye Look is used per avatar; skipped.", other);
            }

            var oldObjects = OldPrefabs(avatarRoot).Select(o => o.go).ToList();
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

            if (oldKinds.Contains(OldPrefab.EyeRotation)) {
                foreach (var x in all) {
                    x.verticalEaseOuts = new List<VAPEyeLook.Fade>();
                }
            }
            var n = Resolve(oldKinds);
            RenameDescriptorParameters(avatarRoot, oldKinds, saveAsset);
            if (oldKinds.Count > 0) {
                Debug.Log(Log + "VRC Eye Look Deprecated Compatibility found, so the old parameter names are used for " + string.Join(" and ", oldKinds.OrderBy(k => k).Select(Label)) + ".", c);
            }
            var root = avatarRoot.transform;
            var descriptor = avatarRoot.GetComponent<VRCAvatarDescriptor>();
            var settings = descriptor != null ? descriptor.customEyeLookSettings : default;
            var limits = RangeOverrides(c);
            if (descriptor != null) {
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

            var shapeNames = ShapeNames(c);
            var meshes = ShapeMeshes(avatarRoot, shapeNames.Values);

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
            var forceBlinks = oldKinds.Contains(OldPrefab.BetterBlink) ? new List<VAPEyeLook.ForceBlink>() : ForceBlinks(c);
            var builder = new Builder(n, meshes, made, shapeNames, forceBlinks);
            if (limits.Length > 0) {
                ApplyLimits(avatarRoot, limits, saveAsset, c);
            }
            var fx = builder.Fx();
            var additive = builder.Additive();
            foreach (var o in made) {
                saveAsset?.Invoke(o);
            }

            var globals = new List<string> { Weight, n.bLX, n.bRX, n.bY, n.bLidL, n.bLidR, n.track, n.sens, n.derp, n.blink, n.overL, n.overR, n.fadeL, n.fadeR, n.vFadeL, n.vFadeR, n.oLX, n.oLY, n.oRX, n.oRY, n.oLidL, n.oLidR };
            globals.AddRange(forceBlinks.Select(e => e.parameter));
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
            ControllerCopy.AddFullController(c.gameObject, vfType, feature, globals.Distinct(),
                (fx, VRCAvatarDescriptor.AnimLayerType.FX), (additive, VRCAvatarDescriptor.AnimLayerType.Additive));
            if (descriptor != null) {
                Debug.Log(Log + "Turned on the descriptor's Eye Look and Face Tracking.", c);
            }
            Debug.Log(Log + $"Built eye look and blinking from \"{n.bLX}\", \"{n.bRX}\", \"{n.bY}\", \"{n.bLidL}\" and \"{n.bLidR}\" into \"{n.oLX}\", \"{n.oLY}\", \"{n.oRX}\", \"{n.oRY}\", \"{n.oLidL}\" and \"{n.oLidR}\".", c);
        }

        internal static void ProcessFade(GameObject avatarRoot, Action<Object> saveAsset) {
            var all = VAPAvatar.RootFirst(avatarRoot.GetComponentsInChildren<VAPEyeLook>(true)).ToList();
            if (all.Count == 0) {
                return;
            }
            var c = all[0];
            var n = Resolve(new OldPrefab[0]);
            PatchFade(avatarRoot, c, n, saveAsset);
            foreach (var x in all) {
                Object.DestroyImmediate(x);
            }
        }

        internal static List<VAPEyeLook.ForceBlink> ForceBlinks(VAPEyeLook c) =>
            (c.forceBlinks ?? new List<VAPEyeLook.ForceBlink>()).Where(e => e != null && !string.IsNullOrEmpty(e.parameter) && (e.useLeft || e.useRight) && e.thresholds != null && e.thresholds.Count > 0).ToList();

        internal static readonly (string muscle, string field)[] Ranges = {
            ("Left Eye In-Out", nameof(VAPEyeLook.leftInOut)),
            ("Left Eye Down-Up", nameof(VAPEyeLook.leftDownUp)),
            ("Right Eye In-Out", nameof(VAPEyeLook.rightInOut)),
            ("Right Eye Down-Up", nameof(VAPEyeLook.rightDownUp)),
        };

        internal static (string muscle, float min, float max)[] RangeOverrides(VAPEyeLook c) {
            var values = new[] { c.leftInOut, c.leftDownUp, c.rightInOut, c.rightDownUp };
            return Ranges.Select((r, i) => (r.muscle, range: values[i])).Where(r => r.range != null && r.range.overridden)
                .Select(r => (r.muscle, Mathf.Clamp(r.range.min, -180f, 0f), Mathf.Clamp(r.range.max, 0f, 180f))).ToArray();
        }

        static void ApplyLimits(GameObject avatarRoot, (string muscle, float min, float max)[] limits, Action<Object> saveAsset, Component c) {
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
            Debug.Log(Log + "Set the rig's eye limits: " +
                      string.Join(", ", limits.Select(l => $"{l.muscle} {l.min:0.#} to {l.max:0.#}")) + ".", c);
        }

        internal static List<(string path, Mesh mesh)> ShapeMeshes(GameObject root, IEnumerable<string> shapes) =>
            root.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Where(r => r.sharedMesh != null && shapes.Any(b => r.sharedMesh.GetBlendShapeIndex(b) >= 0))
                .Select(r => (AnimationUtility.CalculateTransformPath(r.transform, root.transform), r.sharedMesh))
                .ToList();

        internal static AnimatorController PreviewShapes(List<Object> made, List<(string path, Mesh mesh)> meshes, Dictionary<string, string> shapeNames, out string[] raw, out string[] looks, out string[] fades) {
            var n = Resolve(new OldPrefab[0]);
            raw = new[] { n.rLX, n.rLY, n.rRX, n.rRY };
            fades = new[] { n.vFadeL, n.vFadeR, n.fadeL, n.fadeR };
            looks = new[] { n.oLX, n.oLY, n.oRX, n.oRY };
            return new Builder(n, meshes, made, shapeNames).PreviewShapes();
        }

        static void PatchFade(GameObject avatarRoot, VAPEyeLook c, Names n, Action<Object> saveAsset) {
            var targets = new[] { n.vFadeL, n.vFadeR, n.fadeL, n.fadeR };
            var amounts = new Dictionary<string, float[]>();
            foreach (var e in c.verticalEaseOuts ?? new List<VAPEyeLook.Fade>()) {
                if (e == null || string.IsNullOrEmpty(e.blendshape) || e.Left <= 0f && e.Right <= 0f) {
                    continue;
                }
                string key = "blendShape." + e.blendshape;
                if (!amounts.TryGetValue(key, out var a)) {
                    amounts[key] = a = new float[targets.Length];
                }
                int offset = e.direction == VAPEyeLook.FadeDirection.All ? 2 : 0;
                a[offset] = Mathf.Max(a[offset], Mathf.Clamp01(e.Left));
                a[offset + 1] = Mathf.Max(a[offset + 1], Mathf.Clamp01(e.Right));
            }
            if (amounts.Count == 0) {
                return;
            }

            int count = 0;
            var patched = new Dictionary<(AnimationClip, string), AnimationClip>();
            var copies = new Dictionary<AnimatorController, AnimatorController>();
            var added = new Dictionary<AnimatorController, List<string>>();

            bool Matches(AnimationClip clip, int t) {
                var bindings = AnimationUtility.GetCurveBindings(clip);
                return !bindings.Any(b => b.type == typeof(Animator) && b.propertyName == targets[t])
                    && bindings.Any(b => b.type == typeof(SkinnedMeshRenderer) && amounts.TryGetValue(b.propertyName, out var a) && a[t] > 0f);
            }

            AnimationCurve FadeCurve(AnimationClip clip, int t) {
                var curves = AnimationUtility.GetCurveBindings(clip)
                    .Where(b => b.type == typeof(SkinnedMeshRenderer) && amounts.TryGetValue(b.propertyName, out var a) && a[t] > 0f)
                    .Select(b => (curve: AnimationUtility.GetEditorCurve(clip, b), amount: amounts[b.propertyName][t]))
                    .Where(x => x.curve != null)
                    .ToList();
                var times = curves.SelectMany(x => x.curve.keys.Select(k => k.time)).Distinct().OrderBy(time => time).ToList();
                var curve = new AnimationCurve(times.Select(time => new Keyframe(time, Mathf.Clamp01(curves.Max(x => x.curve.Evaluate(time) / 100f * x.amount)))).ToArray());
                for (int i = 0; i < curve.length; i++) {
                    AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                }
                return curve;
            }

            AnimationClip Patch(AnimationClip clip, bool[] active) {
                if (clip == null) {
                    return null;
                }
                var doing = Enumerable.Range(0, targets.Length).Where(t => active[t] && Matches(clip, t)).ToArray();
                if (doing.Length == 0) {
                    return clip;
                }
                var key = (clip, string.Join(",", doing));
                if (!patched.TryGetValue(key, out var copy)) {
                    copy = Object.Instantiate(clip);
                    copy.name = clip.name;
                    foreach (int t in doing) {
                        AnimationUtility.SetEditorCurve(copy, EditorCurveBinding.FloatCurve("", typeof(Animator), targets[t]), FadeCurve(clip, t));
                    }
                    saveAsset?.Invoke(copy);
                    patched[key] = copy;
                }
                return copy;
            }

            Motion SwapMotion(Motion motion, bool[] active, HashSet<Object> seen, HashSet<string> written) {
                if (motion is AnimationClip clip) {
                    var result = Patch(clip, active);
                    if (result != clip) {
                        var bindings = AnimationUtility.GetCurveBindings(result);
                        for (int t = 0; t < targets.Length; t++) {
                            if (active[t] && bindings.Any(b => b.type == typeof(Animator) && b.propertyName == targets[t])) {
                                written.Add(targets[t]);
                            }
                        }
                    }
                    return result;
                }
                if (motion is BlendTree tree && seen.Add(tree)) {
                    tree.children = tree.children.Select(ch => {
                        ch.motion = SwapMotion(ch.motion, active, seen, written);
                        return ch;
                    }).ToArray();
                }
                return motion;
            }

            Motion WithReset(Motion motion, HashSet<string> written) {
                if (!(motion is BlendTree tree) || written.Count == 0) {
                    return motion;
                }
                var reset = new AnimationClip { name = "Reset " + string.Join(", ", written.OrderBy(p => p)), hideFlags = HideFlags.HideInHierarchy };
                foreach (string p in written.OrderBy(p => p)) {
                    AnimationUtility.SetEditorCurve(reset, EditorCurveBinding.FloatCurve("", typeof(Animator), p), new AnimationCurve(new Keyframe(0f, 0f)));
                }
                saveAsset?.Invoke(reset);
                var resetChild = new ChildMotion { motion = reset, timeScale = 1f, directBlendParameter = Weight };
                if (tree.blendType == BlendTreeType.Direct) {
                    tree.children = new[] { resetChild }.Concat(tree.children).ToArray();
                    return tree;
                }
                var wrap = new BlendTree { name = tree.name, blendType = BlendTreeType.Direct, hideFlags = HideFlags.HideInHierarchy };
                wrap.children = new[] { resetChild, new ChildMotion { motion = tree, timeScale = 1f, directBlendParameter = Weight } };
                saveAsset?.Invoke(wrap);
                return wrap;
            }

            void SwapMachine(AnimatorStateMachine machine, bool[] active, HashSet<Object> seen) {
                if (machine == null || !seen.Add(machine)) {
                    return;
                }
                foreach (var child in machine.states) {
                    if (child.state != null) {
                        var written = new HashSet<string>();
                        var motion = SwapMotion(child.state.motion, active, seen, written);
                        child.state.motion = WithReset(motion, written);
                    }
                }
                foreach (var child in machine.stateMachines) {
                    SwapMachine(child.stateMachine, active, seen);
                }
            }

            AnimatorController Swap(AnimatorController controller) {
                if (copies.TryGetValue(controller, out var done)) {
                    return done;
                }
                if (controller.name.StartsWith("VAP Eye Look")) {
                    copies[controller] = null;
                    return null;
                }
                var layers = controller.layers;
                var sides = layers.Select(layer => {
                    var clips = layer.syncedLayerIndex >= 0 ? new HashSet<AnimationClip>() : ControllerCopy.Clips(layer.stateMachine);
                    return Enumerable.Range(0, targets.Length).Select(t => clips.Any(cl => Matches(cl, t))).ToArray();
                }).ToArray();
                if (!sides.Any(s => s.Any(x => x))) {
                    copies[controller] = null;
                    return null;
                }
                var map = new Dictionary<Object, Object>();
                var copy = ControllerCopy.Clone(controller, map);
                var names = new List<string>();
                var copyLayers = copy.layers;
                for (int i = 0; i < copyLayers.Length; i++) {
                    if (!sides[i].Any(x => x)) {
                        continue;
                    }
                    count++;
                    SwapMachine(copyLayers[i].stateMachine, sides[i], new HashSet<Object>());
                    for (int t = 0; t < targets.Length; t++) {
                        if (!sides[i][t]) {
                            continue;
                        }
                        if (copy.parameters.All(x => x.name != targets[t])) {
                            copy.AddParameter(targets[t], AnimatorControllerParameterType.Float);
                        }
                        if (!names.Contains(targets[t])) {
                            names.Add(targets[t]);
                        }
                    }
                }
                if (copy.parameters.All(x => x.name != Weight)) {
                    copy.AddParameter(new AnimatorControllerParameter { name = Weight, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
                }
                names.Add(Weight);
                foreach (var o in map.Values) {
                    saveAsset?.Invoke(o);
                }
                copies[controller] = copy;
                added[copy] = names;
                return copy;
            }

            var vfType = VRCFuryWrap.FindType(VRCFuryWrap.VRCFuryType);
            foreach (var component in avatarRoot.GetComponentsInChildren<Component>(true)) {
                if (component == null || component is Transform || AnimationCombinerBuild.IsToggle(component)) {
                    continue;
                }
                AnimationCombinerBuild.SwapControllers(component, Swap);
                if (vfType != null && vfType.IsInstanceOfType(component)) {
                    var globals = ControllerCopy.FullControllers(component).Where(added.ContainsKey).SelectMany(x => added[x]).ToList();
                    if (globals.Count > 0) {
                        ControllerCopy.AddGlobals(component, globals);
                    }
                }
            }
            if (count > 0) {
                Debug.Log(Log + $"Added eye look fade curves to {patched.Count} animations in {count} layers.", c);
            }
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

        class Builder {
            readonly Names n;
            readonly List<(string path, Mesh mesh)> meshes;
            readonly List<Object> made;
            readonly Motion none;
            readonly Dictionary<string, string> shapeNames;
            readonly List<VAPEyeLook.ForceBlink> forceBlinks;

            internal Builder(Names n, List<(string path, Mesh mesh)> meshes, List<Object> made, Dictionary<string, string> shapeNames, List<VAPEyeLook.ForceBlink> forceBlinks = null) {
                this.forceBlinks = forceBlinks ?? new List<VAPEyeLook.ForceBlink>();
                this.n = n;
                this.meshes = meshes;
                this.shapeNames = shapeNames ?? new Dictionary<string, string>();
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

            string ShapeName(string shape) => shapeNames.TryGetValue(shape, out var name) ? name : shape;

            AnimationClip Shape(params (string shape, float value)[] values) =>
                Clip(string.Join(" + ", values.Select(v => ShapeName(v.shape))), values.SelectMany(v => meshes.Where(m => m.mesh.GetBlendShapeIndex(ShapeName(v.shape)) >= 0).Select(m => (m.path, typeof(SkinnedMeshRenderer), "blendShape." + ShapeName(v.shape), v.value))).ToArray());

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

            List<(List<VAPEyeLook.ForceBlink> entries, string proxy)> BlinkGroups(bool left) {
                var groups = new List<List<VAPEyeLook.ForceBlink>>();
                foreach (var e in forceBlinks.Where(e => left ? e.useLeft : e.useRight)) {
                    if (e.mode == VAPEyeLook.ForceBlinkMode.Additive && groups.Count > 0) {
                        groups[groups.Count - 1].Add(e);
                    } else {
                        groups.Add(new List<VAPEyeLook.ForceBlink> { e });
                    }
                }
                float Max(VAPEyeLook.ForceBlink e) => e.thresholds.Count == 0 ? 0f : e.thresholds.Max(t => Mathf.Clamp01(t.blink));
                return groups.Select((g, i) => (g, g.Count > 1 && (i < groups.Count - 1 || g.Sum(Max) > 1f)
                    ? "VAP/EyeLook/ForceBlink" + (left ? "Left" : "Right") + i : null)).ToList();
            }

            AnimationClip BlinkAmount(float amount, bool left) {
                float lid = Mathf.Lerp(Open, Closed, amount);
                return left ? Lid(lid, null) : Lid(null, lid);
            }

            AnimationClip LidDelta(float amount, bool left) {
                float d = (Closed - Open) * amount;
                var values = new List<(string, float)> { (left ? n.oLidL : n.oLidR, d) };
                string blink = left ? n.blinkL : n.blinkR;
                if (blink != null) {
                    values.Add((blink, -d / Open));
                }
                return Aap(values.ToArray());
            }

            Motion EntryTree(string name, VAPEyeLook.ForceBlink e, Func<float, Motion> blink) =>
                Line(name + " " + e.parameter, e.parameter, e.thresholds.OrderBy(x => x.value).Select(x => (x.value, blink(Mathf.Clamp01(x.blink)))).ToArray());

            Motion ForceBlinkTree(string name, string input, bool left) {
                var groups = BlinkGroups(left);
                if (groups.Count == 0) {
                    return Line(name, input, (0f, BlinkAmount(0f, left)), (1f, BlinkAmount(1f, left)));
                }
                Motion next = BlinkAmount(0f, left);
                for (int g = groups.Count - 1; g >= 0; g--) {
                    var (group, proxy) = groups[g];
                    var off = next;
                    Motion Head() => EntryTree(name, group[0], b => b <= 0f ? off : BlinkAmount(b, left));
                    if (group.Count == 1) {
                        next = Head();
                    } else if (proxy == null) {
                        next = Direct(name + " " + group[0].parameter + " Additive",
                            new[] { Head() }.Concat(group.Skip(1).Select(e => EntryTree(name, e, b => b <= 0f ? null : LidDelta(b, left)))).ToArray());
                    } else {
                        var sum = Direct(name + " " + group[0].parameter + " Sum", group.Select(e => EntryTree(name, e, b => Aap((proxy, b)))).ToArray());
                        next = Direct(name + " " + group[0].parameter + " Additive", sum,
                            Line(name + " " + group[0].parameter + " Capped", proxy, (0f, off), (1f, BlinkAmount(1f, left))));
                    }
                }
                return next;
            }

            AnimatorControllerLayer BlinkLayer() {
                var machine = Machine("VAP Eye Look Blink");
                BlendTree Control() => Direct("Blink Control", ForceBlinkTree("Left Blink", n.overL, true), ForceBlinkTree("Right Blink", n.overR, false));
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

            BlendTree Fade(string name, string fade, string verticalFade, string x, string y, string down, string up, string minus, string plus) =>
                Line(name, fade,
                    (0f, Direct(name + " Shapes",
                        Line(name + " Vertical Fade", verticalFade,
                            (0f, Line(name + " Vertical", y, (-1f, Shape((down, 100f))), (0f, null), (1f, Shape((up, 100f))))),
                            (1f, null)),
                        Line(name + " Horizontal", x, (-1f, Shape((minus, 100f))), (0f, null), (1f, Shape((plus, 100f)))))),
                    (1f, null));

            Motion[] ShapeTrees() => new Motion[] {
                Direct("Left Eye Rotate",
                    Line("Left Eye Rotate Horizontal", n.oLX, (-1f, Shape(("EyeRotateOutLeft", 100f))), (0f, null), (1f, Shape(("EyeRotateInLeft", 100f)))),
                    Line("Left Eye Rotate Vertical", n.oLY, (-1f, Shape(("EyeRotateDownLeft", 100f))), (0f, null), (1f, Shape(("EyeRotateUpLeft", 100f))))),
                Direct("Right Eye Rotate",
                    Line("Right Eye Rotate Horizontal", n.oRX, (-1f, Shape(("EyeRotateInRight", 100f))), (0f, null), (1f, Shape(("EyeRotateOutRight", 100f)))),
                    Line("Right Eye Rotate Vertical", n.oRY, (-1f, Shape(("EyeRotateDownRight", 100f))), (0f, null), (1f, Shape(("EyeRotateUpRight", 100f))))),
                Fade("Eye Look Left", n.fadeL, n.vFadeL, n.oLX, n.oLY, "EyeLookDownLeft", "EyeLookUpLeft", "EyeLookOutLeft", "EyeLookInLeft"),
                Fade("Eye Look Right", n.fadeR, n.vFadeR, n.oRX, n.oRY, "EyeLookDownRight", "EyeLookUpRight", "EyeLookInRight", "EyeLookOutRight"),
            };

            internal AnimatorController Fx() {
                var trees = new List<Motion> { Reset(), DerpTree() };
                trees.AddRange(LimitTrees());
                trees.AddRange(ShapeTrees());
                var controller = Controller(FxName, Parameters(true));
                controller.layers = new[] { BlinkLayer(), Layer("VAP Eye Look", Direct("VAP Eye Look", trees.ToArray())) };
                return controller;
            }

            internal AnimatorController PreviewShapes() {
                var controller = Controller("VAP Eye Look Preview",
                    F(Weight, 1f), F(n.rLX), F(n.rLY), F(n.rRX), F(n.rRY), F(n.oLX), F(n.oLY), F(n.oRX), F(n.oRY), F(n.fadeL), F(n.fadeR), F(n.vFadeL), F(n.vFadeR));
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
                        F(n.bLidL), F(n.bLidR), F(n.overL), F(n.overR), F(n.fadeL), F(n.fadeR), F(n.vFadeL), F(n.vFadeR),
                        F(n.oLidL, Open), F(n.oLidR, Open), F(BlinkWeight),
                        (n.blink, AnimatorControllerParameterType.Bool, 1f), (BlinkDouble, AnimatorControllerParameterType.Bool, 0f),
                    });
                }
                if (fx) {
                    list.AddRange(forceBlinks.Select(e => F(e.parameter)));
                    list.AddRange(new[] { true, false }.SelectMany(BlinkGroups).Where(g => g.proxy != null).Select(g => F(g.proxy)));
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

    public class EyeLookFadePlugin : Plugin<EyeLookFadePlugin> {
        public override string QualifiedName => "tech.azuki.vrc-prefabs.eye-look-fade";
        public override string DisplayName => "VAP VRC Eye Look Fade";

        protected override void Configure() {
            InPhase(BuildPhase.Transforming)
                .AfterPlugin("tech.azuki.vrc-prefabs.eye-look")
                .AfterPlugin("tech.azuki.vrc-prefabs.animation-combiner")
                .BeforePlugin("nadena.dev.modular-avatar")
                .BeforePlugin("tech.azuki.vrc-prefabs.expressions")
                .Run("Add eye look fade to animations", ctx =>
                    EyeLookBuild.ProcessFade(ctx.AvatarRootObject, o => ctx.AssetSaver.SaveAsset(o)));
        }
    }
#endif
}
#endif
