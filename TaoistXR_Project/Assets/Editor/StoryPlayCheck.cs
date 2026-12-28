using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif
using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.Intro;
using TaoistMagicAcademy.Level2;
using TaoistMagicAcademy.Level3;

// -batchmode -executeMethod StoryPlayCheck.Run (no -quit). Run in an isolated project.
// Default input is the public panel. Add -storyKeyboard to test the actual key bindings.
// -dragonOnly stops after the first second in the hall. Add -storyGestures for active play.
[InitializeOnLoad]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static class StoryPlayCheck
{
    private const string SessionKey = "StoryPlayCheck.running";
    private static string last, failure;
    private static double start, lastAction, since;
    private static int chapter = -1;
    private static bool bookReady, bookPlaced;
    private static bool sawSeal, sawPaper, sawCracks, sawWand, sawBox, sawCloseUp;
    private static bool sawBothPreludes;
    private static bool sawCardLaunch, sawCardTravel, sawWorldRelease;
    private static bool sawFilmedBlend, sawLiveRelease, sawFinalTail;
    private static bool sawLeft, sawRight, sawArrival, sawGallery, sawLanding;
    private static double lookStart, arrivalStart;
    private static readonly bool exerciseGestures = Array.IndexOf(Environment.GetCommandLineArgs(), "-storyGestures") >= 0;
    private static readonly bool dragonOnly = Array.IndexOf(Environment.GetCommandLineArgs(), "-dragonOnly") >= 0;
    private static bool dragonPassed;
    private static double dragonPlayback;
    private static int gestureFrame = -1;
    private static double squatStart, finishedAt;
    private static float squatGameStart = -1;
    private static float promptBegan;
    private static int handChapters;
    private static bool gapHeld, gapHidden, reacquiredOpen, cutsceneHidden;
    private static TaoistHandPoseDetector detector;
    private static SkinnedMeshRenderer leftHand, rightHand;
    private static ShotTriggerBus sceneBus;
    private static SGradeReportCard sceneCard;
    private static DefenseDuelStoryDirector sceneDuel;
    private static Vector3 standingPosition;
    private static bool lowConfirmed, rose, stairBoost;
    private static readonly HashSet<string> seen = new HashSet<string>();
    private static readonly HashSet<DefenseStoryStage> duelStages = new HashSet<DefenseStoryStage>();
    private static readonly HashSet<int> choices = new HashSet<int>();
#if ENABLE_INPUT_SYSTEM
    private static readonly bool useKeyboard = Array.IndexOf(Environment.GetCommandLineArgs(), "-storyKeyboard") >= 0;
    private static Keyboard keyboard;
    private static int releaseFrame = -1;
#endif

    static StoryPlayCheck()
    {
        if (!Application.isBatchMode || !SessionState.GetBool(SessionKey, false)) return;
        Subscribe();
    }

    private static void Subscribe()
    {
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
        Application.logMessageReceived -= Watch;
        Application.logMessageReceived += Watch;
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Requires an isolated batch editor.");
        var catalog = Resources.Load<StoryCatalog>("StoryCatalog");
        if (!catalog || !catalog.unlit || catalog.reportCards.Length != 4 ||
            Array.Exists(catalog.reportCards, t => t == null)) throw new Exception("Missing catalog/cards");
        var ids = new HashSet<string>();
        foreach (var s in catalog.shots)
            if (!ids.Add(s.id) || !s.clip || s.clip.length < .5f) throw new Exception($"Invalid shot {s.id}");
        var finale = catalog.Find("F01_F03");
        if (finale.clip && (!finale.poster || finale.poster == finale.tail ||
            finale.poster.width != finale.clip.width || finale.poster.height != finale.clip.height))
            throw new Exception("Missing F01 opening frame for the return.");
        var departure = catalog.Find("F04");
        if (!departure.clip || departure.clip.name != "F04" || departure.clip.length < 5 ||
            !departure.tail || departure.tail.width != departure.clip.width || departure.tail.height != departure.clip.height)
            throw new Exception("Missing F04 flight or matching courtyard tail.");
        foreach (string old in new[] { "A01","A02","A03","B01","B03","PortraitExit","PortraitEnter","F05" })
            if (ids.Contains(old)) throw new Exception($"Retired shot still referenced: {old}");
        foreach (string id in new[] { "HallArrival","LadyIdle",
            "LadyApprove","ElizabethHint","CountSleep","ElizabethThanks","LadyReport",
            "C01_C02","C03","C04_C07","C09_C11","E01_E02" })
            if (!ids.Contains(id)) throw new Exception($"Missing shot {id}");
        LocalPicoBuild.ValidateDragon(catalog.Find(DragonOpening.Shot).clip);
        foreach (string name in new[] { "Rift", "Cavern", "Roar", "Flame", "Fall" })
        {
            var cue = Resources.Load<AudioClip>("DragonSound/" + name);
            if (!cue || cue.samples < 1) throw new Exception($"Missing dragon sound {name}");
        }
        var hall = catalog.Find("HallArrival");
        if (!hall.tail || !hall.poster || hall.tail == hall.poster || hall.poster.width != hall.clip.width ||
            hall.poster.height != hall.clip.height || hall.clip.length < 12 || hall.clip.audioTrackCount == 0 ||
            !Resources.Load<Texture2D>("StoryProps/HallLanding") || !catalog.transition || !catalog.transition.isSupported)
            throw new Exception("Missing complete narrated stairway film, landing or transition.");
        CheckLookAround();
        CheckSquat();
        HandPoseCheck.Run();
        ThunderGestureCheck.Run();
        FlightCatchCheck.Run();
        foreach (string id in new[] { "C03", "C04_C07", "C09_C11", "E06_E08" })
        {
            var take = catalog.Find(id);
            if (!take.clip) continue;
            if (!take.tail || take.tail.width != take.tail.height)
                throw new Exception($"Missing square source for prop projection in {id}");
        }
        foreach (string id in new[] { "HallArrival", "LadyIdle", "CountSleep",
                                      "ElizabethHint", "C01_C02", "E06_E08" })
            if (ids.Contains(id) && !catalog.Find(id).poster)
                throw new Exception($"Missing interaction frame for {id}");
        foreach (string name in new[] { "TalismanProjectile", "WesternSpellProjectile" })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/{name}.prefab");
            if (!prefab || !prefab.GetComponent<SpellProjectile>()) throw new Exception($"Invalid {name}");
        }
        foreach (string effect in new[] { "DragonSphere", "DragonRift", "HallSurround", "HallGallery", "DuelHall", "DuelFire", "BaguaLacquer", "ProfessorWard", "ThunderInk", "ThunderPaper", "FlightSwordPatch", "FlightFinish", "FlightReturn", "FlightSky", "FlightSpire", "CloudPass", "WorldRelease", "ReportParchment", "HallLimestone", "DeskBook", "WandWalnut", "SilkHand", "HandMagic" })
        {
            var shader = Resources.Load<Shader>("StoryProps/" + effect);
            if (!shader || !shader.isSupported || ShaderUtil.ShaderHasError(shader))
                throw new Exception($"Missing or unsupported story shader {effect}");
        }
        foreach (string cue in new[] { "Cast", "Seal", "Reflect", "Throw", "Charge", "Strike", "DrawHeat", "GlassFall", "BronzeImpact", "CaseLatch", "WingBeat", "Tailwind", "AirChime" })
        {
            var audio = Resources.Load<AudioClip>("DuelSound/" + cue);
            if (!audio || audio.samples < 1) throw new Exception($"Missing duel sound {cue}");
        }
        var hintShader = Resources.Load<Shader>("StoryProps/SpellHint");
        if (!hintShader || !hintShader.isSupported || ShaderUtil.ShaderHasError(hintShader))
            throw new Exception("Invalid binocular spell prompt shader");
        Debug.Log($"[StoryCheck] Catalog OK, {ids.Count} clips, four cards, both projectiles and duel effects.");
        EditorSceneManager.OpenScene("Assets/Scenes/Scene0_StaircaseHall.unity");
        SessionState.SetBool(SessionKey, true);
        Subscribe();
        EditorApplication.delayCall += EditorApplication.EnterPlaymode;
    }

    private static void CheckSquat()
    {
        // Test the same recognizer as the landing at several refresh rates,
        // including relative tracking origins, a partial rise and a brief dropout.
        foreach (int hz in new[] { 30, 72, 90, 120 })
        {
            float dt = 1f / hz;
            var squat = new HallSquat();
            int count = 0;
            void Frame(float y, float pitch = 0, bool tracked = true)
            {
                if (squat.Sample(y, Quaternion.Euler(pitch, 0, 0), dt, tracked)) count++;
            }
            void Travel(float a, float b, float duration)
            {
                for (int i = 1; i <= Mathf.CeilToInt(duration * hz); i++)
                    Frame(Mathf.SmoothStep(a, b, i * dt / duration));
            }
            foreach (float height in new[] { 0f, 1.25f, 1.81f })
            {
                foreach (var depth in new[] { .12f, .18f, .38f })
                {
                    squat = new HallSquat();
                    count = 0;
                    Travel(height, height, .2f);
                    Travel(height, height - depth, depth < .15f ? .25f : 1.1f);
                    Travel(height - depth, height - depth, .12f);
                    if (count != 0 || !squat.Down) throw new Exception($"No squat feedback at {hz}Hz, {depth}m");
                    Frame(0, 0, false);
                    Travel(height - depth, height - depth * .25f, .35f);
                    Travel(height - depth * .25f, height, .15f);
                    Travel(height, height, .4f);
                    if (count != 1) throw new Exception($"Squat missed or fired twice at {hz}Hz, {depth}m");
                }
            }
            squat = new HallSquat();
            count = 0;
            for (int i = 0; i < hz * 4; i++)
            {
                float nod = Mathf.Abs(Mathf.Sin(i * dt * 3));
                Frame(1.6f - .13f * nod + .026f * Mathf.Sin(i * dt * 12), 60f * nod);
            }
            Frame(.2f); Frame(1.6f); // tracking discontinuity
            Travel(1.6f, 1.54f, .4f);
            Travel(1.54f, 1.6f, .4f);
            Travel(1.6f, 1.35f, .4f);
            for (int i = 0; i < hz; i++) Frame(0, 0, false);
            Travel(1.6f, 1.6f, .25f);
            if (count != 0 || squat.Down) throw new Exception("Nod, sway or reacquisition incorrectly raised the stairs");
        }
        Debug.Log("[StoryCheck] 36 down/up samples passed, no false triggers on nods, sway or tracking jumps.");
    }

    private static void CheckLookAround()
    {
        foreach (float sign in new[] { 1f, -1f })
        {
            var look = new HallLookAround();
            bool Look(float yaw, int frames, float pitch = 0)
            {
                var forward = Quaternion.Euler(pitch, yaw, 0) * Vector3.forward;
                for (int i = 0; i < frames; i++)
                    if (look.Sample(forward, .02f)) return true;
                return false;
            }
            if (Look(0, 500) || Look(15, 30) || Look(-15, 30) || Look(0, 50) ||
                Look(sign*37, 10) || Look(-sign*36, 2) || Look(0, 50) || look.Both ||
                Look(-sign*165, 20) || look.Both || Look(-sign*39, 10) || !look.Both ||
                Look(0, 5) || Look(18, 4) || Look(0, 20, 57) || Look(0, 12) || !Look(0, 9))
                throw new Exception("Incorrect hall head-turn order, dwell or return-to-centre.");
        }
        Debug.Log("[StoryCheck] Hall gate passed both orders, one-sided, idle, jitter and look-down checks.");
    }

