using System.Collections.Generic;
using UnityEngine;

namespace TaoistMagicAcademy.Intro
{
    // A hinged flight and a fixed surround, both built once per visit. Distances are metres in the hinge frame.
    // The slight splay follows the two existing newels at the near end and
    // squares up with the far jambs. The bottom line always lies on local X.
    internal sealed class HallStonework
    {
        private const int Count = 12;
        // HallLanding, 1440 px: floor edge y=712, inner jambs x=811 and 969.
        // At 7.485 m the clear opening spans 2.62 m. The end posts sit outside it.
        internal const float OpeningHalfWidth = 1.31f;
        internal static readonly Quaternion DoorYaw = Quaternion.Euler(0, 9.384f, 0);
        private const float HalfSpan = .956f, FarSpan = OpeningHalfWidth + .122f;
        private const float Rise = .162555f;
        private static readonly Vector3 Step = new Vector3(.098819f, Rise, .408549f);
        internal static Vector3 End => Step * Count;
        private static readonly Vector3 DoorRight = DoorYaw * Vector3.right;
        private readonly List<Vector3> vertices = new List<Vector3>(16000);
        private readonly List<Vector2> uv = new List<Vector2>(16000);
        private readonly List<Vector2> local = new List<Vector2>(16000);
        private readonly List<Color> tint = new List<Color>(16000);
        private readonly List<int> indices = new List<int>(24000);

        internal static Mesh Build()
        {
            var stone = new HallStonework();
            stone.Steps();
            stone.Parapet(-1);
            stone.Parapet(1);
            return stone.Finish("B09 · Carved limestone");
        }

        internal static Mesh BuildLanding(Vector3 pivot, Quaternion hinge)
        {
            var stone = new HallStonework();
            stone.Newel(-1);
            stone.Newel(1);
            stone.Threshold(pivot, hinge);
            stone.Recess(pivot, hinge);
            return stone.Finish("B09 · Fixed limestone");
        }

        private Mesh Finish(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, local);
            mesh.SetColors(tint);
            mesh.SetTriangles(indices, 0);
            mesh.UploadMeshData(true);
            return mesh;
        }

        // Each rail follows a straight line from its hinge post to its jamb.
        // Translate the profile outwards without scaling its cross-section.
        private static Vector3 At(float t, float x, float height = 0)
        {
            float far = x + Mathf.Sign(x) * (FarSpan - HalfSpan);
            Vector3 side = Vector3.Lerp(Vector3.right * x, DoorRight * far, t / Count);
            return Step * t + side + Vector3.up * height;
        }

        private void Vertex(Vector3 p, float light, bool walking)
        {
            // Sample a clean region of the actual foreground steps. Retain the
            // plate's left-to-right lighting gradient on treads and carved faces.
            float t = p.z / Step.z;
            float x = (p.x - Step.x * t) * HalfSpan / Mathf.Lerp(HalfSpan, FarSpan, t / Count);
            vertices.Add(p);
            uv.Add(new Vector2(.563f + x * .104f, .238f + .025f * Mathf.Sin(t * 2.17f + p.y * 5f + x)));
            local.Add(new Vector2(x, t));
            float warm = Mathf.Clamp01(light);
            tint.Add(new Color(light, light * (.68f + .24f * warm), light * (.49f + .34f * warm), walking ? 1 : 0));
        }

