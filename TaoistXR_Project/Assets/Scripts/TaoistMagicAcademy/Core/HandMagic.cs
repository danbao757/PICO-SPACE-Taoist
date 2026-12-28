using UnityEngine;
using UnityEngine.Rendering;

namespace TaoistMagicAcademy.Core
{
    // One small mesh for both hands, line of control, gaze cue and success bursts.
    // Fixed budgets keep the work bounded even if several props are active at once.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class HandMagic
    {
        private struct Thread
        {
            public Vector3 start, end;
            public float power;
        }

        private struct Bloom
        {
            public Vector3 origin;
            public float end;
        }

        private const int Limit = 96;
        private readonly Vector3[] points = new Vector3[Limit*4];
        private readonly Color32[] colors = new Color32[Limit*4];
        private readonly Vector2[] uv = new Vector2[Limit*4];
        private readonly int[] indices = new int[Limit*6];
        private readonly MeshRenderer view;
        private readonly Mesh mesh;
        private readonly Material material;
        private readonly Thread[] links = new Thread[2];
        private readonly Bloom[] bursts = new Bloom[2];
        private int cursor, linked, burst;
        private Vector3 horizontal, vertical, eye;
        private float opacity;
        private static HandMagic current;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear() => current = null;

        internal HandMagic(Transform parent, Shader shader)
        {
            current = this;
            var root = new GameObject("Gold Filaments");
            root.transform.SetParent(parent,false);
            mesh = new Mesh { name = "Gold Filaments" };
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            view = root.AddComponent<MeshRenderer>();
            view.shadowCastingMode = ShadowCastingMode.Off;
            view.receiveShadows = false;
            material = new Material(shader);
            view.sharedMaterial = material;
            view.enabled = false;
            for (int j = 0; j < Limit; j++)
            {
                int k = j*4, t = j*6;
                indices[t++] = k; indices[t++] = k+1; indices[t++] = k+2;
                indices[t++] = k; indices[t++] = k+2; indices[t] = k+3;
                uv[k] = new Vector2(-1,-1); uv[k+1] = new Vector2(1,-1);
                uv[k+2] = new Vector2(1,1); uv[k+3] = new Vector2(-1,1);
            }
            mesh.vertices = points;
            mesh.uv = uv;
            mesh.colors32 = colors;
        }

        internal void Dispose()
        {
            if (current == this) current = null;
            Object.Destroy(mesh);
            Object.Destroy(material);
        }

        public static void Link(Vector3 from, Vector3 to, float amount = 1f)
        {
            var fx = current;
            if (fx == null || fx.linked >= fx.links.Length) return;
            fx.links[fx.linked++] = new Thread { start=from, end=to, power=Mathf.Clamp01(amount) };
        }

        public static void Burst(Vector3 position)
        {
            var fx = current;
            if (fx == null) return;
            fx.bursts[fx.burst] = new Bloom { origin=position, end=Time.time+.60f };
            fx.burst = (fx.burst+1) % fx.bursts.Length;
        }

        internal void Render(Transform head, TaoistHandPoseDetector detector, Transform aim, float visible)
            => Render(head, detector, aim, visible, visible);

        internal void Render(Transform head, TaoistHandPoseDetector detector, Transform aim, float leftVisible, float rightVisible,
            bool showSpell = false)
        {
            cursor = 0;
            // Object trails and impact sparks must also work on a hands-free rescue.
            float maxVis = showSpell ? 1f : Mathf.Max(leftVisible, rightVisible);
            opacity = maxVis;
            horizontal = head.right;
            vertical = head.up;
            eye = head.position;
            if (leftVisible > .01f) Finger(detector.Left, .13f, leftVisible);
            if (rightVisible > .01f) Finger(detector.Right, 0f, rightVisible);
            if (maxVis > .01f)
            {
                for (int i = 0; i < linked; i++) Trace(links[i]);
                for (int i = 0; i < bursts.Length; i++) Scatter(bursts[i]);
                if (aim) Spark(eye+aim.forward*2, .032f, .85f, true);
            }
            linked = 0;
            view.enabled = cursor != 0;
            if (!view.enabled) return;
            mesh.SetVertices(points,0,points.Length,MeshUpdateFlags.DontRecalculateBounds);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0, cursor/4*6, 0, false);
            mesh.bounds = new Bounds(eye,Vector3.one * 28);
        }

