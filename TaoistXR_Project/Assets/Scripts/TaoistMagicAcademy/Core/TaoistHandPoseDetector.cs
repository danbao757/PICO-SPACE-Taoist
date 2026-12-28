using System;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Management;

namespace TaoistMagicAcademy.Core
{
    /// <summary>
    /// v3 道士纯裸手手势与头部姿态识别器（基于 Unity XR Hands OpenXR 26 关节）：
    /// - 保留 v2 额前视野内举剑指、起始推掌、起始下劈与丢帧宽限
    /// - 新增 v3 动作：掌心朝上快抬（魔咒课“起！”）、掌心下压（“收！”）、
    ///   双掌向外画弧（八卦反弹盾）、双手摊平（召唤本命飞剑）、头显蹲起与左右侧倾基线
    /// - 所有离散招式统一派发至 ShotTriggerBus，并支持 PoseReplayer 离线回放覆盖
    /// </summary>
    [DefaultExecutionOrder(-70)]
    public class TaoistHandPoseDetector : MonoBehaviour
    {
        [Header("核心引用")]
        [SerializeField] private ShotTriggerBus triggerBus;
        [SerializeField] private Transform xrOriginTransform;
        [SerializeField] private Transform headCamera;

        [Header("基础手势阈值（偏向宽容）")]
        [SerializeField] private float pinchDistanceThreshold = 0.032f;
        [SerializeField] private float fingerExtendedDotThreshold = 0.46f;
        [SerializeField] private float fingerCurledDotThreshold = 0.58f;
        [SerializeField] private float swordFingerReleaseGrace = 0.18f;
        [SerializeField] private float pointSmoothSpeed = 18f;
        [Tooltip("Unity XR Hands 默认 Palm 的 -Y 指向掌心朝向；若特定运行时相反，勾选此项翻转")]
        [SerializeField] private bool invertPalmNormal = false;

        [Header("仅挂画、召剑与古书归位")]
        [SerializeField] internal SpellThresholds spellThresholds = new SpellThresholds();

        [Header("v2 视野内举剑指 & 起始推掌/下劈")]
        [SerializeField] private float foreheadHeightOffsetY = -0.04f;
        [SerializeField] private float minForwardViewDot = 0.35f;
        [SerializeField] private float palmPushOnsetSpeed = 0.52f;
        [SerializeField] private float palmPushOnsetAccel = 2.0f;
        [SerializeField] private float palmPushCooldown = 0.85f;
        [SerializeField] private float slashDownOnsetSpeed = 0.72f;
        [SerializeField] private float trackingLossGraceSeconds = 0.35f;

        [Header("v3 魔咒课：掌心上抬“起！” & 下压“收！”")]
        [SerializeField] private float palmFaceAlignDot = 0.60f;
        [SerializeField] private float palmLiftUpSpeed = 0.85f;
        [SerializeField] private float palmPressDownSpeed = 0.90f;
        [SerializeField] private float charmsGestureCooldown = 1.0f;

        [Header("v3 防御课八卦盾 & 飞行课摊平召剑")]
        [SerializeField] private float baguaPalmOutwardDot = 0.18f;
        [SerializeField] private float baguaArcExpandDelta = 0.14f;
        [SerializeField] private float baguaSteadySpanThreshold = 0.40f;
        [SerializeField] private float baguaSteadyHoldSeconds = 0.12f;
        [SerializeField] private float baguaCooldown = 1.5f;
        [SerializeField] private float summonSwordHandSpan = 0.92f;
        [SerializeField] private float summonSwordCooldown = 2.0f;

        [Header("v3 头显蹲起与侧倾基线（旋转楼梯 & 飞行课）")]
        [SerializeField] private float squatTriggerDepth = -0.22f;
        [SerializeField] private float squatStandReturnDepth = -0.09f;
        [SerializeField] private float squatCooldown = 1.4f;

