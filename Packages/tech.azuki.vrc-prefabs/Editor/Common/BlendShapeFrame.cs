using System.Linq;
using UnityEngine;

namespace VAP.Editor {
    internal class BlendShapeFrame {
        internal readonly Vector3[] Vertices, Normals, Tangents;

        internal BlendShapeFrame(int count) {
            Vertices = new Vector3[count];
            Normals = new Vector3[count];
            Tangents = new Vector3[count];
        }

        internal BlendShapeFrame Read(Mesh mesh, int shape, int frame) {
            mesh.GetBlendShapeFrameVertices(shape, frame, Vertices, Normals, Tangents);
            return this;
        }

        internal void Write(Mesh mesh, string name, float weight) => mesh.AddBlendShapeFrame(name, weight, Vertices, Normals, Tangents);

        internal void Add(BlendShapeFrame other) {
            for (int index = 0; index < Vertices.Length; index++) {
                Vertices[index] += other.Vertices[index];
                Normals[index] += other.Normals[index];
                Tangents[index] += other.Tangents[index];
            }
        }

        internal bool Moves => Vertices.Any(Moved) || Normals.Any(Moved) || Tangents.Any(Moved);

        static bool Moved(Vector3 vector) => vector != Vector3.zero;
    }
}
