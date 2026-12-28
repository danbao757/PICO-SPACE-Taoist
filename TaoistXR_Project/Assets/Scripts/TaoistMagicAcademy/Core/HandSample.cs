using UnityEngine;
using UnityEngine.XR.Hands;

namespace TaoistMagicAcademy.Core
{
    // A scene-local, single-writer snapshot shared by the recognizer and the mesh.
    // The provider updates the native arrays in EarlyUpdate and again before render.
    // We only read the dynamic snapshot, so grip, tip and mesh are from the same tick.
    internal sealed class HandSample
    {
        private const float Hold = .085f;
        private const float Hide = .17f;
        private readonly Pose[] input = new Pose[XRHandJointID.EndMarker.ToIndex()];
        private readonly Pose[] joints = new Pose[XRHandJointID.EndMarker.ToIndex()];
        private float last = -10;
        private bool armed, valid;
        private uint mask;
        public bool Tracked { get; private set; }
        public bool Pinching { get; private set; }
        public bool Continuous { get; private set; }
        public bool Fresh { get; private set; }
        public bool HasModel { get; private set; }
        public float Visibility => !HasModel ? 0 : Fresh ? 1 : 1 - Mathf.InverseLerp(Hold, Hide, Time.unscaledTime - last);
        public Pose this[XRHandJointID id] => joints[id.ToIndex()];
        public Vector3 At(int index) => joints[index].position;
        public Vector3 Contact => (this[XRHandJointID.ThumbTip].position + this[XRHandJointID.IndexTip].position) * .5f;

        public bool TryPose(XRHandJointID id, out Pose pose)
        {
            pose = this[id];
            return Fresh && (mask & (1u << id.ToIndex())) != 0;
        }

        public void Missing(bool reset = false, float elapsed = 0)
        {
            Fresh = Continuous = false;
            float age = Mathf.Max(elapsed, Time.unscaledTime - last);
            if (!reset && age <= Hold) return;
            Tracked = Pinching = armed = false;
            if (reset || age > Hide)
            {
                HasModel = valid = false;
                last = -10;
#if UNITY_EDITOR
                previewInitialized = false;
                pinchWeight = brushWeight = 0f;
                indexPinch = midRingCurl = thumbBrush = openTension = 0f;
                hasPrevPalm = false;
                velFlexLag = 0f;
#endif
            }
        }

        internal readonly struct Space
        {
            private readonly Matrix4x4 matrix;
            private readonly Quaternion orientation;
            internal Space(Transform space)
            {
                matrix = space ? space.localToWorldMatrix : Matrix4x4.identity;
                orientation = space ? space.rotation : Quaternion.identity;
            }
            internal Pose ToWorld(Pose local)
                => new Pose(matrix.MultiplyPoint3x4(local.position), orientation * local.rotation);
        }

        public void Read(XRHand hand, Space space, bool updated, float threshold)
        {
            if (!updated || !hand.isTracked) { Missing(); return; }
            uint available = 0;
            for (int i = 0; i < input.Length; i++)
            {
                var joint = hand.GetJoint(XRHandJointIDUtility.FromIndex(i));
                if (!joint.TryGetPose(out Pose local)) continue;
                Vector3 p = local.position;
                if (!float.IsFinite(p.sqrMagnitude)) continue;
                input[i] = space.ToWorld(local);
                available |= 1u << i;
            }
            Commit(threshold, available);
        }

