using System;
using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.Level1_Charms;
using UnityEngine;

// Author only eye and hand poses. The live directors decide whether a grab,
// release, return or spell actually succeeded. No bus or game-state writes.
public static class StoryHallCharmsInput
{
    private enum Move { Rest, Hang, Pair, Receive, Lift, Wig, Hat, Desk, Finish }
    private static Move move;
    private static float began, yaw, pitch;
    private static bool hung, exchanged, received, wig, hat, lowering, lifted, landed, bookGap;
    private static Transform book;
    internal static readonly bool LeftOnly = Array.IndexOf(Environment.GetCommandLineArgs(), "-spellLeft") >= 0;
    internal static readonly bool Timeout = Array.IndexOf(Environment.GetCommandLineArgs(), "-spellTimeout") >= 0;
    private static readonly bool BookPinch = Array.IndexOf(Environment.GetCommandLineArgs(), "-bookPinch") >= 0;
    private static readonly bool PalmHang = Array.IndexOf(Environment.GetCommandLineArgs(), "-palmHang") >= 0;

    internal static void Single(TaoistHandPoseDetector hands, Pose pose, bool pinch)
    {
        hands.PreviewHands(pose, pose, !LeftOnly && pinch, LeftOnly && pinch,
            rightTracked: !LeftOnly, leftTracked: LeftOnly);
    }
    public static bool HallPassed { get; private set; }
    public static bool BookPassed { get; private set; }
    public static bool CharmsPassed { get; private set; }
    private static CharmsClassController lesson;
    private static Transform felt, curls, feather;
    private static bool inverted, slipped, missedThrow, recalled, overthrown, recalledAgain, supported;
    private static float castHeight, arcRise;
    private static readonly bool PlaceWig = Array.IndexOf(Environment.GetCommandLineArgs(), "-wigPlace") >= 0;
    private static float initialWigHeight;
    private static bool wigReleased;

    private static void Start(Move next, float now)
    {
        if (move == next) return;
        move = next;
        began = now;
    }

