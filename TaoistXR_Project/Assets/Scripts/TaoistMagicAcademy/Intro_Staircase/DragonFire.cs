using UnityEngine;

namespace TaoistMagicAcademy.Level2
{
    // One dynamic mesh for the opening's light, arcs, debris and reticles.
    internal sealed partial class DuelFire
    {
        private static readonly Color Cobalt = new(.075f, .32f, 1f);
        private static readonly Color Amethyst = new(.43f, .085f, 1f);
        private static readonly Color Sun = new(1f, .56f, .11f);

        internal void RiftStart(Transform eye, float t, Vector3 heart, Vector3 head, Vector3 orb, float approach,
            Vector3 ward, float shield, float blockAge, float hurtAge, float dodge, bool exposed, bool defeated)
        {
            Begin(eye);
            Ash(t);
            if (t >= 4.28f && t < 6.69f)
                Breath(t,eye.position + new Vector3(0,.61f,6.8f),ward,shield);

            if (blockAge < .65f)
            {
                Shock(ward,1.28f,blockAge,Cobalt);
                Scatter(ward,blockAge,1.27f,Silver,65);
                Flare(ward,1.05f,Silver,Mathf.Exp(-10*blockAge));
                // The outer ice splinters peel off tangentially at contact.
                for (int i = 1; i <= 28; ++i)
                {
                    float angle = 2.4f * i + blockAge * (.4f + Hash(i));
                    Vector3 n = Radial(angle);
                    Vector3 side = Radial(angle + 1.57f);
                    float f = Mathf.Clamp01(blockAge * (1.65f + .73f*Hash(i+29)));
                    Vector3 chip = ward + n * (.50f + f*(.31f + .57f*Hash(i+37)))
                                   + Vector3.forward * (f * Hash(i+45) * .38f);
                    Color c = (i%3 == 0 ? Sun : Silver) * (1-f);
                    BladeFacet(chip,chip + n * .016f,chip - side * (.055f+.04f*Hash(i+8)),c*.28f,c);
                    Strand(chip,chip-side*.15f,.005f,c,.02f);
                }
            }
            if (hurtAge < .55f)
            {
                Scatter(ward,hurtAge,1.68f,Ember,88);
                float pulse = Mathf.Exp(-hurtAge*7);
                for (int j=0;j<12;j++)
                {
                    var edge = eye.position + eye.rotation * (Vector3.forward + Radial(j*.5236f)*1.16f);
                    Dot(edge,.73f,Ember*(pulse*.47f));
                }
            }
            if (orb != Vector3.zero)
            {
                float glow = Mathf.Clamp01(approach*9);
                Dot(orb,.66f,Amethyst*(.22f*glow));
                for (int i=0;i<3;i++)
                {
                    var end = orb + Radial(t*1.6f+i*2.1f)*.23f;
                    Arc(head,end,.16f,6*t,i+32,.035f,.36f*glow,Amethyst);
                }
                for (int k=0;k<8;k++)
                {
                    var dir = Radial(k * .7854f - t);
                    Strand(orb + dir*.405f,orb + dir*.33f,.014f,Silver*glow,.04f);
                }
            }
            if (dodge >= 0 && dodge < .8f)
            {
                for (int k=1;k<=27;k++)
                {
                    Vector3 p = Vector3.Lerp(head,heart,Hash(k)) + Radial(k*2.4f)*(.37f+Hash(k+2));
                    var trail = Vector3.left * ((head.x-eye.position.x)*.68f);
                    Strand(p,p+trail,.015f,Amethyst*(.75f*(1-dodge/.8f)),.02f);
                }
            }
            if (exposed && !defeated)
            {
                float pulse = .64f + .31f*Mathf.Sin(t*8);
                for (int k=0;k<12;k++)
                {
                    var d = Radial(k*Mathf.PI/6+t*.63f);
                    var p = heart+d*(.72f+.14f*pulse);
                    Strand(p,p-d*.17f,.052f,Sun,.05f);
                }
                Flare(heart,1.42f,Sun,pulse);
            }
        }