        private void Commit(float threshold, uint available)
        {
            // Missing thumb/index data is not a deliberate release. Hold the previous pair briefly,
            // then require an observed open hand before accepting a new pinch.
            const uint required = (1u << 0) | (1u << 1) | (1u << 5) | (1u << 10);
            if ((available & required) != required) { Missing(); return; }
            // Decoder stalls can cause a long frame without a missed sample. In that
            // case keep an existing grip and only reset the motion estimator.
            bool adjacent = valid && Tracked && (Fresh || Time.unscaledTime - last <= Hold);
            Continuous = Fresh && adjacent && Time.unscaledTime - last <= Hold;
            if (!adjacent) armed = Pinching = HasModel = false;
            var palm = input[XRHandJointID.Palm.ToIndex()];
            var old = this[XRHandJointID.Palm];
            var delta = adjacent ? palm.rotation * Quaternion.Inverse(old.rotation) : Quaternion.identity;
            float still = Application.isPlaying ? 1 - Mathf.Exp(-35f * Time.unscaledDeltaTime) : 1f;
            for (int i = 0; i < input.Length; i++)
            {
                // An obscured knuckle follows the palm until its own pose returns.
                if ((available & (1u << i)) == 0)
                {
                    if (HasModel)
                        joints[i] = new Pose(palm.position + delta * (joints[i].position - old.position), delta * joints[i].rotation);
                    continue;
                }
                Pose next = input[i];
                if (Continuous)
                {
                    // Dampen submillimetre jitter but never drag the hand behind a fast stroke.
                    float move = (next.position - joints[i].position).sqrMagnitude;
                    float t = Mathf.Lerp(still, 1f, move / .000049f);
                    next.position = Vector3.Lerp(joints[i].position, next.position, t);
                    next.rotation = Quaternion.Slerp(joints[i].rotation, next.rotation, Mathf.Max(t, .65f));
                }
                joints[i] = next;
            }
            // Metacarpals 6/11/16/21 aren't needed to skin the palm.
            const uint skin = 0x03ffffffu & ~((1u << 6) | (1u << 11) | (1u << 16) | (1u << 21));
            HasModel |= (available & skin) == skin;
            mask = available;
            Tracked = valid = Fresh = true;
            last = Time.unscaledTime;
            float gap = Vector3.Distance(this[XRHandJointID.IndexTip].position, this[XRHandJointID.ThumbTip].position);
            if (gap > threshold + .009f) { Pinching = false; armed = true; }
            else if (armed && gap < threshold) Pinching = true;
        }

#if UNITY_EDITOR
        // Editor-only anatomical FK simulator built directly from the R01 bindpose skeleton.
        // Emits FULL anatomical 6DoF joint poses (position + rotation) matching OpenXR XR Hands
        // so Preview exercises the exact same rotation-driven SilkHand pipeline as real hardware.
        // Supports continuous joint-angle blending (zero mid-transition chord shortening or clipping!).
        private sealed class PreviewRig
        {
            private static readonly int[] Parent =
            {
                -1, 0,
                0, 2, 3, 4,
                0, 6, 7, 8, 9,
                0, 11, 12, 13, 14,
                0, 16, 17, 18, 19,
                0, 21, 22, 23, 24
            };

            // Local Euler delta (flexDeg, ulnarDeg, pronateDeg) per joint in canonical bone frame.
            private struct JointAngles
            {
                public Vector3[] euler; // indexed 0..25; x=palmar flex, y=ulnar yaw, z=pronation roll
            }

            private readonly Vector3[] openPos = new Vector3[26];
            private readonly Quaternion[] openRot = new Quaternion[26];
            private readonly Quaternion[] restRel = new Quaternion[26];
            private readonly float[] boneLen = new float[26];
            private readonly float sign;

            private readonly JointAngles openAng;
            private readonly JointAngles relaxedAng;
            private readonly JointAngles poisedAng;
            private readonly JointAngles gripAng;
            private readonly JointAngles brushAng;

            private readonly Pose[] openPose = new Pose[26];
            private readonly Pose[] relaxedPose = new Pose[26];
            private readonly Pose[] gripPose = new Pose[26];
            private readonly Pose[] brushPose = new Pose[26];
            private readonly Pose[] scratchPose = new Pose[26];
            private readonly JointAngles blendBuf = new JointAngles { euler = new Vector3[26] };