        // 实时状态（供各关卡轮询或 PoseRecorder 采样）
        public bool IsReplayOverride { get; set; }
        public bool IsLeftHandTracked { get; private set; }
        public bool IsRightHandTracked { get; private set; }
        public bool IsLeftPinching { get; private set; }
        public bool IsRightPinching { get; private set; }
        public bool IsRightSwordFinger { get; private set; }
        // The paper checks the path itself. A briefly occluded ring or little finger
        // must not cancel an otherwise continuous stroke.
        internal bool IsThunderBrush { get; private set; }
        // Long pose hysteresis is useful for casting, but would join two separate strokes.
        internal bool IsDrawingWithRightHand => IsRightHandTracked && IsRightSwordFinger &&
            !IsRightPinching && (IsReplayOverride || Time.time-_lastRawSwordFingerTime<=.045f);
        public bool IsRightPointingUp { get; private set; }
        public bool BothPalmsOutward { get; private set; }
        private float _swordStartTime = -10f;
        private float _swordStartHeight;

        public Pose LeftPalmPose { get; private set; }
        public Pose RightPalmPose { get; private set; }
        public Pose LeftIndexTipPose { get; private set; }
        public Pose RightIndexTipPose { get; private set; }

        /// <summary>指数平滑后的右手食指尖位置与指向方向（用于顺滑虚空画符、隔空御物与天雷指敌）</summary>
        public Vector3 SmoothedRightIndexTipPos { get; private set; }
        public Vector3 SmoothedRightPointDir { get; private set; } = Vector3.forward;

        /// <summary>相对站立基线的头显高度差（米，下蹲为负，起立/踮脚为正）</summary>
        public float HeadHeightDelta { get; private set; }
        /// <summary>相对站立基线的头显横向偏移（米，右倾为正，左倾为负）</summary>
        public float HeadLateralLean { get; private set; }

        internal readonly HandSample Left = new HandSample();
        internal readonly HandSample Right = new HandSample();
        public Vector3 LeftPinchPoint { get; private set; }
        public Vector3 RightPinchPoint { get; private set; }
        public Vector3 LeftPalmNormal => GetPalmFaceNormal(LeftPalmPose);
        public Vector3 RightPalmNormal => GetPalmFaceNormal(RightPalmPose);

        private XRHandSubsystem _handSubsystem;
        private Vector3 _prevLocalPalm;
        private float _prevForwardSpeed;
        private bool _hasPrevRightPalm;
        private float _lastPalmPushTime = -10f;
        private float _lastPointUpTime = -10f;
        private float _lastCharmsGestureTime = -10f;
        private float _lastBaguaTime = -10f;
        private float _lastSummonSwordTime = -10f;
        private float _lastSquatTime = -10f;

        private bool _wasPointingUp;
        private float _lastRawSwordFingerTime = -10f;
        private bool _hasSmoothedRightPoint;

        private bool _baguaTrackingArc;
        private float _baguaStartSpan;
        private float _baguaArcStartTime;
        private float _baguaSteadyTimer;

        private bool _hasHeadBaseline;
        private float _baselineHeadLocalY;
        private float _baselineHeadLocalX;
        private bool _isCurrentlySquatting;
        private bool _isQuittingOrDisabled;

        private void OnEnable()
        {
            _isQuittingOrDisabled = false;
        }

        private void OnDisable()
        {
            ResetTrackingFlags();
            _isQuittingOrDisabled = true;
            _handSubsystem = null;
        }

        private void OnApplicationQuit()
        {
            ResetTrackingFlags();
            _isQuittingOrDisabled = true;
            _handSubsystem = null;
        }

        private void Start()
        {
            if (headCamera == null && Camera.main != null)
            {
                headCamera = Camera.main.transform;
            }
            TryBindHandSubsystem();
            RecalibrateHeadBaseline();
        }

        // Discard the movement that produced the summon before listening for a new push.
        internal void ResetSummonInput()
        {
            _swordStartTime = -10f;
            _hasPrevRightPalm = false;
            _prevForwardSpeed = 0f;
            _lastPalmPushTime = -10f;
        }

        public void RecalibrateHeadBaseline()
        {
            if (headCamera == null) return;
            _baselineHeadLocalY = headCamera.localPosition.y;
            _baselineHeadLocalX = headCamera.localPosition.x;
            _hasHeadBaseline = true;
            _isCurrentlySquatting = false;
            HeadHeightDelta = 0f;
            HeadLateralLean = 0f;
        }