        // Anchor the fatal hit to the moving sternum until the filmed explosion.
        // The seal draws inward as the dragon lunges, then ruptures outwards.
        internal void RiftBreak(Vector3 heart, Vector3 hit, float t, float age)
        {
            float burst = t - 16.12f;
            if (burst >= .68f) return;
            var center = Vector3.Lerp(hit, heart, Mathf.SmoothStep(0, 1, age / .28f));
            if (burst < 0)
            {
                float build = Mathf.SmoothStep(0, 1, (t - 15.5f) / .62f);
                float scale = Mathf.SmoothStep(.12f, 1f, age / .25f) * (1 - .86f * build);
                float phase = age * 1.9f + 2.5f * build;
                Flare(center, 1.2f + 2.1f * build, Sun, .68f + .66f * build);
                for (int i = 0; i < 6; ++i)
                {
                    float a = phase + i * Mathf.PI / 3;
                    var p = center + Radial(a) * (scale * 1.36f);
                    var q = center + Radial(a + Mathf.PI * 2 / 3) * (scale * 1.36f);
                    Strand(p, q, .042f, Sun * .35f);
                    Strand(p, q, .009f, Silver);
                    Arc(p, center, .17f * scale, t * 14, 52 + i, .033f, .64f, Sun, .4f);
                    Flare(p, .27f, Silver, .91f);
                }
            }
            else
            {
                Shock(center, 5.6f, burst, Sun);
                Scatter(center, burst, 4.7f, Honey, 98);
                Flare(center, 4.4f, Silver, Mathf.Exp(-burst * 9));
            }
        }

        internal void AimRay(Vector3 tip,Vector3 direction, float t, bool charged)
        {
            Flare(tip,.078f,Sun,.78f);
            if (charged)
            {
                // Lightning is stored in the casting hand until a palm strike.
                for (int i = 0; i < 3; ++i)
                {
                    float a = i * 2.0944f + t * 3.8f;
                    var bead = tip + direction * .035f + Radial(a) * .038f;
                    Arc(tip,bead,.009f,t*17,29+i,.0045f,.64f,Jade);
                    Flare(bead,.025f,Silver,.65f);
                }
            }
            var p = tip + direction * 5.7f;
            Dot(p,.047f,Color.white*.96f);
            for (int k=0;k<4;k++)
            {
                var n = Radial(k*Mathf.PI*.5f+.7854f);
                Strand(p+n*.103f,p+n*.065f,.014f,Sun*.91f);
            }
        }

        internal void RiftBolt(Vector3 from, Vector3 p, float fraction, float hitAge, int kind, bool perfect, float t)
        {
            bool strong = kind != 0;
            var color = kind == 2 ? Jade : perfect ? Silver : Sun;
            if (hitAge < 0)
            {
                var tail = Vector3.Lerp(from,p,Mathf.Clamp01(1 - (strong ? .75f : .40f)/Mathf.Max(.05f,fraction)));
                Strand(tail,p,strong ? .062f : .028f,color*(strong ? .73f : .55f),.45f);
                Strand(tail,p,strong ? .016f : .008f,Color.white*.84f,.75f);
                Flare(p,(strong ? .95f : .35f)*(.43f+fraction),color,1);
                // Gold and vermilion threads wind around the bolt. Reflected
                // projectiles reverse the twist and take on the guard's colour.
                if (fraction > .045f && (kind == 0 || kind == 2))
                {
                    Vector3 axis = (p - tail).normalized;
                    Vector3 side = Vector3.Cross(axis,_eye.up).normalized;
                    Vector3 up = Vector3.Cross(side,axis);
                    float width = strong ? .19f : .061f;
                    for (int k=0; k<2; k++)
                    {
                        var prev = tail;
                        var tint = (k == 0 ? color : strong ? Silver : Ember);
                        for (int j=1; j<=12; j++)
                        {
                            float u = j / 12f;
                            float a = (strong ? -t : t)*17 + k*Mathf.PI + u*8f;
                            var offset = (side*Mathf.Cos(a) + up*Mathf.Sin(a)) * (width * Mathf.Sin(u*Mathf.PI));
                            var next = Vector3.Lerp(tail,p,u) + offset;
                            Strand(prev,next,width*.105f,tint * (.14f+.52f*u));
                            if (j % 4 == 1) Dot(next,width*.34f,tint*.65f);
                            prev = next;
                        }
                    }
                }
                if (strong)
                {
                    for (int k=0;k<4;k++)
                        Arc(from,p,.18f,18*t,k+12,.035f,.62f,color,1);
                }
                return;
            }
            float size = strong ? 2.18f : perfect ? 1.52f : .79f;
            float pulse = Mathf.Exp(-hitAge*10);
            Flare(p,size,color,pulse);
            Scatter(p,hitAge,size,color,strong ? 60 : 24);
            if (strong || perfect)
            {
                Shock(p,size,hitAge,color);
                if (strong && hitAge < .21f)
                    Arc(from,p,.21f,t*8,7,.054f,pulse,color,1);
            }
        }