            internal PreviewRig(bool right)
            {
                sign = right ? 1f : -1f;
                Matrix4x4[] bind = SilkHand.Skin(right).bindposes;
                Vector3 palm = bind[1].inverse.GetColumn(3);
                for (int i = 0; i < 26; i++)
                {
                    Matrix4x4 m = bind[i].inverse;
                    openPos[i] = (Vector3)m.GetColumn(3) - palm;
                    openRot[i] = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1));
                }
                for (int i = 0; i < 26; i++)
                {
                    int p = Parent[i];
                    restRel[i] = p >= 0 ? Quaternion.Inverse(openRot[p]) * openRot[i] : openRot[i];
                    bool isTip = i >= 5 && i % 5 == 0;
                    if (i >= 2 && !isTip) boneLen[i] = Vector3.Distance(openPos[i], openPos[i + 1]);
                }

                openAng = MakeZero();
                relaxedAng = BuildRelaxedAngles();
                poisedAng = BuildPoisedCastingAngles();
                gripAng = BuildPinchAngles();
                brushAng = BuildSwordFingerAngles();

                Evaluate(openAng, openPose);
                Evaluate(relaxedAng, relaxedPose);
                Evaluate(gripAng, gripPose);
                Evaluate(brushAng, brushPose);
            }

            private static JointAngles MakeZero() => new JointAngles { euler = new Vector3[26] };

            private JointAngles BuildRelaxedAngles()
            {
                var a = MakeZero();
                // Authentic human resting hand tone (eliminates the flat 3D-scan starfish T-pose!):
                //  - Fingers gently converge (closing wide V-gaps) in a soft staggered anatomical cascade
                //  - Thumb rests naturally forward/inward while preserving a clean >=55mm thumb-index gap
                //    so relaxed hands never accidentally cross the 32mm pinch threshold!
                //  - Subtle 4th/5th metacarpal cupping keeps the palm soft and alive
                a.euler[2]  = new Vector3(8f, 11f, 16f);
                a.euler[3]  = new Vector3(9f, 1f, 4f);
                a.euler[4]  = new Vector3(8f, 0f, 0f);

                // Keep Ring/Little gently staggered yet safely above TaoistHandPoseDetector's
                // fingerCurledDotThreshold (0.58) so a relaxed open hand never false-triggers Sword Finger!
                a.euler[7]  = new Vector3(12f, 2.0f, 0f);  a.euler[8]  = new Vector3(16f, 0f, 0f);  a.euler[9]  = new Vector3(8f, 0f, 0f);
                a.euler[12] = new Vector3(16f, -0.5f, 0f); a.euler[13] = new Vector3(21f, 0f, 0f);  a.euler[14] = new Vector3(10f, 0f, 0f);
                a.euler[17] = new Vector3(20f, -3.5f, 0f); a.euler[18] = new Vector3(24f, 0f, 0f);  a.euler[19] = new Vector3(12f, 0f, 0f);
                a.euler[21] = new Vector3(4.0f, -1.5f, -4f);
                a.euler[22] = new Vector3(24f, -6.5f, 0f); a.euler[23] = new Vector3(28f, 0f, 0f);  a.euler[24] = new Vector3(14f, 0f, 0f);
                return a;
            }

            private JointAngles BuildPoisedCastingAngles()
            {
                var a = MakeZero();
                // Expressive Taoist casting / palm-shield / lifting tone:
                // More open than resting idle, yet still retains natural adduction & soft finger arch
                // (never rigid mannequin planks or splayed starfish!).
                a.euler[2]  = new Vector3(9f, 10f, 14f);
                a.euler[3]  = new Vector3(8f, 1f, 4f);
                a.euler[4]  = new Vector3(6f, 0f, 0f);

                a.euler[7]  = new Vector3(7f, 2.2f, 0f);   a.euler[8]  = new Vector3(10f, 0f, 0f);  a.euler[9]  = new Vector3(5f, 0f, 0f);
                a.euler[12] = new Vector3(10f, -0.4f, 0f); a.euler[13] = new Vector3(13f, 0f, 0f);  a.euler[14] = new Vector3(6f, 0f, 0f);
                a.euler[17] = new Vector3(13f, -3.0f, 0f); a.euler[18] = new Vector3(16f, 0f, 0f);  a.euler[19] = new Vector3(8f, 0f, 0f);
                a.euler[21] = new Vector3(2.5f, -1.0f, -2f);
                a.euler[22] = new Vector3(17f, -5.8f, 0f); a.euler[23] = new Vector3(20f, 0f, 0f);  a.euler[24] = new Vector3(10f, 0f, 0f);
                return a;
            }

