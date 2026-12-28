using System;
using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.Level2;
using TaoistMagicAcademy.Level3;
using UnityEngine;
using Object = UnityEngine.Object;

// Integration inputs only. Observe the gameplay state and move the simulated
// palms and head. Never invoke a bus action, director method or stamp event.
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static class StoryDuelFlightInput
{
    public static bool Drew { get; private set; }
    public static bool ReturnedPrize { get; private set; }
    public static bool PreciseGuard { get; private set; }
    public static int GuardBeats { get; private set; }
    public static bool WaveCleared { get; private set; }
    public static bool ThunderBoosted { get; private set; }
    static float heldAt = -1, pointAt = -1, lateral;
    static Vector3 strokeEnd;
    static Quaternion strokeBasis;
    static float forwardReach;
    static int pointFrames;
    public static int ChallengeHits { get; private set; }
    public static int DodgeCount { get; private set; }
    public static bool EnhancedBoost { get; private set; }
    public static bool SkywayPassed { get; private set; }
    static float skywayBegan = -1f, skywayLast;
    static int observedRolls;
    static bool crossedCut;
    // Right with the body before the lap, right with hands in the former left window,
    // left twice in free glide, right during the push, left over the cut, right in pursuit.
    static readonly int[] rollSides = { 1, 1, -1, -1, 1, -1, 1 };

    static DefenseDuelStoryDirector duel;
    static DefenseDuelController defense;
    static EnemyDuelCaster caster;
    static FlightStoryDirector flight;
    static FlyingSwordSplineRig rig;
    static Transform arc, paper, seat;
    static int stage = -1;
    static float began, castAt = -1, stroke, pinchAt = -1, boxAt = -1, releaseAt = -1;
    static double firstPinch;
    static float flightCueAt, followUpAt, missAt = -1;
    static string flightShot, flightCue;
    static Vector3 caughtPoint;
    static bool wentLeft, wentRight;
    static bool handedOver, sawSummon, sawBlade, pushHeld;
    static float summonStart;
    static Vector3 offered, headStart;
    static readonly Vector2[] bolt = {
        new(.045f,.141f),new(-.066f,-.012f),new(.066f,.012f),new(-.048f,-.172f)
    };

    public static void Step(StoryFlow flow, StoryPlayback player, TaoistHandPoseDetector hands, float now, float promptAge)
    {
        if (flow.Chapter == 2)
        {
            if (!duel)
            {
                duel = Object.FindAnyObjectByType<DefenseDuelStoryDirector>();
                defense = Object.FindAnyObjectByType<DefenseDuelController>();
                caster = Object.FindAnyObjectByType<EnemyDuelCaster>();
            }
            if (duel && defense && caster && InDuel(player,hands,now)) return;
        }
        else if (flow.Chapter == 3)
        {
            if (!rig) rig = Object.FindAnyObjectByType<FlyingSwordSplineRig>();
            if (!flight) flight = Object.FindAnyObjectByType<FlightStoryDirector>();
            if (flight && rig && InFlight(player,hands,now)) return;
        }
        StoryPlayCheck.Rest(hands);
    }

    static float Age(int current, float now)
    {
        if (stage != current)
        {
            began = now;
            stage = current;
        }
        return now-began;
    }

    static bool InDuel(StoryPlayback p, TaoistHandPoseDetector hands, float now)
    {
        float t = Age((int)duel.CurrentStage,now);
        switch (duel.CurrentStage)
        {
            case DefenseStoryStage.Waiting_Unity1_BaguaReflect:
                if (t>14) throw new Exception($"Guard stopped at beat {defense.GuardBeats}, misses {defense.GuardMisses}");
                if (!arc) arc = GameObject.Find("BaguaTrace")?.transform;
                if (!arc) return false;
                if (!arc.gameObject.activeInHierarchy)
                {
                    if (heldAt < 0) heldAt = now;
                    // Hold the first arc, miss the first lateral curve on purpose,
                    // then follow the new direction without redrawing the seal.
                    float side = defense.GuardBeats == 1 && defense.GuardMisses > 0 ? defense.AttackSide : 0;
                    lateral = Mathf.MoveTowards(lateral,side*.14f,.45f*Time.unscaledDeltaTime);
                    float thrust = defense.GuardBeats == 2 ?
                        Mathf.SmoothStep(0,.129f,(.326f-caster.SecondsToImpact)/.227f) : 0;
                    float ready = Mathf.SmoothStep(0,1,(now-heldAt)/.45f);
                    float sway = Mathf.Sin(now * 2.1f);
                    Vector3 middle = arc.position + arc.rotation*new Vector3(lateral,.16f-.14f*ready,thrust);
                    var spread = arc.right*(.057f+.07f*ready);
                    // Classic organic Tai Chi / Bagua martial guard: slight left-right lead/height asymmetry
                    // and gently cupped inward wrists rather than mirrored flat parallel glass-wall hands!
                    Vector3 rOff = arc.rotation * new Vector3(0f,  .014f + .005f * sway,  .018f);
                    Vector3 lOff = arc.rotation * new Vector3(0f, -.014f - .005f * sway, -.012f);
                    var rOut = arc.rotation * Quaternion.Euler(-76f + 2f * sway, -12f, -15f);
                    var lOut = arc.rotation * Quaternion.Euler(-74f - 2f * sway,  12f,  15f);
                    hands.PreviewHands(TaoistHandPoseDetector.PreviewPalm(middle+spread+rOff,rOut,true),
                        TaoistHandPoseDetector.PreviewPalm(middle-spread+lOff,lOut,false));
                    return true;
                }
                if (caster.StoryProjectile && castAt < 0) castAt = now;
                float phase = .62f * Mathf.SmoothStep(0,1,(t-.43f)/.75f);
                if (castAt >= 0) phase = Mathf.Lerp(.62f,1,Mathf.Clamp01((now-castAt)/.48f));
                float a = phase*Mathf.PI;
                Vector3 delta = Vector3.right * (.026f+.148f*Mathf.Sin(a));
                Vector3 center = arc.position-Vector3.up*(.17f*Mathf.Cos(a));
                var rPalm = arc.rotation * Quaternion.Euler(-78f, -11f, -14f);
                var lPalm = arc.rotation * Quaternion.Euler(-76f,  11f,  14f);
                Vector3 asym = arc.rotation * new Vector3(0f, .012f, .014f);
                hands.PreviewHands(
                    Approach(TaoistHandPoseDetector.PreviewPalm(center+arc.rotation*delta+asym,rPalm,true),true,t/.42f),
                    Approach(TaoistHandPoseDetector.PreviewPalm(center-arc.rotation*delta-asym,lPalm,false),false,(t-.04f)/.42f));
                if (t>6) throw new Exception("Two palm arcs did not raise the shield");
                return true;
            case DefenseStoryStage.Playing_D02_ReflectAndProfStepUp:
                if (defense.GuardMisses!=1 || defense.GuardBeats!=3)
                    throw new Exception($"Expected one lateral retry before D02, got {defense.GuardMisses} misses and {defense.GuardBeats} guards");
                if (GuardBeats==0) Debug.Log("[StoryCheck] Held the seal, missed and recovered a side block, then countered the heavy spell.");
                GuardBeats = defense.GuardBeats;
                PreciseGuard = defense.PreciseGuard;
                return false;
            case DefenseStoryStage.Waiting_Unity2_ThunderBreak:
                if (t>7) throw new Exception("Tracked lightning did not break the ward");
                if (defense.DrawingComplete)
                {
                    // The guide is hidden when the paper forms. Continue from
                    // the tracked stroke endpoint in world space, not its mesh.
                    if (pointAt<0)
                    {
                        pointAt = now;
                        strokeEnd = hands.RightIndexTipPose.position;
                        strokeBasis = p.Head.rotation;
                    }
                    float elapsed = now-pointAt;
                    if (elapsed>.57f) return false;
                    float push = Mathf.SmoothStep(0,.128f,(elapsed-.064f)/.24f);
                    Vector3 point = strokeEnd + strokeBasis*Vector3.forward*push;
                    var pose = TaoistHandPoseDetector.PreviewPalm(point,strokeBasis*Quaternion.Euler(-16,-24,-36),true,false,true);
                    hands.PreviewHands(pose,StoryPlayCheck.RestPalm(false),brush:true);
                    if (hands.IsRightHandTracked && hands.IsRightSwordFinger && !hands.IsRightPinching)
                    {
                        pointFrames++;
                        float reach = Vector3.Dot(hands.RightIndexTipPose.position-strokeEnd,strokeBasis*Vector3.forward);
                        forwardReach = Mathf.Max(forwardReach,reach);
                    }
                    return true;
                }
                if (!paper) paper = GameObject.Find("TalismanGuideOverlay")?.transform;
                if (!paper || t<.54f) return false;
                int leg = Mathf.Min(2,(int)stroke);
                var mark = Vector2.Lerp(bolt[leg],bolt[leg+1],stroke-leg);
                var eye = p.Head.position;
                var depth = Vector3.Dot(paper.position-eye,paper.forward);
                if (depth<.16f) return false;
                Vector3 tip = eye+(paper.TransformPoint(mark)-eye)*(.5f/depth);
                // Approach diagonally so the fingertips lead the stroke without
                // covering the stencil with the back of the right hand.
                var pen = TaoistHandPoseDetector.PreviewPalm(tip,paper.rotation*Quaternion.Euler(-16,-24,-36),true,false,true);
                float sweep = Mathf.SmoothStep(0,1,(t-.92f)/.265f);
                var left = new Pose(p.Head.TransformPoint(new Vector3(-.119f-.196f*sweep,-.127f,.418f)),
                    p.Head.rotation*Quaternion.Euler(-66,10,18));
                var wave = Approach(left,false,Mathf.Min((t-.54f)/.33f,(1.66f-t)/.42f));
                hands.PreviewHands(Approach(pen,true,(t-.54f)/.34f),wave,brush:true,
                    rightTracked:stroke<1.32f || stroke>1.43f);
                if (t>.88f) stroke += Mathf.Min(.12f,Time.unscaledDeltaTime/.39f);
                stroke = Mathf.Min(3,stroke);
                return true;
            case DefenseStoryStage.Playing_D03_DropWandShock:
                if (stroke < 2.50f) throw new Exception("Shield advanced without a complete hand stroke");
                WaveCleared = defense.WaveCleared;
                ThunderBoosted = defense.ThunderBoosted;
                if (!Drew) Debug.Log($"[StoryCheck] Single stroke after a brief occlusion, wave dispelled {WaveCleared}, sword-finger boost {ThunderBoosted}, reach {forwardReach:F3} m in {pointFrames} tracked frames.");
                Drew = true;
                return false;
            case DefenseStoryStage.Waiting_Unity3_ReturnWand:
                if (t<.32f) return false;
                if (t>5) throw new Exception("Wand remained on the table");
                Vector3 toward = Vector3.ProjectOnPlane(defense.WandRecipient-defense.WandPickup,Vector3.up).normalized;
                offered = defense.WandPickup + (toward*.184f+Vector3.up*.139f)*Mathf.SmoothStep(0,1,(t-1.04f)/.8f);
                HandsAt(hands,offered,t>.89f,(t-.32f)/.48f);
                return true;
            case DefenseStoryStage.Playing_D04_ApplauseAndStamp:
                if (handedOver) return false;
                if (p.Prompt.Contains("松开手指") && releaseAt<0) releaseAt = now+.56f;
                handedOver = releaseAt>=0 && now>=releaseAt;
                HandsAt(hands,offered,!handedOver);
                return true;
        }
        return false;
    }

    static Pose Approach(Pose target,bool right,float time)
    {
        if (time >= 1) return target;
        var start = StoryPlayCheck.RestPalm(right);
        float blend = Mathf.SmoothStep(0,1,Mathf.Clamp01(time));
        Vector3 arc = Vector3.up * (Mathf.Sin(blend * Mathf.PI) * .022f);
        return new Pose(Vector3.Lerp(start.position,target.position,blend) + arc,
            Quaternion.Slerp(start.rotation,target.rotation,blend));
    }

    static void HandsAt(TaoistHandPoseDetector hands,Vector3 point,bool closed,float approach=1)
    {
        var right = TaoistHandPoseDetector.PreviewPalm(point,Quaternion.Euler(-14,-18,-42),true,closed);
        hands.PreviewHands(Approach(right,true,approach),StoryPlayCheck.RestPalm(false),closed);
    }

    static bool Race(StoryPlayback p, TaoistHandPoseDetector hands, float now)
    {
        if (flightShot != p.ShotId)
        {
            flightShot = p.ShotId;
            flightCue = null;
            p.Head.localPosition = headStart;
            followUpAt = -1;
        }
        if (flightCue == null)
        {
            if (string.IsNullOrEmpty(p.Prompt)) return false;
            flightCue = p.Prompt;
            flightCueAt = now;
        }
        float t = now-flightCueAt;
        float lean = Mathf.SmoothStep(0,1,(t-.21f)/.44f)*Mathf.SmoothStep(1,0,(t-1.15f)/.62f);
        bool dive = flightShot=="E13_E15", tower = flightShot=="E16_E18";
        Vector3 axis = dive ? Vector3.down : tower ? Vector3.right :
            flightShot=="E11_E12" ? Vector3.left : Vector3.zero;
        float bank = flightShot == "E09_E10" || flightShot == "E19_E21" ? Bank(t,1.96f,2.94f) : 0;
        p.Head.localPosition = headStart+axis*(.107f*lean)+Vector3.right*bank;
        if (flightShot=="E11_E12") return false;
        if (dive || tower)
        {
            if (followUpAt<0 && (p.Prompt=="推掌超车" || p.Prompt=="剑指横扫")) followUpAt=now;
            if (followUpAt<0) return false;
            t = now-followUpAt;
        }
        if (tower)
        {
            var tip = p.Head.position + new Vector3(Mathf.SmoothStep(.233f,.012f,(t-.55f)/.59f),-.045f,.49f);
            var brush = TaoistHandPoseDetector.PreviewPalm(tip,Quaternion.Euler(-16,-22,-36),true,false,true);
            var reach = Mathf.SmoothStep(0,1,t/.43f)*Mathf.SmoothStep(1,0,(t-1.23f)/.48f);
            hands.PreviewHands(Approach(brush,true,reach),StoryPlayCheck.RestPalm(false),brush:reach>.68f);
            return true;
        }
        return Push(p,hands,t,dive);
    }

    static bool Push(StoryPlayback p, TaoistHandPoseDetector hands, float t, bool singleHand)
    {
        float thrust = Mathf.SmoothStep(0,1,(t-.60f)/.32f);
        float lift = Mathf.SmoothStep(0,1,t/.39f)*Mathf.SmoothStep(1,0,(t-1.16f)/.48f);
        Vector3 center = p.Head.position+new Vector3(0,-.196f,.276f+.23f*thrust);
        var right = new Pose(center+new Vector3(.161f,.012f,.012f),Quaternion.Euler(-75,-12,-14));
        var left = new Pose(center+new Vector3(-.161f,-.010f,-.010f),Quaternion.Euler(-74,12,14));
        hands.PreviewHands(Approach(right,true,lift),singleHand ? StoryPlayCheck.RestPalm(false) : Approach(left,false,lift));
        return true;
    }

    static float Bank(float t, float start, float end) =>
        .155f*Mathf.SmoothStep(0,1,(t-start)/.30f)*Mathf.SmoothStep(1,0,(t-end)/.32f);

    static void CheckRolls(StoryPlayback p)
    {
        if (flight.FlightRolls != observedRolls)
        {
            if (observedRolls >= rollSides.Length || flight.FlightRolls != observedRolls+1 ||
                flight.RollDirection != rollSides[observedRolls] || !flight.Rolling)
                throw new Exception($"Unexpected roll {flight.FlightRolls} side={flight.RollDirection} on {p.ShotId}");
            observedRolls++;
            Debug.Log($"[StoryCheck] Free roll {observedRolls} on {p.ShotId} at {p.PlaybackTime:F2}s side={flight.RollDirection}");
        }
        if (p.ShotId == "E13_E15" && p.IsPlaying && p.PlaybackTime > .06 && p.PlaybackTime < .50 &&
            observedRolls == 6 && flight.Rolling && flight.RollDirection == -1)
            crossedCut = true;
    }

    // Follow the lap clock independently of the changing gesture prompt.
    static bool Skyway(StoryPlayback p, TaoistHandPoseDetector hands, float now)
    {
        if (p.ShotId != "E12_Lap" || !p.IsPlaying || !p.Visible)
            throw new Exception($"Missing filmed lap during skyway: {p.ShotId}");
        if (skywayBegan < 0)
        {
            if (flightShot != "E11_E12" || ChallengeHits != 2)
                throw new Exception($"Unexpected skyway entry after {flightShot}, hits={ChallengeHits}");
            skywayBegan = now;
        }
        float seconds = flight.SkywaySeconds;
        if (seconds > .2f && Math.Abs(seconds - p.PlaybackTime) > .2)
            throw new Exception($"Lap gestures out of sync: cue={seconds:F2}s, video={p.PlaybackTime:F2}s");
        if (seconds < skywayLast || SkywayPassed || ChallengeHits != 2)
            throw new Exception($"Skyway restarted or changed the original race score at {seconds:F2}s");
        skywayLast = seconds;
        if (seconds < 12.4f && p.Prompt.Length != 0)
            throw new Exception($"Unexpected roll prompt at {seconds:F2}s: {p.Prompt}");
        if ((seconds < 12.6f && flight.LapSprint) || (seconds >= 14f && !flight.LapSprint))
            throw new Exception($"Sprint mistimed at {seconds:F2}s");
        if ((seconds < 1.1f && observedRolls != 1) ||
            (seconds > 2.6f && seconds < 4 && observedRolls != 2) ||
            (seconds > 5.2f && seconds < 7 && observedRolls != 3) ||
            (seconds > 8.2f && seconds < 12.4f && observedRolls != 4) ||
            (seconds > 14 && seconds < 17 && observedRolls != 5))
            throw new Exception($"Unexpected cumulative roll count {observedRolls} at lap {seconds:F2}s");

        // The first left lean lasts longer than a full roll. Reset, then lean left again.
        float bank = -Bank(seconds,4.2f,6.45f)-Bank(seconds,7.10f,7.94f)
            +Bank(seconds,12.64f,13.70f)-Bank(seconds,17.06f,17.79f);
        p.Head.localPosition = headStart + Vector3.right*bank;
        if (seconds >= 12.4f && seconds < 14.5f) return Push(p,hands,seconds-12.4f,false);
        float t = seconds-1.1f;
        if (t < 0 || t > 2.1f) return false;
        float lift = Mathf.SmoothStep(0,1,t/.42f)*Mathf.SmoothStep(1,0,(t-1.55f)/.5f);
        float reach = Mathf.SmoothStep(0,1,(t-.60f)/.50f);
        var center = p.Head.position + new Vector3(0,-.10f,.38f);
        var spread = new Vector3(.21f,-.09f*reach,0);
        hands.PreviewHands(Approach(new Pose(center+spread,Quaternion.Euler(8,-12,-16)),true,lift),
            Approach(new Pose(center-spread,Quaternion.Euler(6,12,16)),false,lift));
        return true;
    }

    static void SummonHand(Transform eye, TaoistHandPoseDetector hands, bool pinch, float forward = 0)
    {
        float sign = StoryHallCharmsInput.LeftOnly ? -1f : 1f;
        var pose = new Pose(eye.position + new Vector3(sign*.195f,-.16f,.30f+forward), Quaternion.Euler(-65,-12*sign,-16*sign));
        StoryHallCharmsInput.Single(hands,pose,pinch);
    }

    static bool InFlight(StoryPlayback p, TaoistHandPoseDetector hands, float now)
    {
        float t = Age(32+(int)rig.CurrentStage,now);
        ChallengeHits = flight.ChallengeHits;
        EnhancedBoost = flight.EnhancedBoost;
        DodgeCount = rig.DodgeCount;
        var eye = p.Head;
        switch (rig.CurrentStage)
        {
            case FlightClassStage.WaitingForSummon:
            {
                if (!sawSummon)
                {
                    if (p.Prompt != "捏合手指，召唤飞剑") return false;
                    sawSummon = true;
                    summonStart = now;
                }
                float elapsed = now-summonStart;
                if (StoryHallCharmsInput.Timeout) hands.PreviewTrackingGap(1);
                else if (elapsed > .25f && elapsed < .44f) hands.PreviewTrackingGap(.14f);
                else SummonHand(eye,hands,elapsed > .88f);
                if (elapsed > (StoryHallCharmsInput.Timeout ? 21 : 2))
                    throw new Exception("Single-hand summon stalled");
                return true;
            }
            case FlightClassStage.SummoningSword:
                if (!sawSummon || (StoryHallCharmsInput.Timeout && now-summonStart < 19.8f))
                    throw new Exception("Unrequested or premature summon");
                sawBlade |= p.Prompt == "飞剑已召来" && GameObject.Find("FlyingSwordVisual");
                if (StoryHallCharmsInput.Timeout) hands.PreviewTrackingGap(1);
                else SummonHand(eye,hands,true);
                return true;
            case FlightClassStage.WaitingToStepOnSword:
                if (!sawBlade) throw new Exception("No hovering blade before professor reaction");
                headStart = eye.localPosition;
                if (t < .82f)
                {
                    // Continue the original grip through the film and thrust it forward.
                    if (StoryHallCharmsInput.Timeout) StoryPlayCheck.Rest(hands);
                    else SummonHand(eye,hands,true,Mathf.SmoothStep(0,.22f,(t-.22f)/.16f));
                    return true;
                }
                if (!pushHeld)
                {
                    pushHeld = true;
                    Debug.Log($"[StoryCheck] Sword hovered, E06 finished, no launch on held grip. Left={StoryHallCharmsInput.LeftOnly}, timeout={StoryHallCharmsInput.Timeout}.");
                }
                float push = Mathf.SmoothStep(0,1,(t-1.65f)/.235f);
                hands.PreviewHands(Approach(new Pose(eye.position+new Vector3(.142f,-.205f,.292f+push*.224f),
                    Quaternion.Euler(-74,-12,-16)),true,(t-.82f)/.43f),StoryPlayCheck.RestPalm(false));
                if (t>4) throw new Exception("Forward palm push failed to launch");
                return true;
            case FlightClassStage.SteppingOnSword:
                if (!pushHeld) throw new Exception("Unexpected launch from summon grip");
                return false;
            case FlightClassStage.FlyingChaseSnitch:
                CheckRolls(p);
                if (flight.InSkyway)
                {
                    began=now;
                    return Skyway(p,hands,now);
                }
                if (skywayBegan >= 0 && !SkywayPassed)
                {
                    float elapsed = now-skywayBegan;
                    if (!flight.LapSprint || observedRolls!=6 || Mathf.Abs(skywayLast-18f)>.25f || Mathf.Abs(elapsed-18f)>.5f)
                        throw new Exception($"Skyway incomplete: sprint={flight.LapSprint}, total rolls={observedRolls}, clock={skywayLast:F2}s, elapsed={elapsed:F2}s");
                    SkywayPassed = true;
                    Debug.Log($"[StoryCheck] Skyway passed: free rolls and sprint, elapsed={elapsed:F2}s.");
                }
                if (p.IsPlaying)
                {
                    began=now;
                    // ShotId changes before the first decoded frame starts the lap.
                    if (p.ShotId == "E12_Lap") return false;
                    return Race(p,hands,now);
                }
                if (!p.Prompt.Contains("抓住")) { began=now; return false; }
                if (!SkywayPassed || !crossedCut || observedRolls != rollSides.Length || flight.Rolling)
                    throw new Exception($"Incomplete free flight: lap={SkywayPassed} across cut={crossedCut} rolls={observedRolls}");
                var prize = rig.PrizePosition;
                if (rig.DynamicChase)
                {
                    wentLeft |= prize.x < eye.position.x - .087f;
                    wentRight |= wentLeft && prize.x > eye.position.x + .085f;
                    if (t>5) throw new Exception($"Chase failed to reverse or dodge: {wentLeft}/{wentRight}, misses {DodgeCount}");
                    if (DodgeCount==0 || now-missAt<.21f)
                    {
                        if (wentLeft && t>.69f && missAt<0) missAt=now;
                        HandsAt(hands,prize+Vector3.right*.158f,missAt>=0,t/.55f);
                        return true;
                    }
                    // Open first, then follow the actual moving mesh to the right.
                    if (!wentRight || t<2.03f || now-missAt<.75f)
                    {
                        HandsAt(hands,prize + Vector3.right*Mathf.SmoothStep(.158f,0,(now-missAt-.21f)/.57f),false);
                        return true;
                    }
                }
                if (t>.94f && pinchAt<0)
                {
                    pinchAt = now;
                    caughtPoint = prize;
                    firstPinch = Time.realtimeSinceStartupAsDouble;
                }
                if (pinchAt>=0 && now-pinchAt>.45f) throw new Exception("Prize did not react to pinch");
                HandsAt(hands,prize,pinchAt>=0,t/.76f);
                return true;
            case FlightClassStage.SnitchCaughtComplete:
                HandsAt(hands,caughtPoint,true);
                return true;
            case FlightClassStage.ReturningSnitch:
                if (boxAt<0)
                {
                    if (pinchAt<0) throw new Exception("Case shown before first tracked pinch");
                    boxAt = now;
                    double elapsed = Time.realtimeSinceStartupAsDouble-firstPinch;
                    Debug.Log($"[StoryCheck] Pinch to interactive case {elapsed*1000:F0} ms.");
                    if (elapsed>.5) throw new Exception("Flight catch response took >500 ms");
                    seat = GameObject.Find("Flight_PrizeCase")?.transform;
                }
                if (!seat || now-pinchAt>3) throw new Exception("Prize failed to return to the open case");
                Vector3 aim = seat.position+new Vector3(0,.079f,-.063f);
                // Carry it around the professor's face on the way to the case.
                float travel = Mathf.SmoothStep(0,1,t/1.09f);
                Vector3 arc = Vector3.right*(.159f*Mathf.Sin(travel*Mathf.PI));
                HandsAt(hands,Vector3.Lerp(caughtPoint,aim,travel)+arc,t<1.28f);
                return true;
            case FlightClassStage.SnitchReturned:
                if (!ReturnedPrize && boxAt>=0)
                {
                    ReturnedPrize = true;
                    Debug.Log($"[StoryCheck] Prize placed by hand. {ChallengeHits} flight challenges hit.");
                }
                return false;
        }
        return false;
    }

}
