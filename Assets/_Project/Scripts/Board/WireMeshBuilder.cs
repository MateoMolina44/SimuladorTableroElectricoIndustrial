using System.Collections.Generic;
using UnityEngine;

namespace Tablero.Board
{
    /// <summary>Genera una malla de tubo a lo largo de una polilínea (marcos de transporte paralelo).</summary>
    public static class WireMeshBuilder
    {
        public static Mesh Tube(IReadOnlyList<Vector3> worldPath, float radius, int sides, Transform space)
        {
            int n = worldPath.Count;
            var verts = new List<Vector3>(n * (sides + 1));
            var normals = new List<Vector3>(n * (sides + 1));
            var tris = new List<int>((n - 1) * sides * 6);

            Vector3 prevTangent = (worldPath[1] - worldPath[0]).normalized;
            Vector3 normal = Vector3.Cross(prevTangent, Vector3.up);
            if (normal.sqrMagnitude < 1e-6f) normal = Vector3.Cross(prevTangent, Vector3.right);
            normal.Normalize();

            for (int i = 0; i < n; i++)
            {
                Vector3 tangent = i < n - 1 ? (worldPath[i + 1] - worldPath[i]).normalized : prevTangent;
                // Transporte paralelo: rota la normal lo mismo que rotó la tangente.
                normal = Quaternion.FromToRotation(prevTangent, tangent) * normal;
                Vector3 binormal = Vector3.Cross(tangent, normal);
                prevTangent = tangent;

                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    Vector3 dir = normal * Mathf.Cos(a) + binormal * Mathf.Sin(a);
                    verts.Add(space.InverseTransformPoint(worldPath[i] + dir * radius));
                    normals.Add(space.InverseTransformDirection(dir));
                }
            }

            int ring = sides + 1;
            for (int i = 0; i < n - 1; i++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = i * ring + s, b = a + ring;
                    tris.Add(a); tris.Add(a + 1); tris.Add(b);
                    tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
                }
            }

            var mesh = new Mesh { name = "Wire" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
