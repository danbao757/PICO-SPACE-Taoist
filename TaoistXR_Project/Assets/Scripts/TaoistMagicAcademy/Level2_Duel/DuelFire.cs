using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TaoistMagicAcademy.Level2
{
    // Shared world-space ribbons and lens-soft points. All passes of a spell
    // share one mesh. In particular a fork is not a GameObject or a light.
    internal sealed partial class DuelFire
    {
        private static readonly int HallLight = Shader.PropertyToID("_Light");
        private readonly Material _hall, _ink;
        private readonly MeshRenderer _render;
        private readonly Mesh _mesh;
        private readonly List<Vector3> _v = new(8192);
        private readonly List<Vector3> _uv = new(8192);
        private readonly List<Color> _c = new(8192);
        private readonly List<int> _idx = new(12288);
        private readonly Vector3[] _path = new Vector3[30];
        private readonly float[] _times = new float[30];
        private int _count;
        private Transform _eye;
        private static readonly Color Ember = new(1f,.037f,.013f);
        private static readonly Color Honey = new(1f,.39f,.046f);
        private static readonly Color Violet = new(.34f,.135f,1f);
        private static readonly Color Silver = new(.54f,.71f,1f);

        public DuelFire(Material hall, string label = "Duel · light in air")
        {
            _hall = hall;
            _mesh = new Mesh { name = "Duel · filaments" };
            _mesh.MarkDynamic();
            var node = new GameObject(label);
            node.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _render = node.AddComponent<MeshRenderer>();
            _render.shadowCastingMode = ShadowCastingMode.Off;
            _render.receiveShadows = false;
            _render.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _render.lightProbeUsage = LightProbeUsage.Off;
            _ink = new Material(Resources.Load<Shader>("StoryProps/DuelFire"));
            _render.sharedMaterial = _ink;
            _render.enabled = false;

        }

        public void Dispose()
        {
            if (_render) Object.Destroy(_render.gameObject);
            Object.Destroy(_mesh);
            Object.Destroy(_ink);
        }

        public void Clear()
        {
            _count = 0;
            _render.enabled = false;
            Tint(Vector4.zero);
        }

        private void Tint(Vector4 value)
        {
            if (_hall && _hall.HasProperty(HallLight)) _hall.SetVector(HallLight, value);
        }

        private void Begin(Transform eye)
        {
            _eye = eye;
            _v.Clear();
            _c.Clear();
            _uv.Clear();
            _idx.Clear();
        }

        private void Finish()
        {
            _render.enabled = _v.Count != 0;
            if (!_render.enabled) return;
            _mesh.Clear();
            _mesh.SetVertices(_v);
            _mesh.SetUVs(0, _uv);
            _mesh.SetColors(_c);
            _mesh.SetTriangles(_idx, 0, false);
            _mesh.bounds = new Bounds(_eye.position, Vector3.one * 16f);
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color light, float cap)
        {
            int n = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
            _c.Add(light); _c.Add(light); _c.Add(light); _c.Add(light);
            _uv.Add(new Vector2(-1,-cap)); _uv.Add(new Vector2(1,-cap));
            _uv.Add(new Vector2(1,cap)); _uv.Add(new Vector2(-1,cap));
            _idx.Add(n); _idx.Add(n+1); _idx.Add(n+2);
            _idx.Add(n); _idx.Add(n+2); _idx.Add(n+3);
        }

        private void Dot(Vector3 p, float r, Color color, float stretch = 1f)
        {
            var h = _eye.up * r;
            var w = _eye.right * (r * stretch);
            Quad(p-w-h, p+w-h, p+w+h, p-w+h, color, 1f);
        }

        private void Strand(Vector3 from, Vector3 to, float width, Color color, float tip = 1f)
        {
            var w = Vector3.Cross(to - from, _eye.position - from).normalized * width;
            Quad(from-w, from+w, to+w*tip, to-w*tip, color, 0f);
        }

        private void Flare(Vector3 p, float r, Color color, float strength)
        {
            Dot(p,r,color*(strength*.064f));
            Dot(p,r*.47f,color*(strength*.25f));
            Dot(p,r*.22f,color*strength);
            Dot(p,r*.088f,Color.Lerp(color,Color.white,.63f)*(strength*2.1f));
            Dot(p,r*.024f,color*(strength*.48f),16f);
        }

        private static float Hash(int i) => Mathf.Repeat(Mathf.Sin(i*17.762f)*631.6f,1);

        private void Trail(Vector3 p, bool gold, float intensity)
        {
            // Time rather than sample number determines the taper at 30/72/120 Hz.
            bool resample = _count < 2 || Time.time-_times[1] > .009f;
            int n = Mathf.Min(resample ? _count : _count-1, _path.Length-1);
            if (resample) for (int i=n; i>0; --i) { _path[i]=_path[i-1]; _times[i]=_times[i-1]; }
            _times[0] = Time.time;
            _path[0] = p;
            _count = n+1;
            var prev = p;
            var lastThread = p;
            for (int i=1; i<=n; ++i)
            {
                float t = (Time.time-_times[i]) / .265f;
                if (t >= 1) break;
                float a = 1-t;
                var tint = (gold ? Honey : Ember) * (a*a*intensity);
                float phase = 11f*t + Time.time*7f;
                var q = _path[i];
                var thread = q + (_eye.right*Mathf.Cos(phase)+_eye.up*Mathf.Sin(phase))*(t*.115f);
                Strand(prev,q,.052f*a,tint*.28f);
                Strand(prev,q,.014f*a,tint*1.33f);
                Strand(lastThread,thread,.008f*a,tint*.89f);
                if (i%3==0) Dot(thread,.018f*a,tint*.73f);
                prev = q;
                lastThread = thread;
            }
        }

        private void Scatter(Vector3 p, float t, float scale, Color light, int n)
        {
            for (int i=1; i<=n; ++i)
            {
                float f = t / (.24f+.45f*Hash(i+37));
                if (f >= 1) continue;
                float a = i*2.39996f;
                var d = _eye.right*Mathf.Cos(a)+_eye.up*Mathf.Sin(a)+_eye.forward*(Hash(i+27)-.56f);
                d *= scale*(.27f+.73f*Hash(i));
                var q = p + d*(1-(1-f)*(1-f)) - _eye.up*(scale*.46f*f*f);
                var color = light*((1-f)*(1-f)*(.4f+Hash(i+9)));
                Strand(q, q-d*(.12f*(1-f)), scale*.006f, color, .04f);
                Dot(q,scale*.018f,color*.47f);
            }
        }

        // The same pooled ribbons outline the wand, wind up at the tip,
        // then travel back along the cast. No extra particle renderers.
        public void Focus(Transform eye, Vector3 p, float age, bool charging,
            Vector3 contact = default, int beat = 0)
        {
            Begin(eye);
            float pulse = .68f + .29f * Mathf.Sin(age * 4.7f);
            float focus = charging ? Mathf.SmoothStep(0,1,age) : pulse;
            float radius = charging ? .36f-.28f*focus : .033f+.014f*pulse;
            Color light = charging ? Ember : Honey;
            for (int k=0;k<12;k++)
            {
                float a = k * Mathf.PI / 6 + age * (charging ? 4f : 1.35f);
                var edge = eye.right * Mathf.Cos(a) + eye.up * Mathf.Sin(a);
                var side = eye.right * Mathf.Sin(a) - eye.up * Mathf.Cos(a);
                var tip = p + edge * radius;
                float w = charging ? .012f : .0022f;
                Strand(tip, tip + side * radius * .25f + edge * w, w, light * focus, .12f);
                if (k%3==0) Dot(tip, w*3, light*focus);
            }
            if (charging)
            {
                Flare(p,beat == 2 ? .59f : .36f,light,focus);
                if (beat > 0) Warning(contact,1f,beat,focus);
            }
            Tint(new Vector4(charging ? focus : 0,0,0,0));
            Finish();
        }

        // The marker sits on the intended contact plane instead of riding the
        // moving shield. Gold signals the short forward-thrust window.
        private void Warning(Vector3 contact, float remaining, int beat, float strength)
        {
            bool counter = beat == 2 && remaining <= .35f;
            var light = (counter ? Honey : Ember) * strength;
            float radius = .058f + .115f*Mathf.Min(1,remaining);
            for (int i=0; i<30; i++)
            {
                float angle = i*Mathf.PI/15 + Time.time*1.8f;
                var n = _eye.right*Mathf.Cos(angle)+_eye.up*Mathf.Sin(angle);
                var t = _eye.up*Mathf.Cos(angle)-_eye.right*Mathf.Sin(angle);
                var edge = contact+n*radius;
                Strand(edge,edge+t*(radius*.17f),.0035f,light);
                if (i%5 == 0) Strand(edge,edge+n*.017f,.005f,light,.15f);
            }
            if (counter) Flare(contact,.13f,Honey,.76f);
        }

        public void Block(Transform eye,Vector3 contact,float age,bool missed)
        {
            Begin(eye);
            float power = 1 - Mathf.SmoothStep(0,1,age/.46f);
            var light = missed ? Ember : Honey;
            Scatter(contact,age,.39f,light,35);
            Flare(contact,.19f,light,power);
            Tint(new Vector4(missed ? power*.57f : 0, missed ? 0 : power*.49f,0,0));
            Finish();
        }

        public void Spell(Transform eye, Vector3 start, Vector3 center, Vector3 spell, float age, float impact,
            bool precise = false, int beat = 0, float remaining = 0)
        {
            Begin(eye);
            bool reflected = impact >= 0;
            float visible = Mathf.Clamp01((Vector3.Distance(spell,eye.position)-.38f)*2.5f);
            float landed = impact - (precise ? DefenseDuelController.PreciseReturn : DefenseDuelController.ReturnFlight);
            float power = visible*(1-Mathf.Clamp01(landed/.11f));
            var color = reflected ? Color.Lerp(Honey,Ember,Mathf.Clamp01(impact*3f)) : Ember;
            Trail(spell, reflected && impact < .26f, power);
            if (!reflected && beat > 0) Warning(center,remaining,beat,1);
            if (!reflected && beat == 2)
            {
                Flare(spell,.32f,Ember,power*.8f);
                for (int i=0; i<3; i++)
                {
                    float a = i*2.0944f + age*11f;
                    var arm = eye.right*Mathf.Sin(a)+eye.up*Mathf.Cos(a);
                    Arc(spell,spell+arm*.154f,.048f,age*15f,i,.019f,.86f,Ember);
                }
            }
            Flare(spell, Mathf.Min(.44f, Vector3.Distance(spell,eye.position)*.21f), color, power*1.4f);
            if (!reflected && age < .3f) Scatter(start,age,.36f,Ember,17);
            if (reflected)
            {
                if (precise)
                {
                    Scatter(center,impact,.68f,Color.Lerp(Honey,Color.white,.56f),22);
                    Flare(spell,.39f,Honey,.78f*power);
                }
                Scatter(center,impact,.43f,Honey,38);
                if (landed >= 0)
                {
                    Flare(start,.7f,Honey,power);
                    Scatter(start,landed,.65f,Honey,28);
                }
            }
            Tint(new Vector4(power*.74f, reflected ? Mathf.Clamp01(1-impact*2f) : 0, 0, 0));
            Finish();
        }

        private void Unfurl(Vector3 wand, Vector3 origin, Quaternion basis, float age)
        {
            float pulse = 1-Mathf.SmoothStep(0,1,(age-.28f)/.35f);
            float t = Mathf.SmoothStep(0,1,(age-.11f)/.35f);
            var upper = Vector3.Lerp(wand,origin,.44f)+basis*new Vector3(0,.81f,0);
            var lower = origin+basis*new Vector3(-.35f,1.32f,.09f);
            var blue = new Color(.17f,.52f,1f);
            Flare(wand,.34f,Silver,pulse);
            for (int k=0;k<2;k++)
            {
                var previous = wand;
                for (int j=1;j<=26;j++)
                {
                    float f = t*j/26f;
                    float bow = Mathf.Sin(f*Mathf.PI);
                    // The wand casts out over the aisle, clear of the actor.
                    float g = 1-f;
                    var pos = g*g*g*wand + 3*g*g*f*upper + 3*g*f*f*lower + f*f*f*origin;
                    pos += basis*new Vector3(.08f*k,.11f*k,.025f)*bow;
                    float power = pulse*f*(k==0 ? 1f : .45f);
                    Strand(previous,pos,.046f,blue*(power*.21f));
                    Strand(previous,pos,.008f,Silver*power);
                    previous = pos;
                }
                if (k==0) Flare(previous,.36f,blue,pulse);
            }
        }

        private void FingerInk(TalismanTrace trace, Transform guide)
        {
            float now = Time.time;
            float seal = trace.Seal;
            // Let the actual stroke cool into the persistent gilded calligraphy.
            // Lifting the hand breaks the line without removing previous marks.
            for (int i=0; i<trace.Count; ++i)
            {
                var mark = trace[i];
                float age = now-mark.time;
                if (age>1.4f) continue;
                float fresh = 1f-Mathf.SmoothStep(0,1,age/1.4f);
                float heat = fresh*(1-seal);
                Strand(mark.from,mark.to,.0065f,Honey*(.24f*heat));
                Strand(mark.from,mark.to,.0024f,new Color(1,.61f,.18f)*(.81f*heat));
                if (i%4 == 0 && age<.54f)
                {
                    Vector3 drift = guide.up*.043f + guide.right*((Hash(i)-.5f)*.052f);
                    Dot(mark.to+drift*age,.0019f,Honey*(heat*(1-age/.54f)));
                }
            }
            if (!trace.Touching && trace.Next!=TalismanTrace.Step.Finished)
                Flare(guide.TransformPoint(trace.Resume),guide.lossyScale.x*.065f,Honey,1.05f);
            if (trace.Touching)
            {
                Flare(trace.Tip,.042f,Honey,1.42f);
                Dot(trace.Tip,.009f,new Color(1,.81f,.41f),.10f);
            }
            if (seal>0)
            {
                float pulse = Mathf.Sin(seal*Mathf.PI);
                // A short blue-white return spark follows the three actual folds.
                var bolt = ThunderInk.Bolt;
                float scale = guide.lossyScale.x;
                for (int i=0; i<bolt.Length-1; ++i)
                {
                    var a = guide.TransformPoint(bolt[i]);
                    var b = guide.TransformPoint(bolt[i+1]);
                    Arc(a,b,.019f*scale,now*29,i+5,.011f*scale,pulse*.78f,Ion,.74f);
                }
                float part = (1-seal)*(bolt.Length-1);
                int leg = Mathf.Min((int)part,bolt.Length-2);
                var position = Vector2.Lerp(bolt[leg],bolt[leg+1],part-leg);
                Flare(guide.TransformPoint(position),.108f*scale,Silver,1.45f*pulse);
            }
        }

        private void Ripple(CounterWave wave)
        {
            float f = wave.Progress;
            Vector3 center = Vector3.Lerp(wave.Origin, wave.Target, f)
                - wave.Right * (.34f*Mathf.Sin(f*Mathf.PI));
            if (wave.Broken)
            {
                float elapsed = Time.time-wave.BrokenAt;
                Scatter(center,elapsed,.33f,wave.Cleared ? Honey : Silver,28);
                if (wave.Cleared) Scatter(center,elapsed,.48f,Silver,21);
                return;
            }
            float radius = Mathf.Lerp(.10f,.18f,f);
            float phase = Time.time * 3.6f;
            var previous = center;
            for (int i=0;i<=42;i++)
            {
                float a = i*Mathf.PI/21;
                var ray = wave.Right*Mathf.Cos(a)+_eye.up*Mathf.Sin(a);
                var point = center+ray*(radius+.009f*Mathf.Sin(a*6+phase));
                if (i>0)
                {
                    Strand(previous,point,.019f,Ion*.38f);
                    Strand(previous,point,.0036f,Silver*(.78f+.35f*Mathf.Cos(a*3+phase)));
                }
                if (i%6==0) Dot(point,.014f,Silver);
                previous = point;
            }
            Flare(center,.21f,Ion,.52f);
        }

        public void Thunder(Transform eye, Transform shield, Vector3 wand, Transform paper, float age,
            float charge, float strike, AirTalismanDrawer drawer, CounterWave wave, bool boosted)
        {
            Begin(eye);
            var origin = DefenseDuelController.WardContact(shield) + shield.forward*.003f;
            var basis = Quaternion.LookRotation(-shield.forward,shield.up);
            if (age<.63f) Unfurl(wand,origin,basis,age);
            if (wave.Visible) Ripple(wave);
            float open = Mathf.SmoothStep(0,1,(age-.42f)/.57f);
            float flash = strike<0 ? 0 : Mathf.Exp(-strike*4.2f)*(1-Mathf.SmoothStep(0,1,(strike-.34f)/.29f));
            float blue = open * (1-Mathf.Clamp01(strike*1.75f));
            float gathering = Mathf.SmoothStep(0,1,charge/DefenseDuelController.ChargeSeconds);
            float air = strike<0 ? gathering : 1-Mathf.SmoothStep(0,1,strike/.68f);
            // A negative x encodes the short, screen-aligned wand windup.
            float tip = Mathf.Clamp01(1-age/.25f);
            Tint(new Vector4(-tip,0,blue*.53f,flash*1.13f+air*.38f));
            if (drawer && drawer.ReadyPaper)
                PaperCorona(drawer.ReadyPaper,age,.79f,false);
            else if (drawer && drawer.TracePlane && drawer.HandTrace.Anchored)
                FingerInk(drawer.HandTrace,drawer.TracePlane);
            else if (drawer && drawer.TracePlane && drawer.Written>.01f)
                PaperCorona(drawer.TracePlane,age,drawer.Written,true);
            else if (drawer && drawer.TracePlane)
            {
                var guide = drawer.TracePlane;
                float glow = Mathf.SmoothStep(0,1,(age-.48f)/.32f)*(.98f+.21f*Mathf.Sin(age*5f));
                Flare(guide.TransformPoint(ThunderInk.Bolt[0]),guide.lossyScale.x*.068f,Honey,glow);
                if (drawer.HandTrace.Aiming) Flare(drawer.HandTrace.Tip,.027f,Honey,.84f);
            }
            if (paper && charge<0)
            {
                Trail(paper.position,true,1);
                PaperCorona(paper,age,1.16f,false);
                Dot(paper.position,.28f,Honey*.14f);
                if (boosted) Arc(paper.position,origin,.125f,age*24,47,.031f,1.2f,Honey);
            }
            if (charge>=0)
            {
                float fuse = Mathf.Clamp01(charge/DefenseDuelController.ChargeSeconds);
                Conduct(origin,basis,age,charge,strike);
                if (strike<.23f)
                {
                    float light = 1-Mathf.Clamp01(strike/.23f);
                    Dot(origin,.46f,Honey*((.075f+.12f*fuse)*light));
                    for (int i=1; i<=38; i++)
                    {
                        float t = Mathf.Repeat(fuse*1.35f+Hash(i),1);
                        float angle = i*2.4f+t*t*1.35f;
                        var d = basis*new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),.03f);
                        var p = origin+d*(.065f+.42f*(1-t));
                        var c = Honey*(t*light);
                        Strand(p,p+d*(.054f*t),.0038f,c,.05f);
                        Dot(p,.014f,c*.48f);
                    }
                }
                if (strike>=0 || charge > DefenseDuelController.ChargeSeconds-.39f)
                    Lightning(origin,basis,strike>=0 ? strike : charge-DefenseDuelController.ChargeSeconds);
                if (strike>=0)
                {
                    if (boosted && strike<.38f)
                    {
                        for (int i=-1; i<=1; i+=2)
                        {
                            Vector3 crown = origin + basis*new Vector3(i*.85f,2.4f,.17f);
                            Arc(crown,origin,.29f,age*25,19+i,.089f,1.45f*flash,Honey,1f);
                        }
                        Scatter(origin,strike,1.37f,Honey,42);
                    }
                    Flare(origin,.91f,Violet,flash*1.84f);
                    Flare(origin,.43f,Silver,flash*1.28f);
                    Scatter(origin,strike,.94f,Silver,56);
                    Scatter(origin,strike,.67f,Honey,21);
                }
            }
            Finish();
        }
    }
}
