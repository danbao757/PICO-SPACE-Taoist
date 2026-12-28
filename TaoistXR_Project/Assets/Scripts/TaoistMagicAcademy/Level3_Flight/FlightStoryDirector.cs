using System.Collections;
using System.Collections.Generic;
using TaoistMagicAcademy.Core;
using UnityEngine;

namespace TaoistMagicAcademy.Level3
{
    public sealed class FlightStoryDirector : MonoBehaviour
    {
        private GameObject _course;
        private GameObject _cast;
        private Material _wood, _brass, _velvet;
        private Transform _case, _lid;
        private Mesh _trayMesh, _lidMesh;
        private Material _panelFinish, _trayFinish, _orbFinish, _swordFinish, _swordPatch;
        private readonly List<Material> _extraFinishes = new List<Material>();
        private Material _gloves;
        private Mesh _gripMesh;
        private Transform _caseViewer;
        private Material _returnFrame, _flightSky;
        private static readonly int ContactId = Shader.PropertyToID("_Contact");
        private static readonly int HandoffId = Shader.PropertyToID("_Handoff");
        private const float SeatDistance = .68f;
        private static readonly Vector3 FilmedSeat = FrameOffset(756.6f, 843.7f, SeatDistance);
        // Pixel positions are measured on the unprojected 1440-square VR180 frames.
        private static Vector3 FrameOffset(float x, float y, float distance) =>
            Quaternion.Euler((y - 720f) / 8f, (x - 720f) / 8f, 0) * Vector3.forward * distance;
        private StoryPlayback _player;
        private FlyingSwordSplineRig _rig;
        private FlightWind _wind;
        public int ChallengeHits => _wind?.Hits ?? 0;
        public bool EnhancedBoost => _wind?.EnhancedBoost ?? false;
        public bool InSkyway => _wind?.Skyway.Active ?? false;
        public bool LapSprint => _wind?.Skyway.Sprinted ?? false;
        public int FlightRolls => _wind?.Roll.Count ?? 0;
        public int RollDirection => _wind?.Roll.Direction ?? 0;
        public bool Rolling => _wind?.Roll.Active ?? false;
        public float SkywaySeconds => _wind?.Skyway.Seconds ?? 0;
        private bool _patchOnChallenge;
        private static readonly Vector3 HeldBox = new Vector3(.042f, -.189f, .64f);
        private static readonly int SwordShiftId = Shader.PropertyToID("_SwordShift");
        private static readonly int CloakBridgeId = Shader.PropertyToID("_CloakBridge");
        private static readonly int ClearBroomId = Shader.PropertyToID("_ClearBroom");
        private static readonly (float t, float dy)[] SwordDriftKeys =
        {
            (0.00f, -26.1f), (0.17f, -35.8f), (0.33f, -38.8f), (0.50f, -35.1f),
            (0.67f, -27.9f), (0.83f, -22.2f), (1.00f, -15.8f), (1.17f,  -9.1f),
            (1.33f,  -4.8f), (1.50f,  +1.1f), (1.67f,  +4.7f), (1.83f,  +5.0f),
            (2.00f,  +3.9f), (2.33f,  -0.6f), (2.67f,  -5.5f), (3.00f,  -5.1f),
            (3.33f,  -2.4f), (3.67f,  +1.2f), (4.00f,  +0.4f), (4.10f,   0.0f)
        };
        private enum Surface { Lid, Tray, Prize, Blade }

