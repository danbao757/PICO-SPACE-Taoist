using UnityEngine;

namespace TaoistMagicAcademy.Level2
{
    internal sealed partial class DuelFire
    {
        private static readonly Color Jade = new(.045f, .72f, .92f);
        private static readonly Color Gilt = new(1f, .75f, .25f);

        // Zero UV selects the centre of the existing glow brush. A colour gradient
        // along each face preserves the centre ridge in both eyes without a new pass.
        private void BladeFacet(Vector3 a, Vector3 b, Vector3 c, Color edge, Color spine)
        {
            int n = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c);
            _uv.Add(Vector3.zero); _uv.Add(Vector3.zero); _uv.Add(Vector3.zero);
            _c.Add(edge); _c.Add(spine); _c.Add(edge);
            _idx.Add(n); _idx.Add(n + 1); _idx.Add(n + 2);
        }

        internal void RiftBlade(Vector3 from, Vector3 p, Vector3 to, float progress,
            float hitAge, int index, float t)
        {
            float fan = (index - 2) * .34f;
            float distance = (p - _eye.position).magnitude;
            var view = (p - _eye.position).normalized;
            var side = Vector3.Cross(Vector3.up, view);
            if (side.sqrMagnitude < .01f) side = _eye.right;
            side.Normalize();
            var up = Vector3.Cross(view, side);
            var spread = up * Mathf.Cos(fan) + side * Mathf.Sin(fan);
            float scale = Mathf.Clamp(distance * .21f, .08f, 1.36f);
            if (hitAge >= 0)
            {
                float fade = Mathf.Clamp01(1 - hitAge/.59f);
                if (fade <= 0) return;
                float flash = Mathf.Exp(-13 * hitAge);
                var cut = (spread + .42f * side).normalized * (scale * (.56f + hitAge));
                Strand(p - cut, p + cut, .047f * scale, Gilt * flash, .04f);
                Flare(p, scale, index == 2 ? Gilt : Jade, flash);
                // Different seeds keep all five showers distinct at a common target.
                for (int i = 0; i < 11; ++i)
                {
                    int seed = index * 13 + i;
                    float a = seed * 2.4f;
                    var d = side * Mathf.Cos(a) + up * Mathf.Sin(a) - view * Hash(seed+61);
                    var q = p + d * (scale * (.38f + Hash(seed+1)) * (1 - fade*fade))
                             - Vector3.up * (scale * hitAge * hitAge);
                    var light = (i % 3 == 0 ? Jade : Gilt) * (fade * fade);
                    BladeFacet(q, q + side * (.012f * scale), q - d * (.21f * scale * fade),
                        light * .34f, light);
                    Strand(q, q - d * (.18f * scale * fade), .024f * scale, light, .05f);
                }
                return;
            }

            // The sword starts upright, then pitches into the flight path. Its tip
            // always coincides with the projectile tested by combat.
            float flight = Mathf.Clamp01(progress);
            var aim = (to - from).normalized;
            var axis = Vector3.Lerp(spread, aim + spread * .32f,
                Mathf.SmoothStep(0, 1, flight / .53f)).normalized;
            var width = Vector3.Cross(axis, view);
            if (width.sqrMagnitude < .001f) width = side;
            width.Normalize();
            var ridge = Vector3.Cross(width, axis);
            float len = Mathf.Min(distance * .36f, .37f + .61f * Mathf.Sqrt(flight));
            var guard = p - axis * len;
            var pommel = guard - axis * (.23f * len);
            var spine = guard + axis * (.23f * len);
            var bevel = guard + axis * (.75f * len);
            float shimmer = .88f + .12f * Mathf.Sin(t * 12 + index);
            for (int j = -1; j <= 1; j += 2)
            {
                var edge = spine + width * (j * .056f * len);
                var keel = spine + ridge * (j * .027f * len);
                var tint = j < 0 ? Jade : Silver;
                BladeFacet(guard, keel, edge, tint * .2f, Gilt * .72f);
                BladeFacet(edge, keel, p, tint * .34f, tint * .89f);
                Strand(edge, p, len * .012f, Jade * shimmer, .08f);
                var wing = guard + width * (j * .17f * len) + axis * (.085f * len);
                var notch = guard + axis * (.09f * len);
                BladeFacet(wing, guard, notch, Sun * .36f, Gilt);
                Strand(guard, wing, .035f * len, Gilt, .12f);
                Strand(wing, notch, .012f * len, Sun, .24f);
            }
            Strand(guard, p, len * .11f, Jade * .18f, .1f);
            Strand(guard, bevel, len * .013f, Gilt * shimmer, .1f);
            Strand(guard, pommel, len * .026f, Sun, .65f);
            Dot(pommel, len * .047f, Gilt);
            Dot(guard, len * .065f, Silver);
            Flare(p, len * .31f, Jade, .69f);

            // Twin curved streamers begin at the moving hilt. Clamp the tail to
            // the launch point, never stretching it backwards through the player.
            if (flight < .04f)
            {
                // A strand of luminous beads climbs the sword before release.
                for (int i = 0; i < 7; ++i)
                {
                    float f = Mathf.Repeat(.87f*t + i/7f + index*.19f, 1);
                    float a = 8*f + 5*t + fan;
                    var orbit = width * Mathf.Cos(a) + ridge * Mathf.Sin(a);
                    var q = guard + (orbit * .125f + axis * f) * len;
                    Dot(q, len * .021f, Gilt * Mathf.Sin(f * Mathf.PI));
                }
                return;
            }
            var end = Vector3.Lerp(pommel, from, Mathf.Min(1, .53f / flight));
            var prior = pommel;
            for (int i = 1; i <= 6; ++i)
            {
                float f = i / 6f;
                float twist = 8*f + 11*t + index;
                var offset = width * Mathf.Sin(twist) + ridge * Mathf.Cos(twist);
                var next = Vector3.Lerp(pommel, end, f) + offset * (len * .28f * f * (1-f));
                float k = 1.12f - f;
                Strand(prior, next, .083f * len * k, Jade * (.43f*k), .84f);
                Strand(prior, next, .019f * len * k, Gilt * (.8f*k), .76f);
                prior = next;
            }
        }

