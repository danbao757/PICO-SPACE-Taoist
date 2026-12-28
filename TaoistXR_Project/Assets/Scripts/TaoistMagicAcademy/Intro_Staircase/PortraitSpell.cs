using UnityEngine;
using TaoistMagicAcademy.Core;

namespace TaoistMagicAcademy.Intro
{
    // A cast is final. Neither of the two inputs owns the frame during the flight.
    internal sealed class PortraitSpell
    {
        internal enum Cast { Waiting, Pinch, Palm, Timeout }

        private readonly float palmSeconds;
        private float leftHold, rightHold;

        internal PortraitSpell(float palmSeconds = .16f)
        {
            this.palmSeconds = palmSeconds;
        }

        internal Cast Read(SpellAssist guide)
        {
            if (guide.Pinch && (guide.Looking || guide.Strong)) return Cast.Pinch;
            // Preserve the open-palm spell, without requiring a pull, aim or push.
            // An idle hand facing up outside the portrait's direction is not a cast.
            leftHold = guide.Looking && guide.PalmUp(false) ? leftHold + guide.Delta : 0;
            rightHold = guide.Looking && guide.PalmUp(true) ? rightHold + guide.Delta : 0;
            if (Mathf.Max(leftHold, rightHold) >= palmSeconds) return Cast.Palm;
            return guide.Expired ? Cast.Timeout : Cast.Waiting;
        }

        // Both transforms live in HallGallery space. Its origin follows the viewer's
        // translation, but the destination and trajectory never turn with the gaze.
        internal static Pose Flight(Pose start, Pose end, float t)
        {
            float lift = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .26f, t));
            float travel = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.19f, .92f, t));
            float seat = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.86f, 1, t));
            Vector3 raised = start.position + Vector3.up * (.32f * lift);
            Vector3 outwards = end.rotation * Vector3.forward;
            Vector3 position = Vector3.Lerp(raised, end.position, travel)
                + outwards * (.10f * travel * (1 - seat))
                + Vector3.up * (.18f * Mathf.Sin(Mathf.PI * travel));
            Quaternion upright = Quaternion.Slerp(start.rotation, Quaternion.LookRotation(-position), lift);
            Quaternion rotation = Quaternion.Slerp(upright, end.rotation, Mathf.SmoothStep(0, 1, travel));
            return new Pose(position, rotation);
        }
    }
}
