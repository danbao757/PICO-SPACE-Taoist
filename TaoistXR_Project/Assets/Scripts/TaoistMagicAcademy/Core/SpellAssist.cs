using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

namespace TaoistMagicAcademy.Core
{
    internal enum SpellDemo { Pinch, PalmUp, Lower }

    [System.Serializable]
    internal sealed class SpellThresholds
    {
        [Tooltip("增强、放宽、强辅助、自动完成的可操作秒数")]
        public Vector4 stages = new Vector4(5, 10, 15, 20);
        [Tooltip("普通、放宽、强辅助的拇指食指距离（米）")]
        public Vector3 pinch = new Vector3(.038f, .046f, SpellAssist.WidePinch);
        [Tooltip("掌心朝上分量，1 代表完全朝上")]
        public Vector3 palm = new Vector3(.38f, .19f, .03f);
        [Tooltip("允许头部或视线偏离目标的角度")]
        public Vector3 gaze = new Vector3(24, 38, 60);
        [Range(0, .6f)] public float gazeGrace = .32f;
    }

    // One instance per playable window. No subscriptions, no input sent to the global gesture bus.
#if UNITY_EDITOR
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    internal sealed class SpellAssist
    {
        internal const float WidePinch = .052f;
#if UNITY_EDITOR
        internal static System.Func<float> PreviewDelta;
#endif
        readonly StoryPlayback story;
        readonly TaoistHandPoseDetector hands;
        readonly SpellThresholds settings;
        int previousFrame = -2;
        float lastLook = -10;
        bool leftOpen, rightOpen;
        public float Seconds { get; private set; }
        public float Delta { get; private set; }
        public bool Enhanced => Seconds >= settings.stages.x;
        public bool Relaxed => Seconds >= settings.stages.y;
        public bool Strong => Seconds >= settings.stages.z;
        public bool Expired => Seconds >= settings.stages.w;
        public bool Looking => Seconds - lastLook <= settings.gazeGrace;
        public bool LeftPinch { get; private set; }
        public bool RightPinch { get; private set; }
        public bool Pinch => LeftPinch || RightPinch;

        public SpellAssist(StoryPlayback movie, TaoistHandPoseDetector detector)
        {
            story = movie;
            hands = detector;
            settings = hands ? hands.spellThresholds : new SpellThresholds();
        }

        float Threshold(Vector3 levels) => Strong ? levels.z : Relaxed ? levels.y : levels.x;

        public bool PalmUp(bool right)
        {
            if (!hands || !(right ? hands.Right : hands.Left).Fresh) return false;
            Vector3 normal = right ? hands.RightPalmNormal : hands.LeftPalmNormal;
            return normal.y >= Threshold(settings.palm);
        }

        bool Close(HandSample sample, ref bool open)
        {
            if (!sample.Fresh)
            {
                if (!sample.Tracked) open = false;
                return false;
            }
            float distance = Vector3.Distance(sample[XRHandJointID.ThumbTip].position,
                sample[XRHandJointID.IndexTip].position);
            float gap = Threshold(settings.pinch);
            if (distance > gap + .007f && !sample.Pinching) open = true;
            if (!open || (!sample.Pinching && distance > gap)) return false;
            open = false;
            return true;
        }

        static bool Present()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Application.isFocused) return false;
            var hmd = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!hmd.isValid || (hmd.TryGetFeatureValue(CommonUsages.userPresence, out bool worn) && !worn)) return false;
            var xr = XRGeneralSettings.Instance;
            if (xr && xr.Manager && xr.Manager.activeLoader is OpenXRLoaderBase)
                return OpenXRUtility.IsSessionFocused && OpenXRUtility.IsUserPresent;
#endif
            return true;
        }

        public bool Tick(Vector3 worldTarget, SpellDemo demo, bool eligible = true)
        {
            LeftPinch = RightPinch = false;
            Delta = 0f;
            if (!eligible || !story || !story.Head || !story.AcceptsSpellInput || !Present())
            {
                Hide();
                leftOpen = rightOpen = false;
                lastLook = -10;
                previousFrame = -2;
                return false;
            }
            // A skipped frame, a long load or returning from standby cannot consume the timeout.
            // In a fixed-rate capture the offline encoder can block for many
            // display frames. Match the playable frame clock, as the films do.
            float frame = Time.unscaledDeltaTime;
#if UNITY_EDITOR
            if (StoryReviewCapture.UsesFrameClock) frame = Time.deltaTime;
#endif
            if (previousFrame == Time.frameCount - 1 && frame < .25f) Delta = frame;
#if UNITY_EDITOR
            if (!Application.isPlaying && PreviewDelta != null) Delta = PreviewDelta();
#endif
            previousFrame = Time.frameCount;
            Seconds += Delta;
            var direction = (worldTarget - story.Head.position).normalized;
            float facing = Vector3.Dot(story.Head.forward, direction);
            if (story.Aim) facing = Mathf.Max(facing, Vector3.Dot(story.Aim.forward, direction));
            if (facing >= Mathf.Cos(Threshold(settings.gaze) * Mathf.Deg2Rad)) lastLook = Seconds;
            if (hands)
            {
                LeftPinch = Close(hands.Left, ref leftOpen);
                RightPinch = Close(hands.Right, ref rightOpen);
            }
            story.Guide(worldTarget, demo, Seconds, Enhanced);
            return true;
        }

        public void Hide()
        {
            if (story) story.HideGuide();
        }
    }
}
