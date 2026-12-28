using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Hands;

namespace TaoistMagicAcademy.Core
{
    // R01 is imported by glTFast at edit time. Both authored skins use the
    // XR Hands joint order, with each bone's +Z pointing to the next joint
    // and +Y pointing dorsally (out the back of the hand / fingernail normal).
    //
    // Unified driver for BOTH real PICO XR Hands tracking and Editor Preview:
    //  - Preserves exact Hunyuan R01 rest bone lengths (zero finger stretching on real devices)
    //  - Extracts physiologically clamped axial twist / thumb pronation from tracked joint rotations
    //  - Applies gentle length-preserving pinch contact closure for real-device pad-to-pad accuracy
    //  - Smoothly distributes forearm swing & wrist roll so cuff and left wooden beads stay solid
    internal sealed class SilkHand
    {
        private const string Folder = "StoryProps/R01Hands/";
        private const int JointCount = 26;
        private static readonly int Opacity = Shader.PropertyToID("_Opacity");
        private static readonly int[] ParentIndex =
        {
            -1, 0,
            0, 2, 3, 4,
            0, 6, 7, 8, 9,
            0, 11, 12, 13, 14,
            0, 16, 17, 18, 19,
            0, 21, 22, 23, 24
        };

        private readonly Transform[] bones = new Transform[JointCount];
        private readonly Vector3[] rest = new Vector3[JointCount];
        private readonly Quaternion[] axes = new Quaternion[JointCount];
        private readonly float[] restLen = new float[JointCount];
        private readonly Quaternion[] restRel = new Quaternion[JointCount];
        private readonly float palmMeasure;
        private readonly Transform root;
        private readonly SkinnedMeshRenderer view;
        private readonly Material finish;
        private readonly bool right;
        private readonly float sign;

        // Working buffers to avoid per-frame GC allocations on PICO mobile.
        private readonly Vector3[] solvedPos = new Vector3[JointCount];
        private readonly Quaternion[] solvedRot = new Quaternion[JointCount];
        private bool hasSmoothedCuff;
        private Quaternion smoothedCuff;
        private readonly RobeSleeve sleeve = new RobeSleeve();

        internal static Mesh Skin(bool right)
        {
            string name = right ? "R01_Right" : "R01_Left";
            Mesh mesh = null;
            foreach (var candidate in Resources.LoadAll<Mesh>(Folder + "R01_Hands"))
                if (candidate.name == name) mesh = candidate;
            if (!mesh || mesh.bindposeCount != JointCount ||
                !mesh.HasVertexAttribute(VertexAttribute.BlendWeight) ||
                !mesh.HasVertexAttribute(VertexAttribute.Tangent))
                throw new InvalidOperationException("Invalid R01 hand skin: " + name);

            return mesh;
        }

