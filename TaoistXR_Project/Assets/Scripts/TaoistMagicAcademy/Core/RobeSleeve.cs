using UnityEngine;

namespace TaoistMagicAcademy.Core
{
    // A visual arm only. XR Hands supplies no tracked elbow or shoulder. All positions
    // below are relative to the solved wrist, in world axes. Never feed them back to XR.
    internal sealed class RobeSleeve
    {
        // The mesh runs from the wrist to 72 cm in bind space. Match SilkHand.shader.
        const int Count = 25, Lip = 3, Elbow = 11, Shoulder = 22;
        const float Step = .03f;
        static readonly int Origin = Shader.PropertyToID("_RobeWrist");
        static readonly int Axis = Shader.PropertyToID("_RobeAxis");
        static readonly int Center = Shader.PropertyToID("_RobeCenter");
        static readonly int Rotation = Shader.PropertyToID("_RobeRotation");
        readonly Vector4[] centers = new Vector4[Count];
        readonly Vector4[] turns = new Vector4[Count];
        Vector3 prevOut;

        public void Reset() => prevOut = Vector3.zero;

        static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            float s = 1f - t;
            return (s*s*s)*a + (3f*s*s*t)*b + (3f*s*t*t)*c + (t*t*t)*d;
        }

        public void Fit(Material material, Transform head, float sign,
                        Vector3 wrist, Quaternion cuff, float size)
        {
            Vector3 back = cuff * Vector3.back;
            // Keep the upper end below and behind the eye, regardless of head pitch.
            Vector3 lateral = Vector3.Cross(Vector3.up, head.forward);
            if (lateral.sqrMagnitude < .025f)
                lateral = Vector3.ProjectOnPlane(head.right, Vector3.up);
            lateral.Normalize();
            Vector3 outward = lateral * sign;
            if (Application.isPlaying && prevOut.sqrMagnitude > .5f)
                outward = Vector3.Slerp(prevOut, outward, 1f - Mathf.Exp(-9f * Time.unscaledDeltaTime)).normalized;
            prevOut = outward;
            Vector3 behind = Vector3.Cross(Vector3.up, outward) * sign;
            Vector3 shoulder = head.position - wrist + outward * .191f + Vector3.down * .20f + behind * .108f;
            // The first 9 cm (inner cuff, piping and embroidered facing) stay at wrist scale.
            Vector3 lip = back * (Lip * Step * size);
            Vector3 chord = shoulder - lip;
            float span = chord.magnitude;
            Vector3 dir = span > .001f ? chord / span : behind;
            Vector3 pole = Vector3.ProjectOnPlane(Vector3.down + outward * .62f, dir);
            if (pole.sqrMagnitude < .035f)
                pole = Vector3.ProjectOnPlane(outward, dir);
            // Two-link reach: fold down and out near the body, open the elbow before
            // lengthening both fabric panels. Never change the tracked hand scale.
            float fore = .241f * size, upper = .327f * size;
            float reach = Mathf.Clamp(span, .16f * size, fore + upper);
            float split = Mathf.Clamp(.5f + (fore*fore - upper*upper) / (2f*reach*reach), .14f, .5f);
            // Ease the transition through full extension instead of snapping into a straight arm.
            float folded = fore*fore - split*split*span*span;
            float easeWidth = .005f * size * size;
            float drop = Mathf.Sqrt(.000625f + .5f * (folded + Mathf.Sqrt(folded*folded + easeWidth*easeWidth)));
            Vector3 elbow = lip + chord * split + pole.normalized * drop;
            Vector3 a = elbow - lip, b = shoulder - elbow;
            Vector3 foreDir = a.normalized, upperDir = b.normalized;
            Vector3 hinge = (foreDir + upperDir).normalized;
            float bend = Mathf.Clamp01((1f - Vector3.Dot(foreDir,upperDir)) * .56f);
            float foreHandle = a.magnitude * (.32f + bend * .09f);
            // Keep the mountain embroidery close to its rest length as the reach increases.
            float cuffHandle = Mathf.Min(foreHandle,.091f*size);
            float upperHandle = b.magnitude * (.32f + bend * .08f);

            for (int j = 0; j < Count; ++j)
            {
                Vector3 p;
                if (j <= Lip) p = back * (j*Step*size);
                else if (j <= Elbow)
                    p = Curve(lip, lip + back * cuffHandle, elbow - hinge * foreHandle,
                              elbow, (float)(j-Lip)/(Elbow-Lip));
                else if (j <= Shoulder)
                    p = Curve(elbow, elbow + hinge * upperHandle, shoulder - upperDir * upperHandle,
                              shoulder, (float)(j-Elbow)/(Shoulder-Elbow));
                else p = shoulder + upperDir * ((j-Shoulder)*Step*size);
                float ease = Mathf.Clamp01(1f - Mathf.Abs(j-Elbow)/5f);
                // Compress the inner folds at the bend without scaling the cuff or bracelet.
                float radius = 1f - .20f*bend*ease*ease;
                // Round the tail behind the shoulder so looking down won't reveal an open tube.
                if (j >= Shoulder) radius *= j == Shoulder ? .90f : (j == Shoulder + 1 ? .58f : .15f);
                centers[j] = new Vector4(p.x,p.y,p.z,radius);
            }

            // Parallel transport the cloth frame along the arm to avoid a twist seam.
            Quaternion turn = Quaternion.identity;
            Vector3 tangent = back;
            for (int j = 0; j < Count; ++j)
            {
                if (j > Lip)
                {
                    Vector3 next = ((Vector3)centers[Mathf.Min(j+1,Count-1)] - (Vector3)centers[j-1]).normalized;
                    turn = Quaternion.FromToRotation(tangent,next) * turn;
                    tangent = next;
                }
                turns[j] = new Vector4(turn.x,turn.y,turn.z,turn.w);
            }
            material.SetVector(Origin,new Vector4(wrist.x,wrist.y,wrist.z,1f/size));
            material.SetVector(Axis,back);
            material.SetVectorArray(Center,centers);
            material.SetVectorArray(Rotation,turns);
        }
    }
}

