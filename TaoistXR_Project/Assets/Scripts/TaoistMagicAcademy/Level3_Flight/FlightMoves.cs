using TaoistMagicAcademy.Core;
using UnityEngine;

namespace TaoistMagicAcademy.Level3
{
    // One continuous roll clock across every airborne shot. Never rotate the XR origin.
    internal sealed class FlightRoll
    {
        const float Duration = 1.26f;
        float elapsed = Duration, held, neutral;
        int candidate;
        bool latched, handsLatched;

        public int Count { get; private set; }
        public int Direction { get; private set; }
        public bool Active => elapsed < Duration;
        public float Angle => Active ? Direction * Mathf.SmoothStep(0, 2*Mathf.PI, elapsed/Duration) : 0;
        public float Kick => Active ? Mathf.Sin(Mathf.PI*elapsed/Duration) : 0;

        public bool Tick(TaoistHandPoseDetector hands, Vector3 eye, bool allowInput)
        {
            elapsed = Mathf.Min(Duration, elapsed + Time.deltaTime);
            if (!allowInput) return false;
#if ENABLE_INPUT_SYSTEM
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (!Active && keys != null)
            {
                if (keys.leftArrowKey.wasPressedThisFrame) return Start(-1, false);
                if (keys.rightArrowKey.wasPressedThisFrame) return Start(1, false);
            }
#endif
            if (!hands) return false;
            float lean = hands.HeadLateralLean;
            var l = hands.LeftPalmPose.position - eye;
            var r = hands.RightPalmPose.position - eye;
            bool tracked = hands.Left.Fresh && hands.Right.Fresh;
            // Both palms up front, so a single push or sword-finger sweep can't bank.
            bool ready = tracked && !hands.IsLeftPinching && !hands.IsRightPinching && !hands.IsRightSwordFinger &&
                l.y > -.31f && r.y > -.31f && l.y < .45f && r.y < .45f &&
                l.z > .18f && r.z > .18f && l.z < .8f && r.z < .8f &&
                Mathf.Abs(l.z-r.z) < .18f && r.x-l.x > .19f;
            if (tracked && (Mathf.Abs(l.y-r.y) < .06f || (l.y < -.31f && r.y < -.31f)))
                handsLatched = false;
            float bank = ready ? l.y-r.y : 0;
            float dt = Mathf.Min(.05f, Time.deltaTime);
            if (latched)
            {
                // Losing tracking won't repeat a hand roll or block later head gestures.
                bool level = Mathf.Abs(lean) < .055f && Mathf.Abs(bank) < .06f;
                neutral = level ? neutral + dt : 0;
                if (neutral >= .10f) latched = false;
                return false;
            }
            if (Active) return false;
            // Ordinary 6 cm steering still completes the ring and tower without rolling.
            bool body = Mathf.Abs(lean) >= .12f && Mathf.Abs(lean) < .38f;
            int side = body ? (lean < 0 ? -1 : 1) : !handsLatched && Mathf.Abs(bank) >= .115f ? (bank < 0 ? -1 : 1) : 0;
            if (side != candidate) { candidate = side; held = 0; }
            if (side == 0) return false;
            held += dt;
            return held >= .15f && Start(side, !body);
        }

        bool Start(int side, bool handInput)
        {
            Direction = side;
            elapsed = held = neutral = 0;
            if (handInput) handsLatched = true;
            latched = true;
            Count++;
            return true;
        }
    }

    // Read the same filtered palms as the hand meshes. Each challenge consumes
    // travel observed inside its own shot; holding a pose through a cut won't push.
    internal sealed class FlightMoves
    {
        internal enum Cue { Launch, Ring, Dive, Pass, Tower, Sweep, Release, Chase, None }
        internal struct PalmPush
        {
            private float start, since, completed;
            private bool primed;

            public float Sample(bool fresh, Vector3 normal, Vector3 palm, float now)
            {
                if (!fresh || normal.z < .36f || palm.z < .14f || palm.z > .78f ||
                    palm.y < -.52f || palm.y > .28f)
                {
                    primed = false;
                    return 0;
                }
                if (!primed || palm.z < start || now-since > .88f)
                {
                    start = palm.z;
                    since = now;
                    completed = -1;
                    primed = true;
                }
                float travel = palm.z - start;
                if (travel >= .105f && now-since >= .07f && completed < 0) completed = now;
                if (completed >= 0) return now-completed < .32f ? 1 : 0;
                return Mathf.Clamp(travel/.105f,0,.98f);
            }
        }