        private void Update()
        {
            if (_isQuittingOrDisabled) return;
            UpdateHeadPostureMetrics();
            if (IsReplayOverride) return;

            try
            {
                if (_handSubsystem == null || !_handSubsystem.running) TryBindHandSubsystem();
                if (_handSubsystem == null || !_handSubsystem.running)
                {
                    Left.Missing();
                    Right.Missing();
                }
                else
                {
                    // In device mode the camera offset can be 1.6m above the origin.
                    // XR Hands and the tracked camera share this same parent space.
                    var space = new HandSample.Space(headCamera && headCamera.parent ? headCamera.parent : xrOriginTransform);
                    var flags = _handSubsystem.updateSuccessFlags;
                    Left.Read(_handSubsystem.leftHand, space,
                        (flags & XRHandSubsystem.UpdateSuccessFlags.LeftHandJoints) != 0, pinchDistanceThreshold);
                    Right.Read(_handSubsystem.rightHand, space,
                        (flags & XRHandSubsystem.UpdateSuccessFlags.RightHandJoints) != 0, pinchDistanceThreshold);
                }
                EvaluateHands();
            }
            catch (Exception e) when (e is ObjectDisposedException || e is ArgumentNullException)
            {
                _handSubsystem = null;
                ResetTrackingFlags();
            }
        }

        private void EvaluateHands()
        {
            IsLeftHandTracked = Left.Tracked;
            IsLeftPinching = Left.Pinching;
            if (IsLeftHandTracked)
            {
                LeftPalmPose = Left[XRHandJointID.Palm];
                LeftIndexTipPose = Left[XRHandJointID.IndexTip];
                LeftPinchPoint = Left.Contact;
            }
            ProcessRightHand(Right);
            if (Left.Fresh && Right.Fresh) ProcessTwoHandGestures();
            else if (!IsRightHandTracked || !IsLeftHandTracked)
            {
                BothPalmsOutward = false;
                _swordStartTime = -10f;
                _baguaTrackingArc = false;
                _baguaSteadyTimer = 0;
            }
        }

#if UNITY_EDITOR
        public static Pose PreviewPalm(Vector3 target, Quaternion rotation, bool right, bool pinch = false, bool brush = false)
            => HandSample.PreviewPalm(target, rotation, right, pinch, brush);

        public void PreviewHands(Pose rightPalm, Pose leftPalm, bool rightPinch = false, bool leftPinch = false,
            bool brush = false, bool rightTracked = true, bool leftTracked = true, Transform trackingSpace = null)
        {
            IsReplayOverride = true;
            var space = new HandSample.Space(trackingSpace);
            Left.Preview(space.ToWorld(leftPalm), false, leftPinch, false, leftTracked, pinchDistanceThreshold);
            Right.Preview(space.ToWorld(rightPalm), true, rightPinch, brush, rightTracked, pinchDistanceThreshold);
            EvaluateHands();
        }

        public void PreviewTrackingGap(float seconds)
        {
            Left.Missing(false, seconds);
            Right.Missing(false, seconds);
            EvaluateHands();
        }
#endif

        private void ResetTrackingFlags()
        {
            Left.Missing(true);
            Right.Missing(true);
            IsRightPointingUp = _wasPointingUp = false;
            BothPalmsOutward = false;
            _swordStartTime = -10f;
            IsLeftHandTracked = false;
            IsLeftPinching = false;
            IsRightHandTracked = false;
            IsRightPinching = false;
            IsRightSwordFinger = false;
            IsThunderBrush = false;
            _hasPrevRightPalm = false;
            _hasSmoothedRightPoint = false;
            _baguaTrackingArc = false;
            _baguaSteadyTimer = 0f;
        }