        public IEnumerator Run(StoryPlayback player)
        {
            var rig = FindAnyObjectByType<FlyingSwordSplineRig>();
            if (rig == null)
            {
                Debug.LogError("Scene3 requires FlyingSwordSplineRig.", this);
                yield break;
            }

            _player = player;
            _rig = rig;
            _wind = new FlightWind(transform,player,rig);
            _course = GameObject.Find("/Environment_CastleFlightCourse");
            _cast = GameObject.Find("/NPCs_FlyingClass");
            bool hasChallenge = player.Has("E06_E08");
            var tail = hasChallenge ? player.Tail("E06_E08") : null;
            var finish = tail ? Resources.LoadAsync<Shader>("StoryProps/FlightFinish") : null;
            var swordPatchReq = hasChallenge ? Resources.LoadAsync<Shader>("StoryProps/FlightSwordPatch") : null;
            var hingedOrb = Resources.LoadAsync<GameObject>("StoryProps/SkyPrize");
            var skyShader = Resources.LoadAsync<Shader>("StoryProps/FlightSky");
            bool hasFinale = player.Has("F01_F03");
            var returnShader = hasFinale ? Resources.LoadAsync<Shader>("StoryProps/FlightReturn") : null;
            rig.BeginStory(hasChallenge);
#if UNITY_EDITOR
            // Let a fixed desktop view include the summoning arc and the open box.
            if (!UnityEngine.XR.XRSettings.isDeviceActive && player.Head.TryGetComponent<Camera>(out var preview))
                preview.fieldOfView = Mathf.Max(preview.fieldOfView, 78f);
#endif
            var race = new List<string>();
            foreach (string id in new[] { "E09_E10", player.Has("E11_E12") ? "E11_E12" : "E11_Temp",
                         "E13_E15", "E16_E18", "E19_E21" })
                if (player.Has(id)) race.Add(id);
            string firstRace = race.Count > 0 ? race[0] : null;
            string nextShot = hasChallenge ? "E06_E08" : firstRace;
            const string taunt = "右侧同学　“瞧他那样儿，东方来的……”";
            float tauntAt = -10f;
            if (player.Has("E01_E02"))
            {
                ShowCourse(false);
                // Subtitle the last part of the take instead of freezing it for another line.
                yield return player.Play("E01_E02", 4.50f, () =>
                {
                    if (nextShot != null) player.Preload(nextShot);
                    player.Dialogue(taunt);
                    tauntAt = Time.unscaledTime;
                    StoryAudio.PlayVoice("V20_Malfoy_FlightTaunt");
                }, 0, () =>
                {
                    player.Dialogue("飞行课教授　“欢迎来到飞行课！看我示范，握紧扫帚，轻蹬离地！”");
                    StoryAudio.PlayVoice("V19_Flight_Intro");
                });
            }
            else if (nextShot != null) player.Preload(nextShot);
            if (hingedOrb != null)
            {
                if (!hingedOrb.isDone) yield return hingedOrb;
                if (hingedOrb.asset is GameObject orbPrefab) rig.MountHingedOrb(orbPrefab);
            }
            if (!skyShader.isDone) yield return skyShader;
            if (rig.HasHingedWings && skyShader.asset is Shader sky && sky.isSupported)
                _flightSky = new Material(sky);
            if (finish != null)
            {
                if (!finish.isDone) yield return finish;
                var shader = finish.asset as Shader;
                if (shader != null && shader.isSupported)
                {
                    _panelFinish = FromTake(shader, tail, Surface.Lid);
                    _trayFinish = FromTake(shader, tail, Surface.Tray);
                    _orbFinish = ApplyOrbFinish(shader, tail, rig.PrizeVisual);
                    _swordFinish = FromTake(shader, tail, Surface.Blade, rig.SwordVisual);
                }
            }
            if (swordPatchReq != null)
            {
                if (!swordPatchReq.isDone) yield return swordPatchReq;
                var patchShader = swordPatchReq.asset as Shader;
                var cleanGrass = player.Tail("E01_E02");
                if (patchShader != null && patchShader.isSupported && cleanGrass != null)
                {
                    _swordPatch = new Material(patchShader) { name = "E06 Straight Sword Dome Patch" };
                    _swordPatch.SetTexture("_GrassTex", cleanGrass);
                }
            }
            ShowCourse(!player.Visible);
            if (!player.Visible)
            {
                yield return player.Fade(false);
                player.Dialogue(taunt);
                yield return new WaitForSeconds(2.8f);
            }
            while (Time.unscaledTime-tauntAt < 2.76f) yield return null;
            player.Dialogue("右侧同学　“怕是连飞天扫帚都没见过吧？”");
            yield return Summon(player, rig);
            while (StoryAudio.IsVoicePlaying && Time.unscaledTime-tauntAt < 6.75f) yield return null;

            if (hasChallenge)
            {
                ShowCourse(false);
                bool maskCurvedSword = _swordPatch != null;
                yield return player.Play("E06_E08", .55f,
                    () => { if (firstRace != null) player.Preload(firstRace); }, 0, () =>
                    {
                        if (maskCurvedSword)
                        {
                            // Erase the curved filmed blade on the dome and keep the straight 3D sword live.
                            _patchOnChallenge = true;
                            ApplySwordPatchParams(0f, true);
                            player.SetFrontOverride(_swordPatch);
                        }
                        else
                        {
                            rig.SetFilmedSword(true);
                        }
                        player.Dialogue("飞行课教授　“这就是东方的本命飞剑？真有意思！”");
                        StoryAudio.PlayVoice("V21_Flight_Challenge");
                    });
                ShowCourse(!player.Visible);
                if (!player.Visible)
                {
                    _patchOnChallenge = false;
                    player.SetFrontOverride(null);
                    rig.SetFilmedSword(false);
                }
                else if (_patchOnChallenge)
                {
                    ApplySwordPatchParams(0f, false);
                }
            }
            bool liveChallenge = !hasChallenge || !player.Visible;
            player.RaisedHint = true;
            if (liveChallenge) yield return OpenCase(player, rig);
            rig.ArmTakeOff();
            if (!liveChallenge) player.Dialogue("飞行课教授　“那就来场比赛，谁先抓到金色飞贼，我就给谁 S 章！”");
            player.ContinueHint("原地推掌起飞");
            rig.AwaitingInput = true;
            while (rig.CurrentStage == FlightClassStage.WaitingToStepOnSword)
            {
                if (liveChallenge) HoverPrize(rig);
                yield return null;
            }
            player.Hint("");
            yield return rig.PlayStepOnSword(player);
            if (liveChallenge)
            {
                Vector3 start = PrizePosition;
                Vector3 origin = _case.position;
                for (float t = 0; t < 1; t += Time.deltaTime / .72f)
                {
                    rig.RevealPrize(start + Vector3.forward * (t * t * 12f) + Vector3.up * (1.4f * t), 1);
                    _case.position = origin + Vector3.down * (.68f * t * t);
                    yield return null;
                }
                _case.gameObject.SetActive(false);
                rig.HideBall();
            }

            // Keep the camera still while the aerial footage provides motion.
            player.RaisedHint = false;
            if (firstRace != null && !player.Visible) yield return player.Fade(true, .14f);
            // Stage the return surface off screen, without replacing the close-up or
            // showing the live orb until the player actually catches the filmed one.
            if (returnShader != null && rig.HasHingedWings && _orbFinish && player.Poster("F01_F03"))
            {
                if (!returnShader.isDone) yield return returnShader;
                if (returnShader.asset is Shader shader && shader.isSupported)
                {
                    _returnFrame = new Material(shader) { mainTexture = player.Poster("F01_F03") };
                    _returnFrame.SetFloat("_SeatDistance", SeatDistance);
                }
            }
            // Stage the return material and parent before the first high-speed shot.
            // Keep the case hidden until a real catch to avoid a duplicate prize.
            if (_returnFrame)
            {
                _standbyCase = new GameObject("Flight_PrizeCase").transform;
                _standbyCase.gameObject.SetActive(false);
            }
            for (int i = 0; i < race.Count; i++)
            {
                ShowCourse(false);
                // Reuse the spare decoder during E19 instead of allocating/preparing
                // the 4096-square return clip on the interaction frame.
                string next = i + 1 < race.Count ? race[i + 1] : hasFinale ? "F01_F03" : null;
                bool lap = race[i] == "E11_E12" && next == "E13_E15";
                string preload = lap && _wind.Skyway.Filmed ? FlightSkyway.Shot : next;
                int index = i;
                yield return player.Play(race[i], .45f, () => { if (preload != null) player.Preload(preload); },
                    0, () =>
                    {
                        _wind.Begin(race[index]);
                        if (index == 0)
                        {
                            _patchOnChallenge = false;
                            player.SetFrontOverride(null);
                            rig.FinishStepForFlight(player);
                        }
                        else
                        {
                            rig.SetFilmedSword(false);
                        }
                    });
                // The extra lap has its own sprint. Do not advance the
                // five original race cues or allocate a third video decoder.
                if (lap && _wind.Skyway.Filmed)
                {
                    yield return player.Play(FlightSkyway.Shot, .45f, () => player.Preload(next),
                        0, _wind.Skyway.Enter);
                    _wind.Skyway.Exit();
                }
                else if (lap && player.Visible && player.Tail(race[i]))
                {
                    _wind.Skyway.Enter();
                    while (InSkyway) yield return null;
                }
            }
            if (race.Count == 0)
            {
                if (hasFinale) player.Preload("F01_F03");
                _patchOnChallenge = false;
                player.SetFrontOverride(null);
                rig.FinishStepForFlight(player);
            }

            if (race.Count == 0 && hasChallenge && !liveChallenge)
            {
                // Never put a second model over the prize baked into E06's final frame.
                if (!player.HoldPoster("E06_E08") && !player.HoldTail("E01_E02")) player.Hide();
            }
            if (!player.Visible) player.HoldTail("E01_E02");
            ShowCourse(!player.Visible);
            // Replace the filmed ball and both wings only on the still frame.
            // The close-up remains the single visible prize if either asset is missing.
            Vector3? filmedPrize = null;
            if (player.Visible && player.ShotId == "E19_E21" && player.Tail("E19_E21"))
                filmedPrize = FrameOffset(742, 626, .52f);
            else if (player.Visible && player.ShotId == "E11_Temp")
                filmedPrize = FrameOffset(701, 786, .52f);
            bool livePrize = filmedPrize.HasValue && player.ShotId == "E19_E21" && _flightSky && _orbFinish;
            if (livePrize) player.SetFrontOverride(_flightSky);
            _wind.BeginCatch();
            rig.BeginChase(player.Visible, race.Count > 0, filmedPrize, livePrize, EnhancedBoost);
            if (!player.Visible)
            {
                yield return player.Fade(false);
                player.Hint("推掌追金球");
                while (rig.CurrentStage == FlightClassStage.FlyingChaseSnitch && !rig.WithinReach)
                    yield return null;
            }
            player.RaisedHint = true;
            if (rig.CurrentStage == FlightClassStage.FlyingChaseSnitch)
                player.Hint("捏合抓住金球");
            while (rig.CurrentStage == FlightClassStage.FlyingChaseSnitch) yield return null;

            // Bind the case on the catch frame. The reveal can animate while the
            // player already moves the ball, even after a slow decoder frame.
            _wind.Caught();
            player.Hint("抓到了！");
            player.CoverUntilFirstFrame();
            if (livePrize) player.SetFrontOverride(null);
            rig.Land();
            player.Hide();
            bool filmedCase = PrepareFilmedCase(player);
            if (!filmedCase)
            {
                bool inHands = player.HoldPoster("E06_E08");
                if (inHands && _swordPatch != null)
                {
                    _swordPatch.SetFloat(SwordShiftId, -3.3f);
                    _swordPatch.SetFloat(CloakBridgeId, 0f);
                    _swordPatch.SetFloat(ClearBroomId, 1f);
                    player.SetFrontOverride(_swordPatch);
                }
                ShowCourse(!inHands && !player.HoldTail("E01_E02"));
                PresentCase(player.Head);
                if (inHands && _trayFinish) FitGloves(player.Head, player.Poster("E06_E08"));
            }
            var box = _case;
            // Track the same head translation as the poster, even during the fade.
            if (rig.PrizeVisual) rig.PrizeVisual.SetParent(box, true);
            // The hand can already move the ball while the case comes into view.
            // A release over the open case during this fade must not be lost.
            StartCoroutine(player.Fade(false, .15f));
            player.RaisedHint = true;
            StartCoroutine(ShowCaseCue(player,rig));
            Debug.Log($"[Story] Flight catch to case input: {(Time.realtimeSinceStartupAsDouble - rig.CaughtAt) * 1000:F0} ms");
            yield return rig.ReturnBall(box, filmedCase);
            _wind.Lock(box.position);
            player.Hint("");
            if (hasFinale)
            {
                if (filmedCase)
                {
                    // Restore exactly the first frame before starting the decoder.
                    for (float t = 0f; t < 1f; t += Time.deltaTime / .18f)
                    {
                        float blend = Mathf.SmoothStep(0, 1, t);
                        _returnFrame.SetFloat(HandoffId, blend);
                        _orbFinish.SetFloat(HandoffId, blend);
                        foreach (var mat in _extraFinishes) mat.SetFloat(HandoffId, blend);
                        yield return null;
                    }
                    _returnFrame.SetFloat(HandoffId, 1f);
                }
                else
                {
                    yield return player.Fade(true);
                    player.SetFrontOverride(null);
                }
                box.gameObject.SetActive(false);
                rig.HideBall();
                ShowCourse(false);
                yield return player.Play("F01_F03", 4f, () =>
                {
                    rig.AwardFlightStamp();
                    player.Dialogue("飞行课教授　“你们东方法师真了不起！”");
                }, 0, () =>
                {
                    player.Dialogue("飞行课教授　“太不可思议了！学院还从没人在一天内拿齐三枚 S 章。”");
                    StoryAudio.PlayVoice("V22_Flight_FinalePraise");
                });
                float deadline = Time.unscaledTime + 3.45f;
                while (StoryAudio.IsVoicePlaying && Time.unscaledTime < deadline) yield return null;
                player.Hint("");
                ShowCourse(!player.Visible);
            }
            else
            {
                var report = FindAnyObjectByType<SGradeReportCard>();
                if (report != null && report.CollectedStampCount == 2)
                {
                    player.Dialogue("飞行课教授　“你已经拿了两个 S？加上飞行课这枚，可就是三个了！”");
                    yield return new WaitForSeconds(2.9f);
                }
                player.Dialogue("飞行课教授　“你们东方魔法师真了不起！”");
                yield return new WaitForSeconds(1.8f);
                player.Hint("");
                if (_caseViewer)
                {
                    // The original poster has the case closed in both hands.
                    // Close the lid there instead of dropping a second case
                    // through the fingers on the way to the stamp.
                    for (float t = 0; t < 1; t += Time.deltaTime / .45f)
                    {
                        _lid.localRotation = Quaternion.Euler(Mathf.SmoothStep(24, -90, t), 0, 0);
                        if (t > .72f) rig.HideBall();
                        yield return null;
                    }
                }
                else
                {
                    Vector3 start = box.position;
                    for (float t = 0; t < 1; t += Time.deltaTime / .35f)
                    {
                        box.position = start + Vector3.down * (t * t * .65f);
                        yield return null;
                    }
                }
                box.gameObject.SetActive(false);
                rig.HideBall();
                rig.AwardFlightStamp();
            }
            if (rig.PrizeVisual) rig.PrizeVisual.SetParent(null, true);
            player.SetFrontOverride(null);
            player.RaisedHint = false;
        }

