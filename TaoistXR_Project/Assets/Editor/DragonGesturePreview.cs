using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.Intro;
using UnityEngine;

// Feed poses through the same joint sampler as the headset. No gameplay events.
[Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
internal static partial class DragonGesturePreview
{
    private static Vector3 aim;

    internal static void Drive(DragonOpening dragon, Transform head,
        TaoistHandPoseDetector hands)
    {
        if (!hands || !head) return;
        float t = dragon.Seconds;
        float Ease(float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));
        Pose Reach(Pose rest, Pose goal, float weight) => new Pose(
            Vector3.Lerp(rest.position, goal.position, weight),
            Quaternion.Slerp(rest.rotation, goal.rotation, weight));

        // Simulate the spectator looking up as the dragon rears. Never move an XR camera.
        if (!UnityEngine.XR.XRSettings.isDeviceActive)
        {
            float pitch = 12f * (Ease(.35f, 1.35f) - Ease(1.55f, 2.9f)) +
                          17f * (Ease(11.45f, 13.3f) - Ease(15.25f, 17.78f));
            head.localRotation = Quaternion.Euler(-pitch, 0, 0);
        }

        var guard = new Pose(head.TransformPoint(-.115f, -.055f, .43f),
            head.rotation * Quaternion.Euler(-77f, 13f, 16f));
        Pose left = Reach(StoryPlayCheck.RestPalm(false), guard, Ease(3.23f, 3.75f) - Ease(6.6f, 7.05f));

        // Deliberately miss high and left, then lower the casting hand for the first
        // block. Later intercept live projectiles and track the exposed weak point.
        bool intercept = t >= 6.55f && dragon.Orb != Vector3.zero;
        Vector3 target = intercept ? dragon.Orb :
            t >= 6.55f && dragon.Exposed ? dragon.Heart : dragon.HeadTarget;
        var tip = head.TransformPoint(.16f, -.058f, .55f);
        if (target == Vector3.zero) target = head.position + head.forward * 5;
        target = Vector3.Lerp(target, head.TransformPoint(-3.6f, 3.7f, 4f), Ease(2.44f, 2.575f) - Ease(3.27f, 3.72f));
        Vector3 bearing = (target - tip).normalized;
        float response = 1 - Mathf.Exp(-Time.unscaledDeltaTime * (intercept ? 24 : 11));
        aim = t < .3f || aim == Vector3.zero ? bearing : Vector3.Slerp(aim, bearing, response);
        var pointing = Quaternion.LookRotation(aim, head.up)
            * Quaternion.Euler(0, 0, -32) * Quaternion.Euler(-5.93f, 3.36f, 0);
        var point = TaoistHandPoseDetector.PreviewPalm(tip, pointing, true, false, true);
        float reach = Ease(.50f, .91f) - Ease(3.25f, 3.65f) + Ease(6.35f, 6.79f) - Ease(15.75f, 16.27f);
        Pose right = Reach(StoryPlayCheck.RestPalm(true), point, reach);

        // Pull in, open the palm, thrust once, then return to the pointing pose.
        float hitAt = t < 11 ? 9.5f : 13.35f;
        float push = Ease(hitAt - .53f, hitAt - .21f) - Ease(hitAt + .2f, hitAt + .52f);
        float thrust = Ease(hitAt - .15f, hitAt + .15f);
        var strike = new Pose(head.TransformPoint(.16f - .06f * thrust, -.18f + .095f * thrust,
            .255f + .245f * thrust), head.rotation * Quaternion.Euler(-74f, -9f, -14f));
        right = Reach(right, strike, push);
        var grip = TaoistHandPoseDetector.PreviewPalm(head.TransformPoint(.17f, -.012f, .48f),
            head.rotation * Quaternion.Euler(-38f,-37f,-18f),true,true);
        float gather = Ease(10.34f, 10.66f) - Ease(11.34f, 11.64f);
        right = Reach(right, grip, gather);
        bool brush = reach > .74f && push < .27f && gather < .38f;
        hands.PreviewHands(right, left, rightPinch: t >= 10.54f && t < 11.36f, brush: brush);
    }
}