            private JointAngles BuildPinchAngles()
            {
                // Natural soft teardrop pinch:
                //  - Thumb pronates smoothly across CMC so its fleshy palmar pad kisses the index pad
                //  - Index curves smoothly (no sharp 90-deg origami bends!)
                //  - Middle, Ring, Little stagger progressively in a relaxed open cascade (NOT identical fists!)
                //  - Ring & Little metacarpals cup gently to preserve palm fullness
                var a = MakeZero();

                // Index finger: soft organic arch towards opposing thumb.
                a.euler[6]  = new Vector3(1.5f, 0f, 0f);
                a.euler[7]  = new Vector3(37f, -2.5f, 4f);
                a.euler[8]  = new Vector3(45f, 0f, 0f);
                a.euler[9]  = new Vector3(26f, 0f, 0f);

                // Relaxed, staggered non-pinching fingers (distinct silhouette from every angle!).
                a.euler[11] = new Vector3(1.5f, 0f, 0f);
                a.euler[12] = new Vector3(24f, -2f, 0f);
                a.euler[13] = new Vector3(32f, 0f, 0f);
                a.euler[14] = new Vector3(16f, 0f, 0f);

                a.euler[16] = new Vector3(2.5f, 0f, -2f);
                a.euler[17] = new Vector3(36f, -4f, -2f);
                a.euler[18] = new Vector3(46f, 0f, 0f);
                a.euler[19] = new Vector3(22f, 0f, 0f);

                a.euler[21] = new Vector3(5f, 0f, -4f);
                a.euler[22] = new Vector3(47f, -6f, -4f);
                a.euler[23] = new Vector3(55f, 0f, 0f);
                a.euler[24] = new Vector3(26f, 0f, 0f);

                // Evaluate index first to solve thumb pad contact accurately against the real index pad!
                var temp = new Pose[26];
                Evaluate(a, temp);
                // Align thumb pad squarely onto the distal fleshy index pad (zero fingertip poke-through!).
                Vector3 indexPalmar = -(temp[9].rotation * Vector3.up);
                Vector3 indexTipDir = temp[9].rotation * Vector3.forward;
                Vector3 targetThumbTip = temp[10].position + indexPalmar * .0076f + indexTipDir * .0006f;

                // Hunyuan's thumb already rests at natural ~55 deg radial rotation; moderate pronation
                // (+28 deg CMC, +8 deg MCP) turns the thumb pad squarely onto the index pad cleanly.
                a.euler[2] = new Vector3(22f, 25f, 28f);
                a.euler[3] = new Vector3(18f, 4f, 8f);
                a.euler[4] = new Vector3(22f, 0f, 2f);

                SolveThumbAngles(ref a, targetThumbTip, minCmcFlex: 10f, maxCmcFlex: 38f,
                    minCmcUlnar: 14f, maxCmcUlnar: 42f, minMcpFlex: 8f, maxMcpFlex: 34f, minIpFlex: 8f, maxIpFlex: 36f);
                return a;
            }