        private PalmPush left, right;
        private float held, sweepFrom;
        private bool sweeping;
        public float Fill { get; private set; }
        public Cue Action { get; private set; }
        public Vector3 Target => Action switch
        {
            Cue.Ring => new Vector3(-.30f, .09f, 1.65f),
            Cue.Tower => new Vector3(.30f, -.055f, 1.65f),
            Cue.Sweep => new Vector3(.119f, -.045f, .49f),
            Cue.Dive => new Vector3(0,-.22f,1.55f),
            _ => new Vector3(0,-.10f,1.55f)
        };

        public string Prompt => Action switch
        {
            Cue.Launch => "双掌前推",
            Cue.Ring => "左倾穿环",
            Cue.Dive => "俯身穿拱",
            Cue.Pass => "推掌超车",
            Cue.Tower => "右倾绕塔",
            Cue.Sweep => "剑指横扫",
            Cue.Release => "双掌放剑气",
            Cue.Chase => "双掌追金球",
            _ => ""
        };

        public void Begin(string shot, int charge)
        {
            Action = shot switch
            {
                "E09_E10" => Cue.Launch,
                "E11_E12" => Cue.Ring,
                "E13_E15" => Cue.Dive,
                "E16_E18" => Cue.Tower,
                "E19_E21" => charge >= 3 ? Cue.Release : Cue.Chase,
                _ => Cue.None
            };
            held = Fill = 0;
            left = right = default;
            sweeping = false;
        }

        public bool Sample(TaoistHandPoseDetector hands, Vector3 eye, float now)
        {
            if (!hands) return false;
            switch (Action)
            {
                case Cue.Dive:
                case Cue.Ring:
                case Cue.Tower:
                    bool diving = Action == Cue.Dive;
                    float amount = diving ? -hands.HeadHeightDelta :
                        (Action == Cue.Ring ? -1 : 1) * hands.HeadLateralLean;
                    held = Mathf.Clamp(held + Mathf.Min(.05f,Time.deltaTime) *
                        (amount >= (diving ? .067f : .06f) && amount < .38f ? 1 : -2), 0,.21f);
                    Fill = held/.21f;
                    if (Fill < 1 || Action == Cue.Ring) return Fill >= 1;
                    Action = diving ? Cue.Pass : Cue.Sweep;
                    Fill = 0;
                    return false;
                case Cue.Sweep:
                    // The shared recognizer already tolerates a brief finger
                    // occlusion. An open palm passing through here isn't a cut.
                    if (!hands.Right.Fresh || hands.IsRightPinching || !hands.IsRightSwordFinger)
                    {
                        sweeping = false;
                        Fill = 0;
                        return false;
                    }
                    Vector3 tip = hands.RightIndexTipPose.position - eye;
                    if (tip.z < .22f || tip.z > .76f) { sweeping = false; Fill = 0; return false; }
                    // Accept a left-to-right or right-to-left pass through the lit
                    // ribbon. Project at its depth to allow different arm lengths.
                    Vector3 mark = tip*(Target.z/tip.z) - Target;
                    if (Mathf.Abs(mark.x) > .26f || Mathf.Abs(mark.y) > .132f)
                    {
                        sweeping = false;
                        Fill = 0;
                        return false;
                    }
                    if (!sweeping && Mathf.Abs(mark.x) >= .044f)
                    {
                        sweepFrom = mark.x;
                        sweeping = true;
                    }
                    if (!sweeping) return false;
                    Fill = Mathf.Clamp01(Mathf.Abs(mark.x-sweepFrom)/.112f);
                    return Fill >= 1 && mark.x*sweepFrom < 0;
                case Cue.None:
                    return false;
                default:
                    float l = left.Sample(hands.Left.Fresh && !hands.IsLeftPinching,
                        hands.LeftPalmNormal,hands.LeftPalmPose.position-eye,now);
                    float r = right.Sample(hands.Right.Fresh && !hands.IsRightPinching && !hands.IsRightSwordFinger,
                        hands.RightPalmNormal,hands.RightPalmPose.position-eye,now);
                    Fill = Action == Cue.Pass ? Mathf.Max(l,r) : Mathf.Min(l,r);
                    return Fill >= 1;
            }
        }
    }
}