        private static IEnumerator ShowCaseCue(StoryPlayback player, FlyingSwordSplineRig rig)
        {
            yield return new WaitForSecondsRealtime(.42f);
            if (rig.CurrentStage == FlightClassStage.ReturningSnitch && rig.AwaitingInput && player.Prompt == "抓到了！")
                player.Hint("移到木盒松手");
        }

        private Transform _standbyCase;

        private bool PrepareFilmedCase(StoryPlayback player)
        {
            // The open lid, carved rim and both gloves all come from F01. Never
            // superimpose the procedural case on this take.
            var frame = player.Poster("F01_F03");
            if (!_returnFrame || !frame || !player.HoldPoster("F01_F03")) return false;
            ShowCourse(false);
            player.SetFrontOverride(_returnFrame);
            _caseViewer = player.Head;
            _case = _standbyCase ? _standbyCase : new GameObject("Flight_PrizeCase").transform;
            _case.position = _caseViewer.position + FilmedSeat;
            _case.gameObject.SetActive(true);
            void MatchFinish(Material mat)
            {
                mat.SetTexture("_ReturnFrame", frame);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry + 1;
            }
            MatchFinish(_orbFinish);
            foreach (var mat in _extraFinishes) MatchFinish(mat);
            return true;
        }

        private IEnumerator Summon(StoryPlayback player, FlyingSwordSplineRig rig)
        {
            // Start only after the introduction, resources and fade are complete.
            var assist = new SpellAssist(player, rig.Hands);
            if (rig.Hands) rig.Hands.ResetSummonInput();
            Vector3 forward = Vector3.ProjectOnPlane(player.Head.forward, Vector3.up);
            if (forward.sqrMagnitude < .001f) forward = Vector3.forward;
            var seal = new Pose(Vector3.zero, Quaternion.LookRotation(forward));
            const string detail = "拇指和食指轻轻一捏";
            player.ContinueHint("捏合手指，召唤飞剑");
            rig.AwaitingInput = true;
            while (rig.CurrentStage == FlightClassStage.WaitingForSummon)
            {
                // A stable heading and the same translation as the VR180 backdrop.
                // Looking at the seal or touching it is never required.
                seal.position = player.Head.position + seal.forward * .86f + Vector3.down * .105f;
                if (rig.TrySummonFromSeal(assist, seal)) break;
                if (assist.Relaxed && player.Prompt != detail) player.ContinueHint(detail);
                _wind.SummonSeal(seal, assist.Seconds, assist.Enhanced);
                yield return null;
            }
            assist.Hide();
            player.Hint("");
            // The seal collapses into the blade during the original launch arc.
            float start = Time.time;
            while (Time.time - start < .46f)
            {
                _wind.SummonSeal(seal, assist.Seconds, true, (Time.time - start) / .46f);
                yield return null;
            }
            _wind.ClearSeal();
            while (Time.time - start < FlyingSwordSplineRig.SummonDuration) yield return null;
            player.ContinueHint("飞剑已召来");
            yield return new WaitForSeconds(FlyingSwordSplineRig.SummonPauseDuration);
            player.Hint("");
        }

