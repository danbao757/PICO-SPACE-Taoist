using System;
using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.Level2;
using UnityEngine;

// The integration pass supplies tracked poses only. It never sends ThunderSlash,
// launches a projectile or advances the director.
public static class ThunderGestureCheck
{
    private static readonly Vector2[] Bolt = {
        new(.045f,.141f), new(-.066f,-.012f), new(.066f,.012f), new(-.048f,-.172f)
    };
    private static readonly Vector2[] Natural = {
        new(.056f,.136f), new(-.040f,-.030f), new(.058f,.021f), new(-.016f,-.146f)
    };

    public static void Run()
    {
        CheckDefense();
        var eye = new GameObject("Trace test eye") { hideFlags = HideFlags.HideAndDontSave }.transform;
        var guide = new GameObject("Trace test guide") { hideFlags = HideFlags.HideAndDontSave }.transform;
        try
        {
            eye.SetPositionAndRotation(new Vector3(-.4f,1.57f,.38f),Quaternion.Euler(8,27,-6));
            void Check(string label, Vector2[] path, bool accepted, float depth=.5f, int samples=16,
                       float gap=0f, float drift=0f)
            {
                guide.SetPositionAndRotation(eye.TransformPoint(new Vector3(.2f,-.125f,1.15f)),eye.rotation);
                guide.localScale = 1.19f*Vector3.one;
                var trace = new TalismanTrace();
                trace.Reset();
                float time = 0;
                for (int i=0; i<=(path.Length-1)*samples; i++)
                {
                    int leg = Mathf.Min(i/samples,path.Length-2);
                    Vector2 point = Vector2.Lerp(path[leg],path[leg+1],(float)(i-leg*samples)/samples);
                    float reach = depth + drift*Mathf.Sin(i*Mathf.PI/samples);
                    Vector3 tip = eye.TransformPoint((new Vector3(.2f,-.125f,1.15f)+(Vector3)point*1.19f)*(reach/1.15f));
                    if (i==samples && gap>0) trace.Pause(time+=gap);
                    trace.Sample(eye,guide,tip,time+=1f/72f);
                }
                if ((trace.Next==TalismanTrace.Step.Finished)!=accepted)
                    throw new InvalidOperationException($"Thunder stroke {label}: stopped at {trace.Next}");
            }
            Check("near",Bolt,true,.31f);
            Check("far",Bolt,true,.72f);
            Check("natural",Natural,true);
            Check("depth variation",Natural,true,drift:.065f);
            Check("brief loss",Bolt,true,gap:.09f);
            Check("sparse",Bolt,true,samples:2);
            Check("partial",new[]{Bolt[0],Bolt[1],Bolt[2]},false);
            Check("straight",new[]{Bolt[0],Bolt[3]},false);
            Check("centre line",new[]{new Vector2(0,.14f),new Vector2(0,-.17f)},false);
            Check("skip first corner",new[]{Bolt[0],Bolt[2],Bolt[3]},false);
            Check("bottom up",new[]{Bolt[3],Bolt[2],Bolt[1],Bolt[0]},false);
            Check("stale jump",Bolt,false,samples:1,gap:.5f);
            Check("too close",Bolt,false,depth:.15f);
            Debug.Log("[ThunderCheck] Passed 6 single-stroke cases and 7 rejected gestures.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(guide.gameObject);
            UnityEngine.Object.DestroyImmediate(eye.gameObject);
        }
    }

    private static void CheckDefense()
    {
        static void Guard(int beat, bool palms, float error, bool thrust, GuardOutcome result)
        {
            if (DefenseDuelController.JudgeGuard(beat,palms,error,thrust)!=result)
                throw new InvalidOperationException($"Wrong outcome for guard {beat+1} at {error:F3} m");
        }
        Guard(0,false,0,false,GuardOutcome.Miss);
        Guard(0,true,0,true,GuardOutcome.Block);
        Guard(1,true,.325f,false,GuardOutcome.Miss);
        Guard(1,true,.13f,false,GuardOutcome.Block);
        Guard(2,true,.24f,true,GuardOutcome.Miss);
        Guard(2,true,.08f,false,GuardOutcome.Reflect);
        Guard(2,true,.03f,true,GuardOutcome.Precise);

        var motion = new DuelMotion();
        bool Push(float z,float t) => motion.Advance(z,t,.055f,.35f);
        if (Push(.32f,0) || Push(.4f,.26f) || Push(.65f,.34f) || Push(.67f,.40f) || !Push(.73f,.48f))
            throw new InvalidOperationException("Counter motion accepted a gap, jump or jitter, or missed a real push");
        Debug.Log("[ThunderCheck] Three guard beats, ordinary and precise reflection, misses and tracking recovery passed.");
    }

    private static TaoistHandPoseDetector hands;
    private static float started, stroke, previousTime;
    private static int frame;
    private static bool previousOverride;

    public static void DriveFrame()
    {
        if (!hands)
        {
            hands = UnityEngine.Object.FindAnyObjectByType<TaoistHandPoseDetector>();
            if (!hands) throw new InvalidOperationException("Missing hand detector in the duel");
            previousOverride = hands.IsReplayOverride;
            hands.IsReplayOverride = true;
            started = previousTime = Time.unscaledTime;
            stroke = 0;
            frame = -1;
        }
        if (frame == Time.frameCount) return;
        frame = Time.frameCount;
        float elapsed = Time.unscaledTime-started;
        float dt = Time.unscaledTime-previousTime;
        previousTime = Time.unscaledTime;
        if (elapsed > 6f)
            throw new InvalidOperationException("Single tracked thunder stroke did not break the shield");
        if (elapsed < .65f) return;
        var stencil = GameObject.Find("TalismanGuideOverlay");
        if (!stencil || stroke>3f)
        {
            hands.ApplyReplayHandState(false,default,default,false,false,default,default);
            return;
        }

        int leg = Mathf.Min(2,(int)stroke);
        Vector3 local = Vector2.Lerp(Natural[leg], Natural[leg+1],stroke-leg);
        Transform guide = stencil.transform;
        Vector3 eye = StoryPlayback.Active.Head.position;
        Vector3 direction = guide.TransformPoint(local)-eye;
        // The desktop guide initially sits at 1.15 m, then anchors at the tip.
        float depth = Vector3.Dot(guide.position-eye,guide.forward);
        Vector3 tip = eye + direction*(.5f/depth);
        bool tracked = stroke<1.28f || stroke>1.43f; // 45 ms of obscured fingertips
        hands.ApplyReplayHandState(tracked,new Pose(tip-guide.forward*.09f,guide.rotation),
            new Pose(tip,guide.rotation),tracked,false,default,default);
        stroke = stroke >= 3f ? 4f : Mathf.Min(3f,stroke+Mathf.Min(.13f,dt/.30f));
    }

    public static void Stop()
    {
        if (hands)
        {
            hands.ApplyReplayHandState(false,default,default,false,false,default,default);
            hands.IsReplayOverride = previousOverride;
        }
        hands = null;
    }
}
