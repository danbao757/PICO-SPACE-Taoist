using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Video;
using TaoistMagicAcademy.Core;

namespace TaoistMagicAcademy.Level2
{
    public enum DefenseStoryStage
    {
        Playing_D01_Intro = 0,
        Waiting_Unity1_BaguaReflect = 1,
        Playing_D02_ReflectAndProfStepUp = 2,
        Waiting_Unity2_ThunderBreak = 3,
        Playing_D03_DropWandShock = 4,
        Waiting_Unity3_ReturnWand = 5,
        Playing_D04_ApplauseAndStamp = 6,
        Completed = 7,
        Playing_D00_PairDemo = 8
    }

    /// <summary>
    /// D 段（黑魔法防御课）PICO Story 180° 视频 + Unity 6 裸手交互总导演：
    /// - 前向 180° 内翻半球幕，按同一套经纬度投影放置视频与三维道具。
    /// - 双 VideoPlayer 交替预加载，使用尾帧等待交互和处理解码失败。
    /// - 与 DefenseDuelController / EnemyDuelCaster / SGradeReportCard 严密状态机互锁：
    ///   D01 -> Unity①八卦盾反弹 -> 原地回弹衔接 D02 -> Unity②天雷破盾 -> 光片散尽衔接 D03 -> Unity③裸手捡棒递还 -> D04 -> 成绩单盖第2枚S章
    /// </summary>
    public class DefenseDuelStoryDirector : MonoBehaviour
    {
        [Header("核心系统引用")]
        [SerializeField] private ShotTriggerBus triggerBus;
        [SerializeField] private Transform headCamera;
        [SerializeField] private DefenseDuelController duelController;
        [SerializeField] private EnemyDuelCaster enemyCaster;
        [SerializeField] private SGradeReportCard reportCard;

        [Header("D 段 4 条 180° 定稿视频（4096x4096 / 1:1）")]
        [SerializeField] private VideoClip clipD01Intro;
        [SerializeField] private VideoClip clipD02ReflectStepUp;
        [SerializeField] private VideoClip clipD03DropWand;
        [SerializeField] private VideoClip clipD04Applause;

        [Header("D 段 4 张 4096x4096 无损尾帧（等待玩家裸手交互时定格零黑屏）")]
        [SerializeField] private Texture2D tailD01;
        [SerializeField] private Texture2D tailD02;
        [SerializeField] private Texture2D tailD03;
        [SerializeField] private Texture2D tailD04;

        [Header("D00 课前两两对决演示（置于 D01 前的 10 秒剧情铺垫）")]
        [SerializeField] private VideoClip clipD00aPairIntro;
        [SerializeField] private VideoClip clipD00bPairDemo;
        [SerializeField] private Texture2D tailD00a;
        [SerializeField] private Texture2D tailD00b;
        [Tooltip("当前 D03 尾帧拍到了桌面魔杖。替换为已清空桌面的尾帧后可关闭。")]
        [SerializeField] private bool maskFilmedWand = true;

        [Header("180° 球幕与转场参数")]
        [SerializeField] private float domeRadius = 35f;
        [SerializeField] private int renderTextureSize = 4096;
        [SerializeField] private float domeYawOffsetDegrees = 0f;
        [SerializeField] private bool disableSceneFogForVideoDome = true;
        [SerializeField] private float round1FirstCastDelay = 0.65f;
        [SerializeField] private float round1RetryCastInterval = 4.2f;
        [SerializeField] private float d04StampTriggerDelay = 4.0f;
        [SerializeField] private bool hideLegacyGeometryOnStart = true;
        [SerializeField] private GameObject[] legacyGeometryRoots;

        [Header("状态监控与编辑器测试")]
        [SerializeField] private DefenseStoryStage currentStage = DefenseStoryStage.Playing_D01_Intro;
#if UNITY_EDITOR
        [Tooltip("勾选后在 Unity 编辑器中可自动演示全套 D01→Unity①→D02→Unity②→D03→Unity③→D04 流程")]
        [SerializeField] private bool autoDemoInEditor = false;
        [SerializeField] private bool showEditorDebugOverlay;
#endif

        public DefenseStoryStage CurrentStage => currentStage;
        public bool PairIntroCompleted { get; private set; }
        public bool PairDemoCompleted { get; private set; }

        private GameObject _domeRoot;
        private MeshRenderer _frontDomeRenderer;
        private Material _frontDomeMat;
        private Material _backDomeMat;
        private MeshRenderer _clothPatch;
        private Material _clothMaterial;
        private FilmedDuelWand _filmedWand;
        private RenderTexture _rtA;
        private RenderTexture _rtB;
        private VideoPlayer _playerA;
        private VideoPlayer _playerB;
        private bool _usingPlayerA = true;
        private VideoPlayer _activePlayer;
        private bool _videoFinishedFlag;
        private bool _videoError;
        private bool _hasFrame;
        private int _framedClip = -1;
        private Quaternion _panFrom, _panTo;
        private float _panStart, _panDuration;
        private bool _stampAwarded;
        private bool _savedFog;
        private VideoClip[] _clips;
        private Texture2D[] _tails;

        private const int ClipD01 = 0, ClipD02 = 1, ClipD03 = 2, ClipD04 = 3, ClipD00a = 4, ClipD00b = 5;
        private int _firstClip = ClipD01;

        private Coroutine _retryCastRoutine;
        private bool _framingOpponent;

        private void Awake()
        {
            _clips = new[] { clipD01Intro, clipD02ReflectStepUp, clipD03DropWand, clipD04Applause, clipD00aPairIntro, clipD00bPairDemo };
            _tails = new[] { tailD01, tailD02, tailD03, tailD04, tailD00a, tailD00b };
        }