        public void ApplyReplayHandState(
            bool rightTracked, Pose rightPalm, Pose rightIndexTip, bool rightSwordFinger,
            bool leftTracked, Pose leftPalm, Pose leftIndexTip,
            bool rightPinching = false, bool leftPinching = false)
        {
            // Legacy recordings store only one fingertip. Use it as the recorded grip point.
            LeftPinchPoint = leftIndexTip.position;
            RightPinchPoint = rightIndexTip.position;
#if UNITY_EDITOR
            Right.Preview(PreviewPalm(RightPinchPoint, rightPalm.rotation, true, rightPinching, rightSwordFinger),
                true, rightPinching, rightSwordFinger, rightTracked, pinchDistanceThreshold);
            Left.Preview(PreviewPalm(LeftPinchPoint, leftPalm.rotation, false, leftPinching),
                false, leftPinching, false, leftTracked, pinchDistanceThreshold);
#endif
            IsLeftPinching = leftTracked && leftPinching;
            IsRightPinching = rightTracked && rightPinching;
            IsRightHandTracked = rightTracked;
            RightPalmPose = rightPalm;
            RightIndexTipPose = rightIndexTip;
            IsRightSwordFinger = rightSwordFinger;
            IsThunderBrush = rightTracked && rightSwordFinger;
            SmoothedRightIndexTipPos = rightIndexTip.position;
            SmoothedRightPointDir = rightPalm.rotation * Vector3.forward;

            IsLeftHandTracked = leftTracked;
            LeftPalmPose = leftPalm;
            LeftIndexTipPose = leftIndexTip;
        }

        private void TryBindHandSubsystem()
        {
            if (_isQuittingOrDisabled)
            {
                _handSubsystem = null;
                return;
            }

            var settings = XRGeneralSettings.Instance;
            if (settings == null || settings.Manager == null || settings.Manager.activeLoader == null)
            {
                _handSubsystem = null;
                return;
            }

            try
            {
                var loaded = settings.Manager.activeLoader.GetLoadedSubsystem<XRHandSubsystem>();
                if (loaded == null || !loaded.running)
                {
                    _handSubsystem = null;
                    return;
                }
                _handSubsystem = loaded;
            }
            catch (ObjectDisposedException)
            {
                _handSubsystem = null;
            }
            catch (ArgumentNullException)
            {
                _handSubsystem = null;
            }
        }

        private void UpdateHeadPostureMetrics()
        {
            if (headCamera == null) return;

            if (!_hasHeadBaseline && headCamera.localPosition.sqrMagnitude > 0.0001f)
            {
                RecalibrateHeadBaseline();
            }

            HeadHeightDelta = headCamera.localPosition.y - _baselineHeadLocalY;
            HeadLateralLean = headCamera.localPosition.x - _baselineHeadLocalX;

            // The guided landing samples the head only during its own prompt.
            // Earlier movements must not consume its cooldown or trigger it twice.
            if (StoryFlow.Active && StoryFlow.Active.Chapter == 0) return;

            // 蹲起单次触发（先下蹲过阈值，起身回到阈值上方触发一次 SquatStairAlign）
            if (!_isCurrentlySquatting && HeadHeightDelta <= squatTriggerDepth)
            {
                _isCurrentlySquatting = true;
            }
            else if (_isCurrentlySquatting && HeadHeightDelta >= squatStandReturnDepth)
            {
                _isCurrentlySquatting = false;
                if (Time.time - _lastSquatTime >= squatCooldown)
                {
                    _lastSquatTime = Time.time;
                    triggerBus?.TriggerFromGesture(ShotAction.SquatStairAlign);
                }
            }
        }

