using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.NPC;

namespace TaoistMagicAcademy.Level1_Charms
{
    [Serializable]
    public class IconicRestoreItem
    {
        public string itemName;
        public Transform itemTransform;
        [Tooltip("可选：归位轮廓虚影提示物体；若留空则直接按初始位姿归位")]
        public Transform snapTargetOverride;
        public GameObject ghostOutlineVisual;
        public float levitateHeight = 1.45f;
        public float snapRadius = 0.75f;

        [HideInInspector] public Vector3 initialPos;
        [HideInInspector] public Quaternion initialRot;
        [HideInInspector] public bool isRestored;
        [HideInInspector] public float phaseSeed;
        [NonSerialized] public Vector3 hoverOffset;
        [NonSerialized] internal CharmsPlacement placement;
    }

    /// <summary>
    /// v3 关卡 1：魔咒课（1 位古典胡须尖帽教授 + 3~4 名学生）：
    /// 1. 旁观学生持杖尝试让羽毛浮起（仅微颤）
    /// 2. 主角掌心朝上快抬（实拍嘴上同步喊“起！”）→ 全屋道具与教授尖帽程序化失重漂浮（零刚体穿模）
    /// 3. 三件任选，放好或抛回假发、转正尖帽、托书降掌或捏合归位。
    /// 4. 左掌托住羽毛，右掌下压收回杂物。
    /// </summary>
    public class CharmsClassController : MonoBehaviour
    {
        [Header("核心引用")]
        [SerializeField] private ShotTriggerBus triggerBus;
        [SerializeField] private TaoistHandPoseDetector handDetector;
        [Tooltip("优先拖入 PICO Eye Gaze Transform，若无则默认使用 Main Camera")]
        [SerializeField] private Transform gazeRayOrigin;
        [SerializeField] private SGradeReportCard reportCard;

        [Header("NPC：1 位教授 + 3~4 个学生")]
        [SerializeField] private NpcDirectorRig professorRig;
        [SerializeField] private NpcDirectorRig[] studentRigs;
        [SerializeField] private Transform demoFeatherTransform;

        [Header("3 件需亲手隔空归位的代表物品（如飞书 / 课桌 / 教授尖帽）")]
        [SerializeField] private List<IconicRestoreItem> iconicItems = new List<IconicRestoreItem>();

        [Header("其余满屋随动悬浮杂物（课桌/椅子/书本，收尾一键唰然归位）")]
        [SerializeField] private List<Transform> ambientFloatObjects = new List<Transform>();
        [SerializeField] private float ambientFloatMinHeight = 0.9f;
        [SerializeField] private float ambientFloatMaxHeight = 2.1f;

        [Header("眼动/射线隔空御物参数")]
        [SerializeField] private LineRenderer telekinesisBeam;
        [SerializeField] private float gazeLockMaxAngle = 28f;
        [SerializeField] private float releaseAimAutoFlyAngle = 24f;
        [SerializeField] private float releaseProximityAutoFlyDist = 1.0f;
        [SerializeField] private float telekinesisMoveSpeed = 10f;