        private void ShowCourse(bool visible)
        {
            if (_course != null) _course.SetActive(visible);
            if (_cast != null) _cast.SetActive(visible);
        }

        private static float EvaluateSwordShift(float t)
        {
            if (t <= SwordDriftKeys[0].t) return SwordDriftKeys[0].dy;
            int last = SwordDriftKeys.Length - 1;
            if (t >= SwordDriftKeys[last].t) return SwordDriftKeys[last].dy;
            for (int i = 0; i < last; i++)
            {
                if (t <= SwordDriftKeys[i + 1].t)
                {
                    float u = Mathf.InverseLerp(SwordDriftKeys[i].t, SwordDriftKeys[i + 1].t, t);
                    return Mathf.Lerp(SwordDriftKeys[i].dy, SwordDriftKeys[i + 1].dy, u);
                }
            }
            return 0f;
        }

        private void ApplySwordPatchParams(float videoTime, bool playing)
        {
            if (_swordPatch == null) return;
            if (!playing)
            {
                _swordPatch.SetFloat(SwordShiftId, 0f);
                _swordPatch.SetFloat(CloakBridgeId, 0f);
                _swordPatch.SetFloat(ClearBroomId, 1f);
                return;
            }
            float t = Mathf.Max(0f, videoTime);
            float cloakBridge = Mathf.SmoothStep(0f, 1f, (t - .42f) / .20f) *
                                (1f - Mathf.SmoothStep(0f, 1f, (t - 1.52f) / .20f));
            float clearBroom = Mathf.SmoothStep(0f, 1f, (t - 1.58f) / .18f);
            _swordPatch.SetFloat(SwordShiftId, EvaluateSwordShift(t));
            _swordPatch.SetFloat(CloakBridgeId, cloakBridge);
            _swordPatch.SetFloat(ClearBroomId, clearBroom);
        }

