using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TaoistMagicAcademy.Level3
{
    // The course translates past the rider. Its geometry and UVs never depend on
    // the direction of the headset, so both eyes see the same passing landmarks.
    internal sealed class FlightSpireCourse
    {
        private readonly MeshRenderer _renderer;
        private readonly Mesh _mesh;
        private readonly Material _stone;
        private static readonly int FadeId = Shader.PropertyToID("_Visibility");

        internal FlightSpireCourse(Transform owner)
        {
            var shader = Resources.Load<Shader>("StoryProps/FlightSpire");
            if (!shader || !shader.isSupported) return;
            var go = new GameObject("Flight · lantern viaducts");
            go.transform.SetParent(owner, true);
            _mesh = new Builder().Build();
            _stone = new Material(shader);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = go.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = _stone;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _renderer.enabled = false;
        }

        internal void Draw(Vector3 eyePosition, float distance, float lateral, float rise, float fade)
        {
            if (!_renderer) return;
            _renderer.enabled = fade > .001f;
            if (!_renderer.enabled) return;
            _renderer.transform.position = eyePosition - new Vector3(lateral, rise, distance);
            _stone.SetFloat(FadeId, Mathf.Clamp01(fade));
        }

        internal void Dispose()
        {
            if (_renderer) Object.Destroy(_renderer.gameObject);
            if (_mesh) Object.Destroy(_mesh);
            if (_stone) Object.Destroy(_stone);
        }

        private sealed class Builder
        {
            // Shared with FlightSpire.shader: stone, lancet wall, slate, gilt, silk.
            private const int Stone = 0, Wall = 1, Slate = 2, Gold = 3, Silk = 4;
            private static readonly Vector3 Up = Vector3.up;
            private static readonly Vector3 East = Vector3.right;
            private static readonly Vector3 North = Vector3.forward;
            private readonly List<Vector3> _vertices = new(32768);
            private readonly List<Vector3> _normals = new(32768);
            private readonly List<Vector4> _tex = new(32768);
            private readonly List<Vector2> _cells = new(32768);
            private readonly List<int> _triangles = new(49152);

            internal Mesh Build()
            {
                // Staggered silhouettes keep the open lane between the two
                // aqueducts readable when approaching either bank at speed.
                Keep(-15, 16, 4.2f, 8, 12);
                Keep(19, 37, 5.6f, 14, 17);
                Keep(-22, 53, 6, 3, 11);
                Viaduct(76, 14, 12);
                Keep(-13, 106, 3.5f, 6, 11);
                Keep(25, 121, 7, 18, 19);
                Keep(-28, 142, 8, 14, 24);
                Keep(12, 155, 3.2f, 4, 8);
                Keep(-15, 177, 4.1f, 11, 14);
                Keep(24, 196, 6, 6, 13);
                Viaduct(218, 16, 15);
                Keep(14, 247, 4.5f, 8, 15);
                Keep(-20, 263, 5.7f, 4, 10);
                Keep(28, 284, 7, 15, 20);
                Keep(-16, 313, 4.4f, 9, 13);
                Keep(20, 351, 6, 5, 12);

                // Distant precincts flank the course. Their broken parapets,
                // chapels and side towers share one material with the near keeps.
                for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 9; i++)
                {
                    int k = i * 11 + side * 3 + 5;
                    var p = new Vector3(side * (42 + k % 19), 0, 9 + i * 43 + side * 9);
                    float y = 4 + k % 13;
                    Tower(p, 5 + k % 5, y, 10 + k % 16, 8, false);
                    Tower(p + new Vector3(side * 8, 0, 13), 4, y - 4, 9, 7, false);
                    Tower(p + new Vector3(side * 23, 0, -12), 8, y + 8, 21, 8, false);
                    Block(p + North * 11, North, 26, 6, -16, y * .45f, Wall);
                    Block(p + North * 11, North, 26, 6.7f, y * .45f, y * .45f + .65f, Stone);
                }
                var mesh = new Mesh { name = "Flight · cloud citadels" };
                if (_vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(_vertices);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _tex);
                mesh.SetUVs(1, _cells);
                mesh.SetTriangles(_triangles, 0);
                mesh.UploadMeshData(true);
                return mesh;
            }

            private void Keep(float x, float z, float radius, float top, float spire)
            {
                var c = new Vector3(x, 0, z);
                Tower(c, radius, top, spire, 12, true);
                float side = Mathf.Sign(x);
                for (int k = -1; k <= 1; k += 2)
                {
                    var dir = new Vector3(.46f * side, 0, .89f * k);
                    var flank = c + dir * (radius + 3.25f);
                    float crown = top * (k < 0 ? .48f : .75f) + 1;
                    Tower(flank, radius * .36f, crown, spire * .52f, 7, false);
                    // Sloping flying buttresses to the lower satellite towers.
                    var start = c + dir * (radius * .81f);
                    var end = flank - dir * (.13f * radius);
                    Rib(start, end, dir, top - .42f, crown - 1.6f, .86f, 1.04f, Stone);
                    Rib(start, end, dir, top - .22f, crown - 1.4f, .21f, 1.20f, Gold);
                }
            }

            private void Tower(Vector3 p, float r, float h, float height, int n, bool detailed)
            {
                // The crown projects beyond the shaft, with a copper drip edge,
                // a narrow lantern storey and a flared slate skirt.
                float a = (p.z * .017f + p.x * .05f) % 1f;
                if (detailed)
                {
                    Band(p, h - 3.55f, h - 3.23f, r * 1.05f, r * 1.05f, n, Stone, a);
                    Band(p, h - 3.23f, h - 3.1f, r * 1.06f, r, n, Gold, a);
                    Band(p, h - .8f, h - .24f, r, r * 1.115f, n, Stone, a);
                    Band(p, h - .24f, h, r * 1.115f, r * 1.115f, n, Gold, a);
                    Band(p, h, h + 1.7f, r * 1.04f, r * 1.04f, n, Wall, a);
                    Band(p, h + 1.7f, h + 2, r * 1.04f, r * 1.19f, n, Stone, a);
                    for (int j = 0; j < n; j += 2)
                    {
                        Vector3 axis = Radial(a + j * 2f * Mathf.PI / n);
                        var foot = p + axis * r;
                        Block(foot, axis, .46f, .39f, -11, h - .53f, Stone);
                        var turret = p + axis * r * 1.04f;
                        float bottom = h + 1.8f;
                        Band(turret, bottom, bottom + .88f, .34f, .34f, 5, Stone, a);
                        Band(turret, bottom + .88f, bottom + 2.71f, .47f, .012f, 5, Slate, a);
                    }
                }
                Band(p, -13, h, r, r, n, Wall, a);
                float footY = detailed ? h + 2 : h;
                float rim = r * (detailed ? 1.19f : 1.12f);
                Band(p, footY - .17f, footY + .04f, rim, rim, n, Gold, a);
                Band(p, footY, footY + height * .19f, rim, r * .74f, n, Slate, a);
                Band(p, footY + height * .19f, footY + height, r * .74f, .055f, n, Slate, a);
                if (detailed)
                {
                    float tip = footY + height;
                    Band(p, tip - .97f, tip + .38f, .26f, .05f, 6, Gold, a);
                    Band(p, tip + .38f, tip + 1.64f, .048f, .032f, 5, Gold, a);
                    Banner(p + Up * (tip + 1.58f), 2.38f, .82f);
                }
            }

            private static Vector3 Radial(float a) => new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));

            private void Band(Vector3 p, float y0, float y1, float r0, float r1, int n, int kind, float yaw)
            {
                float da = Mathf.PI * 2 / n;
                float width = 2 * Mathf.Sin(da * .5f) * r0;
                Vector3 u = Radial(yaw);
                for (int j = 1; j <= n; j++)
                {
                    Vector3 v = Radial(yaw + j * da);
                    var normal = ((u + v).normalized * (y1 - y0) + Up * (r0 - r1)).normalized;
                    Face(p + u * r0 + Up * y0, p + v * r0 + Up * y0,
                         p + v * r1 + Up * y1, p + u * r1 + Up * y1, normal, kind, width, y1 - y0);
                    u = v;
                }
            }

            private void Viaduct(float z, float span, float high)
            {
                // A broad pointed span overhead, narrow paired archivolts and
                // an open row of battlements. All supports are outside the lane.
                var p = North * z;
                for (int side = -1; side <= 1; side += 2)
                {
                    Tower(p + East * (span * side), 4.3f, high + 3 + side, 13 + 2 * side, 10, true);
                    Vector3 prev = p;
                    float last = high;
                    for (int i = 1; i <= 12; i++)
                    {
                        float t = i / 12f;
                        var next = p + East * (side * span * .88f * Mathf.Sin(t * Mathf.PI * .5f));
                        float top = high - 2.8f * t - 10f * (1 - Mathf.Cos(t * Mathf.PI * .5f));
                        float cap = high + 1.9f;
                        for (int f = -1; f <= 1; f += 2)
                        {
                            var edge = North * (f * 1.42f);
                            Face(prev + edge + Up * last, next + edge + Up * top,
                                next + edge + Up * cap, prev + edge + Up * cap,
                                North * f, Stone, (next - prev).magnitude, cap - top);
                        }
                        Rib(prev, next, East, last, top, .44f, 3.19f, Stone);
                        Rib(prev, next, East, last + .21f, top + .21f, .14f, 3.25f, Gold);
                        prev = next;
                        last = top;
                    }
                }
                Block(p, East, span * 2, 3.52f, high + 1.76f, high + 2.2f, Stone);
                for (int i = -6; i <= 6; i++)
                {
                    var post = p + East * (i * 1.64f);
                    Block(post, East, .88f, 3, high + 2.2f, high + 3.12f, Stone);
                    if ((i % 3) != 0) continue;
                    Block(post, East, .094f, .094f, high + 3.1f, high + 6.42f, Gold);
                    Banner(post + Up * (high + 6.37f), 2.5f, 1.18f);
                }
            }

            private void Banner(Vector3 p, float length, float height)
            {
                Vector3 axis = new Vector3(.9f, 0, -.44f);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * .125f, b = a + .125f;
                    Vector3 start = p + axis * (length * a) - Up * (.17f * a);
                    Vector3 end = p + axis * (length * b) - Up * (.17f * b);
                    Face(start - Up * (height * (1 - .83f * a)), end - Up * (height * (1 - .83f * b)),
                        end, start, -North, Silk, length, height, a, b);
                }
            }

            private void Block(Vector3 centre, Vector3 axis, float length, float width, float low, float high, int kind)
            {
                var half = axis * (length * .5f);
                Rib(centre - half, centre + half, axis, high, high, high - low, width, kind, true);
            }

            private void Rib(Vector3 start, Vector3 end, Vector3 axis,
                float y0, float y1, float thick, float width, int kind, bool capped = false)
            {
                var dir = Vector3.Cross(axis, Up);
                var edge = dir * (.5f * width);
                var a = start + Up * y0;
                var b = end + Up * y1;
                var down = Up * thick;
                float length = Vector3.Distance(a, b);
                for (int j = -1; j <= 1; j += 2)
                {
                    var s = edge * j;
                    Face(a + s - down, b + s - down, b + s, a + s, dir * j, kind, length, thick);
                }
                Face(a - edge, b - edge, b + edge, a + edge, Up, Stone, length, width);
                Face(a - edge - down, b - edge - down, b + edge - down, a + edge - down, -Up, Stone, length, width);
                if (!capped) return;
                Face(a - edge - down, a + edge - down, a + edge, a - edge, -axis, kind, width, thick);
                Face(b - edge - down, b + edge - down, b + edge, b - edge, axis, kind, width, thick);
            }

            private void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, int kind,
                float width, float height, float u0 = 0, float u1 = 1)
            {
                int n = _vertices.Count;
                _vertices.Add(a); _vertices.Add(b); _vertices.Add(c); _vertices.Add(d);
                for (int k = 0; k < 4; k++) _normals.Add(normal);
                float salt = (n * .008337f) % 1;
                _tex.Add(new Vector4(0, 0, kind, salt));
                _tex.Add(new Vector4(width, 0, kind, salt));
                _tex.Add(new Vector4(width, height, kind, salt));
                _tex.Add(new Vector4(0, height, kind, salt));
                float cols = Mathf.Max(1, Mathf.Round(width / 2.35f));
                float rows = Mathf.Max(1, Mathf.Round(height / 3.73f));
                _cells.Add(new Vector2(u0, 0)); _cells.Add(new Vector2(u1 * cols, 0));
                _cells.Add(new Vector2(u1 * cols, rows)); _cells.Add(new Vector2(u0, rows));
                _triangles.Add(n); _triangles.Add(n + 1); _triangles.Add(n + 2);
                _triangles.Add(n); _triangles.Add(n + 2); _triangles.Add(n + 3);
            }
        }
    }
}