        private void ProcessRightHand(HandSample hand)
        {
            IsRightHandTracked = hand.Tracked;
            IsRightPinching = hand.Pinching;
            if (!hand.Continuous)
            {
                // Never infer a slash, lift or thrust from the distance across an occlusion.
                _hasPrevRightPalm = _hasSmoothedRightPoint = false;
                _prevForwardSpeed = 0;
            }
            if (!hand.Fresh)
            {
                IsThunderBrush = false;
                if (!hand.Tracked)
                {
                    IsRightSwordFinger = false;
                    _lastPointUpTime = _lastRawSwordFingerTime = -10f;
                    SetPointingUpState(false);
                }
                return;
            }
            Pose palmPose = hand[XRHandJointID.Palm];
            RightPalmPose = palmPose;
            RightIndexTipPose = hand[XRHandJointID.IndexTip];
            RightPinchPoint = hand.Contact;

            // 指数平滑右手食指尖位置与指敌方向（消除裸手高频微抖）
            Vector3 rawPointDir = palmPose.rotation * Vector3.forward;
            if (hand.TryPose(XRHandJointID.IndexProximal, out Pose indexProx))
            {
                Vector3 delta = RightIndexTipPose.position - indexProx.position;
                if (delta.sqrMagnitude > 0.0001f) rawPointDir = delta.normalized;
            }

            if (!_hasSmoothedRightPoint)
            {
                SmoothedRightIndexTipPos = RightIndexTipPose.position;
                SmoothedRightPointDir = rawPointDir.normalized;
                _hasSmoothedRightPoint = true;
            }
            else
            {
                float smoothT = 1f - Mathf.Exp(-pointSmoothSpeed * Time.deltaTime);
                SmoothedRightIndexTipPos = Vector3.Lerp(SmoothedRightIndexTipPos, RightIndexTipPose.position, smoothT);
                SmoothedRightPointDir = Vector3.Slerp(SmoothedRightPointDir, rawPointDir.normalized, smoothT).normalized;
            }

            // 2. 剑指/指敌（宽容判定：食指伸直 + 无名指与小指弯曲，中指微弯不误判失败 + 0.18s 释放防抖滞回）
            bool indexExt = IsFingerExtended(hand, XRHandJointID.IndexProximal, XRHandJointID.IndexTip, palmPose);
            bool ringCurl = IsFingerCurled(hand, XRHandJointID.RingProximal, XRHandJointID.RingTip, palmPose);
            bool littleCurl = IsFingerCurled(hand, XRHandJointID.LittleProximal, XRHandJointID.LittleTip, palmPose);
            bool middleExt = IsFingerExtended(hand, XRHandJointID.MiddleProximal, XRHandJointID.MiddleTip, palmPose);
            bool paired = hand.TryPose(XRHandJointID.MiddleTip, out Pose middleTip) &&
                          Vector3.Distance(middleTip.position, RightIndexTipPose.position) < 0.045f;
            bool rawSwordFinger = indexExt && middleExt && paired && ringCurl && littleCurl;
            IsThunderBrush = indexExt && (middleExt || paired);

            if (rawSwordFinger)
            {
                _lastRawSwordFingerTime = Time.time;
                IsRightSwordFinger = true;
            }
            else if (IsRightSwordFinger && Time.time - _lastRawSwordFingerTime <= swordFingerReleaseGrace)
            {
                IsRightSwordFinger = true;
            }
            else
            {
                IsRightSwordFinger = false;
            }

            // 3. 额前视野内举剑指
            bool pointingUpNow = false;
            if (IsRightSwordFinger && headCamera != null)
            {
                Vector3 toHand = (palmPose.position - headCamera.position).normalized;
                bool inFrontOfFace = Vector3.Dot(toHand, headCamera.forward) > minForwardViewDot;
                bool atForeheadHeight = palmPose.position.y >= headCamera.position.y + foreheadHeightOffsetY;
                pointingUpNow = inFrontOfFace && atForeheadHeight;
            }
            SetPointingUpState(pointingUpNow);

            // Measure the physical stroke in tracking space. The moving flight rig
            // must not generate another boost while the user's hand is stationary.
            Vector3 localPalm = xrOriginTransform != null
                ? xrOriginTransform.InverseTransformPoint(palmPose.position) : palmPose.position;
            if (_hasPrevRightPalm && Time.deltaTime > 0.0001f && headCamera != null)
            {
                Vector3 velocity = (localPalm - _prevLocalPalm) / Time.deltaTime;
                if (xrOriginTransform != null) velocity = xrOriginTransform.TransformDirection(velocity);
                float forwardSpeed = Vector3.Dot(velocity, headCamera.forward);
                float forwardAccel = (forwardSpeed - _prevForwardSpeed) / Time.deltaTime;
                float upwardSpeed = velocity.y;
                float downwardSpeed = -velocity.y;

                Vector3 palmNormal = GetPalmFaceNormal(palmPose);

                // 4a. 魔咒课“起！”：掌心朝上快速上抬
                if (!IsRightPinching && !IsRightSwordFinger &&
                    Vector3.Dot(palmNormal, Vector3.up) >= palmFaceAlignDot &&
                    upwardSpeed >= palmLiftUpSpeed &&
                    Time.time - _lastCharmsGestureTime >= charmsGestureCooldown)
                {
                    _lastCharmsGestureTime = Time.time;
                    triggerBus?.TriggerFromGesture(ShotAction.PalmLiftRise);
                }

                // 4b. 魔咒课“收！”：掌心朝下快速下压（避开举剑指下劈窗口）
                if (!IsRightPinching && !IsRightSwordFinger &&
                    Time.time - _lastPointUpTime > trackingLossGraceSeconds &&
                    Vector3.Dot(palmNormal, Vector3.down) >= palmFaceAlignDot &&
                    downwardSpeed >= palmPressDownSpeed &&
                    Time.time - _lastCharmsGestureTime >= charmsGestureCooldown)
                {
                    _lastCharmsGestureTime = Time.time;
                    triggerBus?.TriggerFromGesture(ShotAction.PalmDownSettle);
                }

                // 4c. 起始推掌
                if (!IsRightPinching && !IsRightSwordFinger &&
                    forwardSpeed >= palmPushOnsetSpeed &&
                    forwardAccel >= palmPushOnsetAccel &&
                    Time.time - _lastPalmPushTime >= palmPushCooldown)
                {
                    _lastPalmPushTime = Time.time;
                    triggerBus?.TriggerFromGesture(ShotAction.PalmPush);
                }

                // 4d. 起始下劈引雷
                if (Time.time - _lastPointUpTime <= trackingLossGraceSeconds && downwardSpeed >= slashDownOnsetSpeed)
                {
                    _lastPointUpTime = -10f;
                    triggerBus?.TriggerFromGesture(ShotAction.ThunderSlash);
                }

                _prevForwardSpeed = forwardSpeed;
            }

            _prevLocalPalm = localPalm;
            _hasPrevRightPalm = true;
        }

