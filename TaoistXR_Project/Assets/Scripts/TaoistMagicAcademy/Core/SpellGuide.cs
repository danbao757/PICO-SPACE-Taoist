using UnityEngine;
using UnityEngine.UI;

namespace TaoistMagicAcademy.Core
{
    // One world-space graphic at the same binocular depth as the instruction.
    // VertexHelper reuses its buffers. No textures, particles or per-joint objects.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class SpellGuide : Graphic
    {
        internal const float Height = .262f;
        const float Units = 1.18f / .00089f;
        static readonly Color Gold = new Color(1f, .79f, .30f, .98f);
        static readonly Color Ivory = new Color(1f, .96f, .75f, .96f);
        static readonly Color Amber = new Color(1f, .62f, .18f, .43f);
        static readonly Color Shade = new Color(.13f, .054f, .012f, .79f);

        internal static bool IsHint(string cue) => cue is
            "看向蓝帽画像，捏合手指" or "看向蓝帽画像，拇指和食指捏一下" or "拇指和食指捏一下" or
            "画像飞回画框" or "画像已挂好" or "掌心朝上，托起古书" or "手掌向下移动，放回古书" or
            "手掌往下移一点" or "看向古书，捏合一次" or "古书正在归位" or "古书已归位" or
            "捏合手指，召唤飞剑" or "拇指和食指轻轻一捏" or "飞剑已召来";

        SpellDemo gesture;
        float time;
        bool bright;
        Vector3 relative;
        Vector2 origin;
        float scale;
        VertexHelper mesh;

        internal void Present(Vector3 target, SpellDemo demo, float seconds, bool enhanced)
        {
            relative = target;
            gesture = demo;
            time = seconds;
            bright = enhanced;
            if (!enabled) enabled = true;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            mesh = vh;
            mesh.Clear();
            float wave = .5f - .5f * Mathf.Cos(time * 4.2f);
            float close = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.12f, .78f, wave));
            // The arrow retains its bearing off-screen. Near the centre, point
            // down from above the prop so the tip never sits on the reticle.
            var xy = new Vector2(relative.x, relative.y);
            Vector2 dir = xy.sqrMagnitude < .000001f ? Vector2.right : xy.normalized;
            float distance = relative.z > .001f ? xy.magnitude / relative.z * Units : 10000;
            float edge = 1f / Mathf.Max(Mathf.Abs(dir.x) / 415f, Mathf.Abs(dir.y) / (dir.y > 0 ? 175f : 272f));
            var tip = dir * Mathf.Min(distance - 44, edge);
            // Once the book is in view, both arrows demonstrate the same motion.
            // After the lift there is no need to track the book with the gaze.
            if (gesture == SpellDemo.Lower || (gesture == SpellDemo.PalmUp && distance < 335))
            {
                tip = new Vector2(Mathf.Clamp(dir.x * distance, -230, 230),
                    gesture == SpellDemo.Lower ? -185 : -62);
                dir = gesture == SpellDemo.Lower ? Vector2.down : Vector2.up;
            }
            // Keep the woman's face and blue hat clear once the portrait is in sight.
            else if (StoryFlow.Active && StoryFlow.Active.Chapter == 0 && distance < 365)
            {
                var target = dir * distance;
                dir = target.y < -112 ? Vector2.down : target.y > 115 ? Vector2.up :
                    target.x < 0 ? Vector2.left : Vector2.right;
                tip = target - dir * (Mathf.Abs(dir.y) > .5f ? 246f : 210f);
            }
            else if (distance < 130)
            {
                tip = dir * distance;
                dir = tip.y > 40 ? Vector2.up : Vector2.down;
                tip -= dir * 70;
            }
            origin = tip - dir * (13 * wave) - Vector2.up * (Height / .00089f);
            scale = bright ? 1.22f : 1f;
            Arrow(dir);