        private void OnEnable()
        {
            if (duelController != null)
            {
                duelController.OnRound1Reflected += HandleRound1Reflected;
                duelController.OnRound2ShieldBroken += HandleRound2ShieldBroken;
                duelController.OnWandOffered += HandleWandOffered;
            }
            if (_domeRoot != null)
            {
                _domeRoot.SetActive(true);
                if (disableSceneFogForVideoDome) RenderSettings.fog = false;
                RestartStorySequence();
            }
        }

        private void OnDisable()
        {
            if (duelController != null)
            {
                duelController.OnRound1Reflected -= HandleRound1Reflected;
                duelController.OnRound2ShieldBroken -= HandleRound2ShieldBroken;
                duelController.OnWandOffered -= HandleWandOffered;
            }
            if (_domeRoot != null)
            {
                StopAllStoryCoroutines();
                _domeRoot.SetActive(false);
                if (disableSceneFogForVideoDome &&
                    gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene())
                    RenderSettings.fog = _savedFog;
            }
        }

        private void Start()
        {
            if (headCamera == null && Camera.main != null) headCamera = Camera.main.transform;
            if (enemyCaster != null) enemyCaster.SetProjectileSpeed(3.2f);

            _savedFog = RenderSettings.fog;
            if (disableSceneFogForVideoDome)
            {
                // PICO Story 180° 视频已自带电影级体积雾，关闭 Unity 全局雾以免冲淡 35m 球幕画面
                RenderSettings.fog = false;
            }

            if (hideLegacyGeometryOnStart)
            {
                HideLegacyVisuals();
            }

            Build180DomeRig();
            if (maskFilmedWand && tailD03 != null) BuildClothPatch();
            BuildDualVideoPlayers();
            if (duelController != null) duelController.BindHall(_frontDomeMat);

            RestartStorySequence();
        }

        private void LateUpdate()
        {
            // 仅跟随玩家头部世界位置，保持世界朝向锁定，避免 6DoF 轻微位移导致球幕畸变
            if (_domeRoot != null && headCamera != null)
            {
                _domeRoot.transform.position = headCamera.position;
                // Do not reframe the frozen opponent during the reflected spell.
                // The desktop pan starts on the new take's first decoded frame.
                if (UnityEngine.XR.XRSettings.isDeviceActive || _framedClip < 0)
                    _domeRoot.transform.rotation = Quaternion.Euler(0, domeYawOffsetDegrees, 0);
                else
                    _domeRoot.transform.rotation = Quaternion.Slerp(_panFrom, _panTo,
                        Mathf.SmoothStep(0, 1, (Time.unscaledTime - _panStart) / _panDuration));
                // 用定稿尾帧的像素坐标定位。头部平移时与球幕一起移动，转头时留在原方向。
                if (currentStage == DefenseStoryStage.Waiting_Unity1_BaguaReflect && enemyCaster != null)
                    enemyCaster.PlaceStoryWand(StoryPoint(470, 689, 3.8f));
                if (currentStage == DefenseStoryStage.Waiting_Unity2_ThunderBreak ||
                    currentStage == DefenseStoryStage.Playing_D03_DropWandShock)
                    PositionWard();
                if (currentStage == DefenseStoryStage.Playing_D03_DropWandShock &&
                    _framedClip == 2 && _activePlayer != null && _hasFrame)
                    _filmedWand?.Drop((float)_activePlayer.time);
                else if (currentStage == DefenseStoryStage.Waiting_Unity3_ReturnWand)
                {
                    duelController.PlaceStoryWandTargets(StoryPoint(791, 1019, 0.68f), StoryPoint(1098, 897, 0.85f));
                    _filmedWand?.Follow(duelController.HoldingStoryWand, duelController.StoryWand);
                }
                else if (currentStage == DefenseStoryStage.Playing_D04_ApplauseAndStamp &&
                    _framedClip == 3 && _activePlayer != null && _hasFrame)
                    _filmedWand?.Handoff((float)_activePlayer.time, duelController?.OfferedPinch);
            }
        }

        private void PositionWard()
        {
            // The end of the wooden wand almost touches D02's right edge.
            // Keep the ward suspended over the aisle, between both casters.
            // The projected right rim stays clear of the professor's hand.
            duelController.PlaceStoryShield(StoryPoint(902,710,2.65f), StoryPoint(1436,496,3.15f));
        }

        private Vector3 StoryPoint(float pixelX, float pixelY, float distance)
        {
            var rotation = Quaternion.Euler((pixelY - 720f) / 8f, (pixelX - 720f) / 8f, 0f);
            return _domeRoot.transform.TransformPoint(rotation * Vector3.forward * distance);
        }

        private void OnDestroy()
        {
            if (_playerA != null) { _playerA.frameReady -= OnFrameReady; _playerA.loopPointReached -= OnVideoLoopPointReached; _playerA.errorReceived -= OnVideoErrorReceived; }
            if (_playerB != null) { _playerB.frameReady -= OnFrameReady; _playerB.loopPointReached -= OnVideoLoopPointReached; _playerB.errorReceived -= OnVideoErrorReceived; }
            if (_rtA != null) { _rtA.Release(); Destroy(_rtA); }
            if (_rtB != null) { _rtB.Release(); Destroy(_rtB); }
            if (_frontDomeMat != null) Destroy(_frontDomeMat);
            if (_backDomeMat != null) Destroy(_backDomeMat);
            if (_clothMaterial != null) Destroy(_clothMaterial);
            _filmedWand?.Dispose();

            if (_domeRoot != null)
            {
                foreach (MeshFilter filter in _domeRoot.GetComponentsInChildren<MeshFilter>(true))
                    if (filter.sharedMesh != null) Destroy(filter.sharedMesh);
                Destroy(_domeRoot);
            }
        }

