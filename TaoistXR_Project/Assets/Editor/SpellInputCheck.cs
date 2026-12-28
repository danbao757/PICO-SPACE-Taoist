using System;
using System.Reflection;
using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.Level1_Charms;
using TaoistMagicAcademy.Level3;
using UnityEngine;
using Object = UnityEngine.Object;

// Batch entry point for the three 0.2.1 spells. Edit Mode supplies a 50 Hz clock
// and joint poses. Game code owns all recognition, timeouts and stage transitions.
public static class SpellInputCheck
{
    // The production assembly keeps these scene helpers internal.
    private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static Type Runtime(string name) =>
        typeof(StoryPlayback).Assembly.GetType("TaoistMagicAcademy." + name, true);
    private static object Make(string name, params object[] args) =>
        Activator.CreateInstance(Runtime(name), Members, null, args, null);
    private static object Call(object target, string name, params object[] args) =>
        target.GetType().GetMethod(name, Members).Invoke(target, args);
    private static T Read<T>(object target, string name) =>
        (T)target.GetType().GetProperty(name, Members).GetValue(target);
    private static object Field(object target, string name) =>
        target.GetType().GetField(name, Members).GetValue(target);
    private static void Bind(object target, string name, object value) =>
        target.GetType().GetField(name, Members).SetValue(target, value);
    private static void Require(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException("[SpellCheck] " + label);
    }

    public static void Run()
    {
        Require(!Application.isPlaying && !StoryPlayback.Active, "Run in Edit Mode without an active story");
        var clock = Runtime("Core.SpellAssist").GetField("PreviewDelta", BindingFlags.NonPublic | BindingFlags.Static);
        Require(clock != null && clock.GetValue(null) == null, "Missing or occupied editor sample clock");
        var root = new GameObject("Spell input fixture") { hideFlags = HideFlags.HideAndDontSave };
        object halo = null;
        try
        {
            clock.SetValue(null, (Func<float>)(() => .02f));
            var camera = root.AddComponent<Camera>();
            var story = root.AddComponent<StoryPlayback>();
            story.Init(camera, Resources.Load<StoryCatalog>("StoryCatalog"));
            var hands = root.AddComponent<TaoistHandPoseDetector>();
            halo = Make("Level1_Charms.CharmsLandingGlow", root.transform);
            var fixture = new Samples(story, hands, halo);
            foreach (bool right in new[] { false, true })
            {
                fixture.Portrait(right);
                fixture.Summon(right);
                fixture.Book(right, "lower");
                fixture.Book(right, "early");
                fixture.Book(right, "pinch");
                Debug.Log($"[SpellCheck] {(right ? "Right" : "Left")} hand only: portrait pinch/palm, off-axis sword, book tilt/roll/loss, early lower and one-pinch return passed.");
            }
            fixture.Summon(false, true);
            fixture.Book(false, "timeout");
            fixture.Timing();
            Debug.Log("[SpellCheck] Passed normal and assisted thresholds, three timeouts, no repeated casts, inactive target, pause and curtain gates.");
        }
        finally
        {
            clock.SetValue(null, null);
            Object.DestroyImmediate(root);
            if (halo != null)
            {
                Object.DestroyImmediate((Object)Field(halo, "mesh"));
                Object.DestroyImmediate((Object)Field(halo, "material"));
            }
        }
    }

    private sealed class Samples
    {
        private readonly StoryPlayback story;
        private readonly TaoistHandPoseDetector hands;
        private readonly object halo, pinch = Enum.Parse(Runtime("Core.SpellDemo"), "Pinch");
        private static readonly Vector3 Away = Vector3.right;

        public Samples(StoryPlayback story, TaoistHandPoseDetector hands, object halo)
        {
            this.story = story;
            this.hands = hands;
            this.halo = halo;
        }

        private Transform Child(string name)
        {
            var node = new GameObject(name).transform;
            node.SetParent(story.Head, false);
            return node;
        }

        private object Assist() => Make("Core.SpellAssist", story, hands);
        private bool Tick(object assist, Vector3 target, bool eligible = true)
            => (bool)Call(assist, "Tick", target, pinch, eligible);

