using UnityEngine;

namespace TaoistMagicAcademy.Level2
{
    // A single stroke with two bends. Work in the guide's local space so
    // drawing a small bolt at short reach is as valid as a large one.
    public sealed class TalismanTrace
    {
        public enum Step { First, Across, Last, Finished }
        public Step Next { get; private set; }
        public bool Anchored { get; private set; }
        public bool Touching { get; private set; }
        public bool Aiming { get; private set; }
        public Vector3 Tip { get; private set; }
        public Vector2 Resume { get; private set; }
        public float Seal => Next == Step.Finished
            ? Mathf.SmoothStep(0,1,(Time.time-_finishedAt)/.16f) : 0f;

        public struct Mark
        {
            public Vector3 from, to;
            public float time;
        }

        private readonly Mark[] _marks = new Mark[384];
        private int _cursor;
        public int Count { get; private set; }
        public Mark this[int i] => _marks[i];
        // The stencil spans about 16 cm at normal arm's length. These radii
        // are in stencil coordinates, so the hit areas stay the same angular size.
        private const float StartRadius = .070f, CornerRadius = .060f, ResumeRange = .085f;
        private const float TrackingGrace = .16f;
        private Vector3 _previous, _anchorEye;
        private Vector2 _lastPoint, _legStart;
        private float _finishedAt, _lastSample;

        public void Reset()
        {
            Anchored = false;
            Next = Step.First;
            Resume = ThunderInk.Bolt[0];
            Count = _cursor = 0;
            Touching = Aiming = false;
        }

        public void Pause(float now)
        {
            Aiming = false;
            if (now-_lastSample > TrackingGrace) Touching = false;
        }

        public bool Abandoned(float now) =>
            Anchored && !Touching && Next != Step.Finished && now-_lastSample > 1.5f;

        public void Sample(Transform eye, Transform guide, Vector3 tip, float now)
        {
            if (Next == Step.Finished) return;
            if (!Anchored)
            {
                // Keep the angle, move to the fingertip depth and then freeze
                // the guide in the room. Head motion cannot paint a stroke.
                float z = Vector3.Dot(tip-eye.position,guide.forward);
                Aiming = z>.20f && z<.85f;
                if (!Aiming) return;
                Tip = tip;
                Vector3 centre = guide.position-eye.position;
                float ratio = z/Vector3.Dot(centre,guide.forward);
                Vector2 start = guide.InverseTransformPoint(eye.position+(tip-eye.position)/ratio);
                if ((start-Resume).sqrMagnitude>StartRadius*StartRadius) return;
                guide.position = eye.position+centre*ratio;
                guide.localScale *= ratio;
                _anchorEye = eye.position;
                _legStart = start;
                Aiming = false;
                Anchored = true;
            }

            // Follow the apparent position on the stencil even if the user's
            // arm arcs in depth. Use the fixed eye at onset, never a live head ray.
            float planeDepth = Vector3.Dot(guide.position-_anchorEye,guide.forward);
            float depth = Vector3.Dot(tip-_anchorEye,guide.forward);
            if (depth<.16f || Mathf.Abs(depth-planeDepth)>.15f)
            {
                Pause(now);
                return;
            }
            Vector2 p = guide.InverseTransformPoint(_anchorEye+(tip-_anchorEye)*(planeDepth/depth));
            if (Mathf.Abs(p.x)>.17f || Mathf.Abs(p.y)>.25f)
            {
                Pause(now);
                return;
            }

            Tip = tip;
            if (Touching && (now-_lastSample>TrackingGrace || (p-_lastPoint).sqrMagnitude>.245f*.245f ||
                (tip-_previous).sqrMagnitude>.16f*.16f)) Touching = false;
            if (!Touching)
            {
                if ((p-Resume).sqrMagnitude>ResumeRange*ResumeRange) return;
                Touching = true;
                _previous = tip;
                _lastPoint = p;
                _lastSample = now;
                return;
            }

            _lastSample = now;
            if ((p-_lastPoint).sqrMagnitude<.002f*.002f) return;
            Advance(_lastPoint,p,now);
            if ((p-Resume).sqrMagnitude>ResumeRange*ResumeRange)
            {
                Touching = false;
                return;
            }
            _marks[_cursor] = new Mark { from=_previous, to=tip, time=now };
            _cursor = (_cursor+1)%_marks.Length;
            Count = Mathf.Min(Count+1,_marks.Length);
            _previous = tip;
            _lastPoint = p;
        }

        private void Advance(Vector2 from, Vector2 to, float now)
        {
            int leg = (int)Next;
            Vector2 a = ThunderInk.Bolt[leg], b = ThunderInk.Bolt[leg+1];
            Vector2 axis = b-a, delta = to-from;
            // Crossing a corner's near edge can advance the step before the
            // finger turns. Retain the full turn for the next direction test.
            if (Next == Step.Across && from.x<_legStart.x ||
                Next == Step.Last && from.x>_legStart.x) _legStart = from;
            float nearest = Mathf.Clamp01(Vector2.Dot(b-from,delta)/delta.sqrMagnitude);
            Vector2 hit = from+nearest*delta;
            Vector2 motion = hit-_legStart;
            bool direction = Next switch
            {
                Step.First => motion.x <= -.035f && motion.y <= -.075f,
                Step.Across => motion.x >= .065f,
                Step.Last => motion.x <= -.035f && motion.y <= -.10f,
                _ => false
            };
            if (!direction || (hit-b).sqrMagnitude>CornerRadius*CornerRadius)
            {
                float t = Mathf.Clamp01(Vector2.Dot(to-a,axis)/axis.sqrMagnitude);
                Vector2 along = a+t*axis;
                if ((to-along).sqrMagnitude<=CornerRadius*CornerRadius && Vector2.Dot(along-Resume,axis)>0)
                    Resume = along;
                return;
            }
            Resume = b;
            _legStart = hit;
            Next++;
            if (Next == Step.Finished)
            {
                _finishedAt = now;
                Touching = false;
            }
        }
    }
}