        public void RestartStorySequence()
        {
            StopAllStoryCoroutines();
            _framedClip = -1;
            _usingPlayerA = true;
            _stampAwarded = false;
            StoryPlayback.Active?.Hint("");
            // 交给总流程维护跨课印章，重播 D01 不能清掉已获得的魔咒课印章。
            _frontDomeRenderer.sharedMaterial = _backDomeMat;
            if (_clothPatch != null) _clothPatch.enabled = false;
            _filmedWand?.Hide();

            if (enemyCaster != null) enemyCaster.ResetCaster();
            if (duelController != null)
            {
                duelController.BeginWaitingForIntro();
            }

            StartCoroutine(PlayD01ThenStartRound1Routine());
        }

        private void StopAllStoryCoroutines()
        {
            StopAllCoroutines();
            StoryAudio.StopVoice();
            _retryCastRoutine = null;
            _framingOpponent = false;
            _activePlayer = null;
            if (_playerA != null) _playerA.Stop();
            if (_playerB != null) _playerB.Stop();

        }

        // =====================================================================
        // 主剧情状态机（D01 -> Unity① -> D02 -> Unity② -> D03 -> Unity③ -> D04）
        // =====================================================================

        private IEnumerator PlayD01ThenStartRound1Routine()
        {
            PairIntroCompleted = PairDemoCompleted = false;
            bool hasD00a = clipD00aPairIntro != null;
            bool hasD00b = clipD00bPairDemo != null;
            _firstClip = hasD00a ? ClipD00a : (hasD00b ? ClipD00b : ClipD01);

            if (hasD00a)
            {
                currentStage = DefenseStoryStage.Playing_D00_PairDemo;
                Debug.Log("[DefenseDuelStoryDirector] 阶段 0a：播放 D00a（教授宣规与两同学列队）");
                StoryPlayback.Active?.Dialogue("防御课教授　“本节分防守与进攻两轮考核。第一轮，两两对决，开始。”");
                yield return PlayClipAndHoldTailRoutine(ClipD00a, preloadNextIndex: hasD00b ? ClipD00b : ClipD01);
            }

            if (hasD00b)
            {
                currentStage = DefenseStoryStage.Playing_D00_PairDemo;
                Debug.Log("[DefenseDuelStoryDirector] 阶段 0b：播放 D00b（两同学西方魔杖攻防演示）");
                yield return PlayClipAndHoldTailRoutine(ClipD00b, preloadNextIndex: ClipD01);
                StoryPlayback.Active?.Hint("");
                // 演示结束后短暂暗场转场，自然切到下一组（玩家登场对阵马尔福）。
                if (StoryPlayback.Active != null) yield return StoryPlayback.Active.Fade(true, 0.20f);
            }
            else if (hasD00a)
            {
                StoryPlayback.Active?.Hint("");
                if (StoryPlayback.Active != null) yield return StoryPlayback.Active.Fade(true, 0.20f);
            }

            currentStage = DefenseStoryStage.Playing_D01_Intro;
            Debug.Log("[DefenseDuelStoryDirector] 阶段 1/7：播放 D01（下一组轮到玩家，马尔福举杖挑衅）");
            if (_firstClip != ClipD01)
                StoryPlayback.Active?.Dialogue("下一组　东方交换生 对阵 马尔福");
            yield return PlayClipAndHoldTailRoutine(ClipD01, preloadNextIndex: ClipD02);

            // 进入 Unity①：第 1 轮防守（八卦盾反弹）
            currentStage = DefenseStoryStage.Waiting_Unity1_BaguaReflect;
            if (StoryPlayback.Active) StoryPlayback.Active.RaisedHint = true;
            StoryPlayback.Active?.Hint("双掌向上画弧");
            enemyCaster?.PlaceStoryWand(StoryPoint(470, 689, 3.8f));
            Debug.Log("[DefenseDuelStoryDirector] 阶段 2/7：等待 Unity① 八卦盾反弹（真手双掌画弧 / 键盘按 6 / 点左上角按钮）");
            if (duelController != null)
            {
                duelController.EnterRound1Defense();
            }

            _retryCastRoutine = StartCoroutine(Round1SpellCastLoopRoutine());

#if UNITY_EDITOR
            if (autoDemoInEditor)
            {
                yield return new WaitForSeconds(1.25f);
                if (currentStage == DefenseStoryStage.Waiting_Unity1_BaguaReflect)
                    duelController?.TriggerDebugActionForCurrentPhase();
            }
#endif
        }

        private IEnumerator Round1SpellCastLoopRoutine()
        {
            yield return new WaitForSeconds(round1FirstCastDelay);
            float waitV15 = 0f;
            while (StoryAudio.IsVoicePlaying && waitV15 < 0.8f) { waitV15 += Time.deltaTime; yield return null; }
            bool voiced = false;
            while (currentStage == DefenseStoryStage.Waiting_Unity1_BaguaReflect)
            {
                if (!duelController || !enemyCaster) yield break;
                int beat = duelController.GuardBeats;
                duelController.WindUp();
                yield return new WaitForSeconds(duelController.Telegraph);
                if (currentStage != DefenseStoryStage.Waiting_Unity1_BaguaReflect) yield break;
                if (!voiced)
                {
                    voiced = true;
                    StoryAudio.PlayVoice("V16_Malfoy_Disarm");
                    StoryPlayback.Active?.Dialogue("马尔福　“除你武器！”");
                    StoryPlayback.Active?.ContinueHint("双掌向上画弧");
                }
                enemyCaster.CastWesternSpell();
                while (enemyCaster.StoryProjectile) yield return null;
                // A miss repeats only this beat. Leave time to see the cracks close
                // before telegraphing the next trajectory.
                bool missed = beat == duelController.GuardBeats;
                yield return new WaitForSeconds(missed ? Mathf.Clamp(round1RetryCastInterval*.23f,.75f,1.24f) : .64f);
            }
        }