#if ENABLE_INPUT_SYSTEM
    private static void EnsureKeyboard()
    {
        if (keyboard != null) return;
        var settings = UnityEngine.Object.Instantiate(InputSystem.settings);
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings = settings;
        keyboard = InputSystem.AddDevice<Keyboard>();
        keyboard.MakeCurrent();
    }
#endif

    // Keep the hall keyboard and gesture drivers idle until the encounter has ended.
    // The unattended run must show an actual hit on the player before the assisted ending.
    private static bool CheckDragon(StoryFlow flow, StoryPlayback p, double now)
    {
        var hall = flow.GetComponent<HallStoryDirector>();
        if (!hall) return false;
        var dragon = hall.Dragon;
        if (hall.LookingAround)
        {
            if (dragon == null || dragon.Active || dragonPlayback < 17)
                throw new Exception($"Incomplete DragonOpening video={dragonPlayback:F2}s");
            string result = $"video={dragonPlayback:F2}s shots={dragon.Shots} hits={dragon.Hits} " +
                $"misses={dragon.Misses} dodges={dragon.Dodges} blocked={dragon.Blocks} incoming={dragon.Incoming} " +
                $"orbs={dragon.OrbsBroken} weak={dragon.WeakHits} pushes={dragon.Pushes} hurt={dragon.Hurts} " +
                $"fans={dragon.SwordFans} blades={dragon.BladeHits} thunder={dragon.ThunderHits} " +
                $"assisted={dragon.Assisted} defeated={dragon.Defeated}";
            if (!dragon.Defeated)
                throw new Exception("Dragon still active at hall arrival. " + result);
            if (exerciseGestures)
            {
                if (dragon.Shots < 16 || dragon.Hits == 0 || dragon.Misses == 0 || dragon.Dodges == 0 ||
                    dragon.Blocks == 0 || dragon.OrbsBroken == 0 || dragon.WeakHits == 0 ||
                    dragon.Pushes < 2 || dragon.SwordFans != 1 || dragon.BladeHits != 5 ||
                    dragon.ThunderHits == 0 || dragon.Assisted)
                    throw new Exception("Free casting or counterattack missing. " + result);
            }
            else if (dragon.Hurts == 0 || !dragon.Assisted || dragon.Shots != 0 || dragon.Pushes != 0 ||
                     dragon.SwordFans != 0 || dragon.ThunderHits != 0)
                throw new Exception("Unattended dragon encounter failed. " + result);
            Debug.Log("[StoryCheck] DragonOpening reached hall. " + result);
            dragonPassed = true;
            return true;
        }
        if (dragon == null || !dragon.Active) return false;
        if (p.IsPlaying && p.Visible && p.ShotId == DragonOpening.Shot)
        {
            seen.Add(p.ShotId);
            if (p.PlaybackTime > dragonPlayback)
            {
                dragonPlayback = p.PlaybackTime;
                since = now;
            }
        }
        if (exerciseGestures && gestureFrame != Time.frameCount)
        {
            gestureFrame = Time.frameCount;
            if (!detector) detector = UnityEngine.Object.FindAnyObjectByType<TaoistHandPoseDetector>();
            if (!detector) throw new Exception("No hand detector during DragonOpening.");
            DragonGesturePreview.Drive(dragon, p.Head, detector);
        }
        return false;
    }

    private static void CheckArrival(StoryPlayback p, double now)
    {
        if (p.Prompt.Contains("传送门") || p.Prompt.Contains("猫头鹰")) failure = "Old opening prompt";
        var director = StoryFlow.Active.GetComponent<HallStoryDirector>();
        if (!director) return;
        if (director.LookingAround)
        {
            double clock = StoryReviewCapture.UsesFrameClock ? StoryReviewCapture.Clock : now;
            if (lookStart == 0) lookStart = clock;
            var view = GameObject.Find("VR180")?.GetComponent<MeshRenderer>();
            if (!p.Visible || p.IsPlaying || !view || view.sharedMaterial.mainTexture != p.Poster("HallArrival"))
                failure = "Missing hall poster before the turn";
            double elapsed = clock - lookStart;
            if (dragonOnly)
            {
                if (elapsed >= 1) Exit(failure);
                return;
            }
            sawLeft |= p.Head.forward.x < -.5f;
            sawRight |= p.Head.forward.x > .5f;
#if ENABLE_INPUT_SYSTEM
            EnsureKeyboard();
            var state = elapsed < 1.1 ? new KeyboardState(Key.LeftArrow) :
                elapsed >= 2.15 && elapsed < 3.35 ? new KeyboardState(Key.RightArrow) : new KeyboardState();
            InputSystem.QueueStateEvent(keyboard, state);
#else
            if (elapsed > 5) failure = "Head-turn integration test requires the Input System";
#endif
        }
        if (p.IsPlaying && !sawArrival)
        {
            double turnedFor = (StoryReviewCapture.UsesFrameClock ? StoryReviewCapture.Clock : now) - lookStart;
            if (p.ShotId != "HallArrival" || !sawLeft || !sawRight || p.Head.forward.z < .98f || turnedFor < 3.5)
                failure = "Hall film did not wait for both head turns and a steady return";
            sawArrival = true;
            arrivalStart = now;
            Debug.Log("[StoryCheck] Looked left, returned, looked right and held centre before the film.");
        }
        if (!sawGallery && p.Prompt.Contains("戴蓝帽子"))
        {
            var view = GameObject.Find("VR180")?.GetComponent<MeshRenderer>();
            var lady = GameObject.Find("FatLady_Portrait");
            var hook = GameObject.Find("PaintingSnapTarget");
            var voice = GameObject.Find("Story Voice")?.GetComponent<AudioSource>();
            float Bearing(Transform item)
            {
                Vector3 d = item.position - p.Head.position;
                return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            }
            if (!sawArrival || director.InArrival || now - arrivalStart < 11.7 ||
                !view || view.sharedMaterial.mainTexture != p.Tail("HallArrival") ||
                view.sharedMaterial.shader.name != "Taoist/HallSurround" ||
                !GameObject.Find("Story VR180/Backdrop").GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_HallLanding"))
                failure = "Gallery must retain the sharp HallArrival tail and share its boundary with the landing";
            else if (!lady || !hook || Bearing(lady.transform) < 40 || Bearing(lady.transform) > 50 ||
                Bearing(hook.transform) < 53 || Bearing(hook.transform) > 63 ||
                !voice || voice.spatialBlend < .99f || Vector3.Distance(voice.transform.position, lady.transform.position) > .05f)
                failure = "Portraits or dialogue not anchored on the right wall";
            sawGallery = true;
        }
        if (!sawLanding && p.Prompt.Contains("轻蹲"))
        {
            var view = GameObject.Find("VR180")?.GetComponent<MeshRenderer>();
            var landing = Resources.Load<Texture2D>("StoryProps/HallLanding");
            var stairs = GameObject.Find("B09 · Moving flight")?.GetComponent<MeshRenderer>();
            if (!view || view.sharedMaterial.mainTexture != landing || !stairs || stairs.sharedMaterial.GetTexture("_BaseMap") != landing)
                failure = "Classroom stairway missing its forward-facing landing";
            var voice = GameObject.Find("Story Voice")?.GetComponent<AudioSource>();
            if (!voice || voice.spatialBlend != 0) failure = "Stair instruction inherited portrait audio position";
            sawLanding = true;
        }
    }

    private static void Watch(string message, string stack, LogType type)
    {
        if (stack.Contains("UnityEditor.Search.SearchDatabase")) return;
        if (message.StartsWith("[肖像]") || message.Contains("播放未完成") || message.Contains("未正常播完"))
            failure ??= message;
        if ((type == LogType.Exception || type == LogType.Error || type == LogType.Assert) &&
            (start > 0 || stack.Contains("TaoistMagicAcademy")))
            failure ??= message;
    }

    // Fixed recordings advance one game frame per capture. A decoder stall must
    // not skip the middle of a scripted gesture. Keep real-time watchdogs intact.
    static float GestureTime => StoryReviewCapture.UsesFrameClock
        ? (float)StoryReviewCapture.Clock : Time.unscaledTime;

    public static Pose RestPalm(bool right)
    {
        var head = StoryPlayback.Active.Head;
        float sign = right ? 1f : -1f;
        float t = GestureTime;
        // Organic non-synchronized breathing & natural asymmetric resting stance:
        // Hands rest lower near chest/ribs with palms angled naturally INWARD (-sign * 42 deg),
        // rather than floating flat face-down at chin height like mirrored mannequin hands!
        float breath = Mathf.Sin(t * (right ? 1.44f : 1.69f) + (right ? 0f : 1.85f));
        float sway   = Mathf.Cos(t * (right ? 0.91f : 1.07f) + (right ? 0.4f : 2.5f));
        float baseX  = right ? .215f : -.232f;
        float baseY  = right ? -.322f : -.352f;
        float baseZ  = right ? .342f : .312f;
        var p = new Vector3(baseX + sign * .007f * sway, baseY + .011f * breath, baseZ + .009f * breath);
        var q = Quaternion.Euler(11f + breath * 2.2f, -sign * (16f + 2f * sway), -sign * (42f + 3f * breath));
        return new Pose(head.TransformPoint(p), head.rotation * q);
    }

    public static void Rest(TaoistHandPoseDetector hands) => hands.PreviewHands(RestPalm(true), RestPalm(false));

    private static void DriveGestures(StoryFlow flow, StoryPlayback p, double now)
    {
        float tGame=GestureTime;
        CaptureSpell(p, tGame - promptBegan);
        if (!detector) detector=UnityEngine.Object.FindAnyObjectByType<TaoistHandPoseDetector>();
        if (!detector) throw new Exception("No detector for chapter " + chapter);
        if (!leftHand) leftHand=StoryReviewCapture.FindHandSkin(flow.transform,false);
        if (!rightHand) rightHand=StoryReviewCapture.FindHandSkin(flow.transform,true);
        if (StoryReviewCapture.HandVisible(leftHand) && StoryReviewCapture.HandVisible(rightHand) &&
            leftHand!=rightHand && detector.IsLeftHandTracked && detector.IsRightHandTracked)
            handChapters |= 1 << chapter;
        if (flow.AwaitingChoice)
        {
            choices.Add(chapter);
            var rest=RestPalm(true);
            rest.position+=p.Head.up * Mathf.SmoothStep(0,.115f,(tGame-promptBegan)/.7f);
            detector.PreviewHands(rest,RestPalm(false),tGame-promptBegan>.78f);
            return;
        }
        if (chapter==0 && !sawGallery)
        {
            // During non-interactive arrival look-around, skinned hands and gold filaments stay hidden.
            float age = (float)((StoryReviewCapture.UsesFrameClock ? StoryReviewCapture.Clock : now) - lookStart);
            if (lookStart > 0 && age > .5f && !StoryReviewCapture.HandVisible(leftHand) && !StoryReviewCapture.HandVisible(rightHand))
                cutsceneHidden = true;
            // Force a brief and then sustained loss. A closed fist on reacquisition must stay unarmed.
            if (lookStart>0 && age>.60f && age<.99f)
            {
                detector.PreviewHands(RestPalm(true),RestPalm(false),rightTracked:false);
                if (age<.67f && detector.IsRightHandTracked) gapHeld=true;
                if (age>.86f && !detector.IsRightHandTracked && (!rightHand || !rightHand.enabled)) gapHidden=true;
            }
            else if (lookStart>0 && age>=.99f && age<1.25f)
            {
                detector.PreviewHands(RestPalm(true),RestPalm(false),true);
                if (detector.IsRightPinching) throw new Exception("Reacquisition grabbed without opening");
                reacquiredOpen |= detector.IsRightHandTracked;
            }
            else Rest(detector);
            return;
        }
        if (chapter == 0 && !stairBoost && (p.Prompt.Contains("轻蹲") || squatStart > 0))
        {
            if (squatStart == 0)
            {
                squatStart = now;
                standingPosition = p.Head.localPosition;
            }
            if (squatGameStart<0) squatGameStart=tGame;
            float t = tGame-squatGameStart;
            float raise = Mathf.SmoothStep(0,1,(t-.85f)/.50f);
            float press = Mathf.SmoothStep(0,1,(t-1.46f)/.40f);
            Pose Lift(float sign) => new Pose(
                p.Head.TransformPoint(sign * (.172f + (sign > 0 ? .008f : -.006f)),
                    -.32f + .196f * raise + (sign > 0 ? .014f : -.010f) * raise,
                    .33f + .16f * press + (sign > 0 ? .012f : -.008f)),
                p.Head.rotation * Quaternion.Euler(-14f + sign * 2f, -sign * 8f, -sign * 18f));
            detector.PreviewHands(Lift(1),Lift(-1));
            if (rose)
            {
                stairBoost=flow.GetComponent<HallStoryDirector>().HelpedStairs;
                if (!stairBoost && t>3.8f) throw new Exception("Two-palm stair lift never reached the push phase");
                return;
            }
            lowConfirmed |= p.Prompt.Contains("站起抬梯");
            if (p.Prompt.Length == 0 || p.Prompt == "推掌助力" || p.Prompt == "石梯合拢")
            {
                p.Head.localPosition = standingPosition;
                if (!lowConfirmed || t < .84f) throw new Exception("Staircase skipped the down/up cycle");
                rose = true;
                Debug.Log("[StoryCheck] One 14 cm squat raised the stairs with feedback.");
                return;
            }
            if (t > 2) throw new Exception("A single 14 cm squat did not raise the stairs");
            float depth = Mathf.SmoothStep(0, .14f, (t - .36f) / .36f) -
                          Mathf.SmoothStep(0, .14f, (t - .84f) / .38f);
            p.Head.localPosition = standingPosition - Vector3.up * depth;
            return;
        }
        if(chapter<2) StoryHallCharmsInput.Step(flow,p,detector,tGame,tGame-promptBegan);
        else StoryDuelFlightInput.Step(flow,p,detector,tGame,tGame-promptBegan);
    }

    private static readonly HashSet<string> screenshots = new HashSet<string>();
    private static void CaptureSpell(StoryPlayback p, float age)
    {
        var name = p.Prompt switch
        {
            "看向蓝帽画像，捏合手指" => age > .82f ? "portrait" : "bearing",
            "画像飞回画框" => "flight",
            "画像已挂好" => "seated",
            "掌心朝上，托起古书" when age > .99f => "book",
            "手掌向下移动，放回古书" when age > .56f => "palm",
            "古书已归位" => "desk",
            "捏合手指，召唤飞剑" => "seal",
            "飞剑已召来" => "sword",
            _ => null
        };
        if (name == null || age < .25f || (name == "flight" && age < .61f) || !screenshots.Add(name)) return;
        if (name is "portrait" or "book" or "palm" or "seal")
        {
            var demo = GameObject.Find("Spell demonstration")?.GetComponent<CanvasRenderer>();
            if (!demo || demo.cull || !demo.GetMesh() || demo.GetMesh().vertexCount < 50)
                throw new Exception($"Missing live gesture guide at {name}");
            var hint = GameObject.Find("Instruction")?.GetComponent<UnityEngine.UI.Text>();
            if (!hint || !hint.enabled || hint.text != p.Prompt || hint.preferredWidth > hint.rectTransform.rect.width)
                throw new Exception($"Clipped spell instruction at {name}");
            foreach (var ch in p.Prompt)
                if (!hint.font.HasCharacter(ch)) throw new Exception($"Missing glyph {ch} in {name}");
        }
        var camera = p.Head.GetComponent<Camera>();
        var prefix = Environment.GetEnvironmentVariable("PICO_REVIEW");
        if (!camera || !camera.targetTexture || string.IsNullOrEmpty(prefix)) return;
        var rt = camera.targetTexture;
        var saved = RenderTexture.active;
        var frame = new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        try
        {
            RenderTexture.active = rt;
            frame.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
            System.IO.File.WriteAllBytes(prefix + "-" + name + ".jpg", frame.EncodeToJPG(93));
        }
        finally
        {
            RenderTexture.active = saved;
            UnityEngine.Object.Destroy(frame);
        }
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
#if ENABLE_INPUT_SYSTEM
        if (releaseFrame >= 0 && Time.frameCount >= releaseFrame)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            releaseFrame = -1;
        }
#endif
        double now = EditorApplication.timeSinceStartup;
        if (start == 0)
        {
            start = since = now;
            Debug.Log($"[StoryCheck] Start in {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}");
        }
        if (failure != null || now - start > 420 || now - since > 60)
        {
            Exit(failure ?? "Timed out at " + last);
            return;
        }
        var flow = StoryFlow.Active;
        var p = StoryPlayback.Active;
        if (!flow || !p)
        {
            if (now - since > 12) Exit("Story not mounted. Scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            return;
        }
        if (!sceneBus) sceneBus=UnityEngine.Object.FindAnyObjectByType<ShotTriggerBus>();
        var bus=sceneBus;
        if (!sceneCard) sceneCard=UnityEngine.Object.FindAnyObjectByType<SGradeReportCard>();
        var card=sceneCard;
        if (!bus || !card) return;
        if (flow.Chapter != chapter)
        {
            if (flow.Chapter != chapter + 1 || card.CollectedStampCount != Mathf.Max(0, flow.Chapter - 1))
            {
                Exit("Scene order or stamp persistence failed");
                return;
            }
            chapter = flow.Chapter;
            sceneDuel = null;
            leftHand = rightHand = null;
        }
        if (chapter == 0)
        {
            if (!dragonPassed)
            {
                try { if (!CheckDragon(flow, p, now)) return; }
                catch (Exception e) { Exit(e.ToString()); return; }
            }
            if (StoryReviewCapture.Benchmarking) return;
            CheckArrival(p, now);
            if (dragonOnly) return;
        }
        if (!string.IsNullOrEmpty(p.ShotId)) seen.Add(p.ShotId);
        if (chapter==2 && !sceneDuel) sceneDuel=UnityEngine.Object.FindAnyObjectByType<DefenseDuelStoryDirector>();
        var duel=sceneDuel;
        if (duel)
        {
            duelStages.Add(duel.CurrentStage);
            if (duel.PairIntroCompleted && duel.PairDemoCompleted) sawBothPreludes = true;
            if (!sawSeal && duel.CurrentStage == DefenseStoryStage.Playing_D02_ReflectAndProfStepUp)
            {
                var shield = GameObject.Find("Bagua · eight gates");
                sawSeal = shield && shield.GetComponent<MeshRenderer>().sharedMaterial.GetVector("_Flow").y >= 0;
            }
            if (duel.CurrentStage == DefenseStoryStage.Waiting_Unity2_ThunderBreak && !sawCracks)
            {
                var shield = GameObject.Find("D02 · Silver tracery");
                if (shield)
                {
                    var clock = shield.GetComponent<MeshRenderer>().sharedMaterial.GetVector("_WardTime");
                    if (clock.y > 0 && clock.z < 0 && GameObject.Find("Thunder · cinnabar")) sawPaper = true;
                    if (clock.z > .15f && clock.z < .75f && GameObject.Find("Duel · light in air")
                        && !GameObject.Find("Thunder · cinnabar")) sawCracks = true;
                }
            }
        }
        string state = $"{chapter} {p.ShotId} {p.IsPlaying} {p.Prompt} {card.CollectedStampCount} {duel?.CurrentStage}";
        if (state != last)
        {
            Debug.Log($"[StoryCheck] {StoryReviewCapture.Clock:F3} {state}");
            promptBegan = GestureTime;
            last = state;
            since = now;
            if (chapter == 1 && !p.IsPlaying && p.ShotId == "C04_C07")
            {
                var book = GameObject.Find("C08_DeskBook");
                if (p.Prompt == "掌心朝上，托起古书")
                {
                    var cover = book ? book.GetComponentInChildren<MeshRenderer>() : null;
                    bookReady = cover && cover.enabled && cover.sharedMaterial &&
                        cover.sharedMaterial.shader.name == "Taoist/DeskBook" && cover.sharedMaterial.mainTexture;
                    if (!bookReady) { Exit("Missing textured desk book at C08"); return; }
                    var hat = GameObject.Find("C08_BlackHat");
                    var curls = GameObject.Find("C03 hairline");
                    var felt = hat ? hat.GetComponent<MeshRenderer>().sharedMaterials : null;
                    if (felt == null || felt.Length != 2 || felt[0].mainTexture != p.Tail("C04_C07") ||
                        felt[1].mainTexture != p.Tail("C09_C11") || !curls ||
                        curls.GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_BaseMap") != p.Tail("C03"))
                    { Exit("C08 missing filmed brim, felt or hairline"); return; }
                }
                if ((p.Prompt.Contains("还有你的作业") || p.Prompt.Contains("压掌复原")))
                {
                    var seat = GameObject.Find("Book on desk");
                    bookPlaced = bookReady && book && seat && !book.GetComponentInChildren<MeshRenderer>().enabled;
                    if (!bookPlaced) { Exit("C08 book did not return to the filmed desk"); return; }
                }
            }
            if (chapter == 2 && duel && duel.CurrentStage == DefenseStoryStage.Waiting_Unity3_ReturnWand &&
                p.Prompt.Contains("捏住魔杖"))
            {
                if (!sawSeal || !sawPaper || !sawCracks || GameObject.Find("D02 · Silver tracery"))
                { Exit($"Duel effects out of sequence. Seal {sawSeal}, contact {sawPaper}, shatter {sawCracks}"); return; }
                sawWand = true;
                var wand = GameObject.Find("D03 · Professor's wand");
                if (!wand || wand.GetComponent<MeshRenderer>().enabled ||
                    !wand.GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_BaseMap"))
                { Exit("D03 missing textured wand or duplicate over the shot"); return; }
            }
            if (chapter == 3 && p.ShotId == "E19_E21" && p.Tail("E19_E21") &&
                p.Prompt.Contains("抓住"))
            {
                var projection = GameObject.Find("Story VR180/VR180")?.GetComponent<MeshRenderer>()?.sharedMaterial;
                var rig = UnityEngine.Object.FindAnyObjectByType<FlyingSwordSplineRig>();
                bool replaced = projection && projection.shader.name=="Taoist/FlightSky";
                bool visibleOrb = GameObject.Find("GoldenWingedOrb") != null;
                if (!rig || !projection || projection.mainTexture != p.Tail("E19_E21") ||
                    rig.DynamicChase != replaced || visibleOrb != replaced || (exerciseGestures && !replaced))
                { Exit($"E19 must show one prize: live={visibleOrb}, replacement={replaced}"); return; }
                if (replaced && !sawCloseUp)
                {
                    var prize = GameObject.Find("SkyPrize");
                    var shells = prize ? prize.GetComponentsInChildren<MeshRenderer>() : null;
                    if (shells == null || !Array.Exists(shells,r => r.name == "Wing_L") ||
                        !Array.Exists(shells,r => r.name == "Wing_R") ||
                        !Array.Exists(shells,r => r.name == "Body") ||
                        Array.Exists(shells,r => r.sharedMaterial.GetTexture("_PrizeFrame") != p.Tail("E19_E21")))
                    { Exit("SkyPrize requires both moving silver wings and the E19 reflection."); return; }
                    Debug.Log("[StoryCheck] SkyPrize body, both wings and filmed reflection active.");
                }
                sawCloseUp = true;
            }
            if (chapter == 3 && p.Has("E06_E08") && p.Prompt.Contains("移到木盒"))
            {
                sawBox = true;
                bool filmed = p.Has("F01_F03");
                if (filmed)
                {
                    var front = GameObject.Find("Story VR180/VR180")?.GetComponent<MeshRenderer>()?.sharedMaterial;
                    var seat = GameObject.Find("Flight_PrizeCase");
                    var orb = GameObject.Find("GoldenWingedOrb");
                    if (!front || front.shader.name != "Taoist/FlightReturn" || front.mainTexture != p.Poster("F01_F03") ||
                        !seat || !orb || !orb.transform.IsChildOf(seat.transform) ||
                        GameObject.Find("Recessed tray") || GameObject.Find("E06 Gloved fingers"))
                    { Exit("F01 requires one open case and a live prize"); return; }
                }
                var obj = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (string root in new[] { "Flight_PrizeCase", "GoldenOrb_AIModel", "FlyingSword_AIModel" })
                {
                    if (filmed && root == "Flight_PrizeCase") continue;
                    var prop = Array.Find(obj, item => item.name == root);
                    var materials = prop ? prop.GetComponentsInChildren<MeshRenderer>(true) : Array.Empty<MeshRenderer>();
                    int projected = 0;
                    foreach (var renderer in materials)
                    {
                        var mat = renderer.sharedMaterial;
                        if (mat && mat.shader.name == "Taoist/FlightFinish" && mat.GetTexture("_Tail") == p.Tail("E06_E08") &&
                            (!filmed || root != "GoldenOrb_AIModel" || mat.GetTexture("_ReturnFrame") == p.Poster("F01_F03")))
                            projected++;
                    }
                    if (projected < (root == "Flight_PrizeCase" ? 2 : 1))
                    { Exit($"Missing E06 projection on {root}"); return; }
                }
                if (!filmed && !GameObject.Find("E06 Gloved fingers")) { Exit("Missing E06 grip"); return; }
            }
        }
        if (card.IsFlyingAway && p.ShotId != "F04")
        { Exit("Unexpected second flight outside F04"); return; }
        if (p.ShotId == "F04" && p.IsPlaying)
        {
            double time = p.PlaybackTime;
            if (chapter != 3 || card.CollectedStampCount != 3 || (p.Has("F01_F03") && !seen.Contains("F01_F03")))
            { Exit("F04 began before the third stamp"); return; }
            var mat = GameObject.Find("Story VR180/VR180")?.GetComponent<MeshRenderer>()?.sharedMaterial;
            if (mat && mat.shader == p.Catalog.transition && mat.GetTexture("_Previous") == p.Tail("F01_F03")
                && mat.mainTexture is RenderTexture && mat.GetFloat("_Progress") > .1f && mat.GetFloat("_Progress") < .9f)
            {
                if (GameObject.Find("CardVisualRoot")) { Exit("Two report cards visible during the F04 transition"); return; }
                sawFilmedBlend = true;
            }
            if (time > .8 && time < 3.5)
            {
                if (!card.IsFlyingAway || !mat || !(mat.mainTexture is RenderTexture) ||
                    GameObject.Find("CardVisualRoot") || flow.ReturningToReality || p.ReleaseProgress > 0)
                { Exit("F04 card obscured, duplicated or released too early"); return; }
                if (time < 1.6) sawCardLaunch = true;
                if (sawCardLaunch && time > 3.2) sawCardTravel = true;
            }
            if (time > 4.75 && p.ReleaseProgress > .2f && mat && mat.shader.name == "Taoist/WorldRelease"
                && mat.mainTexture is RenderTexture) sawLiveRelease = true;
        }
        if (p.ShotId == "F04" && !p.IsPlaying && p.Visible && p.ReleaseProgress > .5f && p.ReleaseProgress < .95f)
        {
            var mat = GameObject.Find("Story VR180/VR180")?.GetComponent<MeshRenderer>()?.sharedMaterial;
            if (mat && mat.mainTexture == p.Tail("F04") && mat.shader.name == "Taoist/WorldRelease")
                sawFinalTail = true;
        }
        if (!sawWorldRelease && p.ReleaseProgress > .25f && p.ReleaseProgress < .8f)
        {
            if (!flow.ReturningToReality || !card.HasFlownAway || !sawCardTravel || GameObject.Find("CardVisualRoot"))
            { Exit("World release must follow the visible card flight"); return; }
            foreach (string half in new[] { "VR180", "Backdrop" })
            {
                var mat = GameObject.Find("Story VR180/" + half)?.GetComponent<MeshRenderer>()?.sharedMaterial;
                if (!mat || mat.shader.name != "Taoist/WorldRelease" ||
                    Mathf.Abs(mat.GetFloat("_Release") - p.ReleaseProgress) > .001f)
                { Exit("Missing release on " + half); return; }
            }
            sawWorldRelease = true;
        }
        if (flow.Finished)
        {
            if (finishedAt==0) finishedAt=now;
            if (now-finishedAt<2.2) return;
            if (exerciseGestures)
            {
                if (!rose || !stairBoost || !StoryHallCharmsInput.HallPassed || !StoryHallCharmsInput.BookPassed ||
                    !StoryHallCharmsInput.CharmsPassed) { Exit("Missing gallery, stair push, object recovery, book or feather"); return; }
                if (!StoryDuelFlightInput.Drew || !StoryDuelFlightInput.PreciseGuard || StoryDuelFlightInput.GuardBeats!=3 ||
                    !StoryDuelFlightInput.WaveCleared || !StoryDuelFlightInput.ThunderBoosted)
                { Exit($"Defense incomplete: guards {StoryDuelFlightInput.GuardBeats}, precision {StoryDuelFlightInput.PreciseGuard}, wave {StoryDuelFlightInput.WaveCleared}, boost {StoryDuelFlightInput.ThunderBoosted}"); return; }
                if (!StoryDuelFlightInput.ReturnedPrize || StoryDuelFlightInput.ChallengeHits!=5 ||
                    !StoryDuelFlightInput.EnhancedBoost || StoryDuelFlightInput.DodgeCount<1)
                { Exit($"Flight incomplete: hits {StoryDuelFlightInput.ChallengeHits}, boost {StoryDuelFlightInput.EnhancedBoost}, dodges {StoryDuelFlightInput.DodgeCount}"); return; }
                if (!StoryDuelFlightInput.SkywayPassed)
                { Exit("Missing the 18-second skyway, free rolls or two-palm dash."); return; }
                if(handChapters!=15 || !gapHeld || !gapHidden || !reacquiredOpen || !cutsceneHidden ||
                   (leftHand && leftHand.enabled) || (rightHand && rightHand.enabled) ||
                   GameObject.Find("Gold Filaments")?.GetComponent<MeshRenderer>()?.enabled==true)
                { Exit($"Hand visibility / recovery failure chapters={handChapters}, hold={gapHeld}, hidden={gapHidden}, returned={reacquiredOpen}, cutsceneHidden={cutsceneHidden}"); return; }
                Debug.Log($"[StoryCheck] Interaction-gated skinned hands verified across all scenes (hidden during non-interactive look-around/cutscenes), dropout held, lost, rearmed, faded. Flight hits {StoryDuelFlightInput.ChallengeHits}.");
            }
            if (!sawCloseUp || !sawBox || !sawWand) { Exit("Missing close-up, case or wand inspection"); return; }
            if (!bookPlaced) { Exit("Skipped C08 book interaction"); return; }
            if (p.Has("E06_E08") && !seen.Contains("E06_E08")) { Exit("Bypassed E06_E08"); return; }
            if (!dragonPassed || !sawGallery || !sawLanding) { Exit("Skipped the opening, arrival or landing"); return; }
            var eye = p.Head.GetComponent<Camera>();
            if (!sawWorldRelease || p.ReleaseProgress < 1 || p.Visible || p.IsPlaying ||
                !eye || eye.clearFlags != CameraClearFlags.SolidColor || eye.backgroundColor.a > .001f ||
                !seen.Contains("F04") || seen.Contains("F05") || !sawLiveRelease || !sawFinalTail ||
                (p.Has("F01_F03") && (!seen.Contains("F01_F03") || !sawFilmedBlend)))
            { Exit($"Incomplete F04 handoff. Blend {sawFilmedBlend}, moving release {sawLiveRelease}, tail {sawFinalTail}"); return; }
            foreach (string id in new[] { "HallArrival","C01_C02","C03","C04_C07","C09_C11","E01_E02","E09_E10","E11_E12","E12_Lap","E13_E15","E16_E18","E19_E21" })
                if (!seen.Contains(id)) { Exit("Bypassed " + id); return; }
            if (!sawBothPreludes) { Exit("D00a and D00b must both finish before D01"); return; }
            foreach (DefenseStoryStage stage in Enum.GetValues(typeof(DefenseStoryStage)))
                if (!duelStages.Contains(stage)) { Exit("Missing defense stage: " + stage); return; }
            Exit(card.CollectedStampCount == 3 && choices.SetEquals(new[] {1, 2}) &&
                p.Head.gameObject.activeInHierarchy ? null : "Missing stamp, course choice or active camera");
            return;
        }
        if (exerciseGestures)
        {
            if (gestureFrame == Time.frameCount) return;
            gestureFrame = Time.frameCount;
            try { DriveGestures(flow, p, now); return; }
            catch (Exception e) { Exit(e.ToString()); return; }
        }
        if (now - lastAction < 1 || now - since < .75 || p.IsPlaying || card.IsPresenting) return;
        ShotAction action = ShotAction.None;
        if (flow.AwaitingChoice)
        {
            choices.Add(chapter);
            action = ShotAction.PalmPush;
        }
        else if (chapter == 0)
        {
            if (p.Prompt.Contains("轻蹲")) action = ShotAction.SquatStairAlign;
            else if (p.Prompt.Contains("捏") || p.Prompt.Contains("蓝帽画") || p.Prompt.Contains("接过")) action = ShotAction.PalmPush;
        }
        else if (chapter == 1)
            action = p.ShotId == "C03" ? ShotAction.PalmLiftRise : ShotAction.PalmDownSettle;
        else if (duel)
        {
            switch (duel.CurrentStage)
            {
                case DefenseStoryStage.Waiting_Unity1_BaguaReflect: action = ShotAction.BaguaReflectShield; break;
                case DefenseStoryStage.Waiting_Unity2_ThunderBreak: action = ShotAction.ThunderSlash; break;
                case DefenseStoryStage.Waiting_Unity3_ReturnWand: action = ShotAction.AwardSStamp; break;
            }
        }
        else if (chapter == 3)
        {
            var rig = UnityEngine.Object.FindAnyObjectByType<FlyingSwordSplineRig>();
            if (!rig) return;
            switch (rig.CurrentStage)
            {
                case FlightClassStage.WaitingForSummon: action = ShotAction.SummonFlyingSword; break;
                case FlightClassStage.WaitingToStepOnSword: action = ShotAction.FlightBoost; break;
                case FlightClassStage.FlyingChaseSnitch:
                    action = p.Prompt.Contains("抓住") ? ShotAction.GrabGoldenSnitch : ShotAction.FlightBoost;
                    break;
                case FlightClassStage.ReturningSnitch: action = ShotAction.GrabGoldenSnitch; break;
            }
        }
        if (action == ShotAction.None) return;
        if (exerciseGestures && (action == ShotAction.SquatStairAlign || action == ShotAction.ThunderSlash ||
            action == ShotAction.GrabGoldenSnitch)) { Exit("Gesture test attempted a shortcut"); return; }
        lastAction = now;
#if ENABLE_INPUT_SYSTEM
        if (useKeyboard)
        {
            EnsureKeyboard();
            var key = action switch
            {
                ShotAction.SquatStairAlign => Key.Digit2,
                ShotAction.ThunderSlash => Key.Digit3,
                ShotAction.PalmLiftRise => Key.Digit4,
                ShotAction.PalmDownSettle => Key.Digit5,
                ShotAction.BaguaReflectShield => Key.Digit6,
                ShotAction.SummonFlyingSword => Key.Digit7,
                ShotAction.GrabGoldenSnitch => Key.Digit8,
                ShotAction.AwardSStamp => Key.Digit9,
                ShotAction.FlightBoost => Key.B,
                ShotAction.PalmPush => Key.Space,
                _ => throw new InvalidOperationException("Missing test key for " + action)
            };
            Debug.Log($"[StoryKey] {key} ({(int)key})");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            releaseFrame = Time.frameCount + 2;
            return;
        }
#endif
        bus.TriggerFromPanel(action);
    }

    private static void Exit(string reason)
    {
        SessionState.SetBool(SessionKey, false);
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= Watch;
        if (reason == null && dragonOnly) Debug.Log($"[StoryCheck] PASS: DragonOpening ({(exerciseGestures ? "free casting" : "unattended rescue")}), stable HallArrival poster for one second.");
        else if (reason == null) Debug.Log($"[StoryCheck] PASS: four scenes, two choices, {duelStages.Count} duel stages, both D00 takes, three stamps, F04 flight and transparent handoff without F05.");
        else Debug.LogError("[StoryCheck] FAIL: " + reason);
        StoryReviewCapture.Finish();
        EditorApplication.Exit(reason == null ? 0 : 1);
    }
}