        // The inactive side is missing, not an extra open hand. PreviewHands
        // generates the same 26-joint hand snapshots used by HandSample.Commit.
        private Pose PoseHand(bool right, bool close = false, float roll = 35f, float drop = 0)
        {
            float side = right ? 1 : -1;
            var palm = new Pose(new Vector3(.11f * side, -.32f - drop, .44f),
                Quaternion.Euler(0, 0, -side * roll));
            hands.PreviewHands(palm, palm, right && close, !right && close, rightTracked: right, leftTracked: !right);
            Require(hands.IsRightHandTracked == right && hands.IsLeftHandTracked != right, "Invalid single-hand sample");
            return palm;
        }

        public void Portrait(bool right)
        {
            hands.PreviewTrackingGap(.30f);
            var assist = Assist();
            var spell = Make("Intro.PortraitSpell", .16f);
            string Cast(Vector3 target)
            {
                Require(Tick(assist, target), "Portrait not playable");
                return Call(spell, "Read", assist).ToString();
            }
            PoseHand(right);
            Require(Cast(Away) == "Waiting", "Unexpected idle cast");
            PoseHand(right, true);
            Require(Cast(Away) == "Waiting", "Early off-target pinch accepted");
            Require(Cast(Vector3.forward) == "Waiting", "Held pinch carried into target");
            PoseHand(right);
            Require(Cast(Vector3.forward) == "Waiting", "Release triggered portrait");
            PoseHand(right, true);
            Require(Cast(Vector3.forward) == "Pinch", "Fresh pinch missed");
            Require(Read<bool>(assist, right ? "RightPinch" : "LeftPinch"), "Wrong hand detected");
            for (int i = 0; i < 30; i++)
            {
                PoseHand(right, true);
                Require(Cast(Vector3.forward) == "Waiting", "Repeated held pinch");
            }
            hands.PreviewTrackingGap(.24f);
            Require(Cast(Vector3.forward) == "Waiting", "Missing hand cast");
            PoseHand(right, true);
            Require(Cast(Vector3.forward) == "Waiting", "Closed hand re-acquired as a pinch");
            string result = "Waiting";
            for (int i = 0; i < 12 && result == "Waiting"; i++)
            {
                PoseHand(right, roll: 120);
                result = Cast(Vector3.forward);
            }
            Require(result == "Palm", "Tilted alternate palm missed");
        }

        public void Summon(bool right, bool timeout = false)
        {
            hands.PreviewTrackingGap(.30f);
            var assist = Assist();
            var rig = Child("Flight").gameObject.AddComponent<FlyingSwordSplineRig>();
            var blade = Child("Blade");
            blade.gameObject.SetActive(false);
            Bind(rig, "handDetector", hands);
            Bind(rig, "headCamera", story.Head);
            Bind(rig, "flyingSwordVisual", blade);
            Call(rig, "BeginStory", true);
            typeof(FlyingSwordSplineRig).GetProperty("AwaitingInput", Members).SetValue(rig, true);
            var seal = new Pose(Away, Quaternion.identity);
            bool TryCast() => (bool)Call(rig, "TrySummonFromSeal", assist, seal);
            if (timeout)
            {
                for (int i = 0; i < 990; i++) Require(!TryCast(), "Premature sword timeout");
                for (int i = 0; i < 14 && !TryCast(); i++) { }
            }
            else
            {
                PoseHand(right);
                Require(!TryCast(), "Open hand summoned sword");
                PoseHand(right, true);
                Require(TryCast() && !Read<bool>(assist, "Looking"), "Sword required aim or second hand");
            }
            Require(rig.CurrentStage == FlightClassStage.SummoningSword && blade.gameObject.activeSelf &&
                Vector3.Distance(blade.position, seal.position) < .001f, "Sword failed to launch from seal");
            for (int i = 0; i < 30; i++)
            {
                if (!timeout) PoseHand(right, true);
                Require(!TryCast() && rig.CurrentStage == FlightClassStage.SummoningSword, "Repeated launch");
            }
        }