        [Header("音效")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip sfxMassLevitateBurst;
        [SerializeField] private AudioClip sfxItemSnapHome;
        [SerializeField] private AudioClip sfxAllSettleWhoosh;

        private bool _isLevitationActive;
        private bool _levelCompleted;
        private int _restoredCount;
        private IconicRestoreItem _currentlyGrabbed;
        private float _grabHoldDistance = 1.6f;
        private Vector3 _grabOffset, _grabHandOffset, _grabAim;
        private bool _gripRight;
        private float _trackingLost;
        private CharmsLandingGlow _landingGlow;
        private AudioSource _spatialSnap;
        [Header("古书归位")]
        [SerializeField, Range(.03f, .05f)] private float bookLowerDistance = .035f;
        private readonly PalmBook _book = new PalmBook();
        private float _bookLandedUntil;
        private Quaternion _grabRotation;
        private Vector3 _lastGrip, _throwVelocity;
        private float _flickUntil, _strongUntil, _wigRoll, _aimError, _aimSide;
        internal const string HatProtest = "黑尖帽同学　“喂，戴反了！”";
        private bool _wigAway, _onTarget, _featherReady;
        private bool CastingWig(CharmsPlacement path) => Time.time <= _flickUntil && !path.WigAtCrown;
        private string _motionHint;
        private int _focus;
        private float _featherStart, _supportTime, _supportLost;
        private int _missedPresses;
        public bool HoldingFeather { get; private set; }
        public bool KeptFeather { get; private set; }
        internal bool Assisted => _missedPresses >= 2 || Time.time - _featherStart >= 6f;
        internal float FeatherLift => Mathf.Clamp01(_supportTime / .27f);
        internal Vector3 FeatherPalm => handDetector.LeftPalmPose.position;
        internal bool BookLandedHint => Time.time < _bookLandedUntil && _currentlyGrabbed == null;
        internal bool BookFocus => _book.Engaged || (_focus == 2 && _currentlyGrabbed == null && !iconicItems[2].isRestored);
        internal bool BookDone => iconicItems[2].isRestored;
        private bool _freshGrip;
        private readonly HashSet<IconicRestoreItem> _autoReturningItems = new HashSet<IconicRestoreItem>();

        private readonly List<Vector3> _ambientInitPos = new List<Vector3>();
        private readonly List<Quaternion> _ambientInitRot = new List<Quaternion>();
        private readonly List<float> _ambientTargetHeight = new List<float>();
        private readonly List<float> _ambientSeed = new List<float>();
        private Vector3 _featherInitPos;

        // Story mode keeps the same gestures, beams and snap logic. Only the director
        // may reopen input between films or award the stamp after the closing shot.
        internal bool StoryMode { get; set; }
        internal bool AwaitingInput { get; set; }
        internal bool Levitating => _isLevitationActive;
        internal bool Settled { get; private set; }
        internal IReadOnlyList<IconicRestoreItem> Items => iconicItems;
        internal int Restored => _restoredCount;
        internal void AwardCharmsStamp() => reportCard?.AwardStamp(0);
        public void BindGaze(Transform origin) => gazeRayOrigin = origin;

        internal void SetStoryItems(params IconicRestoreItem[] items)
        {
            foreach (var original in iconicItems)
            {
                if (original.ghostOutlineVisual != null) original.ghostOutlineVisual.SetActive(false);
                if (original.itemTransform != null) original.itemTransform.gameObject.SetActive(false);
            }
            iconicItems = new List<IconicRestoreItem>(items);
            _freshGrip = false;
            _wigAway = _featherReady = false;
            _motionHint = null;
            _focus = 0;
            _supportTime = _supportLost = _missedPresses = 0;
            HoldingFeather = KeptFeather = false;
            _book.Reset();
            _bookLandedUntil = 0;
            if (!_spatialSnap)
            {
                _spatialSnap = new GameObject("Charms · landing").AddComponent<AudioSource>();
                _spatialSnap.transform.SetParent(transform,false);
                _spatialSnap.spatialBlend = 1;
                _spatialSnap.minDistance = 2.4f;
                _spatialSnap.dopplerLevel = 0;
                _spatialSnap.playOnAwake = false;
            }
            _landingGlow?.Dispose();
            _landingGlow = new CharmsLandingGlow(items[0].itemTransform.parent);
            for (int i = 0; i < items.Length; ++i)
            {
                items[i].itemTransform.gameObject.SetActive(true);
                items[i].placement = new CharmsPlacement(items[i], i);
            }
        }

        private void OnEnable()
        {
            if (triggerBus != null) triggerBus.OnActionTriggered += HandleBusAction;
        }

        private void OnDisable()
        {
            if (triggerBus != null) triggerBus.OnActionTriggered -= HandleBusAction;
            _landingGlow?.Hide();
            _book.Suspend();
        }

        private void OnDestroy() => _landingGlow?.Dispose();

        private void Start()
        {
            if (gazeRayOrigin == null && Camera.main != null) gazeRayOrigin = Camera.main.transform;
            if (demoFeatherTransform != null) _featherInitPos = demoFeatherTransform.position;
            if (telekinesisBeam != null) telekinesisBeam.enabled = false;
            sfxSource = StoryAudio.EnsureSfxSource(this, sfxSource);
            if (sfxMassLevitateBurst == null) sfxMassLevitateBurst = StoryAudio.LoadSfx("Sfx_MassLevitate");
            if (sfxItemSnapHome == null) sfxItemSnapHome = StoryAudio.LoadSfx("Sfx_ItemSnapHome");
            if (sfxAllSettleWhoosh == null) sfxAllSettleWhoosh = StoryAudio.LoadSfx("Sfx_AllSettleWhoosh");

            CacheInitialTransforms();
        }

        private void CacheInitialTransforms()
        {
            for (int i = 0; i < iconicItems.Count; i++)
            {
                var item = iconicItems[i];
                if (item.itemTransform == null) continue;
                item.initialPos = item.itemTransform.position;
                item.initialRot = item.itemTransform.rotation;
                item.phaseSeed = UnityEngine.Random.Range(0f, 10f);
                item.isRestored = false;
                if (item.ghostOutlineVisual != null) item.ghostOutlineVisual.SetActive(false);
            }

            _ambientInitPos.Clear();
            _ambientInitRot.Clear();
            _ambientTargetHeight.Clear();
            _ambientSeed.Clear();

            for (int i = 0; i < ambientFloatObjects.Count; i++)
            {
                var tr = ambientFloatObjects[i];
                _ambientInitPos.Add(tr != null ? tr.position : Vector3.zero);
                _ambientInitRot.Add(tr != null ? tr.rotation : Quaternion.identity);
                _ambientTargetHeight.Add(UnityEngine.Random.Range(ambientFloatMinHeight, ambientFloatMaxHeight));
                _ambientSeed.Add(UnityEngine.Random.Range(0f, 12f));
            }
        }

        private void Update()
        {
            if (StoryMode && !AwaitingInput) return;
            if (!_isLevitationActive && !_levelCompleted)
            {
                // 开局同学念咒时羽毛轻微抖动
                if (demoFeatherTransform != null)
                {
                    float jitter = Mathf.Sin(Time.time * 7f) * 0.015f;
                    demoFeatherTransform.position = _featherInitPos + Vector3.up * (0.04f + jitter);
                }
                return;
            }

            if (_isLevitationActive)
            {
                UpdateProceduralLevitation();
                UpdateTelekinesisPinch();
            }
        }

        private void HandleBusAction(ShotAction action, string source)
        {
            if (StoryMode && !AwaitingInput) return;
            switch (action)
            {
                case ShotAction.PalmLiftRise:
                    if (!_isLevitationActive && !_levelCompleted)
                    {
                        TriggerMassLevitation();
                    }
                    break;

                case ShotAction.PalmDownSettle:
                    if (_isLevitationActive && !_levelCompleted)
                    {
                        if (StoryMode && _restoredCount < iconicItems.Count)
                        {
                            // A press is the final spell, never a shortcut through C08.
                            // The panel, keyboard and recorded takes can assist one item at a time.
                            if (source == "Panel" || source == "PedalOrKey" || source == "Replay")
                            {
                                if (_autoReturningItems.Count == 0)
                                {
                                    var next = _book.Engaged ? iconicItems[2] : _currentlyGrabbed ?? iconicItems[AvailableIndex()];
                                    _book.Suspend();
                                    _wigAway = false;
                                    _currentlyGrabbed = null;
                                    UpdateTelekinesisBeam(Vector3.zero, Vector3.zero, false);
                                    StartCoroutine(AutoFlyItemHomeRoutine(next));
                                }
                            }
                            return;
                        }
                        // A landing and a second input can arrive on the same frame.
                        // Let V13 introduce the feather before accepting any press.
                        if (StoryMode && !_featherReady) return;
                        if (StoryMode && source == "Gesture")
                        {
                            if (!HoldingFeather && !Assisted)
                            {
                                _missedPresses++;
                                return;
                            }
                            KeptFeather = HoldingFeather;
                        }
                        StartCoroutine(SettleAllAndCompleteRoutine());
                    }
                    break;

                case ShotAction.ResetLevel:
                    ResetClass();
                    break;
            }
        }

        public void TriggerMassLevitation()
        {
            if (StoryMode) AwaitingInput = false;
            _isLevitationActive = true;
            _restoredCount = 0;
            _currentlyGrabbed = null;

            if (sfxSource != null && sfxMassLevitateBurst != null) sfxSource.PlayOneShot(sfxMassLevitateBurst);

            professorRig?.PerformAction("AngryHatLost");
            if (studentRigs != null)
            {
                for (int i = 0; i < studentRigs.Length; i++)
                {
                    studentRigs[i]?.PerformAction("ShockedLookUp");
                }
            }

            for (int i = 0; i < iconicItems.Count; i++)
            {
                if (iconicItems[i].ghostOutlineVisual != null)
                {
                    iconicItems[i].ghostOutlineVisual.SetActive(true);
                }
            }
        }

        private void UpdateProceduralLevitation()
        {
            float t = Time.time;

            for (int i = 0; i < iconicItems.Count; i++)
            {
                var item = iconicItems[i];
                if (item.itemTransform == null || item.isRestored || item == _currentlyGrabbed ||
                    (StoryMode && ((i == 2 && _book.Engaged) || (i == 0 && _wigAway))) ||
                    _autoReturningItems.Contains(item)) continue;

                if (StoryMode)
                {
                    item.placement?.Hover(t * 2f + i);
                    continue;
                }

                Vector3 hoverTarget = item.initialPos + Vector3.up * (item.levitateHeight + Mathf.Sin(t * 1.8f + item.phaseSeed) * 0.12f);
                item.itemTransform.position = Vector3.Lerp(item.itemTransform.position, hoverTarget, Time.deltaTime * 2.5f);
                item.itemTransform.Rotate(new Vector3(12f, 22f, 8f) * Time.deltaTime, Space.World);
            }

            for (int i = 0; i < ambientFloatObjects.Count; i++)
            {
                var tr = ambientFloatObjects[i];
                if (tr == null || !tr.gameObject.activeInHierarchy) continue;

                Vector3 targetPos = _ambientInitPos[i] + Vector3.up * (_ambientTargetHeight[i] + Mathf.Sin(t * 1.5f + _ambientSeed[i]) * 0.14f);
                tr.position = Vector3.Lerp(tr.position, targetPos, Time.deltaTime * 2.2f);
                tr.Rotate(new Vector3(10f, 18f, 6f) * Time.deltaTime, Space.World);
            }
        }

        private void UpdateTelekinesisPinch()
        {
            if (handDetector == null || gazeRayOrigin == null) return;
            if (StoryMode)
            {
                UpdateStoryPinch();
                return;
            }

            bool pinching = handDetector.IsRightPinching || handDetector.IsLeftPinching;
            Vector3 handPos = handDetector.IsRightPinching
                ? handDetector.SmoothedRightIndexTipPos
                : (handDetector.IsLeftPinching
                    ? handDetector.LeftIndexTipPose.position
                    : (handDetector.IsRightHandTracked
                        ? handDetector.SmoothedRightIndexTipPos
                        : (handDetector.IsLeftHandTracked
                            ? handDetector.LeftIndexTipPose.position
                            : gazeRayOrigin.position + gazeRayOrigin.forward * 0.35f + Vector3.down * 0.18f)));

            if (pinching)
            {
                if (_currentlyGrabbed == null)
                {
                    _currentlyGrabbed = FindBestGazedIconicItem();
                    if (_currentlyGrabbed != null)
                    {
                        _grabHoldDistance = Mathf.Clamp(
                            Vector3.Distance(gazeRayOrigin.position, _currentlyGrabbed.itemTransform.position),
                            0.85f, 3.2f);
                    }
                }

                if (_currentlyGrabbed != null)
                {
                    // 用视线方向 + 手部牵引偏移实现顺滑隔空御物
                    Vector3 aimPoint = gazeRayOrigin.position + gazeRayOrigin.forward * _grabHoldDistance;
                    Vector3 handOffset = (handPos - (gazeRayOrigin.position + gazeRayOrigin.forward * 0.45f)) * 1.6f;
                    Vector3 desiredPos = aimPoint + handOffset;
                    _currentlyGrabbed.itemTransform.position = Vector3.Lerp(
                        _currentlyGrabbed.itemTransform.position, desiredPos, Time.deltaTime * telekinesisMoveSpeed);

                    UpdateTelekinesisBeam(handPos, _currentlyGrabbed.itemTransform.position, visible: true, isHoverPreview: false);

                    Vector3 snapPos = GetItemSnapPos(_currentlyGrabbed);
                    float effectiveSnapRadius = Mathf.Max(_currentlyGrabbed.snapRadius, 0.75f);

                    if (Vector3.Distance(_currentlyGrabbed.itemTransform.position, snapPos) <= effectiveSnapRadius)
                    {
                        SnapIconicItemHome(_currentlyGrabbed);
                    }
                }
                else
                {
                    UpdateTelekinesisBeam(Vector3.zero, Vector3.zero, visible: false, isHoverPreview: false);
                }
            }
            else
            {
                // 松手瞬间检测：若正看向/指向目标虚影(<=24°)或已拖到目标1m内，自动丝滑飞回归位
                if (_currentlyGrabbed != null)
                {
                    var releasedItem = _currentlyGrabbed;
                    _currentlyGrabbed = null;

                    if (ShouldAutoFlyHomeOnRelease(releasedItem))
                    {
                        StartCoroutine(AutoFlyItemHomeRoutine(releasedItem));
                    }
                }

                // 未捏合时显示轻微悬停瞄准光束，明确提示已锁定可抓目标
                IconicRestoreItem hoverItem = FindBestGazedIconicItem();
                if (hoverItem != null && hoverItem.itemTransform != null)
                {
                    UpdateTelekinesisBeam(handPos, hoverItem.itemTransform.position, visible: true, isHoverPreview: true);
                }
                else
                {
                    UpdateTelekinesisBeam(Vector3.zero, Vector3.zero, visible: false, isHoverPreview: false);
                }
            }
        }

        private int AvailableIndex()
        {
            for (int i = 0; i < iconicItems.Count; i++)
                if (!iconicItems[i].isRestored) return i;
            return -1;
        }

        internal string Instruction(float wait)
        {
            if (_restoredCount == iconicItems.Count)
            {
                if (HoldingFeather) return "右掌收屋";
                if (Assisted) return "右掌快速下压";
                return FeatherLift > 0 ? "稳稳托住" : "左掌托羽";
            }
            if (_motionHint != null) return _motionHint;
            if (_autoReturningItems.Contains(iconicItems[2])) return "古书正在归位";
            if (_autoReturningItems.Count > 0) return "";
            if (BookLandedHint) return "古书已归位";
            if (_wigAway) return "捏合召回";
            if (BookFocus) return _book.Hint;
            if (_currentlyGrabbed != null)
            {
                if (_currentlyGrabbed == iconicItems[0])
                {
                    if (!_currentlyGrabbed.placement.WigReady) return "移到教授头顶";
                    bool casting = CastingWig(_currentlyGrabbed.placement);
                    if (casting && Time.time <= _strongUntil) return "稍停再松手";
                    return casting && _onTarget ? "轻抛松手" : "松手戴好";
                }
                if (!_currentlyGrabbed.placement.Upright) return "转腕扶正";
                return _currentlyGrabbed.placement.CloseEnough ? "松手扣帽" : "向下扣帽";
            }
            if (_restoredCount == 0 && wait < 1.65f) return "任选一件";
            return _focus switch
            {
                1 => wait > 5 ? "看右侧尖帽" : "捏住尖帽",
                _ => wait > 5 ? "抬头看假发" : "捏住假发"
            };
        }

        internal void BeginFeather()
        {
            _featherReady = true;
            _featherStart = Time.time;
            _supportLost = _supportTime = _missedPresses = 0;
            HoldingFeather = KeptFeather = false;
        }

        private void SupportFeather()
        {
            if (!_featherReady) return;
            Transform head = gazeRayOrigin.parent ? gazeRayOrigin.parent : gazeRayOrigin;
            bool supported = handDetector.IsLeftHandTracked && !handDetector.IsLeftPinching &&
                handDetector.LeftPalmNormal.y > .57f &&
                Vector3.Dot(FeatherPalm - gazeRayOrigin.position, head.forward) > .14f;
            float dt = Mathf.Min(.08f,Time.deltaTime);
            if (supported)
            {
                _supportLost = 0;
                _supportTime = Mathf.Min(.27f, _supportTime + dt);
                if (!HoldingFeather && _supportTime >= .27f)
                {
                    HoldingFeather = true;
                    HandMagic.Burst(FeatherPalm + Vector3.up * .11f);
                }
            }
            else if ((_supportLost += dt) > .14f)
            {
                HoldingFeather = false;
                _supportTime = Mathf.Max(0, _supportTime - dt * 2f);
            }
        }

        // Reserve the book for a look at the desk. Keep the original hand-ray
        // selection for both high props, even when the book is still available.
        private int SelectItem(bool pinching)
        {
            int best = -1;
            float score = gazeLockMaxAngle;
            Vector3 origin = gazeRayOrigin.position;
            Vector3 aim = gazeRayOrigin.forward;
            Vector3 handRay = GripTip() - origin;
            var book = iconicItems[2];
            if (!book.isRestored && Vector3.Angle(aim, book.itemTransform.position - origin) <= gazeLockMaxAngle)
                return 2;
            for (int i = 0; i < 2; ++i)
            {
                var item = iconicItems[i];
                if (item.isRestored) continue;
                Vector3 direction = item.itemTransform.position - origin;
                float angle = Vector3.Angle(aim, direction);
                if (pinching)
                    angle = Mathf.Min(angle + 4f, Vector3.Angle(handRay, direction));
                if (angle < score)
                {
                    best = i;
                    score = angle;
                }
            }
            return best;
        }

        private void UpdateStoryPinch()
        {
            if (_restoredCount >= iconicItems.Count) { SupportFeather(); return; }
            if (_autoReturningItems.Count != 0) return;
            if (_currentlyGrabbed == null)
            {
                bool pinch = handDetector.IsRightPinching || handDetector.IsLeftPinching;
                if (!pinch) _freshGrip = true;
                _gripRight = handDetector.IsRightPinching;
                if (_wigAway)
                {
                    if (pinch && _freshGrip)
                    {
                        _freshGrip = false;
                        StartCoroutine(RecallWig(iconicItems[0]));
                    }
                    return;
                }
                int picked = _book.Engaged ? 2 : SelectItem(pinch);
                _focus = picked >= 0 ? picked : AvailableIndex();
                var item = iconicItems[_focus];
                if (_focus == 2)
                {
                    if (_book.Sample(handDetector, gazeRayOrigin, item, _landingGlow, bookLowerDistance))
                        StartCoroutine(AutoFlyItemHomeRoutine(item));
                    return;
                }
                if (!BookDone) _book.Suspend();
                _landingGlow.Show(item,_focus,.32f + .22f * Mathf.Sin(4f * Time.time));
                if (!pinch || !_freshGrip || picked < 0) return;
                _currentlyGrabbed = item;
                _freshGrip = false;
                _trackingLost = 0;
                _lastGrip = _grabHandOffset = GripTip() - gazeRayOrigin.position;
                _grabAim = gazeRayOrigin.forward;
                _grabOffset = item.placement.Offset;
                _grabRotation = GripRotation();
                _throwVelocity = Vector3.zero;
                _flickUntil = _strongUntil = -1;
                if (_focus == 0) item.placement.ResetWigGrip();
            }

            bool tracked = _gripRight ? handDetector.IsRightHandTracked : handDetector.IsLeftHandTracked;
            if (_focus == 0) tracked &= (_gripRight ? handDetector.Right : handDetector.Left).Fresh;
            if (!tracked && (_trackingLost += Time.deltaTime) < .12f) return;
            bool held = _gripRight ? handDetector.IsRightPinching : handDetector.IsLeftPinching;
            var current = _currentlyGrabbed;
            var path = current.placement;
            if (!tracked || !held)
            {
                _currentlyGrabbed = null;
                _landingGlow.Hide();
                // Tracking loss is never a throw, a miss or a successful drop.
                if (!tracked || _trackingLost > 0) return;
                if (_focus == 0)
                {
                    bool thrown = CastingWig(path);
                    bool tooFar = thrown && Time.time <= _strongUntil;
                    if (path.WigReady && !tooFar)
                        StartCoroutine(AutoFlyItemHomeRoutine(current, placeWig: !thrown || !_onTarget));
                    else StartCoroutine(MissWig(current, tooFar, thrown && !_onTarget && _aimError <= 29f));
                }
                else if (!path.Upright) StartCoroutine(SlipHat(current));
                else if (path.CloseEnough) StartCoroutine(AutoFlyItemHomeRoutine(current));
                return;
            }

            Vector3 hand = GripTip();
            Vector3 offset = hand - gazeRayOrigin.position;
            Vector3 movement = offset - _grabHandOffset;
            if (_focus == 0)
            {
                float dt = Mathf.Max(.001f, Time.deltaTime);
                if (_trackingLost > 0)
                {
                    _lastGrip = offset;
                    _throwVelocity = default;
                    _flickUntil = _strongUntil = -1;
                    path.ResetWigGrip();
                }
                _throwVelocity = Vector3.Lerp(_throwVelocity, (offset - _lastGrip) / dt, 1 - Mathf.Exp(-19f * dt));
                _lastGrip = offset;
                var target = current.snapTargetOverride.localPosition.normalized;
                _aimError = Vector3.Angle(offset,target);
                _aimSide = Mathf.Sign(Vector3.Dot(offset,path.Across));
                _onTarget = _aimError <= 16 || (_aimError <= 25 && Vector3.Angle(gazeRayOrigin.forward, target) < 13);
                float thrust = Vector3.Dot(_throwVelocity,target);
                // A quick fingertip twitch alone must never count as a wild throw.
                if (thrust > 1.38f && Vector3.Dot(movement,target) > .105f)
                    _strongUntil = Time.time + .21f;
                if (thrust > .19f || Vector3.Dot(_throwVelocity,-path.Air.normalized) > .29f)
                    _flickUntil = Time.time + .23f;
                path.AimWig(Vector3.Dot(movement,path.Across) * 1.72f,
                    .20f - Vector3.Dot(movement,target) * 1.8f, -movement.y, _onTarget);
            }
            else
            {
                Quaternion q = Quaternion.Inverse(_grabRotation) * GripRotation();
                float roll = Mathf.Abs(Mathf.DeltaAngle(0, 2f * Mathf.Rad2Deg * Mathf.Atan2(q.z,q.w)));
                path.Turn(roll);
                path.Drag(_grabOffset + movement * 1.85f +
                    (gazeRayOrigin.forward - _grabAim) * .42f, telekinesisMoveSpeed);
            }
            _trackingLost = 0;
            _landingGlow.Show(current, _focus, _focus == 0 && path.WigReady ? 1 : .23f);
            HandMagic.Link(hand, current.itemTransform.position);
        }

        private Quaternion GripRotation() =>
            (_gripRight ? handDetector.RightPalmPose : handDetector.LeftPalmPose).rotation;

        private void Rustle(Transform source, float volume)
        {
            if (!_spatialSnap || !sfxAllSettleWhoosh) return;
            _spatialSnap.transform.position = source.position;
            _spatialSnap.PlayOneShot(sfxAllSettleWhoosh,volume);
        }

        private IEnumerator MissWig(IconicRestoreItem item, bool tooFar, bool glancing)
        {
            _autoReturningItems.Add(item);
            var path = item.placement;
            var from = path.Offset;
            Vector3 missed;
            _wigRoll = 0;
            if (tooFar)
            {
                _motionHint = "用力过猛啦";
                // Cross above the head and recede into the classroom.
                missed = item.snapTargetOverride.localPosition.normalized * .82f
                    + path.Across * (_aimSide * .45f) + Vector3.up * .19f;
                _wigRoll = _aimSide * 125f;
            }
            else if (glancing)
            {
                _motionHint = "假发戴歪了";
                missed = path.Across * (_aimSide * .062f) + path.Air * .065f;
                _wigRoll = -_aimSide * 28f;
            }
            else
            {
                _motionHint = _onTarget ? "移到头顶再松手" : "抛偏了";
                missed = path.Across * (_aimSide * .55f) + path.Air * .43f;
            }
            Rustle(item.itemTransform,tooFar ? .36f : .18f);
            for (float t = 0; t < 1; t += Time.deltaTime / (tooFar ? .72f : .58f))
            {
                path.Toss(from, missed, t, 0, _wigRoll, tooFar ? .39f : .24f);
                yield return null;
            }
            path.Toss(from, missed, 1, 0, _wigRoll);
            _wigAway = true;
            _motionHint = null;
            _autoReturningItems.Remove(item);
        }

        private IEnumerator RecallWig(IconicRestoreItem item)
        {
            _autoReturningItems.Add(item);
            _motionHint = "假发飞回";
            var path = item.placement;
            var from = path.Offset;
            for (float t = 0; t < 1; t += Time.deltaTime / .57f)
            {
                path.Toss(from, path.Air, Mathf.SmoothStep(0,1,t), _wigRoll);
                HandMagic.Link(item.itemTransform.position, GripTip(), .62f);
                yield return null;
            }
            path.Toss(from, path.Air, 1);
            _wigAway = false;
            _motionHint = null;
            _autoReturningItems.Remove(item);
        }

        private IEnumerator SlipHat(IconicRestoreItem item)
        {
            _autoReturningItems.Add(item);
            _motionHint = "帽尖朝上";
            var model = item.itemTransform;
            Rustle(model,.23f);
            var path = item.placement;
            Vector3 start = path.Offset;
            Quaternion rotation = model.localRotation;
            for (float t = 0; t < 1; t += Time.deltaTime / .67f)
            {
                if (t > .28f) _motionHint = HatProtest;
                float slide = Mathf.Sin(Mathf.PI*t);
                var pos = Vector3.Lerp(start,path.Air,t) +
                    slide * (path.Across*.34f - Vector3.up*.125f);
                model.SetLocalPositionAndRotation(item.snapTargetOverride.localPosition+pos,
                    Quaternion.AngleAxis(-38f * slide, item.snapTargetOverride.localPosition.normalized) * rotation);
                yield return null;
            }
            yield return new WaitForSeconds(.16f);
            _motionHint = null;
            _autoReturningItems.Remove(item);
        }

        private Vector3 GripTip() => _gripRight ? handDetector.RightPinchPoint : handDetector.LeftPinchPoint;

        private Vector3 GetItemSnapPos(IconicRestoreItem item)
        {
            return item.snapTargetOverride != null ? item.snapTargetOverride.position : item.initialPos;
        }

        private Quaternion GetItemSnapRot(IconicRestoreItem item)
        {
            return item.snapTargetOverride != null ? item.snapTargetOverride.rotation : item.initialRot;
        }

        private bool ShouldAutoFlyHomeOnRelease(IconicRestoreItem item)
        {
            if (item == null || item.itemTransform == null || item.isRestored) return false;

            Vector3 snapPos = GetItemSnapPos(item);
            if (Vector3.Distance(item.itemTransform.position, snapPos) <= releaseProximityAutoFlyDist)
            {
                return true;
            }

            if (gazeRayOrigin != null)
            {
                Vector3 toTarget = (snapPos - gazeRayOrigin.position).normalized;
                if (Vector3.Angle(gazeRayOrigin.forward, toTarget) <= releaseAimAutoFlyAngle)
                {
                    return true;
                }
            }

            if (handDetector != null && handDetector.IsRightHandTracked)
            {
                Vector3 handToTarget = (snapPos - handDetector.SmoothedRightIndexTipPos).normalized;
                if (Vector3.Angle(handDetector.SmoothedRightPointDir, handToTarget) <= releaseAimAutoFlyAngle)
                {
                    return true;
                }
            }

            return false;
        }

        private IEnumerator AutoFlyItemHomeRoutine(IconicRestoreItem item, bool placeWig = false)
        {
            if (item == null || item.itemTransform == null || item.isRestored || _autoReturningItems.Contains(item))
                yield break;

            _autoReturningItems.Add(item);
            Vector3 startPos = item.itemTransform.position;
            Quaternion startRot = item.itemTransform.rotation;
            Vector3 endPos = GetItemSnapPos(item);
            Quaternion endRot = GetItemSnapRot(item);

            float t = 0f;
            // Desktop and replay use the same fitted path as a hand release.
            var path = item.placement;
            Vector3 from = path != null ? path.Offset : Vector3.zero;
            int index = iconicItems.IndexOf(item);
            bool book = index == 2 && path != null;
            if (book)
            {
                _book.Reset();
                _freshGrip = false;
                path.BeginBookReturn();
                HandMagic.Burst(item.itemTransform.position + Vector3.up * .045f);
                Rustle(item.itemTransform, .20f);
            }
            bool toss = path != null && index == 0 && !placeWig;
            float duration = path == null ? .42f : toss ? .61f : placeWig ? .26f : path.CloseEnough ? .43f : .96f;
            while (t < duration && _isLevitationActive && !item.isRestored)
            {
                t += Time.deltaTime;
                if (path != null)
                {
                    if (toss) path.Toss(from, Vector3.zero, Mathf.Clamp01(t / duration));
                    else path.Land(from, t / duration);
                    _landingGlow.Show(item, index, book ? 1 : 0);
                }
                else
                {
                    float k = Mathf.SmoothStep(0f, 1f, t / duration);
                    item.itemTransform.SetPositionAndRotation(
                        Vector3.Lerp(startPos, endPos, k),
                        Quaternion.Slerp(startRot, endRot, k));
                }
                yield return null;
            }

            _autoReturningItems.Remove(item);
            if (_isLevitationActive && !item.isRestored)
            {
                SnapIconicItemHome(item);
            }
        }

        private IconicRestoreItem FindBestGazedIconicItem()
        {
            IconicRestoreItem best = null;
            float bestAngle = gazeLockMaxAngle;
            bool hasHandRay = handDetector != null && handDetector.IsRightHandTracked;

            for (int i = 0; i < iconicItems.Count; i++)
            {
                var item = iconicItems[i];
                if (item.itemTransform == null || item.isRestored || _autoReturningItems.Contains(item)) continue;

                float angle = float.MaxValue;
                if (gazeRayOrigin != null)
                {
                    Vector3 dir = (item.itemTransform.position - gazeRayOrigin.position).normalized;
                    angle = Mathf.Min(angle, Vector3.Angle(gazeRayOrigin.forward, dir));
                }
                if (hasHandRay)
                {
                    Vector3 handDir = (item.itemTransform.position - handDetector.SmoothedRightIndexTipPos).normalized;
                    angle = Mathf.Min(angle, Vector3.Angle(handDetector.SmoothedRightPointDir, handDir));
                }

                if (angle < bestAngle)
                {
                    bestAngle = angle;
                    best = item;
                }
            }
            return best;
        }

        private void SnapIconicItemHome(IconicRestoreItem item)
        {
            _landingGlow?.Hide();
            item.isRestored = true;
            _autoReturningItems.Remove(item);
            _currentlyGrabbed = null;
            UpdateTelekinesisBeam(Vector3.zero, Vector3.zero, visible: false, isHoverPreview: false);

            if (item.snapTargetOverride != null)
            {
                item.itemTransform.SetPositionAndRotation(item.snapTargetOverride.position, item.snapTargetOverride.rotation);
            }
            else
            {
                item.itemTransform.SetPositionAndRotation(item.initialPos, item.initialRot);
            }

            if (item.ghostOutlineVisual != null) item.ghostOutlineVisual.SetActive(false);
            if (StoryMode && _spatialSnap)
            {
                HandMagic.Burst(item.itemTransform.position);
                _spatialSnap.transform.position = item.itemTransform.position;
                if (sfxItemSnapHome) _spatialSnap.PlayOneShot(sfxItemSnapHome, item == iconicItems[2] ? .38f : .88f);
            }
            else if (sfxSource != null && sfxItemSnapHome != null) sfxSource.PlayOneShot(sfxItemSnapHome);

            _restoredCount++;
            if (StoryMode)
            {
                if (item == iconicItems[2]) _bookLandedUntil = Time.time + .68f;
                _focus = AvailableIndex();
                _freshGrip = false;
            }
            if (!StoryMode && _restoredCount >= iconicItems.Count)
            {
                StartCoroutine(SettleAllAndCompleteRoutine());
            }
        }

        private IEnumerator SettleAllAndCompleteRoutine()
        {
            if (StoryMode) AwaitingInput = false;
            _isLevitationActive = false;
            _levelCompleted = true;
            _currentlyGrabbed = null;
            _autoReturningItems.Clear();
            UpdateTelekinesisBeam(Vector3.zero, Vector3.zero, visible: false, isHoverPreview: false);

            if (sfxSource != null && sfxAllSettleWhoosh != null) sfxSource.PlayOneShot(sfxAllSettleWhoosh);

            // 其余物品与未归位项“唰”一下整齐落回原位
            float t = 0f;
            // The recorded classroom already contains the settling animation.
            // Do not run the old 750 ms animation on a completely hidden set.
            bool liveSet = !StoryMode || StoryPlayback.Active == null || !StoryPlayback.Active.Visible;
            while (liveSet && t < 0.75f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / 0.75f);

                for (int i = 0; i < iconicItems.Count; i++)
                {
                    var item = iconicItems[i];
                    if (item.itemTransform == null || item.isRestored) continue;
                    Vector3 targetPos = item.snapTargetOverride != null ? item.snapTargetOverride.position : item.initialPos;
                    Quaternion targetRot = item.snapTargetOverride != null ? item.snapTargetOverride.rotation : item.initialRot;
                    item.itemTransform.SetPositionAndRotation(
                        Vector3.Lerp(item.itemTransform.position, targetPos, k),
                        Quaternion.Slerp(item.itemTransform.rotation, targetRot, k));
                    if (item.ghostOutlineVisual != null) item.ghostOutlineVisual.SetActive(false);
                }

                for (int i = 0; i < ambientFloatObjects.Count; i++)
                {
                    var tr = ambientFloatObjects[i];
                    if (tr == null || !tr.gameObject.activeInHierarchy) continue;
                    tr.SetPositionAndRotation(
                        Vector3.Lerp(tr.position, _ambientInitPos[i], k),
                        Quaternion.Slerp(tr.rotation, _ambientInitRot[i], k));
                }

                yield return null;
            }

            professorRig?.PerformAction("ApproveAndStamp");
            if (studentRigs != null)
            {
                for (int i = 0; i < studentRigs.Length; i++)
                {
                    studentRigs[i]?.PerformAction("ClapCheer");
                }
            }

            Settled = true;
            if (StoryMode) yield break;
            yield return new WaitForSeconds(0.6f);
            AwardCharmsStamp();
        }

