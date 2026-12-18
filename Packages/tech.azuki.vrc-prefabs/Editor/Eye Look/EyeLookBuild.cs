using System;
using System.Collections.Generic;
using System.Globalization;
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
        const string BlinkDouble = "VAP/EyeLook/BlinkRepeat";
        const string BlinkWait = "VAP/EyeLook/BlinkWait";
        const string BlinkSpeed = "VAP/EyeLook/BlinkSpeed";
        const string BlinkCurve = "VAP/EyeLook/BlinkCurve";
        const string BlinkTotalLeft = "VAP/EyeLook/BlinkTotalLeft";
        const string BlinkTotalRight = "VAP/EyeLook/BlinkTotalRight";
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

        internal static string EyeLookName(VAPExpressions expressions, string key) => expressions.eyeLookNames.FirstOrDefault(nameEntry => nameEntry.key == key)?.name;

        internal static string Renamed(VAPExpressions expressions, string key, string name) {
            string renamed = EyeLookName(expressions, key);
            return string.IsNullOrEmpty(renamed) || renamed == name ? null : renamed;
        }

        internal static bool Duplicate(VAPExpressions expressions) => expressions is VAPDescriptorExpressions descriptorExpressions && descriptorExpressions.Other() != null;

        internal static IEnumerable<VAPExpressions> NameOwners(GameObject avatarRoot) => avatarRoot.GetComponentsInChildren<VAPExpressions>(true).Where(owner => owner.eyeLookParameters && !Duplicate(owner));

        internal static string NameProblem(VAPExpressions expressions, string key, ICollection<OldPrefab> kinds) {
            string name = EyeLookName(expressions, key);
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
            if (expressions.eyeLookNames.Count(nameEntry => nameEntry.name == name && shown.Any(field => field.key == nameEntry.key)) > 1) {
                return $"\"{name}\" is listed more than once.";
            }
            return null;
        }

        internal static Dictionary<string, string> Renames(VAPExpressions expressions, ICollection<OldPrefab> kinds) {
            var names = new Dictionary<string, string>();
            foreach (var field in Shown(kinds)) {
                if (!(Renamed(expressions, field.key, field.name) is string renamed)) {
                    continue;
                }
                if (NameProblem(expressions, field.key, kinds) is string problem) {
                    Debug.LogWarning(Log + $"{expressions.name}: {problem} Skipped.", expressions);
                    continue;
                }
                names[renamed] = field.name;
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
            foreach (var expressions in NameOwners(avatarRoot)) {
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
            internal string rawLeftX, rawRightX, rawY, rawLidLeft, rawLidRight;
            internal string unlimitedLeftX, unlimitedLeftY, unlimitedRightX, unlimitedRightY;
            internal string tracking, sensitivity, derp, blink, shutLidLeft, shutLidRight, fadeLeft, fadeRight, verticalFadeLeft, verticalFadeRight;
            internal string outputLeftX, outputLeftY, outputRightX, outputRightY, outputLidLeft, outputLidRight;
            internal string blinkLeft, blinkRight;
            internal string faceTrackingLeftX, faceTrackingLeftY, faceTrackingRightX, faceTrackingRightY, faceTrackingLidLeft, faceTrackingLidRight;
        }

        internal static string[] RawEyelids() {
            var names = Resolve(new OldPrefab[0]);
            return new[] { names.rawLidLeft, names.rawLidRight };
        }

        internal static string[] Eyelids() {
            var names = Resolve(new OldPrefab[0]);
            return new[] { names.outputLidLeft, names.outputLidRight };
        }

        static Names Resolve(ICollection<OldPrefab> old) => new Names {
            rawLeftX = "VAP/EyeLeftXRaw",
            rawRightX = "VAP/EyeRightXRaw",
            rawY = "VAP/EyeYRaw",
            unlimitedLeftX = "VAP/EyeLook/EyeLeftXUnlimited",
            unlimitedLeftY = "VAP/EyeLook/EyeLeftYUnlimited",
            unlimitedRightX = "VAP/EyeLook/EyeRightXUnlimited",
            unlimitedRightY = "VAP/EyeLook/EyeRightYUnlimited",
            rawLidLeft = "VAP/EyeLidLeftRaw",
            rawLidRight = "VAP/EyeLidRightRaw",
            tracking = "UserEyeTracking",
            sensitivity = Name("sens", old),
            derp = Name("derp", old),
            blink = Name("blink", old),
            shutLidLeft = Name("overL", old),
            shutLidRight = Name("overR", old),
            fadeLeft = Name("fadeL", old),
            fadeRight = Name("fadeR", old),
            verticalFadeLeft = Name("vFadeL", old),
            verticalFadeRight = Name("vFadeR", old),
            outputLeftX = Name("oLX", old),
            outputLeftY = Name("oLY", old),
            outputRightX = Name("oRX", old),
            outputRightY = Name("oRY", old),
            outputLidLeft = Name("oLidL", old),
            outputLidRight = Name("oLidR", old),
            blinkLeft = Name("blinkL", old),
            blinkRight = Name("blinkR", old),
            faceTrackingLeftX = Name("ftLX", old),
            faceTrackingLeftY = Name("ftLY", old),
            faceTrackingRightX = Name("ftRX", old),
            faceTrackingRightY = Name("ftRY", old),
            faceTrackingLidLeft = Name("ftLidL", old),
            faceTrackingLidRight = Name("ftLidR", old),
        };

        static IEnumerable<OldPrefab> OldVRCFury(Component vrcFury) {
            foreach (var controller in ControllerCopy.FullControllers(vrcFury)) {
                if (OldControllers.TryGetValue(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(controller)), out var kind)) {
                    yield return kind;
                }
            }
        }

        static bool IsOldVRCFury(Component vrcFury) => OldVRCFury(vrcFury).Any();

        internal static List<(GameObject gameObject, OldPrefab kind)> OldPrefabs(GameObject avatarRoot) {
            var vrcFuryType = VRCFuryWrap.FindType(VRCFuryWrap.VRCFuryType);
            var found = new List<(GameObject, OldPrefab)>();
            foreach (var transform in avatarRoot.GetComponentsInChildren<Transform>(true)) {
                var gameObject = transform.gameObject;
                var kinds = new HashSet<OldPrefab>();
                if (vrcFuryType != null) {
                    foreach (var vrcFury in gameObject.GetComponents(vrcFuryType)) {
                        kinds.UnionWith(OldVRCFury(vrcFury));
                    }
                }
                foreach (var kind in kinds.OrderBy(prefabKind => prefabKind)) {
                    found.Add((gameObject, kind));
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

            var oldObjects = OldPrefabs(avatarRoot).Select(owner => owner.gameObject).ToList();
            var oldType = VRCFuryWrap.FindType(VRCFuryWrap.VRCFuryType);
            foreach (var gameObject in oldObjects.Distinct()) {
                Debug.Log(Log + $"Removed the old \"{gameObject.name}\" prefab; VRC Eye Look replaces it.", eyeLook);
                var oldVrcFuryComponents = oldType == null ? new Component[0] : gameObject.GetComponents(oldType).Where(IsOldVRCFury).ToArray();
                if (oldVrcFuryComponents.Length > 0) {
                    foreach (var component in gameObject.GetComponents<Component>()) {
                        if (component is VAPFullController || component is VAPParameterBehaviors) {
                            Object.DestroyImmediate(component);
                        }
                    }
                }
                foreach (var vrcFury in oldVrcFuryComponents) {
                    Object.DestroyImmediate(vrcFury);
                }
                if (gameObject.transform.childCount == 0 && gameObject.GetComponents<Component>().Length == 1 && gameObject != avatarRoot) {
                    Object.DestroyImmediate(gameObject);
                }
            }

            var vrcFuryType = VRCFuryWrap.FindType(VRCFuryWrap.VRCFuryType);
            var feature = VRCFuryWrap.FindType(FullControllerSource.FeatureType);
            if (vrcFuryType == null || feature == null) {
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
                Behavior(names.rawLeftX, "EyeLookInLeft - EyeLookOutLeft"),
                Behavior(names.rawRightX, "EyeLookOutRight - EyeLookInRight"),
                Behavior(names.rawY, "(EyeLookUpLeft + EyeLookUpRight - EyeLookDownLeft - EyeLookDownRight) / 2"),
                Behavior(names.rawLidLeft, "(1 - EyeClosedLeft) * 0.75 + EyeWideLeft * 0.25"),
                Behavior(names.rawLidRight, "(1 - EyeClosedRight) * 0.75 + EyeWideRight * 0.25"),
            };

            var made = new List<Object>();
            var blinks = oldKinds.Contains(OldPrefab.BetterBlink) ? BlinkTrees.Empty : BlinkTrees.Of(eyeLook);
            var builder = new Builder(names, meshes, made, shapeNames, blinks, eyeLook);
            if (limits.Length > 0) {
                ApplyLimits(avatarRoot, limits, saveAsset, eyeLook);
            }
            var fx = builder.Fx();
            var additive = builder.Additive();
            foreach (var asset in made) {
                saveAsset?.Invoke(asset);
            }

            var globals = new List<string> { Weight, names.rawLeftX, names.rawRightX, names.rawY, names.rawLidLeft, names.rawLidRight, names.tracking, names.sensitivity, names.derp, names.blink, names.shutLidLeft, names.shutLidRight, names.fadeLeft, names.fadeRight, names.verticalFadeLeft, names.verticalFadeRight, names.outputLeftX, names.outputLeftY, names.outputRightX, names.outputRightY, names.outputLidLeft, names.outputLidRight };
            globals.AddRange(blinks.Parameters());
            if (names.blinkLeft != null) {
                globals.Add(names.blinkLeft);
                globals.Add(names.blinkRight);
            }
            if (names.faceTrackingLeftX != null) {
                globals.AddRange(new[] { names.faceTrackingLeftX, names.faceTrackingLeftY, names.faceTrackingRightX, names.faceTrackingRightY });
            }
            if (names.faceTrackingLidLeft != null) {
                globals.AddRange(new[] { names.faceTrackingLidLeft, names.faceTrackingLidRight });
            }
            ControllerCopy.AddFullController(ControllerCopy.LastChild(avatarRoot, "VAP Eye Look"), vrcFuryType, feature, globals.Distinct(),
                (fx, VRCAvatarDescriptor.AnimLayerType.FX), (additive, VRCAvatarDescriptor.AnimLayerType.Additive));
            if (descriptor != null) {
                Debug.Log(Log + "Turned on the descriptor's Eye Look and Face Tracking.", eyeLook);
            }
            Debug.Log(Log + $"Built eye look and blinking from \"{names.rawLeftX}\", \"{names.rawRightX}\", \"{names.rawY}\", \"{names.rawLidLeft}\" and \"{names.rawLidRight}\" into \"{names.outputLeftX}\", \"{names.outputLeftY}\", \"{names.outputRightX}\", \"{names.outputRightY}\", \"{names.outputLidLeft}\" and \"{names.outputLidRight}\".", eyeLook);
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
            eyeLook.forceBlinks.Where(blink => !string.IsNullOrEmpty(blink.parameter) && (blink.useLeft || blink.useRight) && blink.thresholds.Count > 0).ToList();

        internal static readonly (string muscle, string field)[] Ranges = {
            ("Left Eye In-Out", nameof(VAPEyeLook.leftInOut)),
            ("Left Eye Down-Up", nameof(VAPEyeLook.leftDownUp)),
            ("Right Eye In-Out", nameof(VAPEyeLook.rightInOut)),
            ("Right Eye Down-Up", nameof(VAPEyeLook.rightDownUp)),
        };

        internal static (string muscle, float? min, float? max)[] RangeOverrides(VAPEyeLook eyeLook) {
            var values = new[] { eyeLook.leftInOut, eyeLook.leftDownUp, eyeLook.rightInOut, eyeLook.rightDownUp };
            return Ranges.Select((row, index) => (row.muscle, range: values[index])).Where(row => row.range.minOverridden || row.range.maxOverridden)
                .Select(row => (row.muscle, row.range.minOverridden ? Mathf.Clamp(row.range.min, -180f, 0f) : (float?)null, row.range.maxOverridden ? Mathf.Clamp(row.range.max, 0f, 180f) : (float?)null)).ToArray();
        }

        static void ApplyLimits(GameObject avatarRoot, (string muscle, float? min, float? max)[] limits, Action<Object> saveAsset, Component component) {
            var root = avatarRoot.transform;
            var animator = VAPAvatar.Humanoid(avatarRoot);
            if (animator == null) {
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
                for (int axis = 0; axis < 3; axis++) {
                    int muscle = HumanTrait.MuscleFromBone((int)bone, axis);
                    if (muscle < 0) {
                        continue;
                    }
                    string name = HumanTrait.MuscleName[muscle];
                    if (limit.useDefaultValues) {
                        min[axis] = HumanTrait.GetMuscleDefaultMin(muscle);
                        max[axis] = HumanTrait.GetMuscleDefaultMax(muscle);
                    }
                    var match = limits.FirstOrDefault(candidate => candidate.muscle == name);
                    if (match.muscle == null) {
                        continue;
                    }
                    if (match.min.HasValue) {
                        min[axis] = match.min.Value;
                    }
                    if (match.max.HasValue) {
                        max[axis] = match.max.Value;
                    }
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
            string Side(float? value) => value.HasValue ? value.Value.ToString("0.#") : "the rig's value";
            Debug.Log(Log + "Set the rig's eye limits: " +
                      string.Join(", ", limits.Select(limit => $"{limit.muscle} {Side(limit.min)} to {Side(limit.max)}")) + ".", component);
        }

        internal static List<(string path, Mesh mesh)> ShapeMeshes(GameObject root, IEnumerable<string> shapes) =>
            root.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Where(renderer => renderer.sharedMesh != null && shapes.Any(second => renderer.sharedMesh.GetBlendShapeIndex(second) >= 0))
                .Select(renderer => (AnimationUtility.CalculateTransformPath(renderer.transform, root.transform), renderer.sharedMesh))
                .ToList();

        internal static AnimatorController PreviewShapes(List<Object> made, List<(string path, Mesh mesh)> meshes, Dictionary<string, string> shapeNames, out string[] unlimited, out string[] looks, out string[] fades) {
            var names = Resolve(new OldPrefab[0]);
            unlimited = new[] { names.unlimitedLeftX, names.unlimitedLeftY, names.unlimitedRightX, names.unlimitedRightY };
            fades = new[] { names.verticalFadeLeft, names.verticalFadeRight, names.fadeLeft, names.fadeRight };
            looks = new[] { names.outputLeftX, names.outputLeftY, names.outputRightX, names.outputRightY };
            return new Builder(names, meshes, made, shapeNames).PreviewShapes();
        }

        static void PatchFade(GameObject avatarRoot, VAPEyeLook eyeLook, Names names, Action<Object> saveAsset) {
            var targets = new[] { names.verticalFadeLeft, names.verticalFadeRight, names.fadeLeft, names.fadeRight };
            var amounts = new Dictionary<string, float[]>();
            foreach (var fade in eyeLook.verticalEaseOuts) {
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
            readonly BlinkTrees blinks;
            readonly VAPEyeLook eyeLook;

            internal Builder(Names names, List<(string path, Mesh mesh)> meshes, List<Object> made, Dictionary<string, string> shapeNames, BlinkTrees blinks = null, VAPEyeLook eyeLook = null) {
                this.blinks = blinks ?? BlinkTrees.Empty;
                this.eyeLook = eyeLook;
                this.names = names;
                this.meshes = meshes;
                this.shapeNames = shapeNames ?? new Dictionary<string, string>();
                this.made = made;
                none = AssetDatabase.LoadAssetAtPath<AnimationClip>(SingleFramePath);
            }

            T Made<T>(T item) where T : Object => ControllerCopy.AddHidden(made, item);

            AnimationClip Clip(string name, params (string path, Type type, string property, float value)[] curves) {
                var clip = Made(new AnimationClip { name = name });
                foreach (var (path, type, property, value) in curves) {
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, type, property), new AnimationCurve(new Keyframe(0f, value)));
                }
                return clip;
            }

            AnimationClip Aap(params (string parameter, float value)[] values) =>
                Clip("AAP " + string.Join(", ", values.Select(pair => pair.parameter + " " + pair.value)), AapCurves(values));

            (string path, Type type, string property, float value)[] AapCurves(params (string parameter, float value)[] values) {
                var copies = new Dictionary<string, string>();
                if (names.faceTrackingLeftX != null) {
                    copies[names.outputLeftX] = names.faceTrackingLeftX;
                    copies[names.outputLeftY] = names.faceTrackingLeftY;
                    copies[names.outputRightX] = names.faceTrackingRightX;
                    copies[names.outputRightY] = names.faceTrackingRightY;
                }
                if (names.faceTrackingLidLeft != null) {
                    copies[names.outputLidLeft] = names.faceTrackingLidLeft;
                    copies[names.outputLidRight] = names.faceTrackingLidRight;
                }
                if (copies.Count > 0) {
                    values = values.Concat(values.Where(pair => copies.ContainsKey(pair.parameter)).Select(pair => (copies[pair.parameter], pair.value))).ToArray();
                }
                return values.Select(pair => ("", typeof(Animator), pair.parameter, pair.value)).ToArray();
            }

            string ShapeName(string shape) => shapeNames.TryGetValue(shape, out var name) ? name : shape;

            AnimationClip Shape(params (string shape, float value)[] values) =>
                Clip(string.Join(" + ", values.Select(pair => ShapeName(pair.shape))), ShapeCurves(values));

            (string path, Type type, string property, float value)[] ShapeCurves(params (string shape, float value)[] values) =>
                values.SelectMany(pair => meshes.Where(item => item.mesh.GetBlendShapeIndex(ShapeName(pair.shape)) >= 0).Select(item => (item.path, typeof(SkinnedMeshRenderer), "blendShape." + ShapeName(pair.shape), pair.value))).ToArray();

            (string path, Type type, string property, float value)[] MuscleCurves(params (string muscle, float value)[] values) =>
                values.Select(pair => ("", typeof(Animator), pair.muscle, pair.value)).ToArray();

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
                var leftX = Line("Eye Left X", names.rawLeftX, (-1f, Aap((names.unlimitedLeftX, -1f))), (1f, Aap((names.unlimitedLeftX, 1f))));
                var rightX = Line("Eye Right X", names.tracking,
                    (0f, Line("Eye Right X Copy", names.rawLeftX, (-1f, Aap((names.unlimitedRightX, -1f))), (1f, Aap((names.unlimitedRightX, 1f))))),
                    (1f, Line("Eye Right X Tracked", names.rawRightX, (-1f, Aap((names.unlimitedRightX, -1f))), (1f, Aap((names.unlimitedRightX, 1f))))));
                var tree = Line("Eye Y", names.rawY, (-1f, Aap((names.unlimitedLeftY, -1f), (names.unlimitedRightY, -1f))), (1f, Aap((names.unlimitedLeftY, 1f), (names.unlimitedRightY, 1f))));
                return new Motion[] { leftX, rightX, tree };
            }

            BlendTree DerpTree() {
                var normal = Direct("Eye Rotation", LookMotions().Append(
                    Plane("Double Sensitivity", names.tracking, names.sensitivity, (0f, 0f, null), (1f, 0f, null), (0f, 1f, null), (1f, 1f, Direct("Double", LookMotions())))).ToArray());
                var derp = Direct("Derp",
                    Line("Eye Left X", names.rawLeftX, (-1f, Aap((names.unlimitedLeftX, -1f))), (4f, Aap((names.unlimitedLeftX, 1f)))),
                    Line("Eye Right X", names.rawRightX, (-4f, Aap((names.unlimitedRightX, -1f))), (1f, Aap((names.unlimitedRightX, 1f)))),
                    Line("Eye Left Y", names.rawY, (-1.25f, Aap((names.unlimitedLeftY, -1f))), (1f, Aap((names.unlimitedLeftY, 1f)))),
                    Line("Eye Right Y", names.rawY, (-1f, Aap((names.unlimitedRightY, -1f))), (1.25f, Aap((names.unlimitedRightY, 1f)))));
                return Line("Derp Rotation", names.derp, (0f, normal), (1f, derp));
            }

            internal const int LimitDirections = 16;

            Motion[] LimitTrees(bool fx) => new Motion[] {
                LimitTree("Eye Left Limit", names.unlimitedLeftX, names.unlimitedLeftY, fx ? names.outputLeftX : null, fx ? names.outputLeftY : null, point => fx
                    ? ShapeCurves(("EyeRotateOutLeft", 100f * Mathf.Max(0f, -point.x)), ("EyeRotateInLeft", 100f * Mathf.Max(0f, point.x)), ("EyeRotateDownLeft", 100f * Mathf.Max(0f, -point.y)), ("EyeRotateUpLeft", 100f * Mathf.Max(0f, point.y)))
                    : MuscleCurves(("Left Eye In-Out", -point.x), ("Left Eye Down-Up", point.y))),
                LimitTree("Eye Right Limit", names.unlimitedRightX, names.unlimitedRightY, fx ? names.outputRightX : null, fx ? names.outputRightY : null, point => fx
                    ? ShapeCurves(("EyeRotateInRight", 100f * Mathf.Max(0f, -point.x)), ("EyeRotateOutRight", 100f * Mathf.Max(0f, point.x)), ("EyeRotateDownRight", 100f * Mathf.Max(0f, -point.y)), ("EyeRotateUpRight", 100f * Mathf.Max(0f, point.y)))
                    : MuscleCurves(("Right Eye In-Out", point.x), ("Right Eye Down-Up", point.y))),
            };

            BlendTree LimitTree(string name, string xParameter, string yParameter, string outX, string outY, Func<Vector2, (string path, Type type, string property, float value)[]> rotation) {
                var tree = Tree(name, BlendTreeType.SimpleDirectional2D, xParameter, yParameter);
                var points = new List<Vector2> { Vector2.zero };
                for (int index = 0; index < LimitDirections; index++) {
                    float angle = index * Mathf.PI * 2f / LimitDirections;
                    points.Add(new Vector2(Round(Mathf.Cos(angle)), Round(Mathf.Sin(angle))));
                }
                tree.children = points.Select(point => new ChildMotion {
                    position = point,
                    motion = Clip(name + " " + point.x.ToString("0.####", CultureInfo.InvariantCulture) + ", " + point.y.ToString("0.####", CultureInfo.InvariantCulture), (outX == null ? rotation(point) : AapCurves((outX, point.x), (outY, point.y)).Concat(rotation(point)).ToArray())),
                    timeScale = 1f,
                    directBlendParameter = Weight,
                }).ToArray();
                return tree;
            }

            static float Round(float value) => Mathf.Round(value * 10000f) / 10000f;

            AnimationClip Reset() => Aap((names.unlimitedLeftX, 0f), (names.unlimitedRightX, 0f), (names.unlimitedLeftY, 0f), (names.unlimitedRightY, 0f));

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

            AnimatorStateMachine Machine(string name) => Made(new AnimatorStateMachine { name = name });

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

            void Driver(AnimatorState state, params VRC_AvatarParameterDriver.Parameter[] parameters) {
                var driver = Made(ScriptableObject.CreateInstance<VRCAvatarParameterDriver>());
                state.behaviours = new StateMachineBehaviour[] { driver };
                driver.parameters = parameters.ToList();
            }

            AnimationClip Lid(float? left, float? right) {
                var values = new List<(string, float)>();
                if (left.HasValue) {
                    values.Add((names.outputLidLeft, left.Value));
                    if (names.blinkLeft != null) {
                        values.Add((names.blinkLeft, Inverted(left.Value)));
                    }
                }
                if (right.HasValue) {
                    values.Add((names.outputLidRight, right.Value));
                    if (names.blinkRight != null) {
                        values.Add((names.blinkRight, Inverted(right.Value)));
                    }
                }
                return Aap(values.ToArray());
            }

            static float Inverted(float lid) => Mathf.Clamp01(1f - lid / Open);

            AnimationClip BlinkAmount(float amount, bool left) {
                float lid = Mathf.Lerp(Open, Closed, amount);
                var values = new List<(string, float)> { (left ? names.outputLidLeft : names.outputLidRight, lid) };
                string blink = left ? names.blinkLeft : names.blinkRight;
                if (blink != null) {
                    values.Add((blink, Inverted(lid)));
                }
                if (blinks.EasedOn(left)) {
                    values.Add((left ? BlinkTotalLeft : BlinkTotalRight, amount));
                }
                return Aap(values.ToArray());
            }

            AnimationClip LidDelta(float amount, bool left, bool total = true) {
                float dilation = (Closed - Open) * amount;
                var values = new List<(string, float)> { (left ? names.outputLidLeft : names.outputLidRight, dilation) };
                string blink = left ? names.blinkLeft : names.blinkRight;
                if (blink != null) {
                    values.Add((blink, -dilation / Open));
                }
                if (total && blinks.EasedOn(left)) {
                    values.Add((left ? BlinkTotalLeft : BlinkTotalRight, amount));
                }
                return Aap(values.ToArray());
            }

            Motion EaseLeaf(string name, float amount, bool left, (float shut, float open) range) {
                if (amount == 0f) {
                    return LidDelta(0f, left, false);
                }
                float reach = amount > 0f ? range.shut : range.open;
                var knots = PupilDilationBuild.Knots(amount, reach);
                return Line(name + " Ease " + amount, left ? BlinkTotalLeft : BlinkTotalRight, knots.Select(knot => (knot, (Motion)LidDelta(PupilDilationBuild.Settled(knot, amount, reach) - knot, left, false))).ToArray());
            }

            Motion BlinkSide(string name, string input, bool left) {
                int root = blinks.EntryOf(left);
                Motion main = blinks.Tree(root) == null
                    ? Line(name, input, (0f, BlinkAmount(0f, left)), (1f, BlinkAmount(1f, left)))
                    : Direct(name, BlinkAmount(0f, left), BlinkNode(name, root, left, new HashSet<int>(), child => LidDelta(Mathf.Clamp(child.blink, -1f, 1f), left)));
                var eases = blinks.EasesOf(left).Where(ease => blinks.Tree(ease) != null).ToList();
                var directs = blinks.DirectsOf(left).Where(direct => blinks.Tree(direct) != null).ToList();
                if (eases.Count == 0 && directs.Count == 0) {
                    return main;
                }
                var motions = new List<Motion> { main };
                for (int index = 0; index < eases.Count; index++) {
                    var range = blinks.Range(eases[index]);
                    string label = name + " Ease " + (index + 1);
                    motions.Add(BlinkNode(label, eases[index], left, new HashSet<int>(), child => EaseLeaf(label, Mathf.Clamp(child.blink, -1f, 1f), left, range)));
                }
                for (int index = 0; index < directs.Count; index++) {
                    motions.Add(BlinkNode(name + " Direct " + (index + 1), directs[index], left, new HashSet<int>(), child => LidDelta(Mathf.Clamp(child.blink, -1f, 1f), left, false)));
                }
                return Direct(name + " Eased", motions.ToArray());
            }

            Motion BlinkNode(string name, int index, bool left, HashSet<int> path, Func<VAPEyeLook.BlinkChild, Motion> leaf) {
                var tree = blinks.Tree(index);
                if (tree == null || tree.children.Count == 0 || !path.Add(index)) {
                    return LidDelta(0f, left, false);
                }
                string label = name + " " + BlinkTrees.Label(tree);
                Motion Child(VAPEyeLook.BlinkChild child) => child.tree >= 0 ? BlinkNode(name, child.tree, left, path, leaf) : leaf(child);
                string Input(string parameter) => string.IsNullOrEmpty(parameter) ? Weight : parameter;
                Motion result;
                if (tree.type == VAPEyeLook.BlinkTreeType.Direct) {
                    var direct = Tree(label, BlendTreeType.Direct, null);
                    direct.children = tree.children.Select(child => new ChildMotion { motion = Child(child) ?? none, timeScale = 1f, directBlendParameter = Weight }).ToArray();
                    result = direct;
                } else if (tree.type == VAPEyeLook.BlinkTreeType.Cartesian2D) {
                    result = Plane(label, Input(tree.parameter), Input(tree.parameterY), tree.children.Select(child => (child.position.x, child.position.y, Child(child))).ToArray());
                } else {
                    result = Line(label, Input(tree.parameter), tree.children.OrderBy(child => child.threshold).Select(child => (child.threshold, Child(child))).ToArray());
                }
                path.Remove(index);
                return result;
            }

            bool RandomBlinkDuration => eyeLook != null && Mathf.Abs(Mathf.Clamp(eyeLook.blinkDurationMin, 0.05f, 0.5f) - Mathf.Clamp(eyeLook.blinkDurationMax, 0.05f, 0.5f)) > 0.0001f;

            int BlinkRepeats => eyeLook == null || eyeLook.blinkRepeatChance <= 0f ? 0 : Mathf.Clamp(eyeLook.blinkMaxRepeats, 0, 2);

            AnimatorControllerLayer BlinkLayer() {
                var machine = Machine("VAP Eye Look Blink");
                BlendTree Control() => Direct("Blink Control", BlinkSide("Left Blink", names.shutLidLeft, true), BlinkSide("Right Blink", names.shutLidRight, false));
                float shortestDuration = Mathf.Clamp(Mathf.Min(eyeLook.blinkDurationMin, eyeLook.blinkDurationMax), 0.05f, 0.5f);
                float longestDuration = Mathf.Clamp(Mathf.Max(eyeLook.blinkDurationMin, eyeLook.blinkDurationMax), 0.05f, 0.5f);
                bool randomDuration = RandomBlinkDuration;
                float close = randomDuration ? 1f : shortestDuration;
                float open = close;
                var curve = Made(new AnimationClip { name = "Blink Curve" });
                AnimationUtility.SetEditorCurve(curve, EditorCurveBinding.FloatCurve("", typeof(Animator), BlinkCurve),
                    new AnimationCurve(new Keyframe(0f, 0f, 3f / close, 3f / close), new Keyframe(close, 1f, 0f, -3f / open), new Keyframe(close + open, 0f, 0f, 0f)));

                var idle = State(machine, "Idle", Control(), new Vector3(300f, 0f));
                var delay = Made(new AnimationClip { name = "Blink Delay" });
                AnimationUtility.SetEditorCurve(delay, EditorCurveBinding.FloatCurve("", typeof(Animator), BlinkCurve), new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 0f)));
                float shortest = Mathf.Max(0.01f, Mathf.Min(eyeLook.blinkRepeatIntervalMin, eyeLook.blinkRepeatIntervalMax));
                float longest = Mathf.Max(0.01f, Mathf.Max(eyeLook.blinkRepeatIntervalMin, eyeLook.blinkRepeatIntervalMax));
                int repeats = BlinkRepeats;
                var blink = State(machine, "Start Blink", Direct("Blink", curve,
                    Line("Blink Curve", BlinkCurve, (0f, Control()), (1f, Lid(Closed, Closed)))), new Vector3(550f, 100f));
                if (randomDuration) {
                    blink.speedParameter = BlinkSpeed;
                    blink.speedParameterActive = true;
                }
                var tracked = State(machine, "Eye Tracking", Direct("Eye Tracking",
                    Line("Left Eyelid", names.rawLidLeft, (0f, Lid(0f, null)), (Open, Lid(Open, null)), (1f, Lid(1f, null))),
                    Line("Right Eyelid", names.rawLidRight, (0f, Lid(null, 0f)), (Open, Lid(null, Open)), (1f, Lid(null, 1f)))), new Vector3(50f, 100f));
                machine.defaultState = idle;
                var roll = new VRC_AvatarParameterDriver.Parameter { type = VRC_AvatarParameterDriver.ChangeType.Random, name = BlinkDouble, valueMin = 0f, valueMax = 1f };
                var speed = new VRC_AvatarParameterDriver.Parameter { type = VRC_AvatarParameterDriver.ChangeType.Random, name = BlinkSpeed, valueMin = 1f / longestDuration, valueMax = 1f / shortestDuration };
                var idleDrives = new List<VRC_AvatarParameterDriver.Parameter>();
                if (repeats > 0) {
                    idleDrives.Add(roll);
                }
                if (randomDuration) {
                    idleDrives.Add(speed);
                }
                if (idleDrives.Count > 0) {
                    Driver(idle, idleDrives.ToArray());
                }
                Transition(idle, blink, null, (AnimatorConditionMode.If, 0f, names.blink), (AnimatorConditionMode.Less, 0.5f, names.rawLidLeft), (AnimatorConditionMode.Less, 0.5f, names.rawLidRight));
                Transition(idle, tracked, null, (AnimatorConditionMode.Greater, 0.5f, names.tracking));
                if (repeats > 0) {
                    var twice = State(machine, "Double Blink", Direct("Double Blink", Control(), delay), new Vector3(300f, 200f));
                    twice.speedParameter = BlinkWait;
                    twice.speedParameterActive = true;
                    var next = new VRC_AvatarParameterDriver.Parameter { type = VRC_AvatarParameterDriver.ChangeType.Add, name = BlinkDouble, value = 1f };
                    Driver(twice, next);
                    Driver(blink, new VRC_AvatarParameterDriver.Parameter { type = VRC_AvatarParameterDriver.ChangeType.Random, name = BlinkWait, valueMin = 1f / longest, valueMax = 1f / shortest });
                    Transition(twice, blink, 1f, (AnimatorConditionMode.Greater, 0f, Weight));
                    foreach (var conditions in RandomTriggerBuild.RepeatConditions(BlinkDouble, eyeLook.blinkRepeatChance, repeats)) {
                        Transition(blink, twice, 1f, conditions);
                    }
                }
                Transition(blink, idle, 1f, (AnimatorConditionMode.Greater, 0.5f, names.rawLidLeft), (AnimatorConditionMode.Greater, 0.5f, names.rawLidRight));
                Transition(tracked, idle, null, (AnimatorConditionMode.Less, 0.5f, names.tracking));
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
                Fade("Eye Look Left", names.fadeLeft, names.verticalFadeLeft, names.outputLeftX, names.outputLeftY, "EyeLookDownLeft", "EyeLookUpLeft", "EyeLookOutLeft", "EyeLookInLeft"),
                Fade("Eye Look Right", names.fadeRight, names.verticalFadeRight, names.outputRightX, names.outputRightY, "EyeLookDownRight", "EyeLookUpRight", "EyeLookInRight", "EyeLookOutRight"),
            };

            internal AnimatorController Fx() {
                var trees = new List<Motion> { Reset(), DerpTree() };
                trees.AddRange(LimitTrees(true));
                trees.AddRange(ShapeTrees());
                var controller = Controller(FxName, Parameters(true));
                controller.layers = new[] { BlinkLayer(), Layer("VAP Eye Look", Direct("VAP Eye Look", trees.ToArray())) };
                return controller;
            }

            internal AnimatorController PreviewShapes() {
                var controller = Controller("VAP Eye Look Preview",
                    F(Weight, 1f), F(names.unlimitedLeftX), F(names.unlimitedLeftY), F(names.unlimitedRightX), F(names.unlimitedRightY), F(names.outputLeftX), F(names.outputLeftY), F(names.outputRightX), F(names.outputRightY), F(names.fadeLeft), F(names.fadeRight), F(names.verticalFadeLeft), F(names.verticalFadeRight));
                controller.layers = new[] { Layer("VAP Eye Look Preview", Direct("VAP Eye Look Preview", LimitTrees(true).Concat(ShapeTrees()).ToArray())) };
                return controller;
            }

            internal AnimatorController Additive() {
                var controller = Controller("VAP Eye Look Additive", Parameters(false));
                var limits = LimitTrees(false);
                controller.layers = new[] { Layer("VAP Eye Look Additive", Direct("VAP Eye Look Additive", Reset(), DerpTree(), limits[0], limits[1])) };
                return controller;
            }

            (string, AnimatorControllerParameterType, float)[] Parameters(bool fx) {
                var list = new List<(string, AnimatorControllerParameterType, float)> {
                    F(Weight, 1f), F(names.tracking), F(names.sensitivity, 0.6f), F(names.derp), F(names.rawLeftX), F(names.rawRightX), F(names.rawY),
                    F(names.unlimitedLeftX), F(names.unlimitedLeftY), F(names.unlimitedRightX), F(names.unlimitedRightY),
                };
                if (fx) {
                    list.AddRange(new[] { F(names.outputLeftX), F(names.outputLeftY), F(names.outputRightX), F(names.outputRightY) });
                }
                if (fx && names.faceTrackingLeftX != null) {
                    list.AddRange(new[] { F(names.faceTrackingLeftX), F(names.faceTrackingLeftY), F(names.faceTrackingRightX), F(names.faceTrackingRightY) });
                }
                if (fx) {
                    list.AddRange(new[] {
                        F(names.rawLidLeft), F(names.rawLidRight), F(names.shutLidLeft), F(names.shutLidRight), F(names.fadeLeft), F(names.fadeRight), F(names.verticalFadeLeft), F(names.verticalFadeRight),
                        F(names.outputLidLeft, Open), F(names.outputLidRight, Open), F(BlinkCurve),
                        (names.blink, AnimatorControllerParameterType.Bool, 1f),
                    });
                }
                if (fx && BlinkRepeats > 0) {
                    list.Add(F(BlinkDouble));
                    list.Add(F(BlinkWait, 100f));
                }
                if (fx && RandomBlinkDuration) {
                    list.Add(F(BlinkSpeed, 10f));
                }
                if (fx) {
                    list.AddRange(blinks.Parameters().Select(parameter => F(parameter)));
                }
                if (fx && blinks.EasedOn(true)) {
                    list.Add(F(BlinkTotalLeft));
                }
                if (fx && blinks.EasedOn(false)) {
                    list.Add(F(BlinkTotalRight));
                }
                if (fx && names.blinkLeft != null) {
                    list.Add(F(names.blinkLeft));
                    list.Add(F(names.blinkRight));
                }
                if (fx && names.faceTrackingLidLeft != null) {
                    list.Add(F(names.faceTrackingLidLeft, Open));
                    list.Add(F(names.faceTrackingLidRight, Open));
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
                .Run("Build eye look and blinking", context =>
                    EyeLookBuild.Process(context.AvatarRootObject, context.AssetSaver.SaveAsset));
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
                .Run("Add eye look fade to animations", context =>
                    EyeLookBuild.ProcessFade(context.AvatarRootObject, context.AssetSaver.SaveAsset));
        }
    }
#endif
}
