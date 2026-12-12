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
                var skinnedMeshRenderer = pair.Key;
                var key = (skinnedMeshRenderer.sharedMesh, string.Join("\n", pair.Value.OrderBy(name => name)));
                if (!done.TryGetValue(key, out var mesh)) {
                    mesh = Recalculate(skinnedMeshRenderer.sharedMesh, pair.Value);
                    saveAsset?.Invoke(mesh);
                    done[key] = mesh;
                }
                skinnedMeshRenderer.sharedMesh = mesh;
            }
        }

        internal static Mesh Recalculate(Mesh source, HashSet<string> names) {
            int count = source.vertexCount;
            var positions = source.vertices;
            var normals = source.normals;
            var triangles = source.triangles;
            var group = Groups(positions, normals, out int groupCount);
            var baseNormals = Shade(positions, triangles, group, groupCount);

            var scratchMesh = new Mesh { indexFormat = source.indexFormat, vertices = positions, normals = normals, uv = source.uv };
            scratchMesh.triangles = triangles;
            scratchMesh.RecalculateTangents();
            var baseTangents = scratchMesh.tangents;
            var finalNormals = new Vector3[count];

            var mesh = ControllerCopy.CopyKeepingName(source);
            mesh.ClearBlendShapes();

            var deltaVertices = new Vector3[count];
            var deltaNormals = new Vector3[count];
            var deltaTangents = new Vector3[count];
            var shaped = new Vector3[count];
            for (int step = 0; step < source.blendShapeCount; step++) {
                string name = source.GetBlendShapeName(step);
                bool redo = names.Contains(name);
                for (int frame = 0; frame < source.GetBlendShapeFrameCount(step); frame++) {
                    source.GetBlendShapeFrameVertices(step, frame, deltaVertices, deltaNormals, deltaTangents);
                    if (redo) {
                        for (int index = 0; index < count; index++) {
                            shaped[index] = positions[index] + deltaVertices[index];
                        }

                        var vectors = Shade(shaped, triangles, group, groupCount);
                        for (int index = 0; index < count; index++) {
                            deltaNormals[index] = vectors[index] - baseNormals[index];
                            finalNormals[index] = (normals[index] + deltaNormals[index]).normalized;
                        }
                        scratchMesh.vertices = shaped;
                        scratchMesh.normals = finalNormals;
                        scratchMesh.RecalculateTangents();
                        var tangentValues = scratchMesh.tangents;
                        for (int index = 0; index < count; index++) {
                            deltaTangents[index] = (Vector3)(tangentValues[index] - baseTangents[index]);
                        }
                    }
                    mesh.AddBlendShapeFrame(name, source.GetBlendShapeFrameWeight(step, frame), deltaVertices, deltaNormals, deltaTangents);
                }
            }
            Object.DestroyImmediate(scratchMesh);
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
                Vector3 cornerA = positions[first], cornerB = positions[bit], cornerC = positions[count];
                var face = Vector3.Cross(cornerB - cornerA, cornerC - cornerA);
                float area = face.magnitude;
                if (area < 1e-12f) {
                    continue;
                }

                face /= area;
                sum[group[first]] += face * Corner(cornerB - cornerA, cornerC - cornerA);
                sum[group[bit]] += face * Corner(cornerC - cornerB, cornerA - cornerB);
                sum[group[count]] += face * Corner(cornerA - cornerC, cornerB - cornerC);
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
                .Run("Recalculate blendshape normals", context => BlendshapeNormalsBuild.Process(context.AvatarRootObject, context.AssetSaver.SaveAsset));
        }
    }
#endif
}
#endif