        internal SilkHand(Transform parent, Shader shader, bool right)
        {
            this.right = right;
            sign = right ? 1f : -1f;
            Mesh mesh = Skin(right);
            root = new GameObject(right ? "Right Silk Hand" : "Left Silk Hand").transform;
            root.SetParent(parent, false);
            var inverseBind = mesh.bindposes;
            for (int j = 0; j < JointCount; j++)
            {
                Matrix4x4 frame = inverseBind[j].inverse;
                rest[j] = frame.GetColumn(3);
                axes[j] = Quaternion.LookRotation(frame.GetColumn(2), frame.GetColumn(1));

                // Sibling joints prevent any accidental scale accumulation down a finger.
                bones[j] = new GameObject(XRHandJointIDUtility.FromIndex(j).ToString()).transform;
                bones[j].SetParent(root, false);
                bones[j].SetLocalPositionAndRotation(rest[j], axes[j]);
            }

            for (int j = 0; j < JointCount; j++)
            {
                int p = ParentIndex[j];
                restRel[j] = p >= 0 ? Quaternion.Inverse(axes[p]) * axes[j] : axes[j];
                bool isTip = j >= 5 && j % 5 == 0;
                if (j >= 2 && !isTip) restLen[j] = Vector3.Distance(rest[j], rest[j + 1]);
            }

            palmMeasure = Measure(rest[0], rest[7], rest[12], rest[17]);
            finish = new Material(shader) { name = mesh.name };
            finish.SetTexture("_BaseMap", Load("Albedo"));
            finish.SetTexture("_RobeWeave", Load("RobeWeave"));
            finish.SetTexture("_BumpMap", Load("Normal"));
            finish.SetTexture("_MetallicGlossMap", Load("MetalRough"));
            view = root.gameObject.AddComponent<SkinnedMeshRenderer>();
            view.enabled = false;
            view.sharedMesh = mesh;
            view.bones = bones;
            view.rootBone = root;
            view.sharedMaterial = finish;
            view.quality = SkinQuality.Bone4;
            // Account for the shader-driven upper arm even when the wrist is beyond the frustum.
            view.localBounds = new Bounds(Vector3.zero, Vector3.one * 3.8f);
            view.shadowCastingMode = ShadowCastingMode.Off;
            view.receiveShadows = false;
            view.lightProbeUsage = LightProbeUsage.Off;
            view.reflectionProbeUsage = ReflectionProbeUsage.Off;
            view.skinnedMotionVectors = false;
        }

        // Fingers and the 5th metacarpal flex independently during palm cupping.
        // Derive hand scale strictly from the anatomically rigid central palm frame (Wrist, Index, Middle, Ring MCP).
        private static float Measure(Vector3 wrist, Vector3 index, Vector3 middle, Vector3 ring)
            => Vector3.Distance(index, ring) + Vector3.Distance(wrist, index) + Vector3.Distance(wrist, middle);

        private static Texture2D Load(string texture)
        {
            var map = Resources.Load<Texture2D>(Folder + texture);
            if (!map) throw new InvalidOperationException("Missing R01 texture: " + texture);
            return map;
        }

        internal void Dispose()
        {
            UnityEngine.Object.Destroy(finish);
        }

