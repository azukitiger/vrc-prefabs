#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;

namespace VAP.Editor {
    [CustomEditor(typeof(VAPEyeLook))]
    public class VAPEyeLookEditor : UnityEditor.Editor {
        string[] found;
        Mesh foundMesh;
        (string label, OldPrefab kind)[] oldPrefabs;
        float[] preview;
        float[] limitedPreview;

        void OnEnable() {
            EditorApplication.hierarchyChanged += ClearFound;
            Undo.undoRedoPerformed += ClearFound;
        }

        void OnDisable() {
            EditorApplication.hierarchyChanged -= ClearFound;
            Undo.undoRedoPerformed -= ClearFound;
            StopPreview();
        }

        void StopPreview() {
            if (EyeLookPreview.Active && (EyeLookPreview.Owner == null || targets.Contains(EyeLookPreview.Owner))) {
                EyeLookPreview.Stop();
            }
            preview = null;
        }

        void ClearFound() {
            found = null;
            oldPrefabs = null;
        }

        (string label, OldPrefab kind)[] OldPrefabs(VAPEyeLook c) {
            if (oldPrefabs == null) {
                EyeLookOldPrefabSync.Sync(c);
                var descriptor = VAPAvatar.Descriptor(c);
                oldPrefabs = descriptor == null ? new (string, OldPrefab)[0] : EyeLookBuild.OldPrefabs(descriptor.gameObject)
                    .Select(o => (o.go.name + " (" + Where(descriptor.transform, o.go.transform) + ")", o.kind)).ToArray();
            }
            return oldPrefabs;
        }

        static string Where(Transform root, Transform t) {
            var parts = new System.Collections.Generic.List<string>();
            for (var p = t.parent; p != null && p != root; p = p.parent) {
                parts.Insert(0, p.name);
            }
            return parts.Count == 0 ? root.name : string.Join("/", parts);
        }

        string[] Found(VAPEyeLook c) {
            var descriptor = VAPAvatar.Descriptor(c);
            var body = descriptor != null ? descriptor.transform.Find(EyeLookBuild.MeshPath) : null;
            var renderer = body != null ? body.GetComponent<SkinnedMeshRenderer>() : null;
            var mesh = renderer != null ? renderer.sharedMesh : null;
            if (found == null && mesh != null || mesh != foundMesh) {
                foundMesh = mesh;
                found = mesh == null ? null : EyeLookBuild.BlendShapes.Where(n => mesh.GetBlendShapeIndex(n) >= 0).ToArray();
            }
            return found;
        }

        public override VisualElement CreateInspectorGUI() => VAPPrefabLock.AddEditButton(VAPInspectorHeader.Create("VRC Eye Look", DrawFields, this), this);

        void DrawFields() {
            if (target == null) {
                return;
            }
            var c = (VAPEyeLook)target;
            var old = OldPrefabs(c);
            if (old.Length > 0) {
                EditorGUILayout.HelpBox("Old prefabs found, using their old parameter names for compatibility:\n" +
                    string.Join("\n", old.Select(o => o.label).Distinct()) +
                    "\nThe old prefabs are removed at build.", MessageType.Warning);
            }
            var kinds = old.Select(o => o.kind).ToList();
            DrawRotations(c);
            foreach (var group in EyeLookBuild.Fields.Select(f => f.group).Distinct()) {
                var rows = EyeLookBuild.Fields.Where(f => f.group == group)
                    .Select(f => (name: EyeLookBuild.Used(f, kinds), f))
                    .Where(r => r.name != null)
                    .Select(r => (new[] { r.name, r.f.type, r.f.range }, r.name != r.f.name)).ToArray();
                EditorGUILayout.Space();
                EditorGUILayout.LabelField(group, EditorStyles.boldLabel);
                Table(new[] { "Parameter", "Type", "Range" }, ParameterColumns, rows, true);
            }
            var shapes = Found(c);
            if (shapes != null) {
                Shapes("EyeLook Blendshapes", "", shapes);
                Shapes("EyeRotate Blendshapes", "Rotate", shapes);
            }
        }