        private void ProcessTwoHandGestures()
        {
            if (!IsLeftHandTracked || !IsRightHandTracked || headCamera == null)
            {
                BothPalmsOutward = false;
                _swordStartTime = -10f;
                _baguaTrackingArc = false;
                _baguaSteadyTimer = 0f;
                return;
            }

            float handSpan = Vector3.Distance(LeftPalmPose.position, RightPalmPose.position);
            Vector3 leftNormal = GetPalmFaceNormal(LeftPalmPose);
            Vector3 rightNormal = GetPalmFaceNormal(RightPalmPose);
            Vector3 forwardFlat = Vector3.ProjectOnPlane(headCamera.forward, Vector3.up).normalized;

            // 1. 飞行课：双手向两侧摊平召唤本命飞剑
            bool handsAtChestBand =
                Mathf.Abs(LeftPalmPose.position.y - (headCamera.position.y - 0.25f)) < 0.35f &&
                Mathf.Abs(RightPalmPose.position.y - (headCamera.position.y - 0.25f)) < 0.35f;

            Vector3 right = Vector3.Cross(Vector3.up, forwardFlat);
            float leftX = Vector3.Dot(LeftPalmPose.position - headCamera.position, right);
            float rightX = Vector3.Dot(RightPalmPose.position - headCamera.position, right);
            float height = (LeftPalmPose.position.y + RightPalmPose.position.y) * 0.5f - headCamera.position.y;
            bool down = handsAtChestBand && !IsLeftPinching && !IsRightPinching &&
                        -leftNormal.y >= 0.35f && -rightNormal.y >= 0.35f;
            if (!down) _swordStartTime = -10f;
            else if (handSpan < 0.27f && Mathf.Abs(leftX + rightX) < 0.35f)
            {
                if (Time.time - _swordStartTime > 1.8f) _swordStartHeight = height;
                _swordStartHeight = Mathf.Max(height, _swordStartHeight);
                _swordStartTime = Time.time;
            }
            else if (Time.time - _swordStartTime <= 1.8f && height <= _swordStartHeight - 0.025f &&
                     leftX < -0.16f && rightX > 0.16f && rightX - leftX >= Mathf.Min(0.50f, summonSwordHandSpan) &&
                     Time.time - _lastSummonSwordTime >= summonSwordCooldown)
            {
                _swordStartTime = -10f;
                _lastSummonSwordTime = Time.time;
                triggerBus?.TriggerFromGesture(ShotAction.SummonFlyingSword);
            }

            // 2. 防御课第 1 轮：双掌胸前掌心向外画弧或轻展双掌展开八卦反弹盾（超宽容手感）
            bool bothPalmsOutward =
                Vector3.Dot(leftNormal, forwardFlat) >= baguaPalmOutwardDot &&
                Vector3.Dot(rightNormal, forwardFlat) >= baguaPalmOutwardDot &&
                !IsLeftPinching && !IsRightPinching;
            BothPalmsOutward = bothPalmsOutward;
            // The story duel recognizes a complete two-handed arc, not a static pose.
            if (StoryFlow.Active != null && StoryFlow.Active.Chapter == 2) return;

            bool bothHandsInFrontOfChest =
                handsAtChestBand &&
                !IsLeftPinching && !IsRightPinching &&
                Vector3.Dot((LeftPalmPose.position - headCamera.position).normalized, forwardFlat) >= 0.20f &&
                Vector3.Dot((RightPalmPose.position - headCamera.position).normalized, forwardFlat) >= 0.20f;

            if (bothPalmsOutward)
            {
                if (!_baguaTrackingArc)
                {
                    _baguaTrackingArc = true;
                    _baguaStartSpan = handSpan;
                    _baguaArcStartTime = Time.time;
                }
                else if (Time.time - _baguaArcStartTime <= 1.2f)
                {
                    if (handSpan - _baguaStartSpan >= baguaArcExpandDelta &&
                        Time.time - _lastBaguaTime >= baguaCooldown)
                    {
                        _lastBaguaTime = Time.time;
                        _baguaTrackingArc = false;
                        _baguaSteadyTimer = 0f;
                        triggerBus?.TriggerFromGesture(ShotAction.BaguaReflectShield);
                        return;
                    }
                }
                else
                {
                    _baguaStartSpan = handSpan;
                    _baguaArcStartTime = Time.time;
                }
            }
            else
            {
                _baguaTrackingArc = false;
            }

            // 兜底快展：胸前双掌非捏合保持间距 >= 0.40m 持续 0.12s 立即展开八卦盾
            if (bothHandsInFrontOfChest && handSpan >= baguaSteadySpanThreshold && handSpan < summonSwordHandSpan)
            {
                _baguaSteadyTimer += Time.deltaTime;
                if (_baguaSteadyTimer >= baguaSteadyHoldSeconds && Time.time - _lastBaguaTime >= baguaCooldown)
                {
                    _lastBaguaTime = Time.time;
                    _baguaTrackingArc = false;
                    _baguaSteadyTimer = 0f;
                    triggerBus?.TriggerFromGesture(ShotAction.BaguaReflectShield);
                }
            }
            else
            {
                _baguaSteadyTimer = 0f;
            }
        }