            origin = new Vector2(0, 114);
            scale = bright ? 1.08f : .94f;
            if (gesture == SpellDemo.Pinch) Pinch(close);
            else OpenPalm(close, gesture == SpellDemo.Lower);
            mesh = null;
        }

        void Arrow(Vector2 d)
        {
            Vector2 wing = new Vector2(-d.y, d.x) * 20;
            for (int i = 0; i < 2; ++i)
            {
                float width = i == 0 ? 14 : 8;
                Color ink = i == 0 ? Shade : Gold;
                Stroke(-d * 29 + wing, Vector2.zero, width, ink);
                Stroke(-d * 29 - wing, Vector2.zero, width, ink);
                Stroke(-d * 52, -d * 8, width, ink);
            }
            Stroke(-d * 29 + wing, Vector2.zero, 2.6f, Ivory);
            Stroke(-d * 29 - wing, Vector2.zero, 2.6f, Ivory);
        }

        void Pinch(float t)
        {
            // Thumb below, arched index above, three curled fingers behind.
            Disc(new Vector2(16,-16), 39, Shade);
            Disc(new Vector2(16,-16), 36, Amber);
            for (int i = 0; i < 3; i++)
            {
                var knuckle = new Vector2(23 + 12*i, 16 - 11*i);
                Digit(knuckle + new Vector2(-3,-36), knuckle, knuckle + new Vector2(-10,10), 12);
            }
            var index = new Vector2(-49 + 4*t, 46 - 34*t);
            var thumb = new Vector2(-54 + 9*t,-24 + 26*t);
            Digit(new Vector2(11,2), new Vector2(3,43 - t*10), new Vector2(-26,58 - t*24), 17);
            Digit(new Vector2(-26,58 - t*24), Vector2.Lerp(new Vector2(-26,58 - t*24),index,.5f), index, 15);
            Digit(new Vector2(0,-32), new Vector2(-28,-32 + t*9), thumb, 19);
            Disc(index, 6, Ivory);
            Disc(thumb, 6, Ivory);
            if (t > .76f)
            {
                float s = (t - .76f) * 110;
                Vector2 p = (index + thumb) * .5f;
                Stroke(p - Vector2.right*s, p + Vector2.right*s, 4, Ivory);
                Stroke(p - Vector2.up*s, p + Vector2.up*s, 4, Ivory);
            }
        }

        void OpenPalm(float t, bool lower)
        {
            origin += Vector2.up * ((lower ? 1 - t : t) - .5f) * 44;
            for (int i = 0; i < 4; ++i)
            {
                float y = i * 6 - 14;
                Digit(new Vector2(31,y-5), new Vector2(-28,y), new Vector2(-65 + Mathf.Abs(2-i)*6,y+16), 13);
            }
            Digit(new Vector2(40,-8), new Vector2(23,8), new Vector2(-2,29), 17);
            Stroke(new Vector2(53,-20), new Vector2(61,8), 6, Gold);
            origin.x += 96;
            origin.y += lower ? -25 : 25;
            scale *= .8f;
            Arrow(lower ? Vector2.down : Vector2.up);
        }

        void Digit(Vector2 a, Vector2 b, Vector2 c, float width)
        {
            for (int i = 0; i < 2; ++i)
            {
                var ink = i == 0 ? Shade : new Color(1f,.76f,.35f,.78f);
                float w = width + (i == 0 ? 5 : 0);
                Stroke(a,b,w,ink);
                Stroke(b,c,w,ink);
                Disc(b,w*.5f,ink);
                Disc(c,w*.5f,ink);
            }
            Stroke(a,b,2.6f,Ivory);
            Stroke(b,c,2.6f,Ivory);
        }

        void Point(Vector2 p, Color ink) => mesh.AddVert(origin + scale*p, ink, Vector2.zero);

        void Stroke(Vector2 a, Vector2 b, float width, Color ink)
        {
            var side = Vector2.Perpendicular((b-a).normalized) * (.5f*width);
            int k = mesh.currentVertCount;
            Point(a-side,ink); Point(a+side,ink); Point(b+side,ink); Point(b-side,ink);
            mesh.AddTriangle(k,k+1,k+2);
            mesh.AddTriangle(k,k+2,k+3);
        }

        void Disc(Vector2 centre, float radius, Color ink)
        {
            int k = mesh.currentVertCount;
            Point(centre,ink);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI/6;
                Point(centre + new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius, ink);
                mesh.AddTriangle(k,k+1+i,k+1+(i+1)%12);
            }
        }
    }
}