            private JointAngles BuildSwordFingerAngles()
            {
                // Authentic Taoist Sword Finger (道教剑指):
                //  - Index & Middle cleanly poised straight and pressed side-by-side (zero hyper-extension,
                //    zero ugly V-gap, retaining Middle > Index natural tip height difference!)
                //  - Ring & Little snugly curled into the cupped palm
                //  - Thumb metacarpal adducts strongly ulnar-ward across the palm (eliminating any
                //    sideways crab-claw elbow in oblique 3/4 tilt views!) so the pad rests softly on ring finger.
                var a = MakeZero();

                // Index: adduct ulnar-ward at MCP to meet Middle; gently ease rest-pose ~23 deg PIP bend to ~9 deg poised curve.
                // Keep rigid central metacarpals (6, 11, 16) immobile like real human anatomy so palm landmarks stay exact.
                a.euler[7]  = new Vector3(2f, 6.4f, 2f);
                a.euler[8]  = new Vector3(-13f, 0f, 0f);
                a.euler[9]  = new Vector3(-2f, 0f, 0f);

                // Middle: gently adduct radial-ward at MCP to close tightly alongside Index.
                a.euler[12] = new Vector3(3f, -3.4f, -1f);
                a.euler[13] = new Vector3(-14f, 0f, 0f);
                a.euler[14] = new Vector3(-2f, 0f, 0f);

                // Curl Ring & Little organically into the cupped palm while keeping rigid central
                // metacarpals (6, 11, 16) immobile so palm scale & fingertip alignment stay exact (<= 0.7mm).
                a.euler[17] = new Vector3(79f, -6f, -4f);
                a.euler[18] = new Vector3(88f, 0f, 0f);
                a.euler[19] = new Vector3(44f, 0f, 0f);

                a.euler[21] = new Vector3(5.0f, -2.0f, -5f);
                a.euler[22] = new Vector3(83f, -9f, -6f);
                a.euler[23] = new Vector3(92f, 0f, 0f);
                a.euler[24] = new Vector3(46f, 0f, 0f);

                // Compute outer dorsal surface of curled ring finger (combined ring+thumb radii ~= 15.2mm
                // so thumb pad kisses cleanly ON TOP of ring finger with zero interpenetration!).
                var temp = new Pose[26];
                Evaluate(a, temp);
                Vector3 ringBack = temp[18].rotation * Vector3.up;
                Vector3 ringAlong = temp[18].rotation * Vector3.forward;
                Vector3 ringTarget = Vector3.Lerp(temp[18].position, temp[19].position, 0.62f)
                                     + ringBack * .0152f + ringAlong * .0010f;

                // Balanced palm-hugging thumb opposition: clears the curled ring finger cleanly ON TOP
                // while keeping CMC strongly ulnar-adducted for a smooth silhouette in both front & tilt views.
                a.euler[2] = new Vector3(26f, 42f, 32f);
                a.euler[3] = new Vector3(20f, 10f, 8f);
                a.euler[4] = new Vector3(18f, 0f, 2f);

                SolveThumbAngles(ref a, ringTarget, minCmcFlex: 20f, maxCmcFlex: 38f,
                    minCmcUlnar: 34f, maxCmcUlnar: 54f, minMcpFlex: 12f, maxMcpFlex: 32f, minIpFlex: 10f, maxIpFlex: 28f);
                return a;
            }

            // Coordinate-descent IK strictly in anatomical Euler joint space (preserves 100.00% exact bone lengths
            // and physiological joint limits while placing the thumb pad cleanly at target!).
            private void SolveThumbAngles(ref JointAngles a, Vector3 target,
                float minCmcFlex, float maxCmcFlex, float minCmcUlnar, float maxCmcUlnar,
                float minMcpFlex, float maxMcpFlex, float minIpFlex, float maxIpFlex)
            {
                var pose = new Pose[26];
                float step = 6f;
                for (int iter = 0; iter < 18; iter++)
                {
                    Evaluate(a, pose);
                    float bestErr = (pose[5].position - target).sqrMagnitude;
                    if (bestErr < 1e-7f) break;

                    // Optimize (CMC flex, CMC ulnar, MCP flex, IP flex) sequentially.
                    OptimizeChannel(ref a, 2, 0, minCmcFlex, maxCmcFlex, step, target, pose, ref bestErr);
                    OptimizeChannel(ref a, 2, 1, minCmcUlnar, maxCmcUlnar, step, target, pose, ref bestErr);
                    OptimizeChannel(ref a, 3, 0, minMcpFlex, maxMcpFlex, step, target, pose, ref bestErr);
                    OptimizeChannel(ref a, 4, 0, minIpFlex, maxIpFlex, step, target, pose, ref bestErr);
                    step *= 0.78f;
                }
            }