        private Vector3 GetPalmFaceNormal(Pose palmPose)
        {
            Vector3 n = -(palmPose.rotation * Vector3.up);
            return invertPalmNormal ? -n : n;
        }

        private void SetPointingUpState(bool active)
        {
            IsRightPointingUp = active;
            if (active) _lastPointUpTime = Time.time;

            if (active && !_wasPointingUp)
            {
                triggerBus?.TriggerFromGesture(ShotAction.PointUpStart);
            }
            else if (!active && _wasPointingUp)
            {
                triggerBus?.TriggerFromGesture(ShotAction.PointUpEnd);
            }
            _wasPointingUp = active;
        }

        private bool IsFingerExtended(HandSample hand, XRHandJointID proximalId, XRHandJointID tipId, Pose palmPose)
        {
            if (!hand.TryPose(proximalId, out Pose prox) ||
                !hand.TryPose(tipId, out Pose tip)) return false;

            Vector3 fingerDir = (tip.position - prox.position).normalized;
            Vector3 handForward = palmPose.rotation * Vector3.forward;
            return Vector3.Dot(fingerDir, handForward) >= fingerExtendedDotThreshold;
        }

        private bool IsFingerCurled(HandSample hand, XRHandJointID proximalId, XRHandJointID tipId, Pose palmPose)
        {
            if (!hand.TryPose(proximalId, out Pose prox) ||
                !hand.TryPose(tipId, out Pose tip)) return false;

            Vector3 fingerDir = (tip.position - prox.position).normalized;
            Vector3 handForward = palmPose.rotation * Vector3.forward;
            return Vector3.Dot(fingerDir, handForward) <= fingerCurledDotThreshold;
        }
    }
}