        private void Finger(HandSample sample, float phase, float handVis)
        {
            float weight = sample.Visibility * handVis;
            if (weight <= .01f) return;
            float inv = opacity > .01f ? 1f / opacity : 0f;
            float scaled = weight * inv;
            bool pinch = sample.Pinching;
            Vector3 centre = pinch ? sample.Contact : sample[UnityEngine.XR.Hands.XRHandJointID.IndexTip].position;
            Vector3 near = (eye-centre).normalized;
            centre += near * (pinch ? .016f : .007f);
            if (pinch) Spark(centre, .017f, scaled);
            for (int i = 0; i < 6; i++)
            {
                float t = Mathf.Repeat(Time.time*.87f+phase+i/6f,1);
                float angle = i*2.4f + t*2;
                float radius = pinch ? .019f*(1-t) : .014f+t*.011f;
                Vector3 orbit = horizontal * Mathf.Cos(angle) + vertical * Mathf.Sin(angle);
                Spark(centre + orbit * radius + Vector3.up * (pinch ? 0 : .025f*t),
                    .0048f + .0025f*t, scaled*4*t*(1-t)*(pinch ? 1 : .71f));
            }
        }

        private void Trace(Thread link)
        {
            float age = Time.time * 1.12f;
            Vector3 delta = link.end - link.start;
            float length = delta.magnitude;
            for (int i = 0; i < 18; i++)
            {
                float t = Mathf.Repeat(age + i/18f, 1);
                float peak = Mathf.Sin(Mathf.PI*t);
                Vector3 pos = link.start + t*delta + Vector3.up * (peak*.052f);
                float size = Mathf.Clamp(Vector3.Distance(eye,pos)*.013f,.005f,.026f);
                Spark(pos,size*(i%5 == 0 ? 1.55f : .86f), link.power * (.37f + .62f*peak));
            }
            // A small travelling focus at the far end gives an object-space distance cue.
            Spark(link.end-delta.normalized*Mathf.Min(.05f,length*.3f),.022f,link.power);
        }

        private void Scatter(Bloom bloom)
        {
            if (Time.time >= bloom.end) return;
            float t = 1 - (bloom.end-Time.time)/.60f;
            float size = Mathf.Clamp(Vector3.Distance(bloom.origin,eye), .68f, 2.4f);
            for (int i = 0; i < 18; i++)
            {
                float a = i*2.39996f;
                Vector3 d = new Vector3(Mathf.Cos(a),Mathf.Sin(a),Mathf.Sin(i*.78f));
                Vector3 p = bloom.origin + size * (d*(.02f + (.14f+.017f*(i%5))*t*(2-t)) - Vector3.up*(.12f*t*t));
                Spark(p, size*(.016f+.004f*(i%3))*(1-.6f*t), 1-t*t);
            }
        }

        private void Spark(Vector3 centre, float size, float alpha, bool gaze=false)
        {
            alpha *= opacity * Mathf.InverseLerp(.11f,.21f,Vector3.Distance(eye,centre));
            if (alpha < .01f || cursor >= points.Length) return;
            var tint = new Color32(gaze ? (byte)0 : (byte)255, 0, 0, (byte)(255 * Mathf.Clamp01(alpha)));
            Vector3 x = horizontal * size, y = vertical * size;
            points[cursor] = centre-x-y; points[cursor+1] = centre+x-y;
            points[cursor+2] = centre+x+y; points[cursor+3] = centre-x+y;
            colors[cursor] = colors[cursor+1] = colors[cursor+2] = colors[cursor+3] = tint;
            cursor += 4;
        }
    }
}