        private void HandleRound1Reflected()
        {
            if (currentStage != DefenseStoryStage.Waiting_Unity1_BaguaReflect) return;
            if (_retryCastRoutine != null) { StopCoroutine(_retryCastRoutine); _retryCastRoutine = null; }
            StoryPlayback.Active?.Hint("");
            currentStage = DefenseStoryStage.Playing_D02_ReflectAndProfStepUp;
            StartCoroutine(PlayD02ThenStartRound2Routine());
        }

        private IEnumerator PlayD02ThenStartRound2Routine()
        {
            // Keep the wand in frame until the returning spell reaches it.
            yield return new WaitForSeconds(duelController.ReflectionSeconds + .10f);
            StoryPlayback.Active?.Hint("");

            enemyCaster?.ResetCaster();
            Debug.Log("[DefenseDuelStoryDirector] 阶段 3/7：播放 D02（反弹退场与教授上台举棒）");
            yield return PlayClipAndHoldTailRoutine(1, preloadNextIndex: 2);

            // 进入 Unity②：教授举杖，银纹蓝盾展开。
            currentStage = DefenseStoryStage.Waiting_Unity2_ThunderBreak;
            if (StoryPlayback.Active) StoryPlayback.Active.RaisedHint = true;
            StoryPlayback.Active?.ContinueHint("并指描雷符");
            Debug.Log("[DefenseDuelStoryDirector] 阶段 4/7：等待 Unity② 虚空画天雷符破蓝盾（并指画到底自动发射 / 键盘按 3 或点左上角按钮）");
            if (duelController != null)
            {
                PositionWard();
                duelController.EnterRound2Offense();
            }

#if UNITY_EDITOR
            if (autoDemoInEditor)
            {
                yield return new WaitForSeconds(1.5f);
                if (currentStage == DefenseStoryStage.Waiting_Unity2_ThunderBreak)
                    duelController?.TriggerDebugActionForCurrentPhase();
            }
#endif
        }

        private void HandleRound2ShieldBroken()
        {
            if (currentStage != DefenseStoryStage.Waiting_Unity2_ThunderBreak) return;
            StoryPlayback.Active?.Hint("");
            if (StoryPlayback.Active) StoryPlayback.Active.RaisedHint = false;
            currentStage = DefenseStoryStage.Playing_D03_DropWandShock;
            StartCoroutine(PlayD03ThenStartReturnWandRoutine());
        }

        private IEnumerator PlayD03ThenStartReturnWandRoutine()
        {
            Debug.Log("[DefenseDuelStoryDirector] 阶段 5/7：播放 D03（破盾余波震落木棒与惊愕）");
            yield return PlayClipAndHoldTailRoutine(2, preloadNextIndex: 3);

            // 进入 Unity③：裸手捏合台面木棒递还教授
            currentStage = DefenseStoryStage.Waiting_Unity3_ReturnWand;
            if (StoryPlayback.Active) StoryPlayback.Active.RaisedHint = true;
            StoryPlayback.Active?.Hint("捏住魔杖");
            Debug.Log("[DefenseDuelStoryDirector] 阶段 6/7：等待 Unity③ 裸手捡棒递还（捏合木棒递向右侧 / 键盘按 9 或点左上角按钮）");
            if (duelController != null)
            {
                duelController.EnterReturnWandPhase(skipDropArc: true, useFilmedWand: _filmedWand != null && maskFilmedWand);
            }

#if UNITY_EDITOR
            if (autoDemoInEditor)
            {
                yield return new WaitForSeconds(1.5f);
                if (currentStage == DefenseStoryStage.Waiting_Unity3_ReturnWand)
                    duelController?.TriggerDebugActionForCurrentPhase();
            }
#endif
        }

        private void HandleWandOffered()
        {
            if (currentStage != DefenseStoryStage.Waiting_Unity3_ReturnWand) return;
            StoryPlayback.Active?.Hint(duelController.WaitingForRelease ? "等教授握稳" : "");
            StartCoroutine(PlayD04AndAwardStampRoutine());
        }

        private IEnumerator PlayD04AndAwardStampRoutine()
        {
            currentStage = DefenseStoryStage.Playing_D04_ApplauseAndStamp;
            Debug.Log("[DefenseDuelStoryDirector] 阶段 7/7：播放 D04（教授接棒赞许鼓掌 + 弹出第2枚S级成绩单）");

            yield return PlayClipAndHoldTailRoutine(3, preloadNextIndex: -1);
            duelController?.CompleteWandReturn();
            // Don't let a fast course choice cut off the professor's award.
            float deadline = Time.unscaledTime + 3.35f;
            while (StoryAudio.IsVoicePlaying && Time.unscaledTime < deadline) yield return null;
            StoryPlayback.Active?.Hint("");
            // 短片、丢帧或解码失败时也先发章，再允许总流程切课。
            AwardDefenseStamp();
            currentStage = DefenseStoryStage.Completed;
            Debug.Log("[DefenseDuelStoryDirector] D 段完整演练通关！按 R 可重新播放。");
        }

        private void AwardDefenseStamp()
        {
            if (_stampAwarded) return;
            _stampAwarded = true;
            reportCard?.AwardStamp(1);
        }

        // =====================================================================
        // 双 VideoPlayer 零黑屏播放 + 无损尾帧保持
        // =====================================================================

