using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TaoistMagicAcademy.Level2
{
    // Air, paper and hand recognition all use the same four points.
    internal sealed class ThunderInk
    {
        // In local metres. Only this descending zigzag is drawn by hand.
        public static readonly Vector2[] Bolt = {
            new(.045f,.141f), new(-.066f,-.012f), new(.066f,.012f), new(-.048f,-.172f)
        };
        private static readonly int Phase = Shader.PropertyToID("_Phase");
        private readonly Mesh _air, _print;
        private readonly Vector2[] _centres;
        private readonly Color32[] _visited;
        private readonly Material _gold, _red;
        private readonly GameObject _guide;

        public ThunderInk(Transform parent)
        {
            var shader = Resources.Load<Shader>("StoryProps/ThunderInk");
            _gold = new Material(shader) { name = "Thunder · suspended gold" };
            _red = new Material(shader) { name = "Thunder · cinnabar" };
            Energize(0);
            var page = new Drawing();
            page.WriteCharm();
            _air = page.Bake(false);
            var vertices = _air.vertices;
            _centres = new Vector2[vertices.Length/2];
            _visited = new Color32[vertices.Length];
            for (int i=0; i<_centres.Length; ++i)
                _centres[i] = (vertices[2*i]+vertices[2*i+1])*.5f;
            _air.colors32 = _visited;
            _guide = Attach(parent,_air,_gold);
            page.AddImpression();
            _print = page.Bake(true);
        }

        private static GameObject Attach(Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(material.name);
            go.transform.SetParent(parent,false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        public void Draw(float age, float written) =>
            _gold.SetVector(Phase,new Vector4(age,Mathf.Clamp01(written),0,0));

        public void DrawManual(float age, float seal) =>
            _gold.SetVector(Phase,new Vector4(age,0,-1,seal));

        public void ClearMarks()
        {
            System.Array.Clear(_visited,0,_visited.Length);
            _air.colors32 = _visited;
        }

        // Sweep a fingertip over the centreline, including between samples.
        // Each pair is the two sides of one cross section of a brush stroke.
        public bool Paint(Vector2 from, Vector2 to)
        {
            const float radius = .036f, core = .018f;
            Vector2 delta = to-from;
            float inv = 1f/Mathf.Max(delta.sqrMagnitude,1e-9f);
            bool contact = false, dirty = false;
            for (int i=0; i<_centres.Length; ++i)
            {
                Vector2 d = _centres[i]-from;
                float t = Mathf.Clamp01(Vector2.Dot(d,delta)*inv);
                float sq = (d-t*delta).sqrMagnitude;
                if (sq>=radius*radius) continue;
                contact = true;
                byte coverage = (byte)(255*Mathf.Clamp01((radius*radius-sq)/(radius*radius-core*core)));
                if (coverage<=_visited[i*2].r) continue;
                _visited[i*2] = _visited[i*2+1] = new Color32(coverage,0,0,255);
                dirty = true;
            }
            if (dirty) _air.colors32 = _visited;
            return contact;
        }

        public void Energize(float energy, float imprint = 1f) =>
            _red.SetVector(Phase,new Vector4(imprint,1,1,Mathf.Clamp01(energy)));

        public void Print(Transform root)
        {
            Energize(0);
            Attach(root,_print,_red);
        }

        public void Dispose()
        {
            Object.Destroy(_guide);
            Object.Destroy(_air); Object.Destroy(_print);
            Object.Destroy(_red); Object.Destroy(_gold);
        }

        private sealed class Drawing
        {
            private enum Layer { Crown, Script, Frame, Stamp }
            private readonly List<Vector2> _positions = new(2400);
            private readonly List<Vector4> _uv = new(2400);
            private readonly List<int> _indices = new(7200);
            private float _length;

            public void WriteCharm()
            {
                // The two shared, slanted cross sections form sharp, continuous
                // folds. A rounded spline here makes the lightning look like an S.
                Vector2 fold = new(23,14);
                BoltLeg(0,new(3,-1),fold,new(5,-7));
                BoltLeg(1,fold,fold,new(-1,-1.5f));
                BoltLeg(2,fold,new(.35f,-.15f),new(1,-5));
            }

            private void BoltLeg(int leg, Vector2 first, Vector2 last, Vector2 pressure)
            {
                Vector2 a = Bolt[leg]*1000f, b = Bolt[leg+1]*1000f;
                float length = Vector2.Distance(a,b);
                int steps = Mathf.CeilToInt(length/4);
                for (int j=leg==0 ? 0 : 1; j<=steps; ++j)
                {
                    float t = (float)j/steps;
                    float d = _length+t*length;
                    float bow = Mathf.Sin(Mathf.PI*t);
                    Vector2 centre = Vector2.Lerp(a,b,t);
                    Vector2 width = Vector2.Lerp(first,last,t)+pressure*bow;
                    width *= 1+bow*(.025f*Mathf.Sin(d*.47f)+.015f*Mathf.Sin(d*.87f));
                    for (int side=-1; side<=1; side+=2)
                    {
                        _positions.Add(centre+width*side);
                        _uv.Add(new Vector4(side,d,(float)Layer.Script,d));
                    }
                    if (leg>0 || j>0) Join();
                }
                _length += length;
            }

            public void AddImpression()
            {
                // The printed header and square seal are automatic, never extra strokes.
                Stroke(Layer.Crown,4.2f,new(-87,147,.03f),new(-60,153,.91f),
                    new(-3,156,.64f),new(58,158,1.06f),new(87,154,.03f));
                for (int i=-1;i<=1;++i)
                {
                    float x = i*39, y = i==0 ? 184 : 178;
                    Stroke(Layer.Crown,4.4f,new(x-8,y,.04f),new(x+4,y-4,1.15f),
                        new(x+1,y-13,.77f),new(x-10,y-24,.06f));
                }
                // Thin, imperfect dry ruled lines only appear on physical paper.
                for (int i=-1;i<=1;i+=2)
                {
                    float s = i;
                    Stroke(Layer.Frame,1.3f,new(s*119,-199,.8f),new(s*118,-46,.89f),
                        new(s*119,100,.98f),new(s*119,199,.85f));
                    Stroke(Layer.Frame,1.5f,new(-119,s*198,.88f),new(16,s*197,.61f),
                        new(119,s*198,1f));
                    for (int j=-1;j<=1;j+=2)
                    {
                        float x = j;
                        Stroke(Layer.Frame,1.6f,new(x*111,s*144,.05f),new(x*111,s*183,.97f),
                            new(x*105,s*190,.84f),new(x*70,s*190,.01f));
                    }
                }
                // Square intaglio seal, applied with a slight clockwise twist.
                // Split the face along its height to preserve the lower paper curl.
                const int rows = 5;
                for (int j=0;j<=rows;j++)
                {
                    float y = 2f*j/rows-1;
                    for (int x=-1;x<=1;x+=2)
                    {
                        _positions.Add(new Vector2(72+31*x-2*y,-151+2*x+28*y));
                        _uv.Add(new Vector4(x,y,(float)Layer.Stamp,0));
                    }
                    if (j>0) Join();
                }
            }

            private void Stroke(Layer layer,float radius,params Vector3[] knots)
            {
                float distance = 0;
                for (int i=0;i<knots.Length-1;i++)
                {
                    Vector2 a = knots[i], b = knots[i+1];
                    float length = Vector2.Distance(a,b);
                    Vector2 u = (b-(Vector2)knots[Mathf.Max(0,i-1)])*.33f;
                    Vector2 v = ((Vector2)knots[Mathf.Min(i+2,knots.Length-1)]-a)*.33f;
                    int steps = Mathf.Clamp(Mathf.CeilToInt(length/11f),4,16);
                    for (int j=i==0?0:1;j<=steps;j++)
                    {
                        float t = (float)j/steps;
                        Vector2 p = Vector2.Lerp(a,b,t*t*(3-2*t)) + t*(1-t)*((1-t)*u-t*v);
                        Vector2 dir = (6*t*(1-t)*(b-a)+(1-t)*(1-3*t)*u+t*(3*t-2)*v).normalized;
                        float d = distance + t*length;
                        float pressure = Mathf.SmoothStep(knots[i].z,knots[i+1].z,t);
                        float nib = pressure * (1+.041f*Mathf.Sin(.31f*d)+.024f*Mathf.Sin(.79f*d));
                        Vector2 normal = new Vector2(-dir.y,dir.x)*radius*nib;
                        float pen = Mathf.Clamp01(.5f-p.y/380f);
                        for (int side=-1;side<=1;side+=2)
                        {
                            _positions.Add(p+normal*side);
                            _uv.Add(new Vector4(side,pen,(float)layer,d));
                        }
                        if (i>0 || j>0) Join();
                    }
                    distance += length;
                }
            }

            private void Join()
            {
                int k = _positions.Count-2;
                _indices.Add(k-2); _indices.Add(k); _indices.Add(k-1);
                _indices.Add(k-1); _indices.Add(k); _indices.Add(k+1);
            }

            public Mesh Bake(bool paper)
            {
                var vertices = new Vector3[_positions.Count];
                var uv = _uv.ToArray();
                for (int i=0; i<vertices.Length; i++)
                {
                    var point = _positions[i];
                    var center = (point+_positions[i^1])*.5f;
                    if (uv[i].z==(float)Layer.Script) uv[i].y /= _length;
                    if (paper)
                    {
                        if (uv[i].z!=(float)Layer.Stamp)
                            point = Vector2.LerpUnclamped(center,point,1.63f);
                        vertices[i] = AirTalismanDrawer.PaperPoint(.5f+point.x/268f,.5f+point.y/432f)
                            - Vector3.forward*.00085f;
                    }
                    else vertices[i] = Vector2.LerpUnclamped(center,point,2.7f)*.001f;
                }
                var mesh = new Mesh { name = paper ? "Printed charm" : "Brush guide", vertices=vertices };
                mesh.SetUVs(0,uv);
                mesh.SetTriangles(_indices,0);
                if (paper) mesh.UploadMeshData(true);
                else mesh.MarkDynamic();
                return mesh;
            }
        }
    }
}
