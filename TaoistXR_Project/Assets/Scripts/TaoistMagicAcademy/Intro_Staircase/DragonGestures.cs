using TaoistMagicAcademy.Core;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace TaoistMagicAcademy.Intro
{
    internal sealed class DragonGestures
    {
        internal readonly Hand Left = new Hand();
        internal readonly Hand Right = new Hand();

        internal void Sample(float dt, Transform head, TaoistHandPoseDetector hands, float help)
        {
            Left.Read(dt, head, hands ? hands.Left : null, hands ? hands.LeftPalmNormal : Vector3.zero, help);
            Right.Read(dt, head, hands ? hands.Right : null, hands ? hands.RightPalmNormal : Vector3.zero, help);
        }

        internal sealed class Hand
        {
            internal bool Aiming { get; private set; }
            internal bool Fire { get; private set; }
            internal bool Guard { get; private set; }
            internal bool Push { get; private set; }
            internal bool Holding { get; private set; }
            internal bool Release { get; private set; }
            internal Vector3 Tip { get; private set; }
            internal Vector3 Direction { get; private set; }
            internal Vector3 Palm { get; private set; }

            private Vector3 lastOffset;
            private bool sampled, pushed;
            private float nextShot, pointing, lost, travel, retreat;

            internal void Read(float dt, Transform head, HandSample hand, Vector3 normal, float help)
            {
                Fire = Push = Release = false;
                if (nextShot > 0) nextShot -= Mathf.Max(0, dt);
                if (!head || hand == null || !hand.Fresh || dt <= 0 || dt > .16f)
                {
                    // A brief occlusion can keep an existing shield, never fire a shot.
                    lost += Mathf.Max(0, dt);
                    sampled = Aiming = false;
                    pointing = travel = retreat = 0;
                    if (!head || hand == null || !hand.Tracked || lost > .075f)
                    {
                        Guard = pushed = Holding = false;
                        Tip = Direction = Palm = Vector3.zero;
                    }
                    return;
                }

                Pose palm = hand[XRHandJointID.Palm];
                Vector3 offset = palm.position - head.position;
                Vector3 movement = palm.position - Palm;
                Vector3 relative = offset - lastOffset;
                float limit = Mathf.Min(.16f, .025f + 3.5f * dt);
                bool continuous = sampled && hand.Continuous && movement.sqrMagnitude < limit * limit &&
                    relative.sqrMagnitude < limit * limit;
                sampled = true;
                lost = 0;
                lastOffset = offset;
                Palm = palm.position;
                Tip = hand[XRHandJointID.IndexTip].position;

                // The ray follows the measured index, independent of gaze and wrist roll.
                Vector3 ray = hand.TryPose(XRHandJointID.IndexProximal, out var baseJoint)
                    ? (Tip - baseJoint.position).normalized : Vector3.zero;
                float turn = Mathf.InverseLerp(.999f, .98f, Vector3.Dot(Direction, ray));
                float blend = 1 - Mathf.Exp(-Mathf.Lerp(32, 110, turn) * dt);
                Direction = continuous && ray != Vector3.zero
                    ? Vector3.Lerp(Direction, ray, blend).normalized : ray;

                Vector3 fingers = palm.rotation * Vector3.forward;
                float index = Vector3.Dot(ray, fingers);
                float ring = Bend(hand, XRHandJointID.RingProximal, XRHandJointID.RingTip, fingers);
                float little = Bend(hand, XRHandJointID.LittleProximal, XRHandJointID.LittleTip, fingers);
                bool raised = Vector3.Dot(offset, head.forward) > .12f && offset.y > -.44f;
                // Losing a hand or lowering it cancels the fan. Only a tracked
                // opening of the same thumb and forefinger releases the swords.
                Release = Holding && continuous && raised && !hand.Pinching;
                // A single missing sample may preserve an existing pinch. It can
                // never begin a fan or turn a tracking gap into a release.
                Holding = hand.Pinching && raised && (continuous || Holding);
                bool ready = !hand.Pinching && raised;
                // Accept either a single index or paired sword fingers. Both outer
                // fingers must be curled, so an open palm cannot also shoot.
                float curl = .36f + .08f * help;
                bool point = ready && index > .68f - .1f * help && ring < curl && little < curl &&
                    Vector3.Dot(ray, head.forward) > .12f;
                pointing = point && continuous ? pointing + dt : 0;
                Aiming = pointing >= .065f;
                if (Aiming && nextShot <= .0001f)
                {
                    Fire = true;
                    nextShot = .25f + Mathf.Clamp(nextShot, -dt, 0);
                }
                if (!Aiming) nextShot = Mathf.Max(0, nextShot);

                Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
                bool shielding = ready && index > .48f && (ring > .52f || little > .52f) &&
                    Vector3.Dot(normal, forward) > (Guard ? .33f : .51f) - .14f * help;
                bool stroke = continuous && Guard && shielding;
                Guard = shielding;
                if (!stroke)
                {
                    travel = retreat = 0;
                    if (!Guard) pushed = false;
                    return;
                }

                // Count only motion seen both in world space and relative to the head.
                // One forward stroke gives one impact until the palm draws back.
                float world = Vector3.Dot(movement, forward);
                float local = Vector3.Dot(relative, forward);
                if (pushed)
                {
                    retreat = Mathf.Max(0, retreat - Mathf.Max(world, local));
                    if (retreat >= .055f) pushed = false;
                    return;
                }
                travel = Mathf.Max(0, travel + Mathf.Min(world, local) - .14f * dt);
                if (travel < .083f - .023f * help) return;
                Push = pushed = true;
                travel = retreat = 0;
            }

            // A missing joint is neither evidence of a curl nor an extended finger.
            private static float Bend(HandSample hand, XRHandJointID start, XRHandJointID end, Vector3 forward)
            {
                if (!hand.TryPose(start, out var a) || !hand.TryPose(end, out var b)) return .45f;
                return Vector3.Dot((b.position - a.position).normalized, forward);
            }
        }
    }
}