        private IEnumerator PlayClipAndHoldTailRoutine(int clipIndex, int preloadNextIndex)
        {
            VideoClip clip = _clips[clipIndex];
            Texture2D tail = _tails[clipIndex];
            var active = _usingPlayerA ? _playerA : _playerB;
            var standby = _usingPlayerA ? _playerB : _playerA;
            _activePlayer = active;
            _videoFinishedFlag = false;
            _videoError = false;
            _hasFrame = false;

            if (clip != null && (active.clip != clip || !active.isPrepared))
            {
                active.Stop();
                active.clip = clip;
                active.Prepare();
                double deadline = Time.realtimeSinceStartupAsDouble + 5.0;
                while (!active.isPrepared && !_videoError && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
            }

            bool needsFadeIn = clipIndex == _firstClip || (clipIndex == ClipD01 && _firstClip != ClipD01);
            bool shown = false;
            if (clip != null && active.isPrepared && !_videoError)
            {
                if (clipIndex == 3 && active.canSetSkipOnDrop) active.skipOnDrop = false;
                active.sendFrameReadyEvents = true;
                active.Play();
                double deadline = Time.realtimeSinceStartupAsDouble + 4.0;
                while (!_hasFrame && !_videoError && !_videoFinishedFlag &&
                       Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                active.sendFrameReadyEvents = false;

                // 只在确认解码出首帧时切换，失败保持上一镜直到能换至新尾帧。
                if (_hasFrame && !_videoError)
                {
                    FrameTake(clipIndex);
                    SetDomeTexture(active.targetTexture);
                    shown = true;
                    if (needsFadeIn && StoryPlayback.Active != null)
                        yield return StoryPlayback.Active.Fade(false, clipIndex == _firstClip ? 0.25f : 0.22f);
                    if (preloadNextIndex >= 0 && _clips[preloadNextIndex] != null)
                    {
                        standby.Stop();
                        standby.clip = _clips[preloadNextIndex];
                        standby.Prepare();
                    }

                    bool introVoicePlayed = false;
                    if (clipIndex == _firstClip)
                    {
                        StoryAudio.PlayVoice("V15_Defense_Intro");
                        introVoicePlayed = true;
                    }
                    bool cueVoicePlayed = introVoicePlayed;
                    bool closingLine = false;
                    bool hintCleared = false;
                    bool received = false;
                    deadline = StoryPlayback.PlaybackClock + Math.Max(clip.length + 2.0, 6.5);
                    while (!_videoFinishedFlag && !_videoError && StoryPlayback.PlaybackClock < deadline)
                    {
                        if (!hintCleared && clipIndex == ClipD00b && active.time >= 0.85)
                        {
                            hintCleared = true;
                            StoryPlayback.Active?.Hint("");
                        }
                        if (!hintCleared && clipIndex == ClipD01 && _firstClip != ClipD01 && active.time >= 2.2)
                        {
                            hintCleared = true;
                            StoryPlayback.Active?.Hint("");
                        }
                        if (!cueVoicePlayed && clipIndex == 1 && active.time >= 1.35)
                        {
                            cueVoicePlayed = true;
                            StoryPlayback.Active?.Dialogue("防御课教授　“有点意思。第二轮由我防守。”");
                            StoryAudio.PlayVoice("V17_Defense_ProfStepUp");
                        }
                        if (!closingLine && clipIndex == 1 && active.time >= 4.84)
                        {
                            closingLine = true;
                            StoryPlayback.Active?.Dialogue("防御课教授　“尽管使出你的东方道术。”");
                        }
                        // If the player opens the same hand during the reach,
                        // keep the offered pose available for a second pinch.
                        if (clipIndex == 3 && !received && active.time < 22.0/24 &&
                            duelController && duelController.ReleasedDuringReach)
                        {
                            double paused = StoryPlayback.PlaybackClock;
                            active.Pause();
                            StoryPlayback.Active?.Hint("重新捏住杖身");
                            while (!_videoError && duelController.ReleasedDuringReach) yield return null;
                            deadline += StoryPlayback.PlaybackClock - paused;
                            if (!_videoError) active.Play();
                            StoryPlayback.Active?.Hint("等教授握稳");
                        }
                        // D04: fingers touch at frame 16 and close around the grip at 23.
                        // Wait on that decoded pose, never on the wall clock or at the empty table.
                        if (clipIndex == 3 && !received && active.time >= 23.0 / 24.0 - .001)
                        {
                            received = true;
                            if (duelController && duelController.StillHoldingWand())
                            {
                                double paused = StoryPlayback.PlaybackClock;
                                active.Pause();
                                StoryPlayback.Active?.Hint("松开手指");
                                while (!_videoError && duelController.StillHoldingWand()) yield return null;
                                deadline += StoryPlayback.PlaybackClock - paused;
                                if (!_videoError) active.Play();
                            }
                            StoryPlayback.Active?.Hint("");
                            duelController?.CompleteWandReturn();
                            // Desktop only. In XR the user retains full head control.
                            _panStart = Time.unscaledTime;
                            _panDuration = 1.08f;
                            _panFrom = _domeRoot.transform.rotation;
                            _panTo = Quaternion.AngleAxis(-5, Vector3.right) *
                                     Quaternion.Euler(0, domeYawOffsetDegrees - 36, 0);
                        }
                        if (!cueVoicePlayed && clipIndex == 3 && active.time >= 1.35)
                        {
                            cueVoicePlayed = true;
                            StoryPlayback.Active?.Dialogue("防御课教授　“能破我的盾，确实有点本事。”");
                            StoryAudio.PlayVoice("V18_Defense_Praise");
                        }
                        if (!closingLine && clipIndex == 3 && active.time >= 4.52)
                        {
                            closingLine = true;
                            StoryPlayback.Active?.Dialogue("防御课教授　“这第二枚 S 章，归你了。”");
                        }
                        if (clipIndex == 3 && active.time >= d04StampTriggerDelay) AwardDefenseStamp();
                        if (clipIndex == 0 && active.time >= clip.length - 1.7) FrameOpponent();
                        yield return null;
                    }
                }
            }

            _activePlayer = null;
            // Both takes share one story stage. A fallback poster is not a completed take.
            bool completed = shown && _videoFinishedFlag && !_videoError;
            if (clipIndex == ClipD00a) PairIntroCompleted = completed;
            if (clipIndex == ClipD00b) PairDemoCompleted = completed && PairIntroCompleted;
            if (!_videoFinishedFlag)
            {
                string label = clipIndex == ClipD00a ? "D00a" : clipIndex == ClipD00b ? "D00b" : $"D0{clipIndex + 1}";
                Debug.LogWarning($"[DefenseDuelStoryDirector] {label} 未正常播完，使用尾帧继续剧情。");
            }

            if (tail != null)
            {
                FrameTake(clipIndex);
                if (clipIndex == 0) FrameOpponent();
                SetDomeTexture(tail);
                active.Stop();
            }
            else if (shown)
                active.Pause();
            else
                active.Stop();

            if (!shown && needsFadeIn && StoryPlayback.Active != null)
                yield return StoryPlayback.Active.Fade(false);
            if (!shown) yield return new WaitForSeconds(0.5f);
            _usingPlayerA = !_usingPlayerA;
        }

        private void FrameTake(int index)
        {
            if (index == _framedClip) return;
            _framedClip = index;
            // Follow the professor only after the opponent has recoiled.
            _panStart = Time.unscaledTime + (index == 1 ? .82f : index == 2 ? .05f : 0f);
            _panDuration = index == 1 ? 2.74f : index == 2 ? .96f : .44f;
            _panFrom = _domeRoot.transform.rotation;
            // Pitch around the screen horizontal after panning. Wider desktop
            // views must still stay inside the 180-degree film at the top right.
            float pan = 41f;
            if (index == 1 && headCamera && headCamera.TryGetComponent<Camera>(out var view))
            {
                float v = Mathf.Tan(.5f*view.fieldOfView*Mathf.Deg2Rad);
                float pitch = 7.5f*Mathf.Deg2Rad;
                float halfWidth = Mathf.Atan2(view.aspect*v,Mathf.Cos(pitch)-v*Mathf.Sin(pitch));
                pan = Mathf.Clamp(89.5f-halfWidth*Mathf.Rad2Deg,0f,41f);
            }
            _panTo = index == 1
                ? Quaternion.AngleAxis(7.5f,Vector3.right) * Quaternion.Euler(0,domeYawOffsetDegrees-pan,0)
                : (index == 0 || index >= ClipD00a) ? Quaternion.Euler(0, domeYawOffsetDegrees, 0)
                : Quaternion.AngleAxis(-22,Vector3.right) * Quaternion.Euler(0, domeYawOffsetDegrees-26, 0);
        }

        private void FrameOpponent()
        {
            if (_framingOpponent) return;
            _framingOpponent = true;
            _panStart = Time.unscaledTime;
            _panFrom = _domeRoot.transform.rotation;
            _panDuration = 1.34f;
            _panTo = Quaternion.Euler(4.5f, domeYawOffsetDegrees + 27f, 0);
        }

        private void OnVideoLoopPointReached(VideoPlayer source)
        {
            if (source == _activePlayer) _videoFinishedFlag = true;
        }

        private void OnFrameReady(VideoPlayer source, long frame)
        {
            if (source == _activePlayer) _hasFrame = true;
        }

        private void SetDomeTexture(Texture tex)
        {
            if (_frontDomeMat == null || tex == null) return;
            if (tex == tailD03 && maskFilmedWand && _clothPatch == null) BuildClothPatch();
            if (_filmedWand != null && maskFilmedWand && _framedClip == 3 && tex is RenderTexture)
                _filmedWand.BeginHandoff(tex);
            else
            {
                _filmedWand?.Hide();
                if (_clothPatch != null)
                {
                    _clothMaterial.SetTexture("_BaseMap", tailD03);
                    _clothPatch.enabled = tex == tailD03 && maskFilmedWand && _filmedWand == null;
                }
            }
            _frontDomeRenderer.sharedMaterial = _frontDomeMat;
            if (_frontDomeMat.HasProperty("_BaseMap")) _frontDomeMat.SetTexture("_BaseMap", tex);
            if (_frontDomeMat.HasProperty("_MainTex")) _frontDomeMat.SetTexture("_MainTex", tex);
            // The D04 handoff can pause the decoder. Only the imported tail
            // textures have the detail pass baked into their pixels.
            if (_frontDomeMat.HasProperty("_VideoDetail"))
                _frontDomeMat.SetFloat("_VideoDetail", tex is RenderTexture ? 1f : 0f);
        }

        // D03 尾帧的桌面上已有一根杖。用同帧左侧红绒布铺一小块球面，边缘渐隐。
        // 仅在木杖离开原位时遮住杖和旧投影。D04 伸手阶段从播放中的画面取样，跟随袖口投影。
        private void BuildClothPatch()
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) return;
            _clothMaterial = new Material(shader) { name = "D03 Cloth", renderQueue = 2950 };
            _clothMaterial.SetTexture("_BaseMap", tailD03);
            _clothMaterial.SetColor("_BaseColor", Color.white);
            _clothMaterial.SetFloat("_Surface", 1f);
            _clothMaterial.SetFloat("_ZWrite", 0f);
            _clothMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _clothMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _clothMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

            // 投影与 StoryPoint 一致，留出杖的投影和桌布阴影所占的边界。
            int[] x = { 755, 772, 803, 817 };
            int[] y = { 939, 959, 1082, 1102 };
            var vertices = new Vector3[16];
            var uv = new Vector2[16];
            var colors = new Color[16];
            var indices = new int[54];
            int k = 0;
            for (int row = 0; row < 4; row++)
            for (int col = 0; col < 4; col++)
            {
                int v = row * 4 + col;
                vertices[v] = _domeRoot.transform.InverseTransformPoint(StoryPoint(x[col], y[row], domeRadius * .98f));
                uv[v] = new Vector2((x[col] - 48) / 1440f, 1f - y[row] / 1440f);
                float alpha = row == 0 || row == 3 || col == 0 || col == 3 ? 0f : 1f;
                colors[v] = new Color(1f, 1f, 1f, alpha);
                if (row == 3 || col == 3) continue;
                indices[k++] = v; indices[k++] = v + 1; indices[k++] = v + 5;
                indices[k++] = v; indices[k++] = v + 5; indices[k++] = v + 4;
            }
            var cloth = new GameObject("D03 Tablecloth", typeof(MeshFilter), typeof(MeshRenderer));
            cloth.transform.SetParent(_domeRoot.transform, false);
            cloth.GetComponent<MeshFilter>().sharedMesh = new Mesh
            {
                name = "D03 Cloth Patch", vertices = vertices, uv = uv, colors = colors, triangles = indices
            };
            _clothPatch = cloth.GetComponent<MeshRenderer>();
            _clothPatch.sharedMaterial = _clothMaterial;
            _clothPatch.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _clothPatch.enabled = false;
            if (duelController != null && duelController.StoryWand != null)
                _filmedWand = new FilmedDuelWand(_domeRoot.transform, _clothPatch, tailD03, _frontDomeMat, tailD02);
        }