        private void LateUpdate()
        {
            _wind?.Tick();
            if (_patchOnChallenge && _swordPatch != null && _player != null)
            {
                bool liveChallengeTake = _player.IsPlaying && _player.ShotId == "E06_E08";
                float t = liveChallengeTake ? Mathf.Max(0f, (float)_player.PlaybackTime) : 0f;
                ApplySwordPatchParams(t, liveChallengeTake);
                if (liveChallengeTake && _rig != null)
                    _rig.SetDesktopPreviewTilt(t < 1.55f ? 22f : 17f);
            }
            // Match the translation of the VR180 background without turning
            // the prop with the head. The fingers and tray share a depth.
            if (!_caseViewer || !_case) return;
            if (!_case.gameObject.activeSelf)
            {
                if (_returnFrame && _player.ShotId == "F01_F03" && _player.IsPlaying)
                    _returnFrame.SetFloat("_NearWeight", Mathf.SmoothStep(1f, 0f, (float)_player.PlaybackTime / 1.4f));
                return;
            }
            _case.position = _caseViewer.position + (_returnFrame ? FilmedSeat : HeldBox);
            if (!_returnFrame || !_rig.PrizeVisual) return;
            Vector3 delta = _rig.PrizeVisual.position - _case.position;
            float contact = 1f - Mathf.SmoothStep(0f, 1f, delta.magnitude / .13f);
            _returnFrame.SetVector("_Shadow", new Vector4(delta.x, delta.z, delta.y, contact));
            _orbFinish.SetFloat(ContactId, contact);
            foreach (var mat in _extraFinishes) mat.SetFloat(ContactId, contact);
        }