        internal void RiftThunder(Vector3 from, Vector3 p, Vector3 to, float progress,
            float hitAge, float t)
        {
            var direction = (to - from).normalized;
            var side = Vector3.Cross(Vector3.up, direction);
            if (side.sqrMagnitude < .01f) side = _eye.right;
            side.Normalize();
            var up = Vector3.Cross(direction, side);
            float travel = Mathf.Clamp01(progress);
            float energy = hitAge < 0 ? 1 : Mathf.Clamp01(1 - hitAge/.21f);
            float distance = (p - _eye.position).magnitude;
            float size = Mathf.Min(2.26f, distance * .33f);
            if (energy > 0)
            {
                float palm = Mathf.Min(.22f, .27f * (from - _eye.position).magnitude);
                Flare(from, palm, Ion, energy);
                Flare(p, .51f * size, Silver, .98f * energy);
                // Reuse the duel's subdivision buffers. Forks leave actual bends
                // in the main channel and end on a helix around the line of fire.
                float length = (p - from).magnitude;
                float width = Mathf.Min(.36f, .061f * length);
                if (width > .004f)
                {
                    _channel[0] = from;
                    _channel[32] = p;
                    Fray(_channel, 0, 32, width, t * 17, 76);
                    Ribbon(_channel, 32, .068f, 1.06f * energy, Ion, 1.38f);
                    for (int i = 0; i < 5; ++i)
                    {
                        float a = t * 5 + i * 2.4f;
                        var spoke = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                        int root = i * 5 + 4;
                        _split[0] = _channel[root];
                        _split[8] = _channel[root + 7] + spoke * (width * (1.16f + Hash(9+i)));
                        Fray(_split, 0, 8, width * .5f, t * 21, i + 28);
                        Ribbon(_split, 8, .043f, .72f * energy, Plasma, .13f);
                    }
                }
                if (hitAge < 0)
                {
                    for (int i = 0; i < 3; ++i)
                    {
                        float a = i * 2.0944f + t * 9;
                        var outer = p + (side*Mathf.Cos(a) + up*Mathf.Sin(a)) * (.28f*size);
                        Arc(p, outer, size*.059f, t*18, i+92, size*.023f, .82f, Ion);
                    }
                    Dot(p, size*.52f, Plasma*(.13f+.14f*travel));
                    return;
                }
            }

            float flash = Mathf.Exp(-10*hitAge);
            Flare(p, size*1.55f, Plasma, flash);
            Scatter(p, hitAge, size*1.16f, Silver, 33);
            if (hitAge < .23f)
            {
                for (int i = 0; i < 5; ++i)
                {
                    float a = i * 1.25664f;
                    var distal = p + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * size * (.52f+hitAge);
                    Arc(p, distal, size*.12f, t*15, 44+i, .05f*size, flash*1.28f, Ion);
                }
            }
            // Two expanding, oppositely inclined wavefronts with genuine depth.
            for (int j = 0; j < 2; ++j)
            {
                float f = (hitAge - j*.068f)/.64f;
                if (f <= 0 || f >= 1) continue;
                var axis = up * .87f + direction * (j == 0 ? .49f : -.49f);
                float radius = size * (1 - (1-f)*(1-f)) * (1.1f-.27f*j);
                float fade = (1-f)*(1-f);
                var prior = p + side*radius;
                for (int i = 1; i <= 32; ++i)
                {
                    float a = i * Mathf.PI / 16;
                    var q = p + (side * Mathf.Cos(a) + axis * Mathf.Sin(a)) * radius;
                    Strand(prior, q, size*.045f, (j == 0 ? Ion : Plasma)*(.37f*fade));
                    Strand(prior, q, size*.009f, Silver*fade);
                    prior = q;
                }
            }
        }
    }
}
