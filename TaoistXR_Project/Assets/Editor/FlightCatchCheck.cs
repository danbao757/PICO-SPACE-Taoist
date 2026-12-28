using System;
using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.Level3;
using UnityEngine;

public static class FlightCatchCheck
{
    // E19's gold centre is (743,622) in 1440-square source coordinates.
    private static Vector3 Ray => Quaternion.Euler(-12.25f, 2.875f, 0) * Vector3.forward;

    public static void Run()
    {
        Vector3 prize = Ray * .52f;
        bool Hits(Vector3 tip) => FlyingSwordSplineRig.HitsFilmedPrize(tip, prize, .42f);
        if (!Hits(prize) || !Hits(prize + Vector3.right * .18f) ||
            !Hits(Ray * .31f) || !Hits(Ray * .76f + Vector3.right * .05f))
            throw new Exception("Missed a reachable pinch on the filmed prize.");
        if (Hits(Vector3.zero) || Hits(-prize) || Hits(Ray * .90f) ||
            Hits(prize + Vector3.right * .24f) || Hits(Ray * .76f + Vector3.right * .22f) ||
            FlyingSwordSplineRig.HitsFilmedPrize(prize, prize, 0f))
            throw new Exception("Out-of-reach or off-target pinch caught the filmed prize.");
        Debug.Log("[StoryCheck] Flight prize depth and off-target checks passed.");
        CheckWingCut();
        CheckMovingPrize(prize);
    }

    private static void CheckWingCut()
    {
        // Upper vane tips on the last E19 frame, measured in the 1600 x 1000,
        // 78-degree review camera. Check both sides after a fresh cut and a replay.
        var path = new WingedChase();
        var heading = Quaternion.Euler(-11.75f, 2.75f, 0);
        var center = heading * Vector3.forward * .52f;
        float focal = 500f / Mathf.Tan(39f * Mathf.Deg2Rad);
        foreach (int hz in new[] { 24, 72, 90 })
        foreach (bool boost in new[] { false, true })
        {
            path.Start(Vector3.zero, center, boost);
            path.Move(Vector3.zero, 0);
            CheckTips();
            path.Move(Vector3.zero, 1f / hz);
            CheckTips();
            for (int i = 1; i < hz / 2; ++i) path.Move(Vector3.zero, 1f / hz);

            void CheckTips()
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var wing = Quaternion.Euler(0, -side * path.WingSweep, -side * path.WingBeat);
                    // Offsets in metres from the hinge in SkyPrize.glb.
                    var tip = Vector3.right * (.0225f * side) + wing * new Vector3(.04126f * side, .02298f, .0017f);
                    var p = path.Position + heading * path.Rotation * tip * path.Scale;
                    var pixel = new Vector2(800 + focal * p.x / p.z, 500 - focal * p.y / p.z);
                    var target = side < 0 ? new Vector2(671, 300) : new Vector2(995, 304);
                    if (Vector2.Distance(pixel, target) > 4f)
                        throw new Exception($"E19 wing tip at {pixel} instead of {target} at {hz} Hz, boost={boost}");
                }
            }
        }
        Debug.Log("[StoryCheck] E19 wing positions matched on entry and replay at 24/72/90 Hz.");
    }

    private static void CheckMovingPrize(Vector3 start)
    {
        var path = new WingedChase();
        foreach (bool boosted in new[] { false, true })
        foreach (int hz in new[] { 24, 72, 90 })
        {
            var origin = new Vector3(.18f,1.54f,.09f);
            path.Start(origin,start,boosted);
            var previous = origin + start;
            bool left = false, right = false, pause = false;
            float pauseTime = 0;
            for (int i=0;i<3*hz;i++)
            {
                path.Move(origin,1f/hz);
                Vector3 point = path.Position - origin;
                if (point.z < .33f || point.z > .58f || Mathf.Abs(point.x) > .26f ||
                    Vector3.Distance(previous,path.Position) > 1.2f/hz)
                    throw new Exception($"Discontinuous or unreachable chase at {hz} Hz");
                left |= point.x < -.11f;
                right |= left && point.x > .13f;
                if (right && (path.Position-previous).magnitude*hz < .05f)
                    pauseTime += 1f/hz;
                else pauseTime = 0;
                pause |= pauseTime>.35f;
                previous = path.Position;
            }
            if (!pause) throw new Exception($"Missing left dodge, right reversal or catch pause at {hz} Hz");
        }
        if (!WingedChase.Hits(start+Vector3.right*.05f,start,0) ||
            WingedChase.Hits(start+Vector3.right*.09f,start,0) ||
            !WingedChase.Hits(start+Vector3.right*.09f,start,3) ||
            WingedChase.Hits(start+Vector3.forward*.16f,start,8))
            throw new Exception("Dynamic capture should ease after misses without catching at the wrong depth");
        Debug.Log("[StoryCheck] Moving prize reversal, pause, reach and accuracy passed at 24/72/90 Hz.");
    }

    // Exercise a real tracked-hand path, without directly invoking rig actions.
    public static void PinchPrize(StoryPlayback player, TaoistHandPoseDetector hand)
    {
        Apply(hand, player.Head.position + Ray * .76f, true);
    }

    public static void PlacePrize(TaoistHandPoseDetector hand, bool release)
    {
        var box = GameObject.Find("Flight_PrizeCase");
        if (!box) throw new Exception("Missing case for the hand release.");
        Apply(hand, box.transform.position + new Vector3(0, .065f, -.035f), !release);
    }

    private static void Apply(TaoistHandPoseDetector hand, Vector3 tip, bool pinch)
    {
        hand.IsReplayOverride = true;
        hand.ApplyReplayHandState(true, new Pose(tip - Vector3.forward * .075f, Quaternion.identity),
            new Pose(tip, Quaternion.identity), false, false, Pose.identity, Pose.identity, rightPinching: pinch);
    }
}