    private static float Ease(float t, float a, float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
    private static Pose Reach(Pose target,float weight,bool right = true)
    {
        Pose start = StoryPlayCheck.RestPalm(right);
        float w = Mathf.Clamp01(weight);
        // Subtle natural curved wrist arc when lifting/lowering instead of a robotic straight line.
        Vector3 arc = Vector3.up * (Mathf.Sin(w * Mathf.PI) * .022f);
        return new Pose(Vector3.Lerp(start.position,target.position,w) + arc,
            Quaternion.Slerp(start.rotation,target.rotation,w));
    }

    public static void Step(StoryFlow flow, StoryPlayback player, TaoistHandPoseDetector hands,
        float now, float promptAge)
    {
        if (!hands) return;
        string cue = player.Prompt;
        if (flow.Chapter == 0)
        {
            Hall(player,hands,now,cue);
            return;
        }
        if (flow.Chapter == 1 && !CharmsPassed && lesson && lesson.KeptFeather)
        {
            if (!supported || !BookPassed || !feather || !feather.gameObject.activeInHierarchy)
                throw new Exception("C08 ended without seeing the left palm support the feather.");
            CharmsPassed = true;
            Debug.Log("[StoryCheck] C08 held feather on left palm and swept right palm down to settle the room.");
        }
        if (flow.Chapter == 1 && !player.IsPlaying && !flow.AwaitingChoice)
        {
            if (cue == "抬掌起羽" || cue == "右掌快抬") Start(Move.Lift,now);
            if (cue == "任选一件" && move != Move.Hat)
            {
                lesson = UnityEngine.Object.FindAnyObjectByType<CharmsClassController>();
                felt = GameObject.Find("C08_BlackHat").transform;
                curls = GameObject.Find("Silver curls").transform;
                Start(Move.Hat,now);
            }
            if (move == Move.Hat && hat && now - began > 4.95f) Start(Move.Wig,now);
            if (cue == "掌心朝上，托起古书" && move != Move.Desk)
            {
                if (PlaceWig)
                {
                    if (!inverted || !slipped || !hat || !wig || !wigReleased || arcRise > .02f)
                        throw new Exception($"C08 failed gentle placement. Hat {hat}, ready {wig}, released {wigReleased}, rise {arcRise:F3}");
                    Debug.Log($"[StoryCheck] C08 gently lowered curls {initialWigHeight-castHeight:F3}m, paused, released and seated. Rise {arcRise:F3}m.");
                }
                else
                {
                    if (!inverted || !slipped || !hat || !missedThrow || !recalled || !overthrown || !recalledAgain || !wig || arcRise < .045f)
                        throw new Exception($"C08 missed retry or arc. Inverted {inverted}, slip {slipped}, hat {hat}, miss {missedThrow}, recall {recalled}, overthrown {overthrown}, recalled again {recalledAgain}, wig {wig}, rise {arcRise:F3}");
                    Debug.Log($"[StoryCheck] C08 hat first: slipped upside down, twisted and seated. Missed, overshot, recalled twice and tossed curls with {arcRise:F3}m rise.");
                }
                Start(Move.Desk,now);
                book = GameObject.Find("C08_DeskBook").transform;
                if (!book) throw new Exception("Missing hovering book");
            }
            if (cue.Contains("还有你的作业") && move == Move.Desk)
            {
                if (!wig || !hat || !landed || (!Timeout && !BookPinch && (!lifted || !lowering || !bookGap)))
                    throw new Exception($"C08 book failed: lifted={lifted}, down={lowering}, loss={bookGap}, landed={landed}.");
                Debug.Log($"[StoryCheck] Book seated. Left={LeftOnly} pinch={BookPinch} timeout={Timeout}, supported={lifted}, gap={bookGap}.");
                BookPassed = true;
                Start(Move.Rest,now);
            }
            if (cue == "左掌托羽" && move != Move.Finish)
            {
                feather = GameObject.Find("C08_KeptFeather").transform;
                Start(Move.Finish,now);
            }
            if (move >= Move.Lift)
            {
                Classroom(player,hands,now - began,cue);
                return;
            }
        }
        else if (player.IsPlaying) Start(Move.Rest,now);
        StoryPlayCheck.Rest(hands);
    }

    private static void Hall(StoryPlayback player, TaoistHandPoseDetector hands, float now, string cue)
    {
        if (player.IsPlaying || player.ShotId != "HallArrival") { StoryPlayCheck.Rest(hands); return; }
        Transform head = player.Head;
        if (cue.Contains("戴蓝帽子")) { yaw = 46; pitch = -3; }
        if (cue.Contains("半个早上")) { yaw = 79; pitch = 36; }
        if (cue == "看向蓝帽画像，捏合手指") Start(Move.Hang,now);
        if (cue.Contains("讲悄悄话"))
        {
            var director=StoryFlow.Active.GetComponent<TaoistMagicAcademy.Intro.HallStoryDirector>();
            hung = director.PortraitHung && (Timeout ? director.AssistedHang : PalmHang ? director.PalmHung : director.PinchHung);
            if (!hung) throw new Exception("Unexpected portrait trigger or incomplete seating");
            yaw = 49; pitch = -3; Start(Move.Rest,now);
        }
        if (cue == "双手捏合") Start(Move.Pair,now);
        if (cue.Contains("挨着她坐") || cue.Contains("这是你的成绩单"))
        {
            yaw = 49; pitch = 0;
            Start(Move.Rest,now);
        }
        if (cue == "伸手接过") Start(Move.Receive,now);
        if (cue.Contains("放学钟响前"))
        {
            if (!HallPassed)
            {
                bool knock = StoryFlow.Active.GetComponent<TaoistMagicAcademy.Intro.HallStoryDirector>().WokeEarl;
                if (!hung || !exchanged || !received || !knock)
                    throw new Exception($"Gallery incomplete: hang {hung}, swap {exchanged}, knock {knock}, report {received}");
                HallPassed = true;
                Debug.Log($"[StoryCheck] Portrait, knock, exchange and report passed. Left={LeftOnly}, timeout={Timeout}, palm={PalmHang}.");
            }
            yaw = 9; pitch = 2;
            Start(Move.Rest,now);
        }
        float t = now - began;
        if (move == Move.Hang)
        {
            // Reproduce the reviewer's rightward look, then follow the live arrow.
            float look = Ease(t,.28f,.86f);
            yaw = Mathf.Lerp(105,79,look); pitch = Mathf.Lerp(17,36,look);
        }
        if (move==Move.Pair)
        {
            yaw=55; pitch=Mathf.Lerp(-12,-2,Ease(t,1.65f,2.14f));
        }
        head.rotation = Quaternion.RotateTowards(head.rotation,Quaternion.Euler(pitch,yaw,0),70*Time.unscaledDeltaTime);
        if (move == Move.Hang)
        {
            if (Timeout) hands.PreviewTrackingGap(1f);
            else
            {
                float sign = LeftOnly ? -1 : 1;
                var pose = new Pose(head.TransformPoint(.11f*sign,-.13f,.39f),
                    Quaternion.Euler(4,79,-sign * (PalmHang && t > 1.22f ? 147 : 39)));
                Single(hands,pose, !PalmHang && t >= 1.25f && t < 1.44f);
            }
            if (t > (Timeout ? 24 : 5)) throw new Exception("Portrait stalled at "+cue);
            return;
        }
        if (move == Move.Pair)
        {
            if (t<2.2f)
            {
                var tap = new Pose(head.TransformPoint(.018f,-.010f,.236f+.192f*Ease(t,.62f,.87f)),
                    head.rotation*Quaternion.Euler(1,-6,-47));
                hands.PreviewHands(Reach(tap,Ease(t,0,.34f)*(1-Ease(t,.98f,1.52f))),StoryPlayCheck.RestPalm(false));
                return;
            }
            t-=2.2f;
            float width = Mathf.Lerp(.202f,.091f,Ease(t,.74f,1.38f));
            bool pinch = t > .49f && t < 1.53f;
            Pose Palm(float sign) => TaoistHandPoseDetector.PreviewPalm(
                head.TransformPoint(sign * width,-.097f,.43f),head.rotation * Quaternion.Euler(0,-sign * 7,-sign * 62),sign > 0,pinch);
            float w = Ease(t,0,.44f) * (1-Ease(t,1.55f,1.85f));
            hands.PreviewHands(Reach(Palm(1),w),Reach(Palm(-1),w,false),pinch,pinch);
            exchanged |= pinch && cue == "向中间合拢" && width < .179f;
            if (t > 1.85f) Start(Move.Rest,now);
            return;
        }
        if (move == Move.Receive)
        {
            received = true;
            var right = new Pose(head.TransformPoint(.12f,-.185f,.24f + .18f * Ease(t,.22f,.80f)),
                head.rotation * Quaternion.Euler(-6,-14,-148));
            hands.PreviewHands(Reach(right,Ease(t,0,.36f)),StoryPlayCheck.RestPalm(false));
            return;
        }
        StoryPlayCheck.Rest(hands);
    }

    private static void Classroom(StoryPlayback player, TaoistHandPoseDetector hands, float t, string cue)
    {
        Transform head = player.Head;
        Pose left = StoryPlayCheck.RestPalm(false);
        if (move == Move.Lift)
        {
            float y = Mathf.Lerp(-.32f,-.065f,Ease(t % 2f,.83f,1.05f));
            var right = new Pose(head.position + new Vector3(.135f,y,.375f),Quaternion.Euler(-8,-16,-158));
            hands.PreviewHands(Reach(right,Ease(t,0,.47f)),left);
            return;
        }
        if (move == Move.Finish)
        {
            Pose support = new Pose(head.position + new Vector3(-.15f,-.20f,.385f),Quaternion.Euler(-9,10,156));
            float y = Mathf.Lerp(-.05f,-.316f,Ease(t,1.42f,1.64f));
            Pose press = new Pose(head.position + new Vector3(.153f,y,.414f),Quaternion.Euler(-10,-14,-18));
            hands.PreviewHands(Reach(press,Ease(t,.5f,1.16f)), Reach(support,Ease(t,.05f,.68f),false));
            if (lesson.HoldingFeather && cue == "右掌收屋")
            {
                Vector3 above = feather.position - hands.LeftPalmPose.position;
                supported |= above.y > .075f && above.magnitude < .20f;
            }
            if (t > 3 && !lesson.KeptFeather) throw new Exception("C08 failed to leave the feather afloat: " + cue);
            return;
        }
        if (move == Move.Hat)
        {
            head.rotation = Quaternion.RotateTowards(head.rotation,Quaternion.Euler(-13,29,0),68*Time.unscaledDeltaTime);
            bool retry = t >= 2.1f;
            bool pinch = retry ? t > 2.48f && t < 4.25f : t > .68f && t < 1.39f;
            float turn = Ease(t,2.65f,3.25f);
            float lower = retry ? Ease(t,3.24f,3.95f) : Ease(t,.87f,1.28f) * (1-Ease(t,1.47f,2.05f));
            var point = head.position + new Vector3(.28f,.207f - lower*.226f,.332f+lower*.037f);
            Pose right = TaoistHandPoseDetector.PreviewPalm(point,Quaternion.Euler(-12,35,-45-71*turn),true,pinch);
            hands.PreviewHands(Reach(right,Ease(t,0,.59f)*(1-Ease(t,4.31f,4.84f))),left,pinch);
            inverted |= felt.up.y < -.48f;
            slipped |= cue == "帽尖朝上";
            hat |= retry && cue == "松手扣帽" && felt.up.y > .52f;
            if (t > 6) throw new Exception("C08 failed to right the hat: " + cue);
            return;
        }
        if (move == Move.Wig)
        {
            head.rotation = Quaternion.RotateTowards(head.rotation,Quaternion.Euler(-9,7,0),68*Time.unscaledDeltaTime);
            if (PlaceWig)
            {
                // Lower gently, pause well beyond the toss window, then separate the fingers
                // with a small sideways movement. The wig must wait for a real release.
                bool held = t > .53f && t < 2.32f;
                var grip = head.position + new Vector3(.06f+.018f*Ease(t,2.15f,2.30f),
                    .18f-.09f*Ease(t,.80f,1.62f),.384f);
                Pose palm = TaoistHandPoseDetector.PreviewPalm(grip,Quaternion.Euler(-16,6,-48),true,held);
                hands.PreviewHands(Reach(palm,Ease(t,0,.42f)*(1-Ease(t,2.37f,2.82f))),left,held);
                if (t < .48f) initialWigHeight = curls.localPosition.y;
                if (held)
                {
                    castHeight = curls.localPosition.y;
                    wig |= t > 2.10f && cue == "松手戴好" && initialWigHeight - castHeight > .20f;
                }
                if (t >= 2.32f)
                {
                    wigReleased = true;
                    arcRise = Mathf.Max(arcRise,curls.localPosition.y-castHeight);
                }
                if (t > 4f || cue == "捏合召回") throw new Exception("C08 failed to place curls: " + cue);
                return;
            }
            float miss = Ease(t,.73f,1.21f)*(1-Ease(t,1.46f,2.13f));
            float strong = Ease(t,3.77f,3.91f)*(1-Ease(t,4.15f,4.76f));
            float cast = Ease(t,6.58f,6.84f);
            bool pinch = t > .53f && t < 1.34f || t > 2.33f && t < 2.59f || t > 3.27f && t < 4.01f
                || t > 5.13f && t < 5.39f || t > 6.07f && t < 6.90f;
            var point = head.position + new Vector3(.06f+.30f*miss,.18f+.01f*cast,.384f+.086f*cast+.057f*miss+.25f*strong);
            Pose right = TaoistHandPoseDetector.PreviewPalm(point,Quaternion.Euler(-16,6,-48),true,pinch);
            hands.PreviewHands(Reach(right,Ease(t,0,.42f)*(1-Ease(t,6.95f,7.44f))),left,pinch);
            missedThrow |= cue == "捏合召回";
            recalled |= missedThrow && cue == "假发飞回";
            overthrown |= recalled && cue == "用力过猛啦";
            recalledAgain |= overthrown && cue == "假发飞回";
            wig |= recalledAgain && t > 6.1f && cue == "轻抛松手";
            if (t < 6.90f) castHeight = curls.localPosition.y;
            else arcRise = Mathf.Max(arcRise,curls.localPosition.y-castHeight);
            if (t > 8.8f) throw new Exception("C08 failed to toss curls: " + cue);
            return;
        }
        if (move == Move.Desk)
        {
            if (cue == "古书已归位") landed = true;
            if (Timeout) hands.PreviewTrackingGap(1f);
            else
            {
                float sign = LeftOnly ? -1 : 1;
                var yaw = Quaternion.Euler(0,69,0);
                var pose = new Pose(head.position + yaw * new Vector3(.065f*sign,t > 2.22f ? -.347f : -.306f,.42f),
                    yaw * Quaternion.Euler(-8, -12*sign, -sign * (!BookPinch && t > 1.17f && t < 2f ? 133 : 39)));
                if (!BookPinch && t >= 1.85f && t < 2.00f)
                {
                    hands.PreviewTrackingGap(.13f);
                    bookGap = true;
                }
                else Single(hands,pose, BookPinch && t > 1.3f && t < 1.6f);
                if (cue == "手掌向下移动，放回古书")
                {
                    var delta = book.position - pose.position;
                    lifted |= delta.y > .06f && delta.magnitude < .21f;
                }
                if (cue == "古书正在归位" && !BookPinch)
                {
                    if (t < 2.22f) throw new Exception("Book landed before downward motion");
                    lowering = true;
                }
            }
            if (t > (Timeout ? 24 : 6)) throw new Exception("Book stalled at "+cue);
        }
    }
}