        internal void Render(HandSample sample, Transform head, float visibility)
        {
            float alpha = visibility * sample.Visibility;
            if (alpha < .005f)
            {
                view.enabled = false;
                hasSmoothedCuff = false;
                sleeve.Reset();
                return;
            }
            if (sample.Fresh)
            {
                Pose palm = sample[XRHandJointID.Palm];
                Vector3 trackedWrist = sample[XRHandJointID.Wrist].position;
                float size = Mathf.Clamp(Measure(trackedWrist, sample.At(7), sample.At(12), sample.At(17))
                                         / palmMeasure, .79f, 1.24f);

                // Keep wrist anchored accurately relative to palm so wrist skin & beads never stretch.
                Vector3 restWrist = palm.position + palm.rotation * ((rest[0] - rest[1]) * size);
                Vector3 wrist = restWrist + Vector3.ClampMagnitude(trackedWrist - restWrist, .006f * size);

                root.SetPositionAndRotation(wrist, palm.rotation);
                root.localScale = Vector3.one * size;

                // Forearm direction inferred from head/shoulder. Limit swing and softly track wrist roll
                // so the dark-teal cuff and rigid left wooden bracelet never twist-pinch or detach.
                Vector3 elbow = head.position + head.right * (right ? .225f : -.225f) + Vector3.down * .42f;
                Vector3 forearm = wrist - elbow;
                Quaternion wristRot = sample[XRHandJointID.Wrist].rotation;
                if (Quaternion.Dot(wristRot, palm.rotation) < 0f)
                    wristRot = new Quaternion(-wristRot.x, -wristRot.y, -wristRot.z, -wristRot.w);
                Quaternion cuff = Quaternion.Slerp(palm.rotation, wristRot, .72f);
                if (forearm.sqrMagnitude > .0001f)
                {
                    Quaternion swing = Quaternion.FromToRotation(cuff * Vector3.forward, forearm);
                    cuff = Quaternion.RotateTowards(Quaternion.identity, swing, 54f) * cuff;
                }
                if (Application.isPlaying && hasSmoothedCuff && Time.unscaledDeltaTime > 0f && Time.unscaledDeltaTime < .15f)
                    cuff = Quaternion.Slerp(smoothedCuff, cuff, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
                smoothedCuff = cuff;
                sleeve.Fit(finish, head, sign, wrist, cuff, size);
                hasSmoothedCuff = true;

                solvedPos[0] = wrist;
                solvedRot[0] = cuff;
                solvedPos[1] = palm.position;
                solvedRot[1] = palm.rotation;

                Drive(sample, palm, size, 2, 5);
                for (int k = 6; k < JointCount; k += 5)
                    Drive(sample, palm, size, k, k + 4);

                // On real devices where user finger ratios differ slightly from the R01 scan,
                // apply gentle length-preserving pad closure when thumb and index approach pinch.
                RefineRealPinchContact(sample, size);

                for (int j = 0; j < JointCount; j++)
                    bones[j].SetPositionAndRotation(solvedPos[j], solvedRot[j]);
            }
            finish.SetFloat(Opacity, alpha);
            view.enabled = true;
        }

        private void Drive(HandSample hand, Pose palm, float size, int first, int tip)
        {
            bool isThumb = first == 2;
            Vector3 restStart = palm.position + palm.rotation * ((rest[first] - rest[1]) * size);
            bool hasFirst = hand.TryPose(XRHandJointIDUtility.FromIndex(first), out _);
            Vector3 start = hasFirst
                ? restStart + Vector3.ClampMagnitude(hand.At(first) - restStart, (isThumb ? .007f : .005f) * size)
                : restStart;

            Quaternion frame = palm.rotation;
            for (int i = first; i < tip; i++)
            {
                Vector3 rawFrom = (i == first && !hasFirst) ? start : hand.At(i);
                Vector3 rawTo = hand.At(i + 1);
                Vector3 delta = rawTo - rawFrom;
                float distance = delta.magnitude;

                Quaternion reference = i == first
                    ? palm.rotation * axes[i]
                    : frame * restRel[i];

                if (distance > .0005f)
                {
                    Vector3 dir = delta / distance;
                    Quaternion swing = Quaternion.FromToRotation(reference * Vector3.forward, dir) * reference;
                    float twistDeg = ResolveAxialTwist(hand, palm, swing, dir, i, isThumb);
                    frame = Quaternion.AngleAxis(twistDeg, dir) * swing;

                    // Preserve exact Hunyuan R01 bone lengths on real devices so fingers never
                    // stretch like rubber or collapse into each other when user proportions differ.
                    float segLen = restLen[i] * size;
                    Vector3 end = start + dir * segLen;

                    solvedPos[i] = start;
                    solvedRot[i] = frame;
                    start = end;
                }
                else
                {
                    frame = reference;
                    solvedPos[i] = start;
                    solvedRot[i] = frame;
                    start += (frame * Vector3.forward) * (restLen[i] * size);
                }
            }
            solvedPos[tip] = start;
            solvedRot[tip] = frame;
        }

        private float ResolveAxialTwist(HandSample hand, Pose palm, Quaternion swingFrame, Vector3 dir, int joint, bool isThumb)
        {
            // Read tracked 6DoF joint rotation whenever available and aligned with the bone vector.
            // Both real OpenXR XRHandSubsystem and our upgraded Editor PreviewRig provide valid joint rotations.
            var id = XRHandJointIDUtility.FromIndex(joint);
            if (hand.TryPose(id, out Pose trackedPose) &&
                Quaternion.Angle(trackedPose.rotation, palm.rotation) > 1.5f)
            {
                Vector3 trackedFwd = trackedPose.rotation * Vector3.forward;
                if (Vector3.Dot(trackedFwd, dir) > .72f)
                {
                    Quaternion aligned = Quaternion.FromToRotation(trackedFwd, dir) * trackedPose.rotation;
                    float measured = Vector3.SignedAngle(swingFrame * Vector3.up, aligned * Vector3.up, dir);
                    if (isThumb)
                    {
                        // Allow generous physiological pronation toward palm (+sign) while blocking wild roll flips.
                        float signed = measured * sign;
                        float clamped = joint == 2
                            ? Mathf.Clamp(signed, -22f, 82f)
                            : joint == 3
                                ? Mathf.Clamp(signed, -20f, 40f)
                                : Mathf.Clamp(signed, -15f, 22f);
                        return clamped * sign;
                    }
                    else
                    {
                        float limit = (joint % 5 == 1) ? 16f : (joint % 5 == 2) ? 14f : 8f;
                        return Mathf.Clamp(measured, -limit, limit);
                    }
                }
            }

            // Fallback when a legacy replay or simplified provider supplies only joint positions:
            // infer natural biomechanical thumb pronation from CMC/MCP opposition across the palm.
            if (isThumb && (joint == 2 || joint == 3))
            {
                Vector3 localDir = Quaternion.Inverse(palm.rotation) * dir;
                float palmarDrop = Mathf.Clamp01((-localDir.y - .12f) / .58f);
                float crossPalm = Mathf.Clamp01((localDir.x * sign + .30f) / .85f);
                float pronation = Mathf.Clamp01(palmarDrop * .62f + crossPalm * .52f);
                return sign * (joint == 2 ? pronation * 30f : pronation * 8f);
            }
            return 0f;
        }

        private void RefineRealPinchContact(HandSample hand, float size)
        {
            // Only activates when real tracked thumb & index tips approach contact AND retargeted FK
            // tips differ from the tracked gap (e.g. a real player whose fingers are slightly shorter/longer).
            // Strictly rotates existing joints without changing any bone length.
            float trackedGap = Vector3.Distance(hand.At(5), hand.At(10));
            if (trackedGap > .028f * size) return;

            float visualGap = Vector3.Distance(solvedPos[5], solvedPos[10]);
            if (Mathf.Abs(visualGap - trackedGap) < .0016f * size) return;

            float blend = 1f - Mathf.SmoothStep(.012f * size, .028f * size, trackedGap);
            Vector3 desiredMid = Vector3.Lerp((solvedPos[5] + solvedPos[10]) * .5f, hand.Contact, blend * .75f);
            Vector3 thumbDirToIndex = (solvedPos[10] - solvedPos[5]).normalized;
            if (thumbDirToIndex.sqrMagnitude < .5f) return;

            float targetHalfGap = Mathf.Lerp(visualGap, trackedGap, blend) * .5f;
            Vector3 thumbTarget = desiredMid - thumbDirToIndex * targetHalfGap;
            Vector3 indexTarget = desiredMid + thumbDirToIndex * targetHalfGap;

            // 3 iterations of small-angle CCD on distal + intermediate joints (strictly length-preserving).
            for (int iter = 0; iter < 3; iter++)
            {
                NudgeChainTip(3, 5, thumbTarget, 12f);
                NudgeChainTip(4, 5, thumbTarget, 15f);
                NudgeChainTip(8, 10, indexTarget, 12f);
                NudgeChainTip(9, 10, indexTarget, 15f);
            }
        }

        private void NudgeChainTip(int pivot, int tip, Vector3 target, float maxDeg)
        {
            Vector3 origin = solvedPos[pivot];
            Vector3 toTip = solvedPos[tip] - origin;
            Vector3 toTarget = target - origin;
            if (toTip.sqrMagnitude < 1e-6f || toTarget.sqrMagnitude < 1e-6f) return;

            Quaternion delta = Quaternion.FromToRotation(toTip, toTarget);
            delta = Quaternion.RotateTowards(Quaternion.identity, delta, maxDeg);
            for (int k = pivot; k <= tip; k++)
            {
                solvedPos[k] = origin + delta * (solvedPos[k] - origin);
                solvedRot[k] = delta * solvedRot[k];
            }
        }
    }
}