        private void FitGloves(Transform head, Texture poster)
        {
            _caseViewer = head;
            _case.position = head.position + HeldBox;
            _case.localScale = Vector3.one * .70f;
            // The visible gloves in the E06 opening frame overlap the front
            // of the case. Sample only the fingers and the two cuffs.
            const int cols = 90, rows = 38;
            var verts = new Vector3[(cols+1)*(rows+1)];
            var uv = new Vector2[verts.Length];
            var colors = new Color[verts.Length];
            var indices = new int[cols*rows*6];
            int k = 0;
            for (int j = 0; j <= rows; ++j)
            for (int i = 0; i <= cols; ++i)
            {
                int a = j*(cols+1)+i;
                float x = 662 + i*2, y = 834 + j*2;
                float w = 2.3f;
                float finger = new Vector2((x-733)/31, (y-879)/20).magnitude;
                float left = Mathf.Max((1-finger)*17, Mathf.Min(725-x, y-855+.35f*(x-705)));
                float right = Mathf.Min(x-811+.09f*(875-y), y-849-.50f*(x-812));
                float mask = Mathf.Max(left, right);
                mask = Mathf.Min(mask, Mathf.Min(y-838, 905-y));
                mask = Mathf.Min(mask, Mathf.Min(x-668, 836-x));
                var ray = Quaternion.Euler((y-720)/8, (x-720)/8, 0) * Vector3.forward;
                verts[a] = (ray * (.573f/ray.z) - HeldBox) / .70f;
                uv[a] = new Vector2(x/1440,1-y/1440);
                colors[a] = new Color(1,1,1,Mathf.SmoothStep(0,1,(mask+w)/(2*w)));
                if (i == cols || j == rows) continue;
                indices[k++]=a; indices[k++]=a+1; indices[k++]=a+cols+2;
                indices[k++]=a; indices[k++]=a+cols+2; indices[k++]=a+cols+1;
            }
            _gripMesh = new Mesh { name = "E06 grip", vertices = verts, uv = uv, colors = colors, triangles = indices };
            _gripMesh.UploadMeshData(true);
            _gloves = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { renderQueue = 2995 };
            _gloves.SetTexture("_BaseMap", poster);
            _gloves.SetColor("_BaseColor", Color.white);
            _gloves.SetFloat("_Surface", 1);
            _gloves.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _gloves.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _gloves.SetInt("_ZWrite", 0);
            _gloves.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            var grip = new GameObject("E06 Gloved fingers", typeof(MeshFilter), typeof(MeshRenderer));
            grip.transform.SetParent(_case, false);
            grip.GetComponent<MeshFilter>().sharedMesh = _gripMesh;
            var renderer = grip.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _gloves;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private Material ApplyOrbFinish(Shader shader, Texture tail, Transform prop)
        {
            if (!prop) return null;
            var host = prop.Find("GoldenOrb_AIModel");
            var hinged = host ? host.Find("SkyPrize") : null;
            if (!hinged) return FromTake(shader, tail, Surface.Prize, prop);
            Material primary = null;
            foreach (var r in hinged.GetComponentsInChildren<MeshRenderer>(true))
            {
                var slots = r.sharedMaterials;
                bool isWing = r.name == "Wing_L" || r.name == "Wing_R";
                for (int i = 0; i < slots.Length; i++)
                {
                    var src = slots[i];
                    Texture atlas = null;
                    if (src != null)
                        atlas = src.HasProperty("baseColorTexture") ? src.GetTexture("baseColorTexture") : src.mainTexture;
                    bool silver = isWing && i == 0;
                    var mat = new Material(shader) { name = "SkyPrize " + r.name + "_" + i };
                    mat.SetFloat("_Part", silver ? 5f : isWing ? 6f : 4f);
                    mat.SetTexture("_Tail", tail);
                    mat.SetTexture("_PrizeFrame", _player.Tail("E19_E21") ?? tail);
                    mat.mainTexture = atlas != null ? atlas : Texture2D.whiteTexture;
                    slots[i] = mat;
                    if (primary == null) primary = mat;
                    else _extraFinishes.Add(mat);
                }
                r.sharedMaterials = slots;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return primary;
        }

        // Preserve the original GLB materials on disk. Projection coordinates
        // are for T01 and T02 only. Other models retain their own materials.
        private static Material FromTake(Shader shader, Texture tail, Surface surface, Transform prop = null)
        {
            MeshRenderer renderer = null;
            Texture atlas = null;
            if (surface == Surface.Prize || surface == Surface.Blade)
            {
                if (!prop) return null;
                var model = prop.Find(surface == Surface.Prize ? "GoldenOrb_AIModel" : "FlyingSword_AIModel");
                if (!model) return null;
                var meshes = model.GetComponentsInChildren<MeshRenderer>(true);
                if (meshes.Length != 1 || meshes[0].sharedMaterials.Length != 1) return null;
                renderer = meshes[0];
                var size = renderer.localBounds.size;
                if (surface == Surface.Prize ? Mathf.Abs(size.x - 1.122f) > .01f : Mathf.Abs(size.y - 1.2f) > .01f)
                    return null;
                var source = renderer.sharedMaterial;
                if (!source) return null;
                atlas = source.HasProperty("baseColorTexture") ? source.GetTexture("baseColorTexture") : source.mainTexture;
                if (!atlas) return null;
            }
            var finish = new Material(shader) { name = "E06 " + surface };
            finish.SetFloat("_Part", (int)surface);
            finish.SetTexture("_Tail", tail);
            if (renderer)
            {
                finish.mainTexture = atlas;
                renderer.sharedMaterial = finish;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return finish;
        }

        // Live interlude if the E06-E08 close-up cannot be played. Reuse the same
        // brass-trimmed case, lid and ball again at the end of the race.
        private IEnumerator OpenCase(StoryPlayback player, FlyingSwordSplineRig rig)
        {
            player.Dialogue("飞行课教授　“那就来场比赛，让我们见识见识！”");
            var box = PresentCase(player.Head);
            var target = box.position;
            for (float t = 0; t < 1; t += Time.deltaTime / 1.8f)
            {
                float open = Mathf.SmoothStep(0, 1, (t - .24f) / .5f);
                float spread = Mathf.SmoothStep(0, 1, (t - .62f) / .38f);
                box.position = target + Vector3.down * Mathf.SmoothStep(.53f, 0, t / .41f);
                _lid.localRotation = Quaternion.Euler(Mathf.Lerp(-90, 24, open), 0, 0);
                rig.RevealPrize(Vector3.Lerp(box.position, PrizePosition, spread), spread);
                yield return null;
            }
            _lid.localRotation = Quaternion.Euler(24, 0, 0);
            player.Dialogue("飞行课教授　“第一个抓到金色飞贼的人，我给予他 S！”");
            for (float t = 0; t < 2.1f; t += Time.deltaTime)
            {
                HoverPrize(rig);
                yield return null;
            }
        }

        private Vector3 PrizePosition => _case.position +
            new Vector3(.013f * Mathf.Sin(Time.time * 2.04f), .18f + .009f * Mathf.Sin(Time.time * 4.5f), 0);

        private void HoverPrize(FlyingSwordSplineRig rig) => rig.RevealPrize(PrizePosition, 1);

        // The origin of the open box is the resting point of the folded ball.
        private Transform PresentCase(Transform head)
        {
            Vector3 position = head.position + Vector3.forward * .59f + Vector3.down * .215f;
            if (_case != null)
            {
                _case.position = position;
                _case.localScale = Vector3.one;
                _case.gameObject.SetActive(true);
                return _case;
            }
            var box = _case = new GameObject("Flight_PrizeCase").transform;
            box.position = position;
            if (!_panelFinish)
            {
                _wood = Finish(new Color(.42f, .20f, .094f), .05f);
                _brass = Finish(new Color(.91f, .64f, .34f), .62f);
                _velvet = Finish(new Color(.28f, .035f, .067f), 0f);
            }
            _trayMesh = BuildCaseHalf(box, false);
            var lid = _lid = new GameObject("Hinged lid").transform;
            lid.SetParent(box, false);
            lid.localPosition = new Vector3(0, -.006f, .081f);
            lid.localRotation = Quaternion.Euler(24, 0, 0);
            _lidMesh = BuildCaseHalf(lid, true);
            return box;
        }

        private static Material Finish(Color color, float metallic)
        {
            // The flight HDR probes overexpose small props at arm's length. Keep
            // the velvet and brass readable against the filmed sunset.
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color * .55f };
            mat.SetFloat("_Smoothness", .27f);
            mat.SetFloat("_Metallic", metallic * .5f);
            mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            return mat;
        }

        // Two small meshes. Each ring follows a rounded rectangle in millimetres.
        // The filmed finish needs one draw per half. The fallback has three slots.
        private Mesh BuildCaseHalf(Transform parent, bool lid)
        {
            var finish = lid ? _panelFinish : _trayFinish;
            var part = new GameObject(lid ? "Raised panel" : "Recessed tray", typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(parent, false);
            part.transform.localPosition = lid ? Vector3.up * .081f : Vector3.down * .006f;
            if (!lid) part.transform.localRotation = Quaternion.Euler(90, 0, 0);
            const int wood = 0, brass = 1, velvet = 2, points = 20;
            var vertices = new List<Vector3>(512);
            var faces = finish ? new[] { new List<int>(2400) } :
                new[] { new List<int>(), new List<int>(), new List<int>() };
            void Triangle(int mat, int a, int b, int c)
            {
                if (finish) mat = 0;
                faces[mat].Add(a);
                faces[mat].Add(b);
                faces[mat].Add(c);
            }
            void Ring(int mat, float x, float y, float radius, float depth)
            {
                int first = vertices.Count;
                for (int i = 0; i < points; i++)
                {
                    float a = (i / 5 + i % 5 * .25f) * Mathf.PI * .5f;
                    var corner = new Vector3(i < 5 || i >= 15 ? x - radius : radius - x,
                        i < 10 ? y - radius : radius - y, depth);
                    vertices.Add((corner + new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * radius) * .001f);
                    if (first == 0) continue;
                    int k = first + i, j = first + (i + 1) % points;
                    Triangle(mat, k - points, k, j - points);
                    Triangle(mat, j - points, k, j);
                }
            }
            void Cap(int mat, bool back)
            {
                int root = vertices.Count - points;
                for (int i = 1; i < points - 1; i++)
                    Triangle(mat, root, root + i + (back ? 0 : 1), root + i + (back ? 1 : 0));
            }
            float thick = lid ? 36 : 51;
            Ring(wood, 109, 74, 8, thick);
            Cap(wood, true);
            Ring(wood, 114, 79, 10, thick - 3);
            Ring(brass, 115, 80, 10, thick - 5);
            Ring(wood, 115, 80, 10, 6);
            Ring(brass, 115, 80, 10, 4);
            Ring(wood, 112, 77, 9, 0);
            Ring(wood, 106, 71, 7, 0);
            Ring(brass, 104, 69, 7, -1);
            Ring(brass, 102, 67, 6, 1);
            Ring(wood, 100, 65, 6, 9);
            Ring(velvet, 97, 62, 6, 10);
            Ring(velvet, 94, 59, 6, 8);
            Ring(velvet, 91, 56, 6, 8);
            Ring(brass, 90, 55, 6, 8);
            Ring(velvet, 84, 49, 7, 7);
            if (!lid)
            {
                Ring(velvet, 49, 33, 27, 7);
                Ring(velvet, 28, 25, 23, 12);
                Ring(velvet, 20, 18, 16, 22);
            }
            Cap(velvet, false);
            if (lid && !finish)
            {
                // Beaten brass wing motif echoes the shape of the prize.
                void Inlay(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
                {
                    int k = vertices.Count;
                    foreach (var p in new[] { a, b, c, d })
                        vertices.Add(new Vector3(p.x, p.y, 6) * .001f);
                    bool reverse = Vector3.Cross(b - a, c - a).z > 0;
                    Triangle(brass, k, k + (reverse ? 2 : 1), k + (reverse ? 1 : 2));
                    Triangle(brass, k, k + (reverse ? 3 : 2), k + (reverse ? 2 : 3));
                }
                Inlay(new Vector2(0, 20), new Vector2(11, 0), new Vector2(0, -20), new Vector2(-11, 0));
                for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 3; i++)
                {
                    float y = 6 - 7 * i;
                    Inlay(new Vector2(side * 13, y), new Vector2(side * 31, y + 2),
                        new Vector2(side * (62 - i * 10), y + 14 - 4 * i), new Vector2(side * 30, y - 2));
                }
            }
            var mesh = new Mesh { name = part.name };
            mesh.SetVertices(vertices);
            mesh.subMeshCount = faces.Length;
            for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i], i);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            if (finish) renderer.sharedMaterial = finish;
            else renderer.sharedMaterials = new[] { _wood, _brass, _velvet };
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return mesh;
        }

        private void OnDestroy()
        {
            _wind?.Dispose();
            if (_player != null)
            {
                _player.SetFrontOverride(null);
                _player.SetDomeOffset(Vector3.zero);
            }
            if (_trayMesh != null) Destroy(_trayMesh);
            if (_lidMesh != null) Destroy(_lidMesh);
            if (_wood != null) Destroy(_wood);
            if (_brass != null) Destroy(_brass);
            if (_velvet != null) Destroy(_velvet);
            if (_panelFinish != null) Destroy(_panelFinish);
            if (_trayFinish != null) Destroy(_trayFinish);
            if (_orbFinish != null) Destroy(_orbFinish);
            foreach (var mat in _extraFinishes) if (mat != null) Destroy(mat);
            _extraFinishes.Clear();
            if (_swordFinish != null) Destroy(_swordFinish);
            if (_swordPatch != null) Destroy(_swordPatch);
            if (_returnFrame) Destroy(_returnFrame);
            if (_flightSky) Destroy(_flightSky);
            if (_gloves) Destroy(_gloves);
            if (_gripMesh) Destroy(_gripMesh);
        }
    }
}