        // =====================================================================
        // 程序化 180° 内翻球幕构建（+Z 正前居中，100% URP Android/Vulkan 兼容）
        // =====================================================================

        private void Build180DomeRig()
        {
            _domeRoot = new GameObject("PICOStory_180VideoDome");
            if (headCamera != null) _domeRoot.transform.position = headCamera.position;

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");

            var hall = Resources.Load<Shader>("StoryProps/DuelHall");
            _frontDomeMat = new Material(hall != null ? hall : unlitShader);
            _frontDomeMat.name = "Mat_PICOStory_180Front";
            if (_frontDomeMat.HasProperty("_BaseColor")) _frontDomeMat.SetColor("_BaseColor", Color.white);
            if (_frontDomeMat.HasProperty("_Color")) _frontDomeMat.SetColor("_Color", Color.white);
            // 关键：URP 中 DrawSkyboxPass 在 Opaque Pass 之后执行，因此 35m 球幕必须开启 ZWrite(1) 且使用 Geometry 队列(2000)，
            // 既能彻底遮挡天空盒不被盖住，又远在所有 0.25m~8m 交互特效之后，保证全部前景 3D 法术稳稳叠在视频上方！
            if (_frontDomeMat.HasProperty("_ZWrite")) _frontDomeMat.SetFloat("_ZWrite", 1f);
            _frontDomeMat.renderQueue = 2000;

            _backDomeMat = new Material(unlitShader);
            _backDomeMat.name = "Mat_PICOStory_180Back";
            Color backColor = new Color(0.03f, 0.05f, 0.09f, 1f);
            if (_backDomeMat.HasProperty("_BaseColor")) _backDomeMat.SetColor("_BaseColor", backColor);
            if (_backDomeMat.HasProperty("_Color")) _backDomeMat.SetColor("_Color", backColor);
            if (_backDomeMat.HasProperty("_ZWrite")) _backDomeMat.SetFloat("_ZWrite", 1f);
            _backDomeMat.renderQueue = 2000;

            var frontGo = new GameObject("FrontHemisphere_180");
            frontGo.transform.SetParent(_domeRoot.transform, false);
            var frontMf = frontGo.AddComponent<MeshFilter>();
            frontMf.sharedMesh = CreateInwardHemisphereMesh(domeRadius, 64, 48, isFront: true);
            _frontDomeRenderer = frontGo.AddComponent<MeshRenderer>();
            _frontDomeRenderer.sharedMaterial = _frontDomeMat;
            _frontDomeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _frontDomeRenderer.receiveShadows = false;

            var backGo = new GameObject("BackHemisphere_DarkFill");
            backGo.transform.SetParent(_domeRoot.transform, false);
            var backMf = backGo.AddComponent<MeshFilter>();
            backMf.sharedMesh = CreateInwardHemisphereMesh(domeRadius * 1.02f, 24, 16, isFront: false);
            var backMr = backGo.AddComponent<MeshRenderer>();
            backMr.sharedMaterial = _backDomeMat;
            backMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            backMr.receiveShadows = false;
        }