        public void Book(bool right, string path)
        {
            hands.PreviewTrackingGap(.30f);
            var spell = Make("Level1_Charms.PalmBook");
            var item = new IconicRestoreItem
            {
                itemTransform = Child("C08 sample book"),
                snapTargetOverride = Child("Desk"),
                hoverOffset = Vector3.up * .058f,
                snapRadius = .18f
            };
            item.snapTargetOverride.position = new Vector3(0, -.33f, .75f);
            item.itemTransform.position = item.snapTargetOverride.position + item.hoverOffset;
            var placement = Make("Level1_Charms.CharmsPlacement", item, 2);
            Bind(item, "placement", placement);
            bool Sample() => (bool)Call(spell, "Sample", hands, story.Aim, item, halo, .035f);
            if (path != "timeout") PoseHand(right);
            Require(!Sample() && !Read<bool>(spell, "Engaged"), "Book took an idle hand");
            if (path == "timeout")
            {
                var assist = Field(spell, "assist");
                for (int i = 0; i < 300; i++) Require(!Sample(), "Book returned while idle");
                float before = Read<float>(assist, "Seconds");
                for (int i = 0; i < 1200; i++) Call(spell, "Suspend");
                Require(before > 5.9f && Read<float>(assist, "Seconds") == before, "Other item consumed book timer");
                for (int i = 0; i < 685; i++) Require(!Sample(), "Early book timeout");
                bool done = false;
                for (int i = 0; i < 20 && !done; i++) done = Sample();
                Require(done && Read<bool>(assist, "Expired"), "Book timeout missing");
                return;
            }
            if (path == "pinch")
            {
                PoseHand(right, true);
                Require(Sample() && !Read<bool>(spell, "Engaged"), "Pinch did not bypass the palm lift");
                return;
            }
            var palm = PoseHand(right, roll: 120);
            Require(!Sample() && Read<bool>(spell, "Engaged"), "Tilted palm could not take book");
            if (path == "early")
            {
                PoseHand(right, roll: 45, drop: .04f);
                Require(!Sample(), "Skipped the lift animation");
                bool done = false;
                for (int i = 0; i < 30 && !done; i++)
                {
                    PoseHand(right, roll: 45);
                    done = Sample();
                }
                Require(done, "Early lowering was discarded");
                return;
            }
            for (int i = 0; i < 40; i++)
            {
                PoseHand(right, roll: 120);
                Require(!Sample(), "Book auto-returned without lowering");
            }
            Require(Vector3.Distance(item.itemTransform.position, palm.position + Vector3.up * .125f) < .012f,
                "Book did not hover above palm");
            hands.PreviewTrackingGap(.26f);
            for (int i = 0; i < 13; i++)
                Require(!Sample() && Read<bool>(spell, "Engaged"), "Tracking loss reset book");
            PoseHand(right, roll: 20, drop: .015f);
            Require(!Sample() && Read<bool>(spell, "Engaged"), "Wrist roll or small motion dropped book");
            PoseHand(right, roll: 20, drop: .04f);
            Require(Sample(), "Four-centimetre drop ignored");
        }

        public void Timing()
        {
            var assist = Assist();
            var portrait = Make("Intro.PortraitSpell", .16f);
            var target = Quaternion.Euler(0, 32, 0) * Vector3.forward;
            hands.PreviewTrackingGap(.30f);
            PoseHand(false, roll: 105);
            Require(Tick(assist, target) && !Read<bool>(assist, "Looking") && !(bool)Call(assist, "PalmUp", false),
                "Loose gaze/palm accepted immediately");
            Call(story, "OnApplicationPause", true);
            float before = Read<float>(assist, "Seconds");
            for (int i = 0; i < 1100; i++) Require(!Tick(assist, target), "Paused spell accepted input");
            Call(story, "OnApplicationPause", false);
            for (int i = 0; i < 1100; i++) Require(!Tick(assist, target, false), "Inactive spell accepted input");
            Require(Read<float>(assist, "Seconds") == before, "Paused/ineligible time consumed");
            for (int i = 1; i <= 1005; i++)
            {
                if (i == 510) hands.PreviewTrackingGap(.30f);
                Require(Tick(assist, target), "Spell failed to resume");
                if (i == 255) Require(Read<bool>(assist, "Enhanced") && !Read<bool>(assist, "Relaxed"), "5 s gate");
                if (i == 505) Require(Read<bool>(assist, "Relaxed") && Read<bool>(assist, "Looking") &&
                    (bool)Call(assist, "PalmUp", false), "10 s gaze and palm relaxation");
                if (i == 755) Require(Read<bool>(assist, "Strong") && !Read<bool>(assist, "Expired"), "15 s gate");
                if (i == 990) Require(!Read<bool>(assist, "Expired"), "Premature portrait timeout");
            }
            Require(Call(portrait, "Read", assist).ToString() == "Timeout", "Missing portrait timeout");
            story.CoverUntilFirstFrame();
            Require(!Tick(assist, target), "Input accepted behind loading curtain");
        }
    }
}