        private void UpdateTelekinesisBeam(Vector3 start, Vector3 end, bool visible, bool isHoverPreview = false)
        {
            if (telekinesisBeam == null) return;
            telekinesisBeam.enabled = visible;
            if (visible)
            {
                telekinesisBeam.positionCount = 2;
                telekinesisBeam.SetPosition(0, start);
                telekinesisBeam.SetPosition(1, end);

                if (isHoverPreview)
                {
                    telekinesisBeam.startWidth = 0.011f;
                    telekinesisBeam.endWidth = 0.005f;
                    telekinesisBeam.startColor = new Color(0.70f, 0.94f, 1.0f, 0.42f);
                    telekinesisBeam.endColor = new Color(1.0f, 0.88f, 0.45f, 0.28f);
                }
                else
                {
                    telekinesisBeam.startWidth = .032f;
                    telekinesisBeam.endWidth = .014f;
                    telekinesisBeam.startColor = new Color(1.0f, 0.88f, 0.32f, 1.0f);
                    telekinesisBeam.endColor = new Color(1.0f, 0.62f, 0.12f, 0.78f);
                }
            }
        }

        public void ResetClass()
        {
            _book.Reset();
            _bookLandedUntil = 0;
            _wigAway = _featherReady = false;
            _motionHint = null;
            _freshGrip = HoldingFeather = KeptFeather = false;
            _focus = 0;
            StopAllCoroutines();
            _landingGlow?.Hide();
            _isLevitationActive = false;
            _levelCompleted = false;
            Settled = false;
            _restoredCount = 0;
            _currentlyGrabbed = null;
            _autoReturningItems.Clear();
            UpdateTelekinesisBeam(Vector3.zero, Vector3.zero, visible: false, isHoverPreview: false);

            for (int i = 0; i < iconicItems.Count; i++)
            {
                var item = iconicItems[i];
                if (item.itemTransform == null) continue;
                item.isRestored = false;
                item.itemTransform.SetPositionAndRotation(item.initialPos, item.initialRot);
                if (item.ghostOutlineVisual != null) item.ghostOutlineVisual.SetActive(false);
            }

            for (int i = 0; i < ambientFloatObjects.Count; i++)
            {
                if (ambientFloatObjects[i] != null)
                {
                    ambientFloatObjects[i].SetPositionAndRotation(_ambientInitPos[i], _ambientInitRot[i]);
                }
            }
        }
    }
}
