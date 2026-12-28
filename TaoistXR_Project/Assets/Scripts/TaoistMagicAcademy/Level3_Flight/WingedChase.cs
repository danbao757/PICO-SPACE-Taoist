using TaoistMagicAcademy.Core;
using UnityEngine;

namespace TaoistMagicAcademy.Level3
{
    // A physical close-up. Use the position at the cut as the reference for the
    // whole flight, so leaning towards the ball actually reduces the distance.
    public sealed class WingedChase
    {
        private Vector3 origin, first, last, dodge;
        private bool rightReady, leftReady, boosted;
        private float age, phase, dodgeAge, bank;
        public int Misses { get; private set; }
        public Vector3 Position { get; private set; }
        public Quaternion Rotation { get; private set; }
        public float Scale { get; private set; }
        public float WingSweep { get; private set; }
        public float WingBeat { get; private set; }
        public float Flurry => Mathf.Clamp01(1f-dodgeAge/.50f);

        public void Start(Vector3 eye, Vector3 filmed, bool surge)
        {
            origin = eye;
            first = filmed;
            boosted = surge;
            last = Position = eye + first;
            Misses = 0;
            rightReady = leftReady = false;
            age = phase = bank = 0;
            dodge = Vector3.zero;
            dodgeAge = 2;
        }

        public void Move(Vector3 eye, float dt)
        {
            // A decoder stall must not teleport the prize through the player's hand.
            dt = Mathf.Clamp(dt, 0, .075f);
            age += dt;
            dodgeAge += dt;
            float help = Mathf.Clamp01(Mathf.Max(Misses * .32f, (age-4f)/6f));
            phase += dt * Mathf.Lerp(boosted ? .87f : 1f, .38f, help);
            // Drift left, cut back right, hang for a catch, then circle closer.
            var left = new Vector3(-.148f, .048f, .49f);
            var right = new Vector3(.162f, -.045f, .447f);
            Vector3 p = Vector3.Lerp(first, left, Mathf.SmoothStep(0,1,(phase-.08f)/.65f));
            p = Vector3.Lerp(p,right,Mathf.SmoothStep(0,1,(phase-.79f)/.74f));
            float loop = Mathf.Max(0, phase - 2.06f);
            if (loop > 0)
            {
                float angle = loop * 2.32f;
                p = new Vector3(.012f+.15f*Mathf.Cos(angle), -.045f+.058f*Mathf.Sin(angle*2),
                    .447f+.031f*Mathf.Sin(angle));
            }
            p = Vector3.Lerp(p, new Vector3(.024f, -.095f, .392f), help*.74f);
            p += dodge * (Mathf.SmoothStep(0,1,dodgeAge/.21f) * (1-Mathf.SmoothStep(0,1,(dodgeAge-.21f)/.45f)));
            // Soft bounds if the rider has shifted stance since the cut.
            Vector3 relative = origin + p - eye;
            Vector3 reachable = new Vector3(Mathf.Clamp(relative.x,-.255f,.255f),
                Mathf.Clamp(relative.y,-.22f,.15f), Mathf.Clamp(relative.z,.335f,.575f));
            origin += reachable - relative;
            Position = eye + reachable;
            float speedX = dt > 0 ? (Position.x-last.x)/dt : 0;
            bank = Mathf.Lerp(bank,Mathf.Clamp(speedX*30,-19,19),1-Mathf.Exp(-14*dt));
            // E19 ends with the left tip slightly higher than the right. Start
            // the stroke on the cut, independent of time spent in earlier scenes.
            float flutter = Mathf.SmoothStep(0, 1, (age - .045f) / .195f);
            float stroke = 18f * Mathf.Sin(46f * (age - .045f));
            WingSweep = Mathf.Lerp(-8.2f, stroke, flutter);
            WingBeat = Mathf.Lerp(-4.35f, -.44f * stroke, flutter);
            Rotation = Quaternion.Euler(4f*Mathf.Sin(age*8),-bank*.6f,-bank - 1.6f*(1f-flutter));
            // Match the filmed wingspan and ~89 mm apparent body at 52 cm.
            // Restore the 42.7 mm model before the pause over the player's palm.
            Scale = Mathf.SmoothStep(2.09f,1,phase/.76f);
            last = Position;
        }

        public static bool Hits(Vector3 finger, Vector3 ball, int misses)
        {
            float radius = Mathf.Lerp(.071f,.103f,Mathf.Clamp01(misses/3f));
            return (finger-ball).sqrMagnitude <= radius*radius;
        }

        private static bool ClosedNow(HandSample hand, ref bool ready)
        {
            if (!hand.Fresh)
            {
                if (!hand.Tracked) ready = false;
                return false;
            }
            bool pressed = ready && hand.Pinching;
            ready = !hand.Pinching;
            return pressed;
        }

        internal bool TryCatch(TaoistHandPoseDetector hands, Vector3 eye, out bool left)
        {
            left = false;
            if (!hands) return false;
            bool r = ClosedNow(hands.Right,ref rightReady);
            bool l = ClosedNow(hands.Left,ref leftReady);
            if (!r && !l) return false;
            if (r && Hits(hands.RightPinchPoint,Position,Misses)) return true;
            if (l && Hits(hands.LeftPinchPoint,Position,Misses)) { left = true; return true; }
            // A closed hand may never sweep through the next pass and collect it.
            // Ignore a pinch in the lap or in the middle of an existing flinch.
            Vector3 tip = r ? hands.RightPinchPoint : hands.LeftPinchPoint;
            if (dodgeAge < .66f || tip.z-eye.z < .19f || (tip-Position).sqrMagnitude > .42f*.42f) return false;
            Misses++;
            float direction = Position.x < tip.x ? -1 : 1;
            dodge = new Vector3(direction*.112f, .044f, .048f) / Mathf.Min(3,Misses);
            dodgeAge = 0;
            return false;
        }
    }
}
