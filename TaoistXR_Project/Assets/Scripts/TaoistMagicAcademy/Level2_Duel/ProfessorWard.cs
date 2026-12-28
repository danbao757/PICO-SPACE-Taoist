using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TaoistMagicAcademy.Level2
{
    /// <summary>
    /// D02: the lancet windows are inscribed on one curved pane. Each fragment
    /// retains its own piece of the moving tracery when the pane comes apart.
    /// </summary>
    internal sealed class ProfessorWard
    {
        private static readonly int Clock = Shader.PropertyToID("_WardTime");
        private readonly GameObject _pane;
        private readonly Mesh _mesh;
        private readonly Material _glass;
        private readonly Renderer _oldDome;
        private readonly bool _oldVisible;

        public ProfessorWard(Transform anchor)
        {
            var shader = Resources.Load<Shader>("StoryProps/ProfessorWard");
            if (!shader || !shader.isSupported)
            {
                Debug.LogWarning("ProfessorWard shader unavailable; retaining the scene barrier.");
                return;
            }

            _oldDome = anchor.GetComponentInChildren<Renderer>(true);
            if (_oldDome)
            {
                _oldVisible = _oldDome.enabled;
                _oldDome.enabled = false;
            }

            _pane = new GameObject("D02 · Silver tracery");
            _pane.transform.SetParent(anchor, false);
            Vector3 scale = anchor.lossyScale;
            _pane.transform.localScale = new Vector3(1f / Mathf.Max(.001f, Mathf.Abs(scale.x)),
                1f / Mathf.Max(.001f, Mathf.Abs(scale.y)), 1f / Mathf.Max(.001f, Mathf.Abs(scale.z)));
            _mesh = CutGlass();
            _pane.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _glass = new Material(shader) { name = "D02 · Arched glass" };
            var renderer = _pane.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.sharedMaterial = _glass;
            Render(0f, -1f, -1f);
        }

        public void Render(float age, float chargeAge, float strikeAge)
        {
            if (_glass) _glass.SetVector(Clock, new Vector4(age, chargeAge, strikeAge, 0f));
        }

        public void Dispose()
        {
            if (_oldDome) _oldDome.enabled = _oldVisible;
            if (_pane) Object.Destroy(_pane);
            if (_mesh) Object.Destroy(_mesh);
            if (_glass) Object.Destroy(_glass);
        }

        // Pre-cut the pane once. A Voronoi cell is the intersection of the
        // half-planes nearer its seed than each other seed. Extra splinters
        // along the strike path break up the regularity of the larger facets.
        private static Mesh CutGlass()
        {
            var random = new System.Random(17491);
            float Next() => (float)random.NextDouble();
            var seeds = new List<Vector2>(140);
            for (int y = -5; y <= 5; y++)
            for (int x = -5; x <= 5; x++)
            {
                var p = new Vector2((x + .87f * Next() - .435f) * .2f, (y + .87f * Next() - .435f) * .2f);
                if (p.sqrMagnitude < 1.13f && Mathf.Abs(p.x) > .08f) seeds.Add(p);
            }
            for (int i = 0; i < 18; i++)
            {
                float y = (i - 8.5f) * .112f;
                float x = .047f * Mathf.Sin(i * 1.39f);
                seeds.Add(new Vector2(x - .026f - .046f * Next(), y));
                seeds.Add(new Vector2(x + .026f + .046f * Next(), y + .03f * Next()));
            }

            var vertices = new List<Vector3>(2700);
            var uv = new List<Vector3>(2700);
            var motion = new List<Vector4>(2700);
            var indices = new List<int>(2700);
            var cell = new List<Vector2>(24);
            var result = new List<Vector2>(24);
            foreach (Vector2 seed in seeds)
            {
                cell.Clear();
                cell.Add(new Vector2(-1.1f, -1.1f));
                cell.Add(new Vector2( 1.1f, -1.1f));
                cell.Add(new Vector2( 1.1f,  1.1f));
                cell.Add(new Vector2(-1.1f,  1.1f));
                foreach (Vector2 other in seeds)
                {
                    if (seed == other) continue;
                    Vector2 normal = other - seed;
                    Vector2 mid = (other + seed) * .5f;
                    result.Clear();
                    Vector2 a = cell[cell.Count - 1];
                    float da = Vector2.Dot(a - mid, normal);
                    foreach (Vector2 b in cell)
                    {
                        float db = Vector2.Dot(b - mid, normal);
                        if ((da > 0f) != (db > 0f))
                            result.Add(Vector2.LerpUnclamped(a, b, da / (da - db)));
                        if (db <= 0f) result.Add(b);
                        a = b;
                        da = db;
                    }
                    var swap = cell;
                    cell = result;
                    result = swap;
                }

                Vector4 shard = new Vector4(seed.x, seed.y, Next(), Next());
                void Add(Vector2 p, float edgeDistance)
                {
                    indices.Add(vertices.Count);
                    vertices.Add(new Vector3(.74f * p.x, .885f * p.y, .12f - .18f * p.sqrMagnitude));
                    uv.Add(new Vector3(p.x, p.y, edgeDistance));
                    motion.Add(shard);
                }

                Vector2 prev = cell[cell.Count - 1];
                foreach (Vector2 point in cell)
                {
                    // Edge distance interpolates to zero on actual cracks,
                    // never on the internal seams of the triangle fan.
                    Vector2 tangent = (point - prev).normalized;
                    float distance = Mathf.Abs(Vector2.Dot(new Vector2(-tangent.y, tangent.x), seed - prev));
                    Add(seed, distance);
                    Add(prev, 0f);
                    Add(point, 0f);
                    prev = point;
                }
            }

            var mesh = new Mesh { name = "Rose window · Fracture cells" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, motion);
            mesh.SetTriangles(indices, 0);
            // Include the vertex shader's lateral spread and tumbling depth.
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(5f, 4f, 2f));
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