        void DrawRotations(VAPEyeLook c) {
            var descriptor = VAPAvatar.Descriptor(c);
            if (descriptor == null) {
                return;
            }
            bool fromDescriptor = VAPEyeLook.UsesDescriptor(descriptor);
            var animator = descriptor.GetComponent<Animator>();
            var avatar = animator != null ? animator.avatar : null;
            bool human = avatar != null && avatar.isHuman;
            bool previewing = preview != null && EyeLookPreview.Active && EyeLookPreview.Owner == c;
            if (preview != null && !previewing) {
                preview = null;
            }
            EditorGUILayout.Space();
            var header = EditorGUILayout.GetControlRect();
            EditorGUI.LabelField(header, "Eye Rotations (" + (fromDescriptor ? "Avatar Descriptor" : "Rig") + ")", EditorStyles.boldLabel);
            if (human && !EditorApplication.isPlayingOrWillChangePlaymode) {
                var button = new Rect(header.xMax - 60f, header.y, 60f, header.height);
                bool toggled = GUI.Toggle(button, previewing, "Preview", EditorStyles.miniButton);
                if (toggled != previewing) {
                    if (toggled && EyeLookPreview.Start(c, animator)) {
                        preview = new float[4];
                        limitedPreview = null;
                        previewing = true;
                    } else {
                        StopPreview();
                        previewing = false;
                    }
                }
            }
            if (!fromDescriptor && !human) {
                EditorGUILayout.HelpBox("The avatar has no humanoid rig, so the eyes can't be turned with muscles.", MessageType.Warning);
                return;
            }
            var limits = (fromDescriptor ? EyeLookBuild.DescriptorLimits(descriptor.customEyeLookSettings)
                : EyeLimits(avatar, HumanBodyBones.LeftEye).Concat(EyeLimits(avatar, HumanBodyBones.RightEye))).ToArray();
            if (!previewing) {
                Table(new[] { "Muscle", "Range" }, RotationColumns, limits.Select(l => (new[] { l.name, $"{l.min:0.#}{Deg} to {l.max:0.#}{Deg}" }, false)).ToArray(), false);
                return;
            }
            var rig = human ? EyeLimits(avatar, HumanBodyBones.LeftEye).Concat(EyeLimits(avatar, HumanBodyBones.RightEye)).ToArray() : limits;
            bool changed = false;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) {
                Row(new[] { "Muscle", "Range", "Preview", "" }, PreviewColumns, EditorStyles.miniBoldLabel, false, false, false);
                var line = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
                if (Event.current.type == EventType.Repaint) {
                    EditorGUI.DrawRect(line, EditorGUIUtility.isProSkin ? new Color(1f, 1f, 1f, 0.12f) : new Color(0f, 0f, 0f, 0.15f));
                }
                for (int i = 0; i < limits.Length && i < preview.Length; i++) {
                    var l = limits[i];
                    float angle = Angle(limitedPreview != null && i < limitedPreview.Length ? limitedPreview[i] : preview[i], l.min, l.max);
                    var rect = Row(new[] { l.name, $"{l.min:0.#}{Deg} to {l.max:0.#}{Deg}", "", $"{angle:0.#}{Deg}" }, PreviewColumns, EditorStyles.label, i % 2 == 1, false, false);
                    float x = rect.x + 2f + Mathf.Round((rect.width - 4f) * (PreviewColumns[0] + PreviewColumns[1]));
                    var slider = new Rect(x, rect.y, Mathf.Round((rect.width - 4f) * PreviewColumns[2]) - 8f, rect.height);
                    float value = GUI.HorizontalSlider(slider, preview[i], -1f, 1f);
                    if (Mathf.Abs(value) < 0.03f) {
                        value = 0f;
                    }
                    if (value != preview[i]) {
                        preview[i] = value;
                        changed = true;
                    }
                }
            }
            if (changed) {
                var limited = Limited(limits, preview);
                limitedPreview = limited;
                var muscles = new System.Collections.Generic.List<(string, float)>();
                for (int i = 0; i < limits.Length; i++) {
                    float v = limited[i];
                    float angle = Angle(v, limits[i].min, limits[i].max);
                    var r = rig.FirstOrDefault(x => x.name == limits[i].name);
                    float muscle = r.name == null ? v : angle >= 0f ? (r.max > 0.01f ? angle / r.max : 0f) : (r.min < -0.01f ? angle / -r.min : 0f);
                    muscles.Add((limits[i].name, muscle));
                }
                EyeLookPreview.Apply(muscles);
            }
        }

        static float[] Limited((string name, float min, float max)[] limits, float[] values) {
            float Get(string name) {
                int index = System.Array.FindIndex(limits, l => l.name == name);
                return index >= 0 && index < values.Length ? values[index] : 0f;
            }
            var look = EyeLookPreview.Evaluate(new[] { -Get("Left Eye In-Out"), Get("Left Eye Down-Up"), Get("Right Eye In-Out"), Get("Right Eye Down-Up") });
            var result = new float[limits.Length];
            for (int i = 0; i < limits.Length; i++) {
                switch (limits[i].name) {
                    case "Left Eye In-Out":
                        result[i] = -look[0];
                        break;
                    case "Left Eye Down-Up":
                        result[i] = look[1];
                        break;
                    case "Right Eye In-Out":
                        result[i] = look[2];
                        break;
                    case "Right Eye Down-Up":
                        result[i] = look[3];
                        break;
                }
            }
            return result;
        }

