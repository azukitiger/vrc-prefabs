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
        const string FxName = "VAP Eye Look";
        internal const float Open = 0.75f;
        internal const float Closed = 0f;
        internal static readonly string[] ShapeFields = {
            nameof(VAPEyeLook.lookUpLeft), nameof(VAPEyeLook.lookDownLeft), nameof(VAPEyeLook.lookInLeft), nameof(VAPEyeLook.lookOutLeft),
            nameof(VAPEyeLook.lookUpRight), nameof(VAPEyeLook.lookDownRight), nameof(VAPEyeLook.lookInRight), nameof(VAPEyeLook.lookOutRight),
            nameof(VAPEyeLook.rotateUpLeft), nameof(VAPEyeLook.rotateDownLeft), nameof(VAPEyeLook.rotateInLeft), nameof(VAPEyeLook.rotateOutLeft),
            nameof(VAPEyeLook.rotateUpRight), nameof(VAPEyeLook.rotateDownRight), nameof(VAPEyeLook.rotateInRight), nameof(VAPEyeLook.rotateOutRight),
        };

        internal static Dictionary<string, string> ShapeNames(VAPEyeLook eyeLook) {
            var names = new Dictionary<string, string>();
            for (int index = 0; index < BlendShapes.Length; index++) {
                string custom = eyeLook != null ? typeof(VAPEyeLook).GetField(ShapeFields[index]).GetValue(eyeLook) as string : null;
                names[BlendShapes[index]] = string.IsNullOrEmpty(custom) ? BlendShapes[index] : custom;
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

        internal static string Used((string key, string name, string oldName, OldPrefab? owner, string group, string type, string range) field, ICollection<OldPrefab> found) =>
            field.owner.HasValue && found.Contains(field.owner.Value) ? field.oldName : field.name;

        static string Name(string key, ICollection<OldPrefab> found) => Used(Fields.First(field => field.key == key), found);

        static readonly Dictionary<string, OldPrefab> CompatInputs = new Dictionary<string, OldPrefab> {
            { "overL", OldPrefab.BetterBlink }, { "overR", OldPrefab.BetterBlink },
            { "fadeL", OldPrefab.EyeRotation }, { "fadeR", OldPrefab.EyeRotation }, { "vFadeL", OldPrefab.EyeRotation }, { "vFadeR", OldPrefab.EyeRotation },
        };

        internal static List<(string key, string name, string group, string type, string range, bool renamed)> Shown(ICollection<OldPrefab> kinds) =>
            Fields.Where(field => !CompatInputs.TryGetValue(field.key, out var needed) || kinds.Contains(needed))
                .Select(field => (field.key, name: Used(field, kinds), field.group, field.type, field.range, renamed: Used(field, kinds) != field.name))
                .Where(field => field.name != null).ToList();

        internal static readonly Dictionary<Component, Dictionary<string, string>> PendingNames = new Dictionary<Component, Dictionary<string, string>>();

        internal static void AddPendingNames(Component component, IReadOnlyDictionary<string, string> names) {
            if (!PendingNames.TryGetValue(component, out var pending)) {
                PendingNames[component] = pending = new Dictionary<string, string>();
            }
            foreach (var pair in names) {
                pending[pair.Key] = pair.Value;
            }
        }

        internal static string NameProblem(VAPExpressions expressions, string key, ICollection<OldPrefab> kinds) {
            var entry = expressions.eyeLookNames.FirstOrDefault(nameEntry => nameEntry != null && nameEntry.key == key);
            string name = entry?.name;
            if (string.IsNullOrEmpty(name)) {
                return null;
            }
            if (name.Any(char.IsControl)) {
                return "Has a character that can't be used.";
            }
            var shown = Shown(kinds);
            if (shown.Any(field => field.key != key && field.name == name)) {
                return $"\"{name}\" is already an Eye Look parameter.";
            }
            if (expressions.eyeLookNames.Count(nameEntry => nameEntry != null && nameEntry.name == name && shown.Any(field => field.key == nameEntry.key)) > 1) {
                return $"\"{name}\" is listed more than once.";
            }
            return null;
        }

        internal static Dictionary<string, string> Renames(VAPExpressions expressions, ICollection<OldPrefab> kinds) {
            var names = new Dictionary<string, string>();
            foreach (var field in Shown(kinds)) {
                var entry = expressions.eyeLookNames.FirstOrDefault(nameEntry => nameEntry != null && nameEntry.key == field.key);
                if (entry == null || string.IsNullOrEmpty(entry.name) || entry.name == field.name) {
                    continue;
                }
                if (NameProblem(expressions, field.key, kinds) is string problem) {
                    Debug.LogWarning(Log + $"{expressions.name}: {problem} Skipped.", expressions);
                    continue;
                }
                names[entry.name] = field.name;
            }
            return names;
        }

        internal static IEnumerable<AnimatorController> Controllers(VAPExpressions expressions) {
            if (expressions is VAPFullController fullController) {
                return ControllerCopy.FullControllers(fullController.wrapped);
            } else if (expressions is VAPDescriptorExpressions descriptorExpressions) {
                return ControllerCopy.DescriptorControllers(descriptorExpressions.Descriptor);
            } else {
                return Enumerable.Empty<AnimatorController>();
            }
        }

        static void RenameDescriptorParameters(GameObject avatarRoot, ICollection<OldPrefab> kinds, Action<Object> saveAsset) {
            foreach (var expressions in avatarRoot.GetComponentsInChildren<VAPExpressions>(true).Where(owner => owner.eyeLookParameters && !(owner is VAPDescriptorExpressions descriptorExpressions && descriptorExpressions.Other() != null))) {
                var names = Renames(expressions, kinds);
                if (names.Count == 0) {
                    continue;
                }
                AnimatorController Renamed(AnimatorController controller) => ControllerCopy.Rename(controller, names, saveAsset);
                if (expressions is VAPFullController fullController && fullController.wrapped != null) {
                    ControllerCopy.SwapFullController(fullController.wrapped, Renamed);
                    ControllerCopy.AddGlobals(fullController.wrapped, names.Values);
                } else if (expressions is VAPDescriptorExpressions descriptorExpressions && descriptorExpressions.Descriptor != null) {
                    ControllerCopy.SwapDescriptor(descriptorExpressions.Descriptor, Renamed);
                } else {
                    continue;
                }
                AddPendingNames(expressions, names);
                Debug.Log(Log + $"{expressions.name}: renamed " + string.Join(", ", names.Select(pair => $"\"{pair.Key}\" to \"{pair.Value}\"")) + ".", expressions);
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

        internal static string[] Eyelids() {
            var names = Resolve(new OldPrefab[0]);
            return new[] { names.oLidL, names.oLidR };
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
            foreach (var controller in ControllerCopy.FullControllers(vf)) {
                if (OldControllers.TryGetValue(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(controller)), out var kind)) {
                    yield return kind;
                }
            }
        }

        static bool IsOldVRCFury(Component vf) => OldVRCFury(vf).Any();

        internal static List<(GameObject go, OldPrefab kind)> OldPrefabs(GameObject avatarRoot) {
            var vfType = VRCFuryWrap.FindType(VRCFuryWrap.VRCFuryType);
            var found = new List<(GameObject, OldPrefab)>();
            foreach (var transform in avatarRoot.GetComponentsInChildren<Transform>(true)) {
                var go = transform.gameObject;
                var kinds = new HashSet<OldPrefab>();
                if (vfType != null) {
                    foreach (var vf in go.GetComponents(vfType)) {
                        kinds.UnionWith(OldVRCFury(vf));
                    }
                }
                foreach (var kind in kinds.OrderBy(prefabKind => prefabKind)) {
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
            foreach (var compatibility in avatarRoot.GetComponentsInChildren<VAPEyeLookDeprecatedCompatibility>(true)) {
                if (compatibility.betterBlink) {
                    kinds.Add(OldPrefab.BetterBlink);
                }
                if (compatibility.eyeRotation) {
                    kinds.Add(OldPrefab.EyeRotation);
                }
            }
            return kinds;
        }

        internal static void Process(GameObject avatarRoot, Action<Object> saveAsset) {
            var oldKinds = Compatible(avatarRoot);
            foreach (var compatibility in avatarRoot.GetComponentsInChildren<VAPEyeLookDeprecatedCompatibility>(true)) {
                Object.DestroyImmediate(compatibility);
            }
            var all = VAPAvatar.RootFirst(avatarRoot.GetComponentsInChildren<VAPEyeLook>(true)).ToList();
            if (all.Count == 0) {
                return;
            }
            var eyeLook = all[0];
            EyeLookPreview.RestoreInto(avatarRoot);
            foreach (var other in all.Skip(1)) {
                Debug.LogWarning(Log + $"{other.name}: only one VRC Eye Look is used per avatar; skipped.", other);
            }

            var oldObjects = OldPrefabs(avatarRoot).Select(owner => owner.go).ToList();
            var oldType = VRCFuryWrap.FindType(VRCFuryWrap.VRCFuryType);
            foreach (var go in oldObjects.Distinct().ToList()) {
                Debug.Log(Log + $"Removed the old \"{go.name}\" prefab; VRC Eye Look replaces it.", eyeLook);
                var oldVFs = oldType == null ? new Component[0] : go.GetComponents(oldType).Where(IsOldVRCFury).ToArray();
                if (oldVFs.Length > 0) {
                    foreach (var component in go.GetComponents<Component>()) {
                        if (component is VAPFullController || component is VAPParameterBehaviors) {
                            Object.DestroyImmediate(component);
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
                Debug.LogWarning(Log + "VRCFury is not installed; skipped.", eyeLook);
                foreach (var other in all) {
                    Object.DestroyImmediate(other);
                }
                return;
            }

            if (oldKinds.Contains(OldPrefab.EyeRotation)) {
                foreach (var other in all) {
                    other.verticalEaseOuts = new List<VAPEyeLook.Fade>();
                }
            }
            var names = Resolve(oldKinds);
            RenameDescriptorParameters(avatarRoot, oldKinds, saveAsset);
            if (oldKinds.Count > 0) {
                Debug.Log(Log + "VRC Eye Look Deprecated Compatibility found, so the old parameter names are used for " + string.Join(" and ", oldKinds.OrderBy(kind => kind).Select(Label)) + ".", eyeLook);
            }
            var root = avatarRoot.transform;
            var descriptor = avatarRoot.GetComponent<VRCAvatarDescriptor>();
            var settings = descriptor != null ? descriptor.customEyeLookSettings : default;
            var limits = RangeOverrides(eyeLook);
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

            var shapeNames = ShapeNames(eyeLook);
            var meshes = ShapeMeshes(avatarRoot, shapeNames.Values);

            var behaviors = eyeLook.gameObject.AddComponent<VAPParameterBehaviors>();
            behaviors.generateCorrectives = false;
            behaviors.parameterBehaviors = new List<VRCAvatarDescriptor.FaceTrackingParameterBehavior> {
                Behavior(names.bLX, "EyeLookInLeft - EyeLookOutLeft"),
                Behavior(names.bRX, "EyeLookOutRight - EyeLookInRight"),
                Behavior(names.bY, "(EyeLookUpLeft + EyeLookUpRight - EyeLookDownLeft - EyeLookDownRight) / 2"),
                Behavior(names.bLidL, "(1 - EyeClosedLeft) * 0.75 + EyeWideLeft * 0.25"),
                Behavior(names.bLidR, "(1 - EyeClosedRight) * 0.75 + EyeWideRight * 0.25"),
            };

            var made = new List<Object>();
            var forceBlinks = oldKinds.Contains(OldPrefab.BetterBlink) ? new List<VAPEyeLook.ForceBlink>() : ForceBlinks(eyeLook);
            var builder = new Builder(names, meshes, made, shapeNames, forceBlinks);
            if (limits.Length > 0) {
                ApplyLimits(avatarRoot, limits, saveAsset, eyeLook);
            }
            var fx = builder.Fx();
            var additive = builder.Additive();
            foreach (var asset in made) {
                saveAsset?.Invoke(asset);
            }

            var globals = new List<string> { Weight, names.bLX, names.bRX, names.bY, names.bLidL, names.bLidR, names.track, names.sens, names.derp, names.blink, names.overL, names.overR, names.fadeL, names.fadeR, names.vFadeL, names.vFadeR, names.oLX, names.oLY, names.oRX, names.oRY, names.oLidL, names.oLidR };
            globals.AddRange(forceBlinks.Select(blink => blink.parameter));
            if (names.blinkL != null) {
                globals.Add(names.blinkL);
                globals.Add(names.blinkR);
            }
            if (names.ftLX != null) {
                globals.AddRange(new[] { names.ftLX, names.ftLY, names.ftRX, names.ftRY });
            }
            if (names.ftLidL != null) {
                globals.AddRange(new[] { names.ftLidL, names.ftLidR });
            }
            ControllerCopy.AddFullController(ControllerCopy.LastChild(avatarRoot, "VAP Eye Look"), vfType, feature, globals.Distinct(),
                (fx, VRCAvatarDescriptor.AnimLayerType.FX), (additive, VRCAvatarDescriptor.AnimLayerType.Additive));
            if (descriptor != null) {
                Debug.Log(Log + "Turned on the descriptor's Eye Look and Face Tracking.", eyeLook);
            }
            Debug.Log(Log + $"Built eye look and blinking from \"{names.bLX}\", \"{names.bRX}\", \"{names.bY}\", \"{names.bLidL}\" and \"{names.bLidR}\" into \"{names.oLX}\", \"{names.oLY}\", \"{names.oRX}\", \"{names.oRY}\", \"{names.oLidL}\" and \"{names.oLidR}\".", eyeLook);
        }

        internal static void ProcessFade(GameObject avatarRoot, Action<Object> saveAsset) {
            var all = VAPAvatar.RootFirst(avatarRoot.GetComponentsInChildren<VAPEyeLook>(true)).ToList();
            if (all.Count == 0) {
                return;
            }
            var eyeLook = all[0];
            var names = Resolve(new OldPrefab[0]);
            PatchFade(avatarRoot, eyeLook, names, saveAsset);
            foreach (var other in all) {
                Object.DestroyImmediate(other);
            }
        }

        internal static List<VAPEyeLook.ForceBlink> ForceBlinks(VAPEyeLook eyeLook) =>
            (eyeLook.forceBlinks ?? new List<VAPEyeLook.ForceBlink>()).Where(blink => blink != null && !string.IsNullOrEmpty(blink.parameter) && (blink.useLeft || blink.useRight) && blink.thresholds != null && blink.thresholds.Count > 0).ToList();

        internal static readonly (string muscle, string field)[] Ranges = {
            ("Left Eye In-Out", nameof(VAPEyeLook.leftInOut)),
            ("Left Eye Down-Up", nameof(VAPEyeLook.leftDownUp)),
            ("Right Eye In-Out", nameof(VAPEyeLook.rightInOut)),
            ("Right Eye Down-Up", nameof(VAPEyeLook.rightDownUp)),
        };

        internal static (string muscle, float min, float max)[] RangeOverrides(VAPEyeLook eyeLook) {
            var values = new[] { eyeLook.leftInOut, eyeLook.leftDownUp, eyeLook.rightInOut, eyeLook.rightDownUp };
            return Ranges.Select((row, index) => (row.muscle, range: values[index])).Where(row => row.range != null && row.range.overridden)
                .Select(row => (row.muscle, Mathf.Clamp(row.range.min, -180f, 0f), Mathf.Clamp(row.range.max, 0f, 180f))).ToArray();
        }

        static void ApplyLimits(GameObject avatarRoot, (string muscle, float min, float max)[] limits, Action<Object> saveAsset, Component component) {
            var root = avatarRoot.transform;
            var animator = avatarRoot.GetComponent<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman) {
                Debug.LogWarning(Log + $"{component.name}: the avatar has no humanoid rig, so the eye limits weren't changed.", component);
                return;
            }
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var armature = hips != null ? hips.parent : null;
            if (armature == null || armature == root) {
                Debug.LogWarning(Log + $"{component.name}: the hips need a parent object under the avatar root, so the eye limits weren't changed.", component);
                return;
            }
            var old = animator.avatar;
            var human = old.humanDescription;
            var bones = human.human;
            foreach (var bone in new[] { HumanBodyBones.LeftEye, HumanBodyBones.RightEye }) {
                string humanName = HumanTrait.BoneName[(int)bone];
                int index = Array.FindIndex(bones, humanBone => humanBone.humanName == humanName);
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
                    var match = limits.FirstOrDefault(candidate => candidate.muscle == name);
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
                Debug.LogError(Log + $"{component.name}: couldn't rebuild the humanoid rig, so the eye limits weren't changed" + (problem != null ? $" ({problem})" : "") + ".", component);
                return;
            }
            rebuilt.name = old.name + " (Eye Look)";
            saveAsset?.Invoke(rebuilt);
            animator.avatar = rebuilt;
            Debug.Log(Log + "Set the rig's eye limits: " +
                      string.Join(", ", limits.Select(limit => $"{limit.muscle} {limit.min:0.#} to {limit.max:0.#}")) + ".", component);
        }

        internal static List<(string path, Mesh mesh)> ShapeMeshes(GameObject root, IEnumerable<string> shapes) =>
            root.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Where(renderer => renderer.sharedMesh != null && shapes.Any(second => renderer.sharedMesh.GetBlendShapeIndex(second) >= 0))
                .Select(renderer => (AnimationUtility.CalculateTransformPath(renderer.transform, root.transform), renderer.sharedMesh))
                .ToList();

        internal static AnimatorController PreviewShapes(List<Object> made, List<(string path, Mesh mesh)> meshes, Dictionary<string, string> shapeNames, out string[] raw, out string[] looks, out string[] fades) {
            var names = Resolve(new OldPrefab[0]);
            raw = new[] { names.rLX, names.rLY, names.rRX, names.rRY };
            fades = new[] { names.vFadeL, names.vFadeR, names.fadeL, names.fadeR };
            looks = new[] { names.oLX, names.oLY, names.oRX, names.oRY };
            return new Builder(names, meshes, made, shapeNames).PreviewShapes();
        }

        static void PatchFade(GameObject avatarRoot, VAPEyeLook eyeLook, Names names, Action<Object> saveAsset) {
            var targets = new[] { names.vFadeL, names.vFadeR, names.fadeL, names.fadeR };
            var amounts = new Dictionary<string, float[]>();
            foreach (var fade in eyeLook.verticalEaseOuts ?? new List<VAPEyeLook.Fade>()) {
                if (fade == null || string.IsNullOrEmpty(fade.blendshape) || fade.Left <= 0f && fade.Right <= 0f) {
                    continue;
                }
                string key = "blendShape." + fade.blendshape;
                if (!amounts.TryGetValue(key, out var values)) {
                    amounts[key] = values = new float[targets.Length];
                }
                int offset = fade.direction == VAPEyeLook.FadeDirection.All ? 2 : 0;
                values[offset] = Mathf.Max(values[offset], Mathf.Clamp01(fade.Left));
                values[offset + 1] = Mathf.Max(values[offset + 1], Mathf.Clamp01(fade.Right));
            }
            if (amounts.Count == 0) {
                return;
            }

            var (clips, layers) = ClipPatch.Apply(avatarRoot, targets, amounts, controller => controller.name.StartsWith("VAP Eye Look") || controller.name.StartsWith("VAP Pupil"), saveAsset, "Eye Look Fades");
            if (layers > 0) {
                Debug.Log(Log + $"Added eye look fade curves to {clips} animations in {layers} layers.", eyeLook);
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
            readonly Names names;
            readonly List<(string path, Mesh mesh)> meshes;
            readonly List<Object> made;
            readonly Motion none;
            readonly Dictionary<string, string> shapeNames;
            readonly List<VAPEyeLook.ForceBlink> forceBlinks;

            internal Builder(Names names, List<(string path, Mesh mesh)> meshes, List<Object> made, Dictionary<string, string> shapeNames, List<VAPEyeLook.ForceBlink> forceBlinks = null) {
                this.forceBlinks = forceBlinks ?? new List<VAPEyeLook.ForceBlink>();
                this.names = names;
                this.meshes = meshes;
                this.shapeNames = shapeNames ?? new Dictionary<string, string>();
                this.made = made;
                none = AssetDatabase.LoadAssetAtPath<AnimationClip>(SingleFramePath);
            }

            T Made<T>(T item) where T : Object {
                item.hideFlags = HideFlags.HideInHierarchy;
                made.Add(item);
                return item;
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
                if (names.ftLX != null) {
                    copies[names.oLX] = names.ftLX;
                    copies[names.oLY] = names.ftLY;
                    copies[names.oRX] = names.ftRX;
                    copies[names.oRY] = names.ftRY;
                }
                if (names.ftLidL != null) {
                    copies[names.oLidL] = names.ftLidL;
                    copies[names.oLidR] = names.ftLidR;
                }
                if (copies.Count > 0) {
                    values = values.Concat(values.Where(pair => copies.ContainsKey(pair.parameter)).Select(pair => (copies[pair.parameter], pair.value))).ToArray();
                }
                return Clip("AAP " + string.Join(", ", values.Select(pair => pair.parameter + " " + pair.value)), values.Select(pair => ("", typeof(Animator), pair.parameter, pair.value)).ToArray());
            }

            string ShapeName(string shape) => shapeNames.TryGetValue(shape, out var name) ? name : shape;

            AnimationClip Shape(params (string shape, float value)[] values) =>
                Clip(string.Join(" + ", values.Select(pair => ShapeName(pair.shape))), values.SelectMany(pair => meshes.Where(item => item.mesh.GetBlendShapeIndex(ShapeName(pair.shape)) >= 0).Select(item => (item.path, typeof(SkinnedMeshRenderer), "blendShape." + ShapeName(pair.shape), pair.value))).ToArray());

            AnimationClip Muscle(params (string muscle, float value)[] values) =>
                Clip(string.Join(" + ", values.Select(pair => pair.muscle + " " + pair.value)), values.Select(pair => ("", typeof(Animator), pair.muscle, pair.value)).ToArray());

            BlendTree Tree(string name, BlendTreeType type, string xParameter, string yParameter = null) {
                var tree = Made(new BlendTree { name = name, blendType = type, useAutomaticThresholds = false });
                if (xParameter != null) {
                    tree.blendParameter = xParameter;
                }
                if (yParameter != null) {
                    tree.blendParameterY = yParameter;
                }
                return tree;
            }

            BlendTree Line(string name, string parameter, params (float threshold, Motion motion)[] children) {
                var tree = Tree(name, BlendTreeType.Simple1D, parameter);
                tree.children = children.Select(child => new ChildMotion { threshold = child.threshold, motion = child.motion ?? none, timeScale = 1f, directBlendParameter = Weight }).ToArray();
                return tree;
            }

            BlendTree Plane(string name, string xParameter, string yParameter, params (float horizontal, float vertical, Motion motion)[] children) {
                var tree = Tree(name, BlendTreeType.FreeformCartesian2D, xParameter, yParameter);
                tree.children = children.Select(child => new ChildMotion { position = new Vector2(child.horizontal, child.vertical), motion = child.motion ?? none, timeScale = 1f, directBlendParameter = Weight }).ToArray();
                return tree;
            }

            BlendTree Direct(string name, params Motion[] children) {
                var tree = Tree(name, BlendTreeType.Direct, null);
                tree.children = children.Select(motion => new ChildMotion { motion = motion ?? none, timeScale = 1f, directBlendParameter = Weight }).ToArray();
                return tree;
            }

            Motion[] LookMotions() {
                var leftX = Line("Eye Left X", names.bLX, (-1f, Aap((names.rLX, -1f))), (1f, Aap((names.rLX, 1f))));
                var rightX = Line("Eye Right X", names.track,
                    (0f, Line("Eye Right X Copy", names.bLX, (-1f, Aap((names.rRX, -1f))), (1f, Aap((names.rRX, 1f))))),
                    (1f, Line("Eye Right X Tracked", names.bRX, (-1f, Aap((names.rRX, -1f))), (1f, Aap((names.rRX, 1f))))));
                var tree = Line("Eye Y", names.bY, (-1f, Aap((names.rLY, -1f), (names.rRY, -1f))), (1f, Aap((names.rLY, 1f), (names.rRY, 1f))));
                return new Motion[] { leftX, rightX, tree };
            }

            BlendTree DerpTree() {
                var normal = Direct("Eye Rotation", LookMotions().Append(
                    Plane("Double Sensitivity", names.track, names.sens, (0f, 0f, null), (1f, 0f, null), (0f, 1f, null), (1f, 1f, Direct("Double", LookMotions())))).ToArray());
                var derp = Direct("Derp",
                    Line("Eye Left X", names.bLX, (-1f, Aap((names.rLX, -1f))), (4f, Aap((names.rLX, 1f)))),
                    Line("Eye Right X", names.bRX, (-4f, Aap((names.rRX, -1f))), (1f, Aap((names.rRX, 1f)))),
                    Line("Eye Left Y", names.bY, (-1.25f, Aap((names.rLY, -1f))), (1f, Aap((names.rLY, 1f)))),
                    Line("Eye Right Y", names.bY, (-1f, Aap((names.rRY, -1f))), (1.25f, Aap((names.rRY, 1f)))));
                return Line("Derp Rotation", names.derp, (0f, normal), (1f, derp));
            }

            internal const int LimitDirections = 16;

            Motion[] LimitTrees() => new Motion[] { LimitTree("Eye Left Limit", names.rLX, names.rLY, names.oLX, names.oLY), LimitTree("Eye Right Limit", names.rRX, names.rRY, names.oRX, names.oRY) };

            BlendTree LimitTree(string name, string xParameter, string yParameter, string outX, string outY) {
                var tree = Tree(name, BlendTreeType.SimpleDirectional2D, xParameter, yParameter);
                var children = new List<ChildMotion> { new ChildMotion { position = Vector2.zero, motion = Aap((outX, 0f), (outY, 0f)), timeScale = 1f, directBlendParameter = Weight } };
                for (int index = 0; index < LimitDirections; index++) {
                    float angle = index * Mathf.PI * 2f / LimitDirections;
                    var point = new Vector2(Round(Mathf.Cos(angle)), Round(Mathf.Sin(angle)));
                    children.Add(new ChildMotion { position = point, motion = Aap((outX, point.x), (outY, point.y)), timeScale = 1f, directBlendParameter = Weight });
                }
                tree.children = children.ToArray();
                return tree;
            }

            static float Round(float value) => Mathf.Round(value * 10000f) / 10000f;

            AnimationClip Reset() => Aap((names.rLX, 0f), (names.rRX, 0f), (names.rLY, 0f), (names.rRY, 0f));

            AnimatorController Controller(string name, params (string parameter, AnimatorControllerParameterType type, float value)[] parameters) {
                var controller = Made(new AnimatorController { name = name });
                foreach (var (parameter, type, value) in parameters.GroupBy(candidate => candidate.parameter).Select(group => group.First())) {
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

            (string, AnimatorControllerParameterType, float) F(string parameter, float value = 0f) => (parameter, AnimatorControllerParameterType.Float, value);

            AnimatorStateMachine Machine(string name) => Made(new AnimatorStateMachine { name = name, hideFlags = HideFlags.HideInHierarchy });

            AnimatorState State(AnimatorStateMachine machine, string name, Motion motion, Vector3 position) {
                var state = machine.AddState(name, position);
                state.motion = motion;
                state.writeDefaultValues = true;
                made.Add(state);
                return state;
            }

            void Transition(AnimatorState from, AnimatorState to, float? exitTime, params (AnimatorConditionMode mode, float threshold, string parameter)[] conditions) {
                var transition = from.AddTransition(to);
                transition.duration = 0f;
                transition.hasFixedDuration = true;
                transition.hasExitTime = exitTime.HasValue;
                transition.exitTime = exitTime ?? 0f;
                foreach (var (mode, threshold, parameter) in conditions) {
                    transition.AddCondition(mode, threshold, parameter);
                }
                made.Add(transition);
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
                    values.Add((names.oLidL, left.Value));
                    if (names.blinkL != null) {
                        values.Add((names.blinkL, Inverted(left.Value)));
                    }
                }
                if (right.HasValue) {
                    values.Add((names.oLidR, right.Value));
                    if (names.blinkR != null) {
                        values.Add((names.blinkR, Inverted(right.Value)));
                    }
                }
                return Aap(values.ToArray());
            }

            static float Inverted(float lid) => Mathf.Clamp01(1f - lid / Open);

            static bool Chained(VAPEyeLook.ForceBlink blink) => blink.mode == VAPEyeLook.ForceBlinkMode.Blend || blink.mode == VAPEyeLook.ForceBlinkMode.Additive;

            List<VAPEyeLook.ForceBlink> Extras(bool left) => forceBlinks.Where(blink => (left ? blink.useLeft : blink.useRight) && !Chained(blink)).ToList();

            static string Proxy(bool left, string stage) => "VAP/EyeLook/ForceBlink" + (left ? "Left" : "Right") + stage;

            List<VAPEyeLook.ForceBlink> Stage(bool left, VAPEyeLook.ForceBlinkMode mode) => Extras(left).Where(blink => blink.mode == mode && blink.thresholds.Count > 0).ToList();

            bool LinearParameter(bool left) {
                var linear = Stage(left, VAPEyeLook.ForceBlinkMode.LinearAdditive);
                return linear.Count > 0 && (Stage(left, VAPEyeLook.ForceBlinkMode.EasedAdditive).Count > 0 || linear.Any(blink => blink.thresholds.Any(threshold => threshold.blink < 0f)));
            }

            bool NeedsChain(bool left) => Stage(left, VAPEyeLook.ForceBlinkMode.EasedAdditive).Count > 0 && Stage(left, VAPEyeLook.ForceBlinkMode.LinearAdditive).Count == 0
                && BlinkGroups(left).Any(group => group.entries.Count > 1);

            List<(List<VAPEyeLook.ForceBlink> entries, string proxy)> BlinkGroups(bool left) {
                var groups = new List<List<VAPEyeLook.ForceBlink>>();
                foreach (var blink in forceBlinks.Where(entry => (left ? entry.useLeft : entry.useRight) && Chained(entry))) {
                    if (blink.mode == VAPEyeLook.ForceBlinkMode.Additive && groups.Count > 0) {
                        groups[groups.Count - 1].Add(blink);
                    } else {
                        groups.Add(new List<VAPEyeLook.ForceBlink> { blink });
                    }
                }
                bool opens = Extras(left).Any(blink => blink.thresholds.Any(threshold => threshold.blink < 0f));
                float Max(VAPEyeLook.ForceBlink blink) => blink.thresholds.Count == 0 ? 0f : blink.thresholds.Max(threshold => Mathf.Clamp01(threshold.blink));
                string sideName = left ? "Left" : "Right";
                return groups.Select((list, index) => (list, list.Count > 1 && (index < groups.Count - 1 || opens && list.Sum(Max) > 1f)
                    ? "VAP/EyeLook/ForceBlink" + sideName + index : null)).ToList();
            }

            AnimationClip BlinkAmount(float amount, bool left, string proxy = null) {
                float lid = Mathf.Lerp(Open, Closed, amount);
                var values = new List<(string, float)> { (left ? names.oLidL : names.oLidR, lid) };
                string blink = left ? names.blinkL : names.blinkR;
                if (blink != null) {
                    values.Add((blink, Inverted(lid)));
                }
                if (proxy != null) {
                    values.Add((proxy, amount));
                }
                return Aap(values.ToArray());
            }

            AnimationClip LidDelta(float amount, bool left, string proxy = null) {
                float dilation = (Closed - Open) * amount;
                var values = new List<(string, float)> { (left ? names.oLidL : names.oLidR, dilation) };
                string blink = left ? names.blinkL : names.blinkR;
                if (blink != null) {
                    values.Add((blink, -dilation / Open));
                }
                if (proxy != null) {
                    values.Add((proxy, amount));
                }
                return Aap(values.ToArray());
            }

            static float EaseRange(VAPEyeLook.ForceBlink blink, bool shut) =>
                Mathf.Max(0.01f, blink.thresholds.Select(threshold => shut ? Mathf.Clamp(threshold.blink, 0f, 1f) : -Mathf.Clamp(threshold.blink, -1f, 0f)).DefaultIfEmpty(0f).Max());

            static float Eased(VAPEyeLook.ForceBlink blink, float amount, float chain) {
                if (amount == 0f) {
                    return 0f;
                }
                float range = EaseRange(blink, amount > 0f);
                float diagonal = Mathf.Clamp01(chain);
                return PupilDilationBuild.Settled(diagonal, amount, range) - diagonal;
            }

            static List<float> EaseKnots(VAPEyeLook.ForceBlink blink, float amount) =>
                PupilDilationBuild.Knots(amount, EaseRange(blink, amount > 0f)).ToList();

            Motion BakedHead(string name, VAPEyeLook.ForceBlink blink, Motion off, bool offIsZero, Func<float, Motion> amount, List<float> knots) {
                var ts = blink.thresholds.OrderBy(threshold => threshold.value).Select(threshold => (value: threshold.value, blink: Mathf.Clamp01(threshold.blink))).ToList();
                var children = new List<(float, Motion)>();
                for (int index = 0; index < ts.Count; index++) {
                    children.Add((ts[index].value, ts[index].blink <= 0f ? off : amount(ts[index].blink)));
                    if (index + 1 == ts.Count || ts[index + 1].value <= ts[index].value) {
                        continue;
                    }
                    if ((ts[index].blink <= 0f || ts[index + 1].blink <= 0f) && !offIsZero) {
                        continue;
                    }
                    float start = ts[index].blink, end = ts[index + 1].blink;
                    var between = knots.Where(knot => knot > Mathf.Min(start, end) + 1e-4f && knot < Mathf.Max(start, end) - 1e-4f);
                    foreach (var knot in start < end ? between.OrderBy(candidate => candidate) : between.OrderByDescending(candidate => candidate)) {
                        children.Add((Mathf.Lerp(ts[index].value, ts[index + 1].value, (knot - start) / (end - start)), amount(knot)));
                    }
                }
                return Line(name + " " + blink.parameter, blink.parameter, children.ToArray());
            }

            Motion EntryTree(string name, VAPEyeLook.ForceBlink entry, Func<float, Motion> blink) =>
                Line(name + " " + entry.parameter, entry.parameter, entry.thresholds.OrderBy(threshold => threshold.value).Select(threshold => (threshold.value, blink(Mathf.Clamp01(threshold.blink)))).ToArray());

            Motion Chain(string name, string input, bool left, Func<float, Motion> amount, Func<float, Motion> delta, List<float> knots = null) {
                var groups = BlinkGroups(left);
                if (groups.Count == 0) {
                    return Line(name, input, (0f, amount(0f)), (1f, amount(1f)));
                }
                Motion next = amount(0f);
                for (int groupIndex = groups.Count - 1; groupIndex >= 0; groupIndex--) {
                    var (group, proxy) = groups[groupIndex];
                    var off = next;
                    bool offIsZero = groupIndex == groups.Count - 1;
                    Motion Head() {
                        if (knots != null) {
                            return BakedHead(name, group[0], off, offIsZero, amount, knots);
                        } else {
                            return EntryTree(name, group[0], blinkAmount => blinkAmount <= 0f ? off : amount(blinkAmount));
                        }
                    }
                    if (group.Count == 1) {
                        next = Head();
                    } else if (proxy == null) {
                        next = Direct(name + " " + group[0].parameter + " Additive",
                            new[] { Head() }.Concat(group.Skip(1).Select(blink => EntryTree(name, blink, delta))).ToArray());
                    } else {
                        var sum = Direct(name + " " + group[0].parameter + " Sum", group.Select(blink => EntryTree(name, blink, blinkAmount => Aap((proxy, blinkAmount)))).ToArray());
                        next = Direct(name + " " + group[0].parameter + " Additive", sum,
                            Line(name + " " + group[0].parameter + " Capped", proxy, (0f, off), (1f, amount(1f))));
                    }
                }
                return next;
            }

            Motion ForceBlinkTree(string name, string input, bool left) {
                var linear = Stage(left, VAPEyeLook.ForceBlinkMode.LinearAdditive);
                var eased = Stage(left, VAPEyeLook.ForceBlinkMode.EasedAdditive);
                if (linear.Count == 0 && eased.Count == 0) {
                    return Chain(name, input, left, amount => BlinkAmount(amount, left), amount => amount <= 0f ? null : LidDelta(amount, left));
                }
                var groups = BlinkGroups(left);
                string lin = LinearParameter(left) ? Proxy(left, "Linear") : null;
                string ease = eased.Count > 1 ? Proxy(left, "Eased") : null;
                string chain = NeedsChain(left) ? Proxy(left, "Chain") : null;

                AnimationClip Out(float value) {
                    if (ease == null) {
                        return BlinkAmount(value, left, chain);
                    } else if (chain != null) {
                        return Aap((ease, value), (chain, value));
                    } else {
                        return Aap((ease, value));
                    }
                }
                AnimationClip OutDelta(float value, bool chained = false) {
                    string proxy = chained ? chain : null;
                    if (ease == null) {
                        return LidDelta(value, left, proxy);
                    } else if (proxy != null) {
                        return Aap((ease, value), (proxy, value));
                    } else {
                        return Aap((ease, value));
                    }
                }
                Motion Entry(VAPEyeLook.ForceBlink blink, Func<float, Motion> child) =>
                    Line(name + " " + blink.parameter, blink.parameter, blink.thresholds.OrderBy(threshold => threshold.value).Select(threshold => (threshold.value, child(Mathf.Clamp(threshold.blink, -1f, 1f)))).ToArray());
                Motion StageEntry(VAPEyeLook.ForceBlink blink, string read, float at) => Entry(blink, start => read == null || start == 0f
                    ? (Motion)OutDelta(Eased(blink, start, at))
                    : Line(name + " " + blink.parameter + " " + start, read, EaseKnots(blink, start).Select(knot => (knot, (Motion)OutDelta(Eased(blink, start, knot)))).ToArray()));

                var children = new List<Motion>();
                if (lin == null && eased.Count == 0) {
                    children.Add(Chain(name, input, left, amount => BlinkAmount(amount, left), amount => amount <= 0f ? null : LidDelta(amount, left)));
                    children.AddRange(linear.Select(blink => Entry(blink, start => LidDelta(start, left))));
                } else if (lin != null) {
                    children.Add(Chain(name, input, left, amount => Aap((lin, amount)), amount => amount <= 0f ? null : Aap((lin, amount))));
                    children.AddRange(linear.Select(blink => Entry(blink, start => Aap((lin, start)))));
                    children.Add(Line(name + " Linear", lin, (0f, Out(0f)), (1f, Out(1f))));
                    children.AddRange(eased.Select(blink => StageEntry(blink, lin, 0f)));
                } else if (groups.Count == 0 || chain != null) {
                    children.Add(Chain(name, input, left, Out, amount => amount <= 0f ? null : OutDelta(amount, true)));
                    children.AddRange(eased.Select(blink => StageEntry(blink, chain ?? input, 0f)));
                } else {
                    var knots = eased.SelectMany(blink => blink.thresholds.SelectMany(threshold => EaseKnots(blink, Mathf.Clamp(threshold.blink, -1f, 1f)))).Distinct().OrderBy(knot => knot).ToList();
                    children.Add(Chain(name, input, left, amount => Direct(name + " At " + amount, new Motion[] { Out(amount) }.Concat(eased.Select(blink => StageEntry(blink, null, amount))).ToArray()), null, knots));
                }
                if (ease != null) {
                    children.Add(Line(name + " Eased", ease, (0f, BlinkAmount(0f, left)), (1f, BlinkAmount(1f, left))));
                }
                return Direct(name + " Combined", children.ToArray());
            }

            AnimatorControllerLayer BlinkLayer() {
                var machine = Machine("VAP Eye Look Blink");
                BlendTree Control() => Direct("Blink Control", ForceBlinkTree("Left Blink", names.overL, true), ForceBlinkTree("Right Blink", names.overR, false));
                var curve = Made(new AnimationClip { name = "Blink Curve" });
                AnimationUtility.SetEditorCurve(curve, EditorCurveBinding.FloatCurve("", typeof(Animator), BlinkWeight),
                    new AnimationCurve(new Keyframe(0f, 0f, 30f, 30f), new Keyframe(0.1f, 1f, 0f, -30f), new Keyframe(0.2f, 0f, 0f, 0f)));

                var idle = State(machine, "Idle", Control(), new Vector3(300f, 0f));
                var twice = State(machine, "Double Blink", Control(), new Vector3(300f, 200f));
                var blink = State(machine, "Start Blink", Direct("Blink", curve,
                    Line("Blink Weight", BlinkWeight, (0f, Control()), (1f, Lid(Closed, Closed)))), new Vector3(550f, 100f));
                var tracked = State(machine, "Eye Tracking", Direct("Eye Tracking",
                    Line("Left Eyelid", names.bLidL, (0f, Lid(0f, null)), (Open, Lid(Open, null)), (1f, Lid(1f, null))),
                    Line("Right Eyelid", names.bLidR, (0f, Lid(null, 0f)), (Open, Lid(null, Open)), (1f, Lid(null, 1f)))), new Vector3(50f, 100f));
                machine.defaultState = idle;
                Driver(idle, VRC_AvatarParameterDriver.ChangeType.Random, 0f, 0.25f, 0.5f, 1f);
                Driver(twice, VRC_AvatarParameterDriver.ChangeType.Set, 0f);
                Transition(idle, blink, null, (AnimatorConditionMode.If, 0f, names.blink), (AnimatorConditionMode.Less, 0.5f, names.bLidL), (AnimatorConditionMode.Less, 0.5f, names.bLidR));
                Transition(idle, tracked, null, (AnimatorConditionMode.Greater, 0.5f, names.track));
                Transition(twice, blink, null, (AnimatorConditionMode.Greater, 0f, Weight));
                Transition(blink, twice, 1f, (AnimatorConditionMode.If, 0f, BlinkDouble));
                Transition(blink, idle, 1f, (AnimatorConditionMode.IfNot, 0f, BlinkDouble), (AnimatorConditionMode.Greater, 0.5f, names.bLidL), (AnimatorConditionMode.Greater, 0.5f, names.bLidR));
                Transition(tracked, idle, null, (AnimatorConditionMode.Less, 0.5f, names.track));
                return new AnimatorControllerLayer { name = "VAP Eye Look Blink", defaultWeight = 0f, stateMachine = machine };
            }

            AnimatorControllerLayer Layer(string name, Motion motion) {
                var machine = Machine(name);
                machine.defaultState = State(machine, name, motion, new Vector3(300f, 0f));
                return new AnimatorControllerLayer { name = name, defaultWeight = 1f, stateMachine = machine };
            }

            BlendTree Fade(string name, string fade, string verticalFade, string xParameter, string yParameter, string down, string up, string minus, string plus) =>
                Line(name, fade,
                    (0f, Direct(name + " Shapes",
                        Line(name + " Vertical Fade", verticalFade,
                            (0f, Line(name + " Vertical", yParameter, (-1f, Shape((down, 100f))), (0f, null), (1f, Shape((up, 100f))))),
                            (1f, null)),
                        Line(name + " Horizontal", xParameter, (-1f, Shape((minus, 100f))), (0f, null), (1f, Shape((plus, 100f)))))),
                    (1f, null));

            Motion[] ShapeTrees() => new Motion[] {
                Direct("Left Eye Rotate",
                    Line("Left Eye Rotate Horizontal", names.oLX, (-1f, Shape(("EyeRotateOutLeft", 100f))), (0f, null), (1f, Shape(("EyeRotateInLeft", 100f)))),
                    Line("Left Eye Rotate Vertical", names.oLY, (-1f, Shape(("EyeRotateDownLeft", 100f))), (0f, null), (1f, Shape(("EyeRotateUpLeft", 100f))))),
                Direct("Right Eye Rotate",
                    Line("Right Eye Rotate Horizontal", names.oRX, (-1f, Shape(("EyeRotateInRight", 100f))), (0f, null), (1f, Shape(("EyeRotateOutRight", 100f)))),
                    Line("Right Eye Rotate Vertical", names.oRY, (-1f, Shape(("EyeRotateDownRight", 100f))), (0f, null), (1f, Shape(("EyeRotateUpRight", 100f))))),
                Fade("Eye Look Left", names.fadeL, names.vFadeL, names.oLX, names.oLY, "EyeLookDownLeft", "EyeLookUpLeft", "EyeLookOutLeft", "EyeLookInLeft"),
                Fade("Eye Look Right", names.fadeR, names.vFadeR, names.oRX, names.oRY, "EyeLookDownRight", "EyeLookUpRight", "EyeLookInRight", "EyeLookOutRight"),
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
                    F(Weight, 1f), F(names.rLX), F(names.rLY), F(names.rRX), F(names.rRY), F(names.oLX), F(names.oLY), F(names.oRX), F(names.oRY), F(names.fadeL), F(names.fadeR), F(names.vFadeL), F(names.vFadeR));
                controller.layers = new[] { Layer("VAP Eye Look Preview", Direct("VAP Eye Look Preview", LimitTrees().Concat(ShapeTrees()).ToArray())) };
                return controller;
            }

            internal AnimatorController Additive() {
                var controller = Controller("VAP Eye Look Additive", Parameters(false));
                var limits = LimitTrees();
                controller.layers = new[] {
                    Layer("VAP Eye Look Additive", Direct("VAP Eye Look Additive", Reset(), DerpTree(), limits[0], limits[1],
                        Plane("Eye Left Rotation", names.oLX, names.oLY,
                            (0f, 0f, Muscle(("Left Eye In-Out", 0f), ("Left Eye Down-Up", 0f))), (-1f, 0f, Muscle(("Left Eye In-Out", 1f))), (1f, 0f, Muscle(("Left Eye In-Out", -1f))),
                            (0f, 1f, Muscle(("Left Eye Down-Up", 1f))), (0f, -1f, Muscle(("Left Eye Down-Up", -1f))),
                            (-1f, 1f, Muscle(("Left Eye In-Out", 1f), ("Left Eye Down-Up", 1f))), (-1f, -1f, Muscle(("Left Eye In-Out", 1f), ("Left Eye Down-Up", -1f))),
                            (1f, -1f, Muscle(("Left Eye In-Out", -1f), ("Left Eye Down-Up", -1f))), (1f, 1f, Muscle(("Left Eye In-Out", -1f), ("Left Eye Down-Up", 1f)))),
                        Plane("Eye Right Rotation", names.oRX, names.oRY,
                            (0f, 0f, Muscle(("Right Eye In-Out", 0f), ("Right Eye Down-Up", 0f))), (1f, 0f, Muscle(("Right Eye In-Out", 1f))), (-1f, 0f, Muscle(("Right Eye In-Out", -1f))),
                            (0f, 1f, Muscle(("Right Eye Down-Up", 1f))), (0f, -1f, Muscle(("Right Eye Down-Up", -1f))),
                            (1f, -1f, Muscle(("Right Eye In-Out", 1f), ("Right Eye Down-Up", -1f))), (1f, 1f, Muscle(("Right Eye In-Out", 1f), ("Right Eye Down-Up", 1f))),
                            (-1f, -1f, Muscle(("Right Eye In-Out", -1f), ("Right Eye Down-Up", -1f))), (-1f, 1f, Muscle(("Right Eye In-Out", -1f), ("Right Eye Down-Up", 1f)))))),
                };
                return controller;
            }

            (string, AnimatorControllerParameterType, float)[] Parameters(bool fx) {
                var list = new List<(string, AnimatorControllerParameterType, float)> {
                    F(Weight, 1f), F(names.track), F(names.sens, 0.6f), F(names.derp), F(names.bLX), F(names.bRX), F(names.bY),
                    F(names.rLX), F(names.rLY), F(names.rRX), F(names.rRY), F(names.oLX), F(names.oLY), F(names.oRX), F(names.oRY),
                };
                if (names.ftLX != null) {
                    list.AddRange(new[] { F(names.ftLX), F(names.ftLY), F(names.ftRX), F(names.ftRY) });
                }
                if (fx) {
                    list.AddRange(new[] {
                        F(names.bLidL), F(names.bLidR), F(names.overL), F(names.overR), F(names.fadeL), F(names.fadeR), F(names.vFadeL), F(names.vFadeR),
                        F(names.oLidL, Open), F(names.oLidR, Open), F(BlinkWeight),
                        (names.blink, AnimatorControllerParameterType.Bool, 1f), (BlinkDouble, AnimatorControllerParameterType.Bool, 0f),
                    });
                }
                if (fx) {
                    list.AddRange(forceBlinks.Select(blink => F(blink.parameter)));
                    list.AddRange(new[] { true, false }.SelectMany(BlinkGroups).Where(group => group.proxy != null).Select(group => F(group.proxy)));
                    list.AddRange(new[] { true, false }.Where(NeedsChain).Select(left => F(Proxy(left, "Chain"))));
                    list.AddRange(new[] { true, false }.Where(LinearParameter).Select(left => F(Proxy(left, "Linear"))));
                    list.AddRange(new[] { true, false }.Where(left => Stage(left, VAPEyeLook.ForceBlinkMode.EasedAdditive).Count > 1).Select(left => F(Proxy(left, "Eased"))));
                }
                if (fx && names.blinkL != null) {
                    list.Add(F(names.blinkL));
                    list.Add(F(names.blinkR));
                }
                if (fx && names.ftLidL != null) {
                    list.Add(F(names.ftLidL, Open));
                    list.Add(F(names.ftLidR, Open));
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
                    EyeLookBuild.Process(ctx.AvatarRootObject, asset => ctx.AssetSaver.SaveAsset(asset)));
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
                    EyeLookBuild.ProcessFade(ctx.AvatarRootObject, asset => ctx.AssetSaver.SaveAsset(asset)));
        }
    }
#endif
}
#endif