        private void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float l0, float l1, bool walking = false)
        {
            int i = vertices.Count;
            Vertex(a, l0, walking); Vertex(b, l0, walking);
            Vertex(c, l1, walking); Vertex(d, l1, walking);
            indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
            indices.Add(i); indices.Add(i + 2); indices.Add(i + 3);
        }

        // Cap the two ends on the fixed side of the hinge. Octagonal
        // mouldings, a square pier and an acorn match the original posts.
        private void Newel(int side)
        {
            Vector3 foot = Vector3.right * (side * .975f);
            Vector3 Corner(int j, float radius, float y)
            {
                const float inset = .78f;
                Vector3 v = new Vector3((j & 1) == 0 ? 1 : inset, 0, (j & 1) == 0 ? inset : 1);
                int turn = (j >> 1) & 3;
                if ((turn & 1) != 0) v = new Vector3(-v.z, 0, v.x);
                if (turn > 1) v = -v;
                return foot + v * radius + Vector3.up * y;
            }
            void Course(float y0, float r0, float y1, float r1, float lit, float top)
            {
                for (int j = 0; j < 8; ++j)
                {
                    float bounce = .84f + .19f * Mathf.Sin(j * .7854f - 1.8f * side);
                    Face(Corner(j,r0,y0), Corner(j+1,r0,y0), Corner(j+1,r1,y1), Corner(j,r1,y1),
                        lit * bounce, top * bounce);
                }
            }
            Course(0, .142f, .07f, .142f, .24f, .43f);
            Course(.07f, .142f, .098f, .118f, .84f, .92f);
            Course(.098f, .118f, .15f, .118f, .46f, .59f);
            Course(.15f, .118f, .167f, .107f, .91f, .86f);
            Course(.167f, .107f, .75f, .107f, .41f, .57f);
            Course(.75f, .107f, .782f, .12f, .24f, .31f);
            Course(.782f, .12f, .815f, .12f, .53f, .74f);
            Course(.815f, .12f, .84f, .118f, .92f, .49f);
            Course(.84f, .118f, .905f, .153f, .27f, .46f);
            Course(.905f, .153f, .957f, .153f, .58f, .67f);
            Course(.957f, .153f, .993f, .106f, 1.08f, 1.15f);
            Course(.993f, .106f, 1.014f, .067f, .64f, .32f);
            Course(1.014f, .067f, 1.066f, .096f, .39f, .72f);
            Course(1.066f, .096f, 1.104f, .084f, .74f, .92f);
            Course(1.104f, .084f, 1.144f, .052f, .86f, 1.27f);
            Course(1.144f, .052f, 1.159f, 0, 1.23f, 1.33f);
        }

        private static Vector2 LandingUV(Vector3 ray)
        {
            ray.Normalize();
            return new Vector2(.5f + Mathf.Atan2(ray.x, ray.z) / Mathf.PI, .5f + Mathf.Asin(ray.y) / Mathf.PI);
        }

        private void Threshold(Vector3 pivot, Quaternion hinge)
        {
            // A narrow shadow on the *existing* landing. Project the frame
            // at the exact shot angle so there is no replacement floor.
            for (int i = 0; i < 16; ++i)
            {
                float x = (i - 8) * .14f, next = x + .14f;
                for (int j = 0; j < 4; ++j)
                {
                    float z = -.32f + j * .08f;
                    int first = vertices.Count;
                    Face(new Vector3(x, 0, z), new Vector3(next, 0, z),
                        new Vector3(next, 0, z + .08f), new Vector3(x, 0, z + .08f), 1, 1);
                    for (int k = first; k < first + 4; k++)
                    {
                        Vector3 p = vertices[k];
                        uv[k] = LandingUV(pivot + hinge * p);
                        float a = Mathf.SmoothStep(1, 0, -p.z / .32f) * Mathf.SmoothStep(1, 0, (Mathf.Abs(p.x) - 1) / .12f);
                        float shade = 1 - a * (.48f + .24f * Mathf.Clamp01(Mathf.Abs(p.x)));
                        tint[k] = new Color(shade, shade, shade, 0);
                        local[k] = new Vector2(0,-2);
                    }
                }
            }
        }

        // Only the vertical doorway image belongs here. The moving flight
        // supplies the entire walking surface, including the last tread.
        private void Recess(Vector3 pivot, Quaternion hinge)
        {
            for (int i = 0; i < 16; ++i)
            {
                float x = (i - 8) / 8f, r = (i - 7) / 8f;
                Vector3 Door(float u, bool high) => End + DoorYaw * new Vector3(
                    u * (OpeningHalfWidth + .056f), high ? 1.18f : 0, .32f);
                int first = vertices.Count;
                Face(Door(x,false), Door(r,false), Door(r,true), Door(x,true), 1.35f, 1);
                for (int k = first; k < first + 4; ++k)
                {
                    // Match the filmed doorway exactly at the top seam, then
                    // extend the last clear strip above the crossing rail.
                    bool low = k < first + 2;
                    Vector3 top = low ? vertices[k] + 1.18f * Vector3.up : vertices[k];
                    uv[k] = LandingUV(pivot + hinge * top) - (low ? Vector2.up * (8f / 1440f) : Vector2.zero);
                    local[k] = new Vector2(0, -3);
                }
            }
        }

        private void Steps()
        {
            for (int i = 0; i < Count; ++i)
            {
                // A recessed joint, shadowed riser, rounded overhang and tread.
                float bounce = .98f + .045f * Mathf.Sin(3.72f * i);
                void Band(float t, float h, float next, float top, float low, float high)
                {
                    Vector3 Corner(float u, float y, float side) => At(i + u, side * HalfSpan, y - u * Rise);
                    Face(Corner(t, h, -1), Corner(t, h, 1), Corner(next, top, 1), Corner(next, top, -1),
                        low * bounce, high * bounce, true);
                    // Keep the worn nosing and joint parallel to each real edge,
                    // even as the tread splays and turns towards the arch.
                    int v = local.Count - 4;
                    local[v] = new Vector2(-1, i+t);
                    local[v+1] = new Vector2(1, i+t);
                    local[v+2] = new Vector2(1, i+next);
                    local[v+3] = new Vector2(-1, i+next);
                }
                Band(0, 0, 0, Rise - .038f, .245f, .108f);
                Band(0, Rise - .038f, -.04f, Rise - .028f, .075f, .15f);
                Band(-.04f, Rise - .028f, -.04f, Rise - .011f, .34f, .62f);
                Band(-.04f, Rise - .011f, -.015f, Rise, .88f, 1.14f);
                Band(-.015f, Rise, .68f, Rise, 1.05f, .83f);
                Band(.68f, Rise, 1, Rise, .83f, i == Count - 1 ? .72f : .38f);
            }
        }

        private void Parapet(int side)
        {
            float inner = side * (HalfSpan - .055f);
            float outer = side * (HalfSpan + .055f);
            float light = side == -1 ? 1.03f : .89f;

            // Sloped stringer and stepped moulding, including their outer faces.
            void Edge(float a, float ha, float b, float hb, float shadeA, float shadeB)
            {
                // Relieve the underside at the threshold. Extend the cap into
                // the fixed tenon, including when the flight is tipped down.
                Vector3 EndPoint(float t, float x, float h) =>
                    At(t, x, t <= 0 ? Mathf.Max(0, h - t * Rise) : h);
                for (int i = 0; i < Count; ++i)
                {
                    float t = i == 0 && ha > .8f ? -.32f : i;
                    Face(EndPoint(t, a, ha), At(i + 1, a, ha), At(i + 1, b, hb), EndPoint(t, b, hb),
                        light * shadeA, light * shadeB);
                }
            }
            Edge(inner, -.26f, outer, -.26f, .1f, .12f);
            Edge(inner, -.26f, inner, .22f, .15f, .26f);
            Edge(outer, -.26f, outer, .22f, .12f, .39f);
            Edge(inner, .22f, outer, .22f, .76f, .65f);
            for (int k = -1; k <= 1; k += 2)
            {
                float x = side * HalfSpan;
                float a = x + k * .055f, b = x + k * .081f;
                Edge(a, .17f, b, .185f, .21f, .31f);
                Edge(b, .185f, b, .218f, .44f, .58f);
                Edge(b, .218f, a, .223f, .93f, .85f);
                Edge(a, .88f, b, .901f, .26f, .30f);
                Edge(b, .901f, b, .941f, .46f, .78f);
                Edge(b, .941f, x + k * .055f, .964f, .85f, 1.18f);
            }
            Edge(inner, .964f, outer, .964f, 1.20f, .98f);

            // Pointed openings echo the small arches under the filmed handrail.
            // Their soffits have depth, so the other flights show through in VR.
            for (int i = 0; i < Count; i++)
            {
                for (int j = 0; j < 8; ++j)
                {
                    float Arch(int n) => .615f + .192f * Mathf.Sqrt(1f - Mathf.Abs(n - 4) * .25f);
                    float a = i + j * .125f, b = a + .125f;
                    float h = Arch(j), k = Arch(j + 1);
                    Face(At(a, inner, h), At(b, inner, k), At(b, inner, .88f), At(a, inner, .88f), .56f * light, .36f * light);
                    Face(At(a, outer, h), At(b, outer, k), At(b, outer, .88f), At(a, outer, .88f), .45f, .29f);
                    Face(At(a, inner, h), At(b, inner, k), At(b, outer, k), At(a, outer, h), .17f, .10f);
                }
            }
            // Leave the existing two finials at the hinge visible.
            for (int i = 1; i <= Count; i++)
                Column(At(i, side * HalfSpan), i == Count, light);
        }

        private static readonly Vector2[] Pier =
        {
            new Vector2(.195f, .078f), new Vector2(.255f, .078f), new Vector2(.281f, .061f),
            new Vector2(.305f, .052f), new Vector2(.566f, .047f), new Vector2(.587f, .061f),
            new Vector2(.606f, .062f), new Vector2(.618f, .052f), new Vector2(.666f, .079f),
            new Vector2(.696f, .079f)
        };
        private static readonly Vector2[] Finial =
        {
            new Vector2(-.23f, .14f), new Vector2(.21f, .14f), new Vector2(.26f, .122f),
            new Vector2(.94f, .122f), new Vector2(.98f, .155f), new Vector2(1.035f, .155f),
            new Vector2(1.068f, .088f), new Vector2(1.104f, .074f), new Vector2(1.154f, .111f),
            new Vector2(1.214f, .091f), new Vector2(1.255f, .05f), new Vector2(1.275f, 0)
        };

        private void Column(Vector3 p, bool end, float exposure)
        {
            var profile = end ? Finial : Pier;
            const int sides = 10;
            for (int j = 0; j < sides; ++j)
            {
                float a = j * (Mathf.PI * 2 / sides);
                float b = (j + 1) * (Mathf.PI * 2 / sides);
                var u = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                var v = new Vector3(Mathf.Sin(b), 0, Mathf.Cos(b));
                float lamp = .31f + .34f * Mathf.Max(0, -Mathf.Sin((a + b) * .5f + .48f));
                for (int n = 0; n + 1 < profile.Length; ++n)
                {
                    Vector2 lo = profile[n], hi = profile[n + 1];
                    float slope = (lo - hi).normalized.y;
                    float shade = exposure * Mathf.Clamp(lamp + .55f * slope, .11f, 1.12f);
                    Vector3 l = p + Vector3.up * lo.x, h = p + Vector3.up * hi.x;
                    Face(l + u * lo.y, l + v * lo.y, h + v * hi.y, h + u * hi.y, shade, shade * .92f);
                }
            }
        }
    }
}
