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
        public bool IsRightPointingUp { get; private set; }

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

        private XRHandSubsystem _handSubsystem;
        private Vector3 _prevRightPalmPos;
        private float _prevForwardSpeed;
        private bool _hasPrevRightPalm;
        private float _lastPalmPushTime = -10f;
        private float _lastPointUpTime = -10f;
        private float _lastCharmsGestureTime = -10f;
        private float _lastBaguaTime = -10f;
        private float _lastSummonSwordTime = -10f;
        private float _lastSquatTime = -10f;

        private bool _wasPointingUp;
        private bool _downwardOnsetDetected;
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
            _isQuittingOrDisabled = true;
            _handSubsystem = null;
        }

        private void OnApplicationQuit()
        {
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
            if (_isQuittingOrDisabled || IsReplayOverride) return;

            UpdateHeadPostureMetrics();

            if (_handSubsystem == null || !_handSubsystem.running)
            {
                TryBindHandSubsystem();
                if (_handSubsystem == null || !_handSubsystem.running) return;
            }

            try
            {
                _handSubsystem.TryUpdateHands(XRHandSubsystem.UpdateType.Dynamic);
                ProcessLeftHand(_handSubsystem.leftHand);
                ProcessRightHand(_handSubsystem.rightHand);
                ProcessTwoHandGestures();
            }
            catch (ObjectDisposedException)
            {
                _handSubsystem = null;
                ResetTrackingFlags();
            }
            catch (ArgumentNullException)
            {
                _handSubsystem = null;
                ResetTrackingFlags();
            }
        }

        private void ResetTrackingFlags()
        {
            IsLeftHandTracked = false;
            IsLeftPinching = false;
            IsRightHandTracked = false;
            IsRightPinching = false;
            IsRightSwordFinger = false;
            _hasPrevRightPalm = false;
            _hasSmoothedRightPoint = false;
            _baguaTrackingArc = false;
            _baguaSteadyTimer = 0f;
        }

        public void ApplyReplayHandState(
            bool rightTracked, Pose rightPalm, Pose rightIndexTip, bool rightSwordFinger,
            bool leftTracked, Pose leftPalm, Pose leftIndexTip)
        {
            IsRightHandTracked = rightTracked;
            RightPalmPose = rightPalm;
            RightIndexTipPose = rightIndexTip;
            IsRightSwordFinger = rightSwordFinger;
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

        private void ProcessLeftHand(XRHand hand)
        {
            IsLeftHandTracked = hand.isTracked;
            if (!IsLeftHandTracked)
            {
                IsLeftPinching = false;
                return;
            }

            if (TryGetWorldPose(hand, XRHandJointID.Palm, out Pose palm)) LeftPalmPose = palm;
            if (TryGetWorldPose(hand, XRHandJointID.IndexTip, out Pose indexTip)) LeftIndexTipPose = indexTip;

            IsLeftPinching = TryGetWorldPose(hand, XRHandJointID.ThumbTip, out Pose thumbTip) &&
                             Vector3.Distance(thumbTip.position, LeftIndexTipPose.position) < pinchDistanceThreshold;
        }

        private void ProcessRightHand(XRHand hand)
        {
            bool trackedNow = hand.isTracked;

            // 追踪丢失宽限：刚举完剑指并出现向下起势后丢帧，自动补判下劈引雷
            if (!trackedNow)
            {
                if (IsRightHandTracked && _downwardOnsetDetected &&
                    Time.time - _lastPointUpTime <= trackingLossGraceSeconds)
                {
                    triggerBus?.TriggerFromGesture(ShotAction.ThunderSlash);
                    _downwardOnsetDetected = false;
                }

                IsRightHandTracked = false;
                IsRightPinching = false;
                IsRightSwordFinger = false;
                SetPointingUpState(false);
                _hasPrevRightPalm = false;
                _hasSmoothedRightPoint = false;
                return;
            }

            IsRightHandTracked = true;

            if (!TryGetWorldPose(hand, XRHandJointID.Palm, out Pose palmPose)) return;
            RightPalmPose = palmPose;

            if (TryGetWorldPose(hand, XRHandJointID.IndexTip, out Pose indexTip)) RightIndexTipPose = indexTip;

            // 指数平滑右手食指尖位置与指敌方向（消除裸手高频微抖）
            Vector3 rawPointDir = palmPose.rotation * Vector3.forward;
            if (TryGetWorldPose(hand, XRHandJointID.IndexProximal, out Pose indexProx))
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

            // 1. 捏合
            IsRightPinching = TryGetWorldPose(hand, XRHandJointID.ThumbTip, out Pose thumbTip) &&
                              Vector3.Distance(thumbTip.position, RightIndexTipPose.position) < pinchDistanceThreshold;

            // 2. 剑指/指敌（宽容判定：食指伸直 + 无名指与小指弯曲，中指微弯不误判失败 + 0.18s 释放防抖滞回）
            bool indexExt = IsFingerExtended(hand, XRHandJointID.IndexProximal, XRHandJointID.IndexTip, palmPose);
            bool ringCurl = IsFingerCurled(hand, XRHandJointID.RingProximal, XRHandJointID.RingTip, palmPose);
            bool littleCurl = IsFingerCurled(hand, XRHandJointID.LittleProximal, XRHandJointID.LittleTip, palmPose);
            bool rawSwordFinger = indexExt && ringCurl && littleCurl;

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

            // 4. 速度与加速度检测
            if (_hasPrevRightPalm && Time.deltaTime > 0.0001f && headCamera != null)
            {
                Vector3 velocity = (palmPose.position - _prevRightPalmPos) / Time.deltaTime;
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
                if (Time.time - _lastPointUpTime <= trackingLossGraceSeconds)
                {
                    if (downwardSpeed > 0.45f) _downwardOnsetDetected = true;
                    if (downwardSpeed >= slashDownOnsetSpeed)
                    {
                        _downwardOnsetDetected = false;
                        _lastPointUpTime = -10f;
                        triggerBus?.TriggerFromGesture(ShotAction.ThunderSlash);
                    }
                }
                else
                {
                    _downwardOnsetDetected = false;
                }

                _prevForwardSpeed = forwardSpeed;
            }

            _prevRightPalmPos = palmPose.position;
            _hasPrevRightPalm = true;
        }

        private void ProcessTwoHandGestures()
        {
            if (!IsLeftHandTracked || !IsRightHandTracked || headCamera == null)
            {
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

            if (handsAtChestBand && handSpan >= summonSwordHandSpan &&
                !IsLeftPinching && !IsRightPinching &&
                Time.time - _lastSummonSwordTime >= summonSwordCooldown)
            {
                _lastSummonSwordTime = Time.time;
                triggerBus?.TriggerFromGesture(ShotAction.SummonFlyingSword);
            }

            // 2. 防御课第 1 轮：双掌胸前掌心向外画弧或轻展双掌展开八卦反弹盾（超宽容手感）
            bool bothPalmsOutward =
                Vector3.Dot(leftNormal, forwardFlat) >= baguaPalmOutwardDot &&
                Vector3.Dot(rightNormal, forwardFlat) >= baguaPalmOutwardDot &&
                !IsLeftPinching && !IsRightPinching;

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

        private bool IsFingerExtended(XRHand hand, XRHandJointID proximalId, XRHandJointID tipId, Pose palmPose)
        {
            if (!TryGetWorldPose(hand, proximalId, out Pose prox) ||
                !TryGetWorldPose(hand, tipId, out Pose tip)) return false;

            Vector3 fingerDir = (tip.position - prox.position).normalized;
            Vector3 handForward = palmPose.rotation * Vector3.forward;
            return Vector3.Dot(fingerDir, handForward) >= fingerExtendedDotThreshold;
        }

        private bool IsFingerCurled(XRHand hand, XRHandJointID proximalId, XRHandJointID tipId, Pose palmPose)
        {
            if (!TryGetWorldPose(hand, proximalId, out Pose prox) ||
                !TryGetWorldPose(hand, tipId, out Pose tip)) return false;

            Vector3 fingerDir = (tip.position - prox.position).normalized;
            Vector3 handForward = palmPose.rotation * Vector3.forward;
            return Vector3.Dot(fingerDir, handForward) <= fingerCurledDotThreshold;
        }

        private bool TryGetWorldPose(XRHand hand, XRHandJointID id, out Pose worldPose)
        {
            if (_isQuittingOrDisabled || !hand.isTracked)
            {
                worldPose = Pose.identity;
                return false;
            }

            try
            {
                var joint = hand.GetJoint(id);
                if (joint.trackingState == XRHandJointTrackingState.None || !joint.TryGetPose(out Pose localPose))
                {
                    worldPose = Pose.identity;
                    return false;
                }

                if (xrOriginTransform != null)
                {
                    worldPose = localPose.GetTransformedBy(new Pose(xrOriginTransform.position, xrOriginTransform.rotation));
                }
                else
                {
                    worldPose = localPose;
                }
                return true;
            }
            catch (ObjectDisposedException)
            {
                _handSubsystem = null;
                worldPose = Pose.identity;
                return false;
            }
        }
    }
}