        internal void RiftEnd() => Finish();

        private static Vector3 Radial(float angle) => new(Mathf.Cos(angle), Mathf.Sin(angle), 0);

        private void Ash(float t)
        {
            for (int i = 1; i <= 82; i++)
            {
                float life = Mathf.Repeat(Hash(i + 60) + t * (.11f + .18f * Hash(i)), 1);
                float z = 1.35f + 4.8f * Hash(i + 34);
                float x = (Hash(i + 10) - .5f) * 2.65f + .05f * Mathf.Sin(t * 2 + i);
                var p = _eye.position + new Vector3(x, life * 1.75f - .82f, 1) * z;
                float light = Mathf.Sin(life * Mathf.PI) * (.47f + .35f * Mathf.Sin(i + t * 3));
                float r = z * (.0011f + .0025f * Hash(i + 93));
                var tint = Color.Lerp(Ember, Honey, Hash(i + 21)) * light;
                Dot(p, r * 3.8f, tint * .12f);
                Strand(p, p + new Vector3(.6f * Mathf.Sin(i + t), 1, 0) * (r * 2), r, tint);
            }
        }

        private void Shock(Vector3 p, float size, float age, Color tint)
        {
            if (age < 0 || age > .68f) return;
            float fade = 1 - age / .68f;
            float r = size * (1 - fade * fade);
            var prev = p + Vector3.right * r;
            for (int i = 1; i <= 64; i++)
            {
                var next = p + Radial(i * Mathf.PI / 32) * r;
                Strand(prev, next, size * .026f * fade, tint * (.21f * fade));
                Strand(prev, next, size * .004f, tint * fade);
                prev = next;
            }
        }

        private void Breath(float t, Vector3 mouth, Vector3 ward, float strength)
        {
            float hit = t - 6.08f;
            float charge = Mathf.SmoothStep(0, 1, (t - 4.28f) / .95f);
            var point = ward + Vector3.forward * .26f;
            if (hit < .28f)
            {
                float travel = Mathf.Clamp01((t - 5.12f) / .96f);
                float energy = charge * Mathf.InverseLerp(.28f, 0, hit);
                var bolt = Vector3.Lerp(mouth, point, travel) +
                    new Vector3(-.78f, .65f, 0f) * Mathf.Sin(travel * Mathf.PI);
                float radius = Mathf.Lerp(.46f, .235f, travel);
                Flare(bolt, radius * 4.6f, Ember, energy * 1.55f);
                // The leading edge reaches the shield at the same time as Clash.
                for (int i = 1; i <= 48; i++)
                {
                    float a = i * 2.4f + t * (2f + Hash(i) * 5f);
                    float seed = Hash(i + 18);
                    var offset = Radial(a) * (radius * (.24f + .8f * seed));
                    var p = bolt + offset;
                    float brightness = energy * (.32f + .33f * Mathf.Sin(t * 15 + i));
                    Dot(p, radius * (.54f - seed * .33f), Color.Lerp(Honey, Ember, seed) * brightness);
                    Strand(p, p + offset * .45f + Vector3.forward * (radius * seed * 2.4f),
                        radius * .064f, Ember * brightness, .1f);
                }
                for (int i = 0; i < 8; ++i)
                {
                    var start = mouth + Radial(i * 2.4f + t) * (.34f + .17f * Mathf.Sin(t * 7 + i));
                    float f = .45f + .38f * Mathf.Sin(i + t * 17);
                    Arc(start, bolt, .13f, t * 17, 31+i, .041f * f, energy * f, Ember, .65f);
                }
                if (travel > 0)
                {
                    Strand(mouth, bolt, .34f, Ember * (energy * .24f), .32f);
                    Strand(mouth, bolt, .083f, Honey * (energy * .83f), .25f);
                }
            }
            if (strength > 0)
            {
                // Seven small moving filaments accent the curved shield's rim.
                for (int k = 0; k < 7; k++)
                {
                    float a = 2 * Mathf.PI * k / 7 + t * .77f;
                    var edge = ward + Radial(a) * (.704f * strength);
                    var end = ward + Radial(a + .51f) * (.704f * strength);
                    Arc(edge, end, .035f, t * 7f, 73 + k, .008f, .29f * strength, Cobalt);
                }
            }
        }
    }
}