        static float Angle(float value, float min, float max) => value >= 0f ? value * max : -value * min;

        static readonly float[] PreviewColumns = { 0.3f, 0.22f, 0.33f, 0.15f };

        static readonly float[] ParameterColumns = { 0.6f, 0.15f, 0.25f };
        static readonly float[] RotationColumns = { 0.45f, 0.55f };

        static void Table(string[] headers, float[] widths, (string[] cells, bool renamed)[] rows, bool selectable) {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) {
                Row(headers, widths, EditorStyles.miniBoldLabel, false, false, false);
                var line = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
                if (Event.current.type == EventType.Repaint) {
                    EditorGUI.DrawRect(line, EditorGUIUtility.isProSkin ? new Color(1f, 1f, 1f, 0.12f) : new Color(0f, 0f, 0f, 0.15f));
                }
                for (int i = 0; i < rows.Length; i++) {
                    Row(rows[i].cells, widths, EditorStyles.label, i % 2 == 1, selectable, rows[i].renamed);
                }
            }
        }

        const string RenamedIcon = "console.warnicon.sml";
        static GUIContent renamedIcon;

        static Rect Row(string[] cells, float[] widths, GUIStyle style, bool shaded, bool selectable, bool renamed) {
            var rect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);
            if (shaded && Event.current.type == EventType.Repaint) {
                EditorGUI.DrawRect(rect, EditorGUIUtility.isProSkin ? new Color(1f, 1f, 1f, 0.04f) : new Color(0f, 0f, 0f, 0.05f));
            }
            float x = rect.x + 2f;
            float width = rect.width - 4f;
            for (int i = 0; i < cells.Length; i++) {
                var cell = new Rect(x, rect.y, Mathf.Round(width * widths[i]) - 4f, rect.height);
                x += Mathf.Round(width * widths[i]);
                if (i == 0 && renamed) {
                    renamedIcon ??= new GUIContent(EditorGUIUtility.IconContent(RenamedIcon).image);
                    GUI.Label(new Rect(cell.x, cell.y + (cell.height - 16f) * 0.5f, 16f, 16f), renamedIcon, GUIStyle.none);
                    cell.xMin += 18f;
                }
                if (i == 0 && selectable) {
                    EditorGUI.SelectableLabel(cell, cells[i], style);
                } else {
                    EditorGUI.LabelField(cell, new GUIContent(cells[i]), style);
                }
            }
            return rect;
        }

        static System.Collections.Generic.IEnumerable<(string name, float min, float max)> EyeLimits(Avatar avatar, HumanBodyBones bone) {
            string humanName = HumanTrait.BoneName[(int)bone];
            var human = avatar.humanDescription.human.FirstOrDefault(h => h.humanName == humanName);
            for (int dof = 0; dof < 3; dof++) {
                int muscle = HumanTrait.MuscleFromBone((int)bone, dof);
                if (muscle < 0) {
                    continue;
                }
                bool defaults = human.humanName == null || human.limit.useDefaultValues;
                float min = defaults ? HumanTrait.GetMuscleDefaultMin(muscle) : human.limit.min[dof];
                float max = defaults ? HumanTrait.GetMuscleDefaultMax(muscle) : human.limit.max[dof];
                yield return (HumanTrait.MuscleName[muscle], min, max);
            }
        }

        static readonly string Deg = ((char)176).ToString();

        static GUIContent foundIcon;

        static void Shapes(string header, string suffix, string[] found) {
            foundIcon ??= new GUIContent(EditorGUIUtility.IconContent("TestPassed").image);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(header, EditorStyles.boldLabel);
            foreach (string direction in new[] { "Up", "Down", "In", "Out" }) {
                var rect = EditorGUILayout.GetControlRect();
                float half = rect.width * 0.5f;
                Shape(new Rect(rect.x, rect.y, half, rect.height), "EyeLook" + direction + "Left" + suffix, found);
                Shape(new Rect(rect.x + half, rect.y, half, rect.height), "EyeLook" + direction + "Right" + suffix, found);
            }
        }

        static GUIStyle missingStyle;

        static void Shape(Rect rect, string shape, string[] found) {
            var label = new Rect(rect.x + 20f, rect.y, rect.width - 20f, rect.height);
            if (found.Contains(shape)) {
                GUI.Label(new Rect(rect.x, rect.y + (rect.height - 16f) * 0.5f, 16f, 16f), foundIcon, GUIStyle.none);
                EditorGUI.LabelField(label, shape);
                return;
            }
            if (missingStyle == null) {
                missingStyle = new GUIStyle(EditorStyles.label);
                var color = missingStyle.normal.textColor;
                missingStyle.normal.textColor = new Color(color.r, color.g, color.b, color.a * 0.5f);
            }
            EditorGUI.LabelField(label, shape, missingStyle);
        }
    }
}
#endif
