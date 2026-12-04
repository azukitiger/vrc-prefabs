#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
#if VAP_NDMF
using nadena.dev.ndmf;
#endif
using Object = UnityEngine.Object;

#if VAP_NDMF
[assembly: ExportsPlugin(typeof(VAP.Editor.BlendshapeNormalsPlugin))]
#endif

namespace VAP.Editor {
    internal static class BlendshapeNormalsBuild {
        internal static void Process(GameObject avatarRoot, Action<Object> saveAsset) {
            var wrappers = avatarRoot.GetComponentsInChildren<VAPSkinnedMeshRenderer>(true)
                .Where(skinnedMesh => skinnedMesh.blendShapeNormals && skinnedMesh.wrapped != null && skinnedMesh.wrapped.sharedMesh != null)
                .ToList();
            if (wrappers.Count == 0) {
                return;
            }

            var wanted = new Dictionary<SkinnedMeshRenderer, HashSet<string>>();
            foreach (var skinnedMesh in wrappers) {
                var has = new HashSet<string>(Blendshapes.Names(skinnedMesh.wrapped.sharedMesh));
                var found = skinnedMesh.normalBlendShapes.Where(name => !string.IsNullOrEmpty(name) && has.Contains(name)).ToList();
                if (found.Count == 0) {
                    continue;
                }

                if (!wanted.TryGetValue(skinnedMesh.wrapped, out var set)) {
                    wanted[skinnedMesh.wrapped] = set = new HashSet<string>();
                }

                set.UnionWith(found);
            }

            var done = new Dictionary<(Mesh, string), Mesh>();
            foreach (var pair in wanted) {
                var smr = pair.Key;
                var key = (smr.sharedMesh, string.Join("\n", pair.Value.OrderBy(name => name)));
                if (!done.TryGetValue(key, out var mesh)) {
                    mesh = Recalculate(smr.sharedMesh, pair.Value);
                    saveAsset?.Invoke(mesh);
                    done[key] = mesh;
                }
                smr.sharedMesh = mesh;
            }
        }

        internal static Mesh Recalculate(Mesh source, HashSet<string> names) {
            int count = source.vertexCount;
            var positions = source.vertices;
            var normals = source.normals;
            var triangles = source.triangles;
            var group = Groups(positions, normals, out int groupCount);
            var baseNormals = Shade(positions, triangles, group, groupCount);

            var temp = new Mesh { indexFormat = source.indexFormat, vertices = positions, normals = normals, uv = source.uv };
            temp.triangles = triangles;
            temp.RecalculateTangents();
            var baseTangents = temp.tangents;
            var finalNormals = new Vector3[count];

            var mesh = Object.Instantiate(source);
            mesh.name = source.name;
            mesh.ClearBlendShapes();

            var dv = new Vector3[count];
            var dn = new Vector3[count];
            var dt = new Vector3[count];
            var shaped = new Vector3[count];
            for (int step = 0; step < source.blendShapeCount; step++) {
                string name = source.GetBlendShapeName(step);
                bool redo = names.Contains(name);
                for (int frame = 0; frame < source.GetBlendShapeFrameCount(step); frame++) {
                    source.GetBlendShapeFrameVertices(step, frame, dv, dn, dt);
                    if (redo) {
                        for (int index = 0; index < count; index++) {
                            shaped[index] = positions[index] + dv[index];
                        }

                        var vectors = Shade(shaped, triangles, group, groupCount);
                        for (int index = 0; index < count; index++) {
                            dn[index] = vectors[index] - baseNormals[index];
                            finalNormals[index] = (normals[index] + dn[index]).normalized;
                        }
                        temp.vertices = shaped;
                        temp.normals = finalNormals;
                        temp.RecalculateTangents();
                        var tangentValues = temp.tangents;
                        for (int index = 0; index < count; index++) {
                            dt[index] = (Vector3)(tangentValues[index] - baseTangents[index]);
                        }
                    }
                    mesh.AddBlendShapeFrame(name, source.GetBlendShapeFrameWeight(step, frame), dv, dn, dt);
                }
            }
            Object.DestroyImmediate(temp);
            return mesh;
        }

        static int[] Groups(Vector3[] positions, Vector3[] normals, out int groupCount) {
            const float sameNormal = 0.985f;
            var group = new int[positions.Length];
            var byPosition = new Dictionary<Vector3, List<(Vector3, int)>>();
            bool hasNormals = normals != null && normals.Length == positions.Length;
            groupCount = 0;
            for (int index = 0; index < positions.Length; index++) {
                var vector = hasNormals ? normals[index] : Vector3.zero;
                if (!byPosition.TryGetValue(positions[index], out var found)) {
                    byPosition[positions[index]] = found = new List<(Vector3, int)>();
                }

                int id = -1;
                foreach (var (other, otherId) in found) {
                    if (!hasNormals || Vector3.Dot(vector, other) >= sameNormal) {
                        id = otherId;
                        break;
                    }
                }

                if (id < 0) {
                    id = groupCount++;
                    found.Add((vector, id));
                }
                group[index] = id;
            }
            return group;
        }

        static Vector3[] Shade(Vector3[] positions, int[] triangles, int[] group, int groupCount) {
            var sum = new Vector3[groupCount];
            for (int step = 0; step < triangles.Length; step += 3) {
                int first = triangles[step], bit = triangles[step + 1], count = triangles[step + 2];
                Vector3 pa = positions[first], pb = positions[bit], pc = positions[count];
                var face = Vector3.Cross(pb - pa, pc - pa);
                float area = face.magnitude;
                if (area < 1e-12f) {
                    continue;
                }

                face /= area;
                sum[group[first]] += face * Corner(pb - pa, pc - pa);
                sum[group[bit]] += face * Corner(pc - pb, pa - pb);
                sum[group[count]] += face * Corner(pa - pc, pb - pc);
            }
            var result = new Vector3[positions.Length];
            for (int index = 0; index < result.Length; index++) {
                result[index] = sum[group[index]].normalized;
            }

            return result;
        }

        static float Corner(Vector3 first, Vector3 second) => Vector3.Angle(first, second) * Mathf.Deg2Rad;
    }

#if VAP_NDMF
    public class BlendshapeNormalsPlugin : Plugin<BlendshapeNormalsPlugin> {
        public override string QualifiedName => "tech.azuki.vrc-prefabs.blendshape-normals";
        public override string DisplayName => "VAP Blendshape Normals";

        protected override void Configure() {
            InPhase(BuildPhase.Transforming)
                .Run("Recalculate blendshape normals", ctx => BlendshapeNormalsBuild.Process(ctx.AvatarRootObject, asset => ctx.AssetSaver.SaveAsset(asset)));
        }
    }
#endif
}
#endif
