using System.Collections.Generic;
using UnityEngine;

namespace TaoistMagicAcademy.Level1_Charms
{
    // Build the silhouette of the hat actually worn by the student. Two separate UV
    // islands use the underside in C04 and the folded crown in C09. Coordinates
    // below are in the original square take, from the upper left.
    internal static class FilmedHat
    {
        internal static Quaternion Pose(float x, float y, float tilt, float roll) =>
            Quaternion.Euler((y - 720) / 8, (x - 720) / 8, 0) *
            Quaternion.AngleAxis(roll, Vector3.forward) * Quaternion.AngleAxis(tilt, Vector3.right);

        internal static Mesh Build()
        {
            const int segments = 48;
            const float unit = 1.65f * Mathf.PI / 1440;
            var positions = new List<Vector3>(1200);
            var uv = new List<Vector2>(1200);
            var rim = new List<int>(2048);
            var crown = new List<int>(4096);
            void Connect(List<int> faces, int i)
            {
                int j = i + ((i+1) % segments == 0 ? 1-segments : 1);
                faces.Add(i-segments); faces.Add(i); faces.Add(j);
                faces.Add(i-segments); faces.Add(j); faces.Add(j-segments);
            }

            // Shallow hollow in the centre and a thin rolled edge. Leave the
            // left-hand glint in the sample instead of adding an HDR reflection.
            void Brim(float radius, float height)
            {
                for (int i = 0; i < segments; ++i)
                {
                    float a = 2 * Mathf.PI * i / segments;
                    float x = Mathf.Cos(a), z = Mathf.Sin(a);
                    float curl = Mathf.Sin(2*a + .2f) * 1.8f + Mathf.Sin(3*a) * .85f;
                    float t = radius / 68;
                    positions.Add(unit * new Vector3(x * radius, height + curl * t*t, z * radius * .92f));
                    uv.Add(new Vector2((1054 + (60*x - 7*z)*t) / 1440,
                        1 - (472 + (14*x + 29*z)*t) / 1440));
                    if (positions.Count > segments) Connect(rim, positions.Count-1);
                }
            }
            Brim(0, 12); Brim(26, 8); Brim(33, 0); Brim(47, -1);
            Brim(63, 0); Brim(67, 1.4f); Brim(68, 2.2f); Brim(67, 3);
            Brim(56, 1); Brim(33, 2);

            // Cross-sections follow the bend all the way round the soft tip.
            // The reverse, unseen in the footage, shares the visible felt.
            void Fold(float cx, float cy, float r, float bend, float sx, float sy, float sw)
            {
                float b = bend * Mathf.Deg2Rad;
                for (int i = 0; i < segments; ++i)
                {
                    float a = 2 * Mathf.PI * i / segments;
                    float x = Mathf.Cos(a), z = Mathf.Sin(a);
                    float h = r * (1 + .045f * Mathf.Sin(3*a + cy*.12f) + .023f * Mathf.Sin(5*a));
                    positions.Add(unit * new Vector3(cx + Mathf.Cos(b)*x*h, cy - Mathf.Sin(b)*x*h,
                        z * h * .92f + cy*.037f));
                    uv.Add(new Vector2((sx + x*sw) / 1440, 1 - (sy + x*sw*.30f) / 1440));
                    if (cy > 1) Connect(crown, positions.Count-1);
                }
            }
            // Inset the UVs from the lit hair and cabinet to avoid a bright
            // fringe when the mip chain is sampled at the student's distance.
            Fold(0, 1, 38, 0, 1048, 596, 30);
            Fold(0, 7, 37, 0, 1050, 593, 29);
            Fold(0, 17, 33, 5, 1054, 585, 24);
            Fold(2, 28, 30, -4, 1059, 578, 19);
            Fold(0, 36, 26, -6, 1062, 572, 16);
            Fold(-2, 43, 25, 8, 1066, 566, 13);
            Fold(0, 51, 19, 8, 1069, 559, 11);
            Fold(0, 58, 18, -6, 1073, 552, 9);
            Fold(-2, 66, 16, 5, 1077, 546, 7);
            Fold(-1, 75, 14, 18, 1081, 540, 7);
            Fold(2, 81, 13, 43, 1086, 535, 6);
            Fold(9, 85, 11, 75, 1092, 535, 5);
            Fold(18, 86, 9, 84, 1099, 539, 5);
            Fold(26, 88, 7, 75, 1105, 543, 4);
            Fold(34, 88, 5, 92, 1111, 546, 3);
            Fold(42, 84, 0, 108, 1118, 550, 0);
            var mesh = new Mesh { name = "C04 brim and C09 folded felt", subMeshCount = 2 };
            mesh.SetVertices(positions);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(rim, 0);
            mesh.SetTriangles(crown, 1);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
