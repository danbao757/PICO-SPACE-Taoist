using UnityEngine;

namespace TaoistMagicAcademy.Level2
{
    // The discharge is a network of soft-ended ribbons in the same world-space
    // mesh as the flight trail. No per-frame meshes, particles or scene lights.
    internal sealed partial class DuelFire
    {
        private readonly Vector3[] _channel = new Vector3[65];
        private readonly Vector3[] _spark = new Vector3[33];
        private readonly Vector3[] _split = new Vector3[17];
        private static readonly Color Plasma = new(.37f,.145f,1f);
        private static readonly Color Ion = new(.21f,.34f,1f);

        private void Ribbon(Vector3[] points, int n, float width, float energy, Color tint, float tip = .2f)
        {
            if (energy < .015f || n < 1) return;
            // Each bent segment has its own longitudinal coordinate. Blending
            // the caps in the shader avoids folded triangles at sharp bends.
            for (int i=0;i<n;i++)
            {
                float f = (i+.5f)/n;
                var start = points[i];
                var end = points[i+1];
                float k = Mathf.Lerp(1,tip,f*f);
                float radius = width*k;
                var normal = (_eye.position-start).normalized;
                var tangent = Vector3.ProjectOnPlane(end-start,normal);
                float length = tangent.magnitude;
                if (length < .0001f) continue;
                tangent /= length;
                var edge = Vector3.Cross(tangent,normal)*radius;
                float span = length/radius;
                var pad = tangent*(radius*.78f);
                tint.a = energy*Mathf.Sqrt(k);
                int j = _v.Count;
                _v.Add(start-pad-edge); _v.Add(start-pad+edge);
                _v.Add(end+pad+edge); _v.Add(end+pad-edge);
                _uv.Add(new Vector3(-1,-.78f,span)); _uv.Add(new Vector3(1,-.78f,span));
                _uv.Add(new Vector3(1,span+.78f,span)); _uv.Add(new Vector3(-1,span+.78f,span));
                _c.Add(tint); _c.Add(tint); _c.Add(tint); _c.Add(tint);
                _idx.Add(j); _idx.Add(j+1); _idx.Add(j+2);
                _idx.Add(j); _idx.Add(j+2); _idx.Add(j+3);
            }
        }

        // Keep both attachment points locked while the air between them
        // flickers. Coarse bends hold their shape, fine channels move faster.
        private static void Fray(Vector3[] path, int first, int count, float noise, float phase, int seed)
        {
            Vector3 dir = (path[first+count]-path[first]).normalized;
            Vector3 normal = Vector3.Cross(dir,Vector3.up);
            if (normal.sqrMagnitude < .01f) normal = Vector3.forward;
            normal.Normalize();
            Vector3 across = Vector3.Cross(dir,normal);
            for (int step=count/2; step>0; step/=2)
            {
                for (int j=first+step;j<first+count;j+=2*step)
                {
                    float offset = seed*1.315f+j*67.248f;
                    float x = Mathf.Sin(offset+phase);
                    float y = Mathf.Cos(offset*5.73f+phase*1.17f);
                    path[j] = (path[j-step]+path[j+step])*.5f + (normal*x+across*y)*noise;
                }
                noise *= .60f;
                phase *= 1.27f;
            }
        }

        private void Arc(Vector3 a, Vector3 b, float amplitude, float phase, int seed,
            float radius, float power, Color color, float tip=.2f)
        {
            _spark[0] = a; _spark[16] = b;
            Fray(_spark,0,16,amplitude,phase,seed);
            Ribbon(_spark,16,radius,power,color,tip);
        }

        private void PaperCorona(Transform paper, float age, float strength, bool guide)
        {
            // Current runs around the outer margins, leaving the ink readable.
            float size = guide ? .195f*(paper.lossyScale.x/1.19f) : .14f*paper.lossyScale.y;
            var center = paper.position-paper.forward*(guide ? .012f : .007f);
            var x = paper.right*size;
            var y = paper.up*size;
            for (int j=0;j<2;j++)
            {
                float side = j==0 ? -1 : 1;
                float phase = age*11+j*3;
                float u = Mathf.Sin(age*5+j*3.5f);
                var a = center+x*(.475f*side)+y*(.25f+.67f*u);
                var b = center+x*((.67f+.14f*Mathf.Sin(phase))*side)+y*(-.30f+.55f*u);
                var c = center+x*(.45f*side)+y*(-.59f+.37f*u);
                float pulse = strength*(.64f+.27f*Mathf.Cos(phase*.83f));
                Arc(a,b,size*.136f,phase,31+j,size*.075f,pulse,Ion,.62f);
                Arc(b,c,size*.11f,phase,37+j,size*.052f,pulse,Plasma,.3f);
                Dot(a,size*.15f,Ion*(pulse*.43f));
                Dot(a,size*.037f,Silver*pulse);
            }
        }