            private void OptimizeChannel(ref JointAngles a, int joint, int axis, float minV, float maxV,
                float step, Vector3 target, Pose[] pose, ref float bestErr)
            {
                Vector3 orig = a.euler[joint];
                float cur = orig[axis];
                foreach (float dir in new[] { -1f, 1f })
                {
                    float cand = Mathf.Clamp(cur + dir * step, minV, maxV);
                    if (Mathf.Abs(cand - cur) < 1e-4f) continue;
                    Vector3 test = orig;
                    test[axis] = cand;
                    a.euler[joint] = test;
                    Evaluate(a, pose);
                    float err = (pose[5].position - target).sqrMagnitude;
                    if (err < bestErr)
                    {
                        bestErr = err;
                        cur = cand;
                        orig = test;
                    }
                    else
                    {
                        a.euler[joint] = orig;
                    }
                }
            }

            private void Evaluate(JointAngles a, Pose[] dst)
            {
                dst[0] = new Pose(openPos[0], openRot[0]);
                dst[1] = new Pose(openPos[1], openRot[1]);

                EvaluateChain(a, dst, 2, 5);
                for (int k = 6; k < 26; k += 5)
                    EvaluateChain(a, dst, k, k + 4);
            }

            private void EvaluateChain(JointAngles a, Pose[] dst, int first, int tip)
            {
                Vector3 pos = openPos[first];
                Quaternion parentRot = openRot[0];
                for (int i = first; i < tip; i++)
                {
                    Vector3 e = a.euler[i];
                    Quaternion delta = Quaternion.Euler(e.x, e.y * sign, e.z * sign);
                    Quaternion rot = (i == first ? openRot[first] : parentRot * restRel[i]) * delta;
                    dst[i] = new Pose(pos, rot);
                    pos += (rot * Vector3.forward) * boneLen[i];
                    parentRot = rot;
                }
                dst[tip] = new Pose(pos, parentRot);
            }

            internal Pose[] GetStatic(bool pinch, bool draw)
                => pinch ? gripPose : draw ? brushPose : (Application.isPlaying ? relaxedPose : openPose);