        /// <summary>
        /// 生成内翻半球 Mesh：
        /// 前半球 theta ∈ [-90°, +90°]（-X 到 +X，中心正对 +Z），phi ∈ [-90°, +90°]（-Y 到 +Y）
        /// u = (theta + 90°) / 180°, v = (phi + 90°) / 180°，严格对齐 Seedance Space 2.5 1:1 VR180 画面
        /// </summary>
        public static Mesh CreateInwardHemisphereMesh(float radius, int lonSegments, int latSegments, bool isFront)
        {
            var mesh = new Mesh { name = isFront ? "VR180_FrontHemisphere" : "VR180_BackHemisphere" };
            int vCount = (lonSegments + 1) * (latSegments + 1);
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var norms = new Vector3[vCount];
            var tris = new int[lonSegments * latSegments * 6];

            float thetaStart = isFront ? -Mathf.PI * 0.5f : Mathf.PI * 0.5f;
            float thetaSpan = Mathf.PI;

            int vi = 0;
            for (int r = 0; r <= latSegments; r++)
            {
                float v = (float)r / latSegments;
                float phi = (v - 0.5f) * Mathf.PI;
                float cosPhi = Mathf.Cos(phi);
                float sinPhi = Mathf.Sin(phi);

                for (int c = 0; c <= lonSegments; c++)
                {
                    float u = (float)c / lonSegments;
                    float theta = thetaStart + u * thetaSpan;
                    float x = radius * cosPhi * Mathf.Sin(theta);
                    float y = radius * sinPhi;
                    float z = radius * cosPhi * Mathf.Cos(theta);

                    var pos = new Vector3(x, y, z);
                    verts[vi] = pos;
                    norms[vi] = -pos.normalized;
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }

            int ti = 0;
            int stride = lonSegments + 1;
            for (int r = 0; r < latSegments; r++)
            {
                for (int c = 0; c < lonSegments; c++)
                {
                    int bl = r * stride + c;
                    int br = bl + 1;
                    int tl = bl + stride;
                    int tr = tl + 1;

                    // 从球心朝 +Z 看为顺时针（朝内渲染）
                    tris[ti++] = bl;
                    tris[ti++] = tl;
                    tris[ti++] = tr;
                    tris[ti++] = bl;
                    tris[ti++] = tr;
                    tris[ti++] = br;
                }
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private void BuildDualVideoPlayers()
        {
            int rtSize = renderTextureSize;
            if (_clips != null)
            {
                for (int i = 0; i < _clips.Length; i++)
                {
                    if (_clips[i] != null)
                        rtSize = Mathf.Max(rtSize, (int)_clips[i].width, (int)_clips[i].height);
                }
            }
            rtSize = Mathf.Clamp(rtSize, 256, SystemInfo.maxTextureSize);

            _rtA = new RenderTexture(rtSize, rtSize, 0, RenderTextureFormat.ARGB32)
            {
                name = "RT_D_VideoA",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            _rtA.Create();

            _rtB = new RenderTexture(rtSize, rtSize, 0, RenderTextureFormat.ARGB32)
            {
                name = "RT_D_VideoB",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            _rtB.Create();

            _playerA = CreateConfiguredPlayer("VideoPlayer_A", _rtA);
            _playerB = CreateConfiguredPlayer("VideoPlayer_B", _rtB);
        }

        private VideoPlayer CreateConfiguredPlayer(string childName, RenderTexture targetRt)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var vp = go.AddComponent<VideoPlayer>();
            vp.playOnAwake = false;
            vp.isLooping = false;
            vp.skipOnDrop = true;
            vp.waitForFirstFrame = true;
            vp.renderMode = VideoRenderMode.RenderTexture;
            vp.targetTexture = targetRt;
#if UNITY_EDITOR
            StoryReviewCapture.SetVideoClock(vp);
#endif
            vp.audioOutputMode = VideoAudioOutputMode.Direct;
            vp.frameReady += OnFrameReady;
            vp.loopPointReached += OnVideoLoopPointReached;
            vp.errorReceived += OnVideoErrorReceived;
            return vp;
        }

        private void OnVideoErrorReceived(VideoPlayer source, string message)
        {
            // 备用解码器失败不能截断正在播放的镜头。轮到该镜头时会再尝试一次。
            Debug.LogWarning($"[DefenseDuelStoryDirector] VideoPlayer({source.name}) 解码报错：{message}");
            if (source == _activePlayer) _videoError = true;
        }

#if UNITY_EDITOR
        private void OnGUI()
        {
            if (!showEditorDebugOverlay) return;

            GUILayout.BeginArea(new Rect(16, 16, 420, 175), GUI.skin.box);
            GUILayout.Label($"D 段 180° 影游融合调试台  |  当前阶段：{currentStage}");

            bool newAuto = GUILayout.Toggle(autoDemoInEditor, " 自动演示全流程（播完自动触发下一段）");
            if (newAuto != autoDemoInEditor)
            {
                autoDemoInEditor = newAuto;
                if (autoDemoInEditor &&
                    (currentStage == DefenseStoryStage.Waiting_Unity1_BaguaReflect ||
                     currentStage == DefenseStoryStage.Waiting_Unity2_ThunderBreak ||
                     currentStage == DefenseStoryStage.Waiting_Unity3_ReturnWand))
                {
                    duelController?.TriggerDebugActionForCurrentPhase();
                }
            }

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            if (currentStage == DefenseStoryStage.Waiting_Unity1_BaguaReflect)
            {
                if (GUILayout.Button("① 触发八卦盾反弹 → 播 D02 (键6)", GUILayout.Height(36)))
                    duelController?.TriggerDebugActionForCurrentPhase();
            }
            else if (currentStage == DefenseStoryStage.Waiting_Unity2_ThunderBreak)
            {
                if (GUILayout.Button("② 触发天雷破蓝盾 → 播 D03 (键3)", GUILayout.Height(36)))
                    duelController?.TriggerDebugActionForCurrentPhase();
            }
            else if (currentStage == DefenseStoryStage.Waiting_Unity3_ReturnWand)
            {
                if (GUILayout.Button("③ 触发递还木棒 → 播 D04+盖章 (键9)", GUILayout.Height(36)))
                    duelController?.TriggerDebugActionForCurrentPhase();
            }
            else
            {
                GUI.enabled = false;
                GUILayout.Button("视频播放中，请稍候...", GUILayout.Height(36));
                GUI.enabled = true;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            if (GUILayout.Button("重置从 D01 重新播放 (键R)", GUILayout.Height(28)))
            {
                if (triggerBus != null && StoryFlow.Active != null) triggerBus.TriggerFromPanel(ShotAction.ResetLevel);
                else RestartStorySequence();
            }
            GUILayout.EndArea();
        }
#endif

        private void HideLegacyVisuals()
        {
            if (legacyGeometryRoots == null) return;
            for (int i = 0; i < legacyGeometryRoots.Length; i++)
            {
                if (legacyGeometryRoots[i] == null) continue;
                var renderers = legacyGeometryRoots[i].GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    // glTF 网格节点可以是任意名字，按引用保留整棵交互物体层级。
                    if (duelController != null && duelController.IsStoryProp(renderers[r].transform)) continue;
                    renderers[r].enabled = false;
                }
            }
        }
    }
}