        private void Conduct(Vector3 origin, Quaternion basis, float age, float charge, float strike)
        {
            float pulse = Mathf.SmoothStep(0,1,charge/.31f)*(1-Mathf.SmoothStep(0,1,strike/.61f));
            for (int j=0;j<7;j++)
            {
                float phase = age*9.6f+j*35f;
                float wave = .5f+.5f*Mathf.Cos(phase*.77f);
                float angle = j*2.39996f+.58f*age+.27f*wave;
                float a = Mathf.Sin(angle), b = Mathf.Cos(angle);
                Vector3 axis = basis*new Vector3(a,b,0);
                float travel = Mathf.SmoothStep(.04f,1f,(charge-.051f*(j%4))/.31f);
                if (travel < .12f) continue;
                float extent = .70f + wave*.25f + .49f*Mathf.Max(0,strike);
                var edge = origin + basis*new Vector3(.74f*a,.885f*b,.18f)*extent*travel;
                var p = origin + axis*.09f;
                float intensity = pulse*(.24f+.72f*wave);
                Arc(p,edge,.13f*travel,phase,45+j,.042f,intensity,j%2==0 ? Plasma : Ion,.29f);
                var spur = _spark[8];
                var q = edge+basis*new Vector3(b,-a,0)*(.24f*travel);
                Arc(spur,q,.068f,phase,37+j,.019f,intensity*.79f,Ion,.12f);
                Dot(edge,.074f,Ion*intensity*.64f);
            }
        }

        private void Lightning(Vector3 origin, Quaternion basis, float t)
        {
            // First the leader descends from the dark vault, then current
            // travels back up it. The terminal never wanders off the seal.
            float travel = Mathf.SmoothStep(0,1,(t+.39f)/.39f);
            int end = Mathf.FloorToInt(travel*64);
            if (end<1 || t>.59f) return;
            float decay = 1-Mathf.SmoothStep(0,1,(t-.18f)/.41f);
            float returnStroke = Mathf.Exp(-Mathf.Pow((t-.168f)*12f,2));
            float power = t<0 ? .32f+.36f*travel : (.96f+.29f*returnStroke)*decay;
            float phase = t*9;
            Vector3 Local(float x,float y,float z) => origin+basis*new Vector3(x,y,z);
            _channel[0]  = Local(.44f,2.76f,.08f);
            _channel[8]  = Local(.73f,2.16f,.14f);
            _channel[16] = Local(.43f,1.79f,.02f);
            _channel[24] = Local(.65f,1.43f,-.05f);
            _channel[32] = Local(.16f,1.23f,.04f);
            _channel[40] = Local(.32f,.93f,.075f);
            _channel[48] = Local(-.09f,.66f,-.04f);
            _channel[56] = Local(.15f,.36f,.02f);
            _channel[64] = origin;
            for (int k=0;k<64;k+=8)
                Fray(_channel,k,8,.085f,phase*.53f,k+1);

            // Alternate shorter forked branches with longer side discharges
            // aimed at the rafters. Keep the actor's face outside the fan.
            for (int j=0; j<9; j++)
            {
                int attach = 10+j*5;
                if (attach>=end) break;
                float side = j%2==0 ? -1 : 1;
                float length = j%3==0 ? .85f : .5f;
                var spread = new Vector3(side*length*(side>0 ? .62f : 1.35f),-.14f-.52f*Hash(249+j),.04f);
                _spark[0]=_channel[attach];
                _spark[32]=_spark[0]+basis*spread;
                Fray(_spark,0,32,.174f,phase*.76f,j+9);
                float strength = power*(.69f+.20f*Mathf.Sin(t*19f+j));
                int head = Mathf.Min(32, (end-attach)*4);
                Ribbon(_spark,head,.048f,strength,Plasma,.08f);
                for (int b=9;b<head;b+=11)
                {
                    _split[0]=_spark[b];
                    _split[16]=_split[0]+basis*new Vector3(side*.21f,-.36f,.04f);
                    Fray(_split,0,16,.066f,phase,b+j);
                    Ribbon(_split,16,.021f,strength*.86f,Ion,.05f);
                }
            }
            float width = t<0 ? .053f : .15f*(.68f+.32f*decay);
            Ribbon(_channel,end,width,power,Plasma,.92f);
            if (t<0)
            {
                Flare(_channel[end],.32f,Ion,.86f);
                // An upward streamer from the charged paper meets the leader.
                float rise = Mathf.SmoothStep(0,1,(t+.25f)/.25f);
                if (rise>.04f)
                    Arc(origin,Local(.15f*rise,.42f*rise,-.04f),.083f*rise,phase,34,.067f,rise,Ion);
            }
            if (t>=0 && t<.45f)
            {
                // A second filament peels away, rejoins the main path, and
                // lights the same point on the glass.
                _spark[0]=_channel[21];
                _spark[16]=Local(-.21f,1.05f,-.01f);
                _spark[32]=origin;
                Fray(_spark,0,16,.22f,phase,7);
                Fray(_spark,16,16,.17f,phase,8);
                Ribbon(_spark,32,.066f,(.28f+.61f*returnStroke)*decay,Ion,.64f);
            }
        }
    }
}