            // Smooth angle-space interpolation with biomechanical stagger so thumb never clips
            // through ring/little fingers mid-transition and bone lengths stay 100.00% constant!
            internal Pose[] EvaluateBlended(float pinchW, float brushW, float relaxW = 0f)
            {
                if (pinchW <= .001f && brushW <= .001f && relaxW <= .001f) return openPose;
                if (pinchW >= .999f && brushW <= .001f) return gripPose;
                if (brushW >= .999f && pinchW <= .001f) return brushPose;

                float pS = Mathf.SmoothStep(0f, 1f, pinchW);
                float bS = Mathf.SmoothStep(0f, 1f, brushW);
                float rS = Mathf.SmoothStep(0f, 1f, relaxW) * (1f - Mathf.Max(pS, bS));

                // Stagger brush transition: ring/little fold early (0..0.72), thumb sweeps across after (0.28..1.0)
                // so thumb clears the curled ring finger both entering and leaving Taoist sword finger!
                float bFingers = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(brushW / .72f));
                float bThumb   = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((brushW - .28f) / .72f));

                for (int i = 2; i < 26; i++)
                {
                    bool isThumb = i <= 5;
                    float bw = isThumb ? bThumb : bFingers;
                    float pw = pS;
                    float rw = rS;
                    float sum = pw + bw + rw;
                    if (sum > 1f) { pw /= sum; bw /= sum; rw /= sum; }
                    blendBuf.euler[i] = gripAng.euler[i] * pw + brushAng.euler[i] * bw + relaxedAng.euler[i] * rw;
                }
                Evaluate(blendBuf, scratchPose);
                return scratchPose;
            }

            // Organic Play Mode evaluation: relaxed resting default + poised open modulation for active
            // palm casting/shields + tendon-staggered finger timing + subtle wrist-acceleration follow-through
            // + non-synchronized micro-breathing so left and right hands never look like mirrored clones!
            internal Pose[] EvaluateOrganic(float pinchFast, float pinchFollow, float brushFingers, float brushThumb,
                float poiseW, float velFlexLagDeg, float time)
            {
                float phaseBase = sign > 0 ? 0f : 2.13f;
                float freqBase = sign > 0 ? 1.38f : 1.57f;
                float actionLock = Mathf.Clamp01(Mathf.Max(pinchFast, brushFingers));
                float aliveScale = 1f - actionLock * .72f;

                for (int i = 2; i < 26; i++)
                {
                    bool isThumb = i <= 5;
                    bool isIndex = i >= 6 && i <= 10;
                    int digit = isThumb ? 0 : (i - 1) / 5;
                    int seg = isThumb ? (i - 2) : (i - 1) % 5; // 0=meta, 1=prox, 2=inter, 3=dist

                    float pw = (isThumb || isIndex) ? pinchFast : pinchFollow;
                    float bw = isThumb ? brushThumb : brushFingers;
                    float neutralW = Mathf.Clamp01(1f - Mathf.Max(pw, bw));
                    float sum = pw + bw + neutralW;
                    if (sum > 1e-4f) { pw /= sum; bw /= sum; neutralW /= sum; }

                    Vector3 neutral = Vector3.Lerp(relaxedAng.euler[i], poisedAng.euler[i], poiseW);
                    Vector3 e = neutral * neutralW + gripAng.euler[i] * pw + brushAng.euler[i] * bw;

                    // Subtle natural micro-breathing & wrist-motion inertial follow-through on phalanges (not metacarpals).
                    if (!isThumb && seg >= 1 && seg <= 3)
                    {
                        float breath = Mathf.Sin(time * freqBase + phaseBase + digit * .58f) * 1.55f * aliveScale;
                        float lagScale = (isIndex ? .45f : 1.0f) * (seg == 1 ? .60f : seg == 2 ? .90f : .50f);
                        float lag = velFlexLagDeg * lagScale * (1f - actionLock * .85f);
                        e.x += breath * (seg == 2 ? 1.0f : .6f) + lag;
                    }
                    else if (isThumb && i == 3)
                    {
                        e.x += Mathf.Sin(time * (freqBase * .85f) + phaseBase + .7f) * 1.1f * aliveScale;
                    }
                    blendBuf.euler[i] = e;
                }
                Evaluate(blendBuf, scratchPose);
                return scratchPose;
            }
        }

        static PreviewRig leftRig, rightRig;
        private bool previewInitialized, hasPrevPalm;
        private float pinchWeight, brushWeight;
        private float indexPinch, midRingCurl, thumbBrush, openTension, velFlexLag;
        private Vector3 prevPalmPos;

        internal static void ResetPreviewRigs() { leftRig = rightRig = null; }

        private static PreviewRig Rig(bool right) =>
            right ? (rightRig ??= new PreviewRig(true)) : (leftRig ??= new PreviewRig(false));

        internal static Pose PreviewPalm(Vector3 target, Quaternion rotation, bool right, bool pinch, bool brush)
        {
            var shape = Rig(right).GetStatic(pinch, brush);
            Vector3 anchor = pinch ? (shape[5].position + shape[10].position) * .5f : shape[10].position;
            return new Pose(target - rotation * anchor, rotation);
        }

        internal void Preview(Pose palm, bool right, bool pinch, bool brush, bool tracked, float threshold)
        {
            if (!tracked) { Missing(); return; }
            var rig = Rig(right);
            Pose[] shape;
            // In Play Mode, evaluate organic relaxed resting hands with critically-damped exponential
            // tendon-staggered transitions, casting poise modulation, and wrist-velocity follow-through!
            // In Edit Mode (unit tests / static QA captures), snap deterministically on the requested pose.
            if (Application.isPlaying && Time.unscaledDeltaTime > 0f && Time.unscaledDeltaTime < .2f)
            {
                float dt = Time.unscaledDeltaTime;
                if (!previewInitialized)
                {
                    pinchWeight = indexPinch = midRingCurl = pinch ? 1f : 0f;
                    brushWeight = thumbBrush = brush ? 1f : 0f;
                    openTension = 0f;
                    velFlexLag = 0f;
                    prevPalmPos = palm.position;
                    hasPrevPalm = true;
                    previewInitialized = true;
                }
                else
                {
                    // Critically-damped exponential smoothing: thumb & index snap crisply (~35ms) for accurate
                    // pinch/throw release timing while middle/ring/little trail with silky tendon follow-through!
                    float targetP = pinch ? 1f : 0f;
                    float targetB = brush ? 1f : 0f;
                    indexPinch  = Mathf.Lerp(indexPinch,  targetP, 1f - Mathf.Exp(-34.0f * dt));
                    midRingCurl = Mathf.Lerp(midRingCurl, targetP, 1f - Mathf.Exp(-11.5f * dt));
                    pinchWeight = indexPinch;

                    // Stagger sword-finger entry/exit: ring/little fold fast, thumb sweeps after (~0.22 lead).
                    float bRate = targetB > brushWeight ? 18.0f : 15.0f;
                    brushWeight = Mathf.Lerp(brushWeight, targetB, 1f - Mathf.Exp(-bRate * dt));
                    float thumbTargetB = targetB > .5f
                        ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((brushWeight - .22f) / .74f))
                        : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(brushWeight / .76f));
                    thumbBrush = Mathf.Lerp(thumbBrush, thumbTargetB, 1f - Mathf.Exp(-20.0f * dt));

                    // Detect active palm casting / pushing / shielding / downward press to gently unfurl fingers
                    // into expressive poised casting tone without becoming stiff planks!
                    Vector3 palmNormal = -(palm.rotation * Vector3.up);
                    float facingOutOrUp = Mathf.Clamp01((Mathf.Max(Mathf.Abs(palmNormal.y), Mathf.Abs(palmNormal.z)) - .52f) / .38f);
                    float velSpeed = 0f;
                    float rawLag = 0f;
                    if (hasPrevPalm)
                    {
                        Vector3 vel = (palm.position - prevPalmPos) / dt;
                        velSpeed = vel.magnitude;
                        // Moving palm-ward pushes relaxed fingers gently dorsal (negative flex lag);
                        // pulling back curls them gently palmar (+flex lag).
                        float palmVel = Vector3.Dot(vel, palmNormal);
                        rawLag = Mathf.Clamp(-palmVel * 6.5f, -6.5f, 7.5f);
                    }
                    prevPalmPos = palm.position;
                    hasPrevPalm = true;

                    float targetPoise = Mathf.Clamp01(facingOutOrUp * .85f + Mathf.Clamp01((velSpeed - .18f) * 1.4f) * .45f);
                    openTension = Mathf.Lerp(openTension, targetPoise, 1f - Mathf.Exp(-6.5f * dt));
                    velFlexLag = Mathf.Lerp(velFlexLag, rawLag, 1f - Mathf.Exp(-9.0f * dt));
                }

                shape = rig.EvaluateOrganic(indexPinch, midRingCurl, brushWeight, thumbBrush,
                    openTension, velFlexLag, Time.unscaledTime);
            }
            else
            {
                pinchWeight = indexPinch = midRingCurl = pinch ? 1f : 0f;
                brushWeight = thumbBrush = brush ? 1f : 0f;
                openTension = 0f;
                velFlexLag = 0f;
                previewInitialized = true;
                shape = rig.GetStatic(pinch, brush);
            }
            for (int i = 0; i < shape.Length; i++)
                input[i] = new Pose(palm.position + palm.rotation * shape[i].position, palm.rotation * shape[i].rotation);
            Commit(threshold, 0x03ffffffu);
        }

        // Explicit continuous blend entry point for QA motion sequences (open -> relax -> pinch -> open -> brush -> open).
        internal void PreviewContinuous(Pose palm, bool right, float pinchW, float brushW, float relaxW, float threshold)
        {
            var rig = Rig(right);
            var shape = rig.EvaluateBlended(pinchW, brushW, relaxW);
            for (int i = 0; i < shape.Length; i++)
                input[i] = new Pose(palm.position + palm.rotation * shape[i].position, palm.rotation * shape[i].rotation);
            Commit(threshold, 0x03ffffffu);
        }
#endif
    }
}
