using UnityEngine;
using UnityEngine.Splines;
using Unity.Mathematics;
using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.NPC;

namespace TaoistMagicAcademy.Level3
{
    public enum FlightClassStage
    {
        WaitingForSummon,
        WaitingToStepOnSword,
        FlyingChaseSnitch,
        SnitchCaughtComplete
    }

    /// <summary>
    /// v3 关卡 3：室外飞行课 + 夺取金色飞球控制器：
    /// 1. 双手向两边摊平（SummonFlyingSword）召唤本命飞剑悬停脚下剑阵
    /// 2. 安全防摔：向前迈一步踏入发光剑阵即升空（严禁戴头显室内起跳）
    /// 3. 防眩晕 Spline 主航线推进 + 头显蹲起微调高度 + 身体左右倾压弯（亦兼容剑指微调，仅倾剑身不歪相机）
    /// 4. 金色飞球沿航线前方橡皮筋领飞，靠近时在 42cm 大半径磁吸球内捏合即捕获 → 盖下最后一枚 S 级印章
    /// </summary>
    public class FlyingSwordSplineRig : MonoBehaviour
    {
        [Header("核心引用")]
        [SerializeField] private ShotTriggerBus triggerBus;
        [SerializeField] private TaoistHandPoseDetector handDetector;
        [SerializeField] private Transform headCamera;
        [SerializeField] private SmoothSpectatorCamera spectatorCamera;
        [SerializeField] private SGradeReportCard reportCard;

        [Header("v3 召剑与迈步登剑阵（安全防起跳）")]
        [SerializeField] private bool startDirectlyInFlight = false;
        [SerializeField] private GameObject groundSwordFormationCircle;
        [SerializeField] private float stepForwardTakeOffDistance = 0.22f;
        [SerializeField] private float stepOnCircleRadius = 0.65f;
        [SerializeField] private AudioClip sfxSwordSummon;

        [Header("御剑轨道与蹲起/侧倾防晕参数")]
        [SerializeField] private SplineContainer playerFlightSpline;
        [SerializeField] private float totalFlightDuration = 40f;
        [SerializeField] private float maxLateralOffset = 3.8f;
        [SerializeField] private float maxVerticalOffset = 1.6f;
        [SerializeField] private float lateralLeanSensitivity = 9.0f;
        [SerializeField] private float squatVerticalSensitivity = 5.5f;
        [SerializeField] private float offsetSmoothSpeed = 4.5f;
        [Tooltip("仅倾斜脚下飞剑，绝不歪斜玩家头显视野防晕")]
        [SerializeField] private float maxSwordVisualBankAngle = 15f;

        [Header("脚下飞剑视觉与剑气加速")]
        [SerializeField] private Transform flyingSwordVisual;
        [SerializeField] private ParticleSystem swordTrailVfx;
        [SerializeField] private ParticleSystem speedLinesVfx;
        [SerializeField] private float boostSpeedMultiplier = 1.65f;
        [SerializeField] private float boostDuration = 3.2f;
        [SerializeField] private AudioSource flightAudioSource;
        [SerializeField] private AudioClip sfxSwordBoost;

        [Header("v3 金色飞球（橡皮筋领飞 + 42cm 磁吸捏合）")]
        [SerializeField] private Transform goldenSnitchTransform;
        [SerializeField] private float snitchLeadProgress = 0.018f;
        [SerializeField] private float snitchWeaveAmplitudeX = 1.15f;
        [SerializeField] private float snitchWeaveAmplitudeY = 0.45f;
        [SerializeField] private float snitchMagneticGrabRadius = 0.42f;
        [SerializeField] private ParticleSystem snitchCaughtBurstVfx;
        [SerializeField] private AudioClip sfxSnitchCaught;

        [Header("并行竞速的扫帚同学与教授")]
        [SerializeField] private SplineContainer broomRivalSpline;
        [SerializeField] private Transform broomRivalTransform;
        [SerializeField] private NpcDirectorRig broomRivalRig;
        [SerializeField] private NpcDirectorRig flightProfessorRig;
        [SerializeField] private float rivalInitialLeadProgress = 0.04f;
        [SerializeField] private float rivalDuration = 43f;

        public FlightClassStage CurrentStage { get; private set; } = FlightClassStage.WaitingForSummon;

        private float _playerProgress;
        private float _rivalProgress;
        private float _currentLateral;
        private float _currentVertical;
        private float _boostTimer;
        private bool _overtakeTriggered;
        private Vector2 _summonHeadXZ;
        private Vector2 _summonFlatForwardXZ = Vector2.up;

        private void OnEnable()
        {
            if (triggerBus != null) triggerBus.OnActionTriggered += HandleBusAction;
        }

        private void OnDisable()
        {
            if (triggerBus != null) triggerBus.OnActionTriggered -= HandleBusAction;
        }

        private void Start()
        {
            if (headCamera == null && Camera.main != null) headCamera = Camera.main.transform;
            ResetFlight();
        }

        private void Update()
        {
            switch (CurrentStage)
            {
                case FlightClassStage.WaitingForSummon:
                    return;

                case FlightClassStage.WaitingToStepOnSword:
                    CheckStepIntoSwordCircle();
                    return;

                case FlightClassStage.FlyingChaseSnitch:
                    UpdateFlightAlongSpline();
                    UpdateGoldenSnitchAndGrab();
                    return;

                case FlightClassStage.SnitchCaughtComplete:
                    KeepSnitchInPalm();
                    return;
            }
        }

        private void HandleBusAction(ShotAction action, string source)
        {
            switch (action)
            {
                case ShotAction.SummonFlyingSword:
                    if (CurrentStage == FlightClassStage.WaitingForSummon)
                    {
                        SummonSwordToFormation();
                    }
                    break;

                case ShotAction.PalmPush:
                case ShotAction.FlightBoost:
                    if (CurrentStage == FlightClassStage.WaitingToStepOnSword)
                    {
                        BeginTakeOff();
                    }
                    else if (CurrentStage == FlightClassStage.FlyingChaseSnitch)
                    {
                        TriggerSwordBoost();
                    }
                    break;

                case ShotAction.GrabGoldenSnitch:
                    if (CurrentStage == FlightClassStage.FlyingChaseSnitch)
                    {
                        CatchGoldenSnitch();
                    }
                    break;

                case ShotAction.ResetLevel:
                    ResetFlight();
                    break;
            }
        }

        public void SummonSwordToFormation()
        {
            CurrentStage = FlightClassStage.WaitingToStepOnSword;
            if (flyingSwordVisual != null) flyingSwordVisual.gameObject.SetActive(true);

            if (headCamera != null)
            {
                Vector3 flatFwd = Vector3.ProjectOnPlane(headCamera.forward, Vector3.up);
                if (flatFwd.sqrMagnitude < 0.001f) flatFwd = transform.forward;
                flatFwd.Normalize();

                _summonHeadXZ = new Vector2(headCamera.position.x, headCamera.position.z);
                _summonFlatForwardXZ = new Vector2(flatFwd.x, flatFwd.z).normalized;

                if (groundSwordFormationCircle != null)
                {
                    groundSwordFormationCircle.transform.position = new Vector3(
                        headCamera.position.x + flatFwd.x * 0.42f,
                        0.04f,
                        headCamera.position.z + flatFwd.z * 0.42f);
                }
            }

            if (groundSwordFormationCircle != null) groundSwordFormationCircle.SetActive(true);
            if (flightAudioSource != null && sfxSwordSummon != null) flightAudioSource.PlayOneShot(sfxSwordSummon);
        }

        private void CheckStepIntoSwordCircle()
        {
            if (headCamera == null) return;

            Vector2 headXZ = new Vector2(headCamera.position.x, headCamera.position.z);
            Vector2 deltaXZ = headXZ - _summonHeadXZ;
            float forwardDisplacement = Vector2.Dot(deltaXZ, _summonFlatForwardXZ);

            if (forwardDisplacement >= stepForwardTakeOffDistance)
            {
                BeginTakeOff();
                return;
            }

            if (groundSwordFormationCircle != null && deltaXZ.magnitude >= 0.14f)
            {
                Vector2 circleXZ = new Vector2(
                    groundSwordFormationCircle.transform.position.x,
                    groundSwordFormationCircle.transform.position.z);

                if (Vector2.Distance(headXZ, circleXZ) <= stepOnCircleRadius)
                {
                    BeginTakeOff();
                }
            }
        }

        public void BeginTakeOff()
        {
            CurrentStage = FlightClassStage.FlyingChaseSnitch;
            _boostTimer = Mathf.Max(_boostTimer, 0.9f);
            if (groundSwordFormationCircle != null) groundSwordFormationCircle.SetActive(false);
            if (swordTrailVfx != null && !swordTrailVfx.isPlaying) swordTrailVfx.Play();
            if (speedLinesVfx != null && !speedLinesVfx.isPlaying) speedLinesVfx.Play();
            handDetector?.RecalibrateHeadBaseline();
        }

        private void UpdateFlightAlongSpline()
        {
            if (playerFlightSpline == null) return;

            float speedMul = 1f;
            if (_boostTimer > 0f)
            {
                _boostTimer -= Time.deltaTime;
                speedMul = boostSpeedMultiplier;
                if (_boostTimer <= 0f && speedLinesVfx != null) speedLinesVfx.Stop();
            }

            _playerProgress = Mathf.Clamp01(_playerProgress + (Time.deltaTime / Mathf.Max(5f, totalFlightDuration)) * speedMul);
            _rivalProgress = Mathf.Clamp01(_rivalProgress + (Time.deltaTime / Mathf.Max(5f, rivalDuration)));

            // 1. 沿 Spline 推进底座（头显保持水平防晕）
            float3 pos = playerFlightSpline.EvaluatePosition(_playerProgress);
            float3 tangent = math.normalize(playerFlightSpline.EvaluateTangent(_playerProgress));
            Vector3 worldPos = (Vector3)pos;
            Vector3 forward = ((Vector3)tangent).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

            // 2. 身体左右倾斜（兼容剑指）控制压弯横移 + 蹲起起伏微调高度
            float targetLateral = 0f;
            float targetVertical = 0f;

            if (handDetector != null)
            {
                targetLateral = Mathf.Clamp(handDetector.HeadLateralLean * lateralLeanSensitivity, -maxLateralOffset, maxLateralOffset);
                if (handDetector.IsRightSwordFinger)
                {
                    Vector3 localHand = transform.InverseTransformPoint(handDetector.RightPalmPose.position);
                    targetLateral = Mathf.Clamp(targetLateral + localHand.x * 4f, -maxLateralOffset, maxLateralOffset);
                }
                targetVertical = Mathf.Clamp(handDetector.HeadHeightDelta * squatVerticalSensitivity, -maxVerticalOffset, maxVerticalOffset);
            }

            float prevLateral = _currentLateral;
            _currentLateral = Mathf.Lerp(_currentLateral, targetLateral, Time.deltaTime * offsetSmoothSpeed);
            _currentVertical = Mathf.Lerp(_currentVertical, targetVertical, Time.deltaTime * offsetSmoothSpeed);
            float lateralVelocity = (_currentLateral - prevLateral) / Mathf.Max(0.0001f, Time.deltaTime);

            transform.position = worldPos + right * _currentLateral + Vector3.up * _currentVertical;

            Vector3 flatForward = new Vector3(forward.x, 0f, forward.z).normalized;
            if (flatForward.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flatForward, Vector3.up), Time.deltaTime * 4f);
            }

            // 3. 仅倾斜脚下玄铁古剑
            if (flyingSwordVisual != null)
            {
                float bankAngle = Mathf.Clamp(-lateralVelocity * 6f, -maxSwordVisualBankAngle, maxSwordVisualBankAngle);
                flyingSwordVisual.localRotation = Quaternion.Slerp(
                    flyingSwordVisual.localRotation,
                    Quaternion.Euler(0f, 0f, bankAngle),
                    Time.deltaTime * 8f);
            }

            // 4. 扫帚同学沿相邻 Spline 并行飞行
            if (broomRivalSpline != null && broomRivalTransform != null)
            {
                float3 rPos = broomRivalSpline.EvaluatePosition(_rivalProgress);
                float3 rTan = math.normalize(broomRivalSpline.EvaluateTangent(_rivalProgress));
                broomRivalTransform.position = (Vector3)rPos;
                if (((Vector3)rTan).sqrMagnitude > 0.001f)
                {
                    broomRivalTransform.rotation = Quaternion.LookRotation((Vector3)rTan, Vector3.up);
                }

                if (!_overtakeTriggered && _playerProgress > _rivalProgress + 0.005f)
                {
                    _overtakeTriggered = true;
                    broomRivalRig?.PerformAction("Taunt");
                }
            }
        }

        private void UpdateGoldenSnitchAndGrab()
        {
            if (goldenSnitchTransform == null || playerFlightSpline == null) return;

            // 橡皮筋领飞：随着航程推进到 65% 后逐渐拉近至触手可及距离，确保 100% 追得上
            float dynamicLead = Mathf.Lerp(snitchLeadProgress, 0.0045f, Mathf.InverseLerp(0.45f, 0.85f, _playerProgress));
            float snitchT = Mathf.Clamp01(_playerProgress + dynamicLead);
            float3 sPos = playerFlightSpline.EvaluatePosition(snitchT);
            float3 sTan = math.normalize(playerFlightSpline.EvaluateTangent(snitchT));
            Vector3 sForward = ((Vector3)sTan).normalized;
            Vector3 sRight = Vector3.Cross(Vector3.up, sForward).normalized;

            float weaveScale = Mathf.Lerp(1f, 0.25f, Mathf.InverseLerp(0.55f, 0.88f, _playerProgress));
            float offsetX = Mathf.Sin(Time.time * 2.4f) * snitchWeaveAmplitudeX * weaveScale;
            float offsetY = 1.15f + Mathf.Cos(Time.time * 3.1f) * snitchWeaveAmplitudeY * weaveScale;

            goldenSnitchTransform.position = (Vector3)sPos + sRight * offsetX + Vector3.up * offsetY;
            goldenSnitchTransform.Rotate(Vector3.up * (220f * Time.deltaTime));

            // 42cm 宽容磁吸半径捏合抓取
            if (handDetector != null)
            {
                bool rightGrab = handDetector.IsRightPinching &&
                                 Vector3.Distance(handDetector.RightIndexTipPose.position, goldenSnitchTransform.position) <= snitchMagneticGrabRadius;
                bool leftGrab = handDetector.IsLeftPinching &&
                                Vector3.Distance(handDetector.LeftIndexTipPose.position, goldenSnitchTransform.position) <= snitchMagneticGrabRadius;

                if (rightGrab || leftGrab)
                {
                    CatchGoldenSnitch();
                }
            }
        }

        public void CatchGoldenSnitch()
        {
            if (CurrentStage == FlightClassStage.SnitchCaughtComplete) return;
            CurrentStage = FlightClassStage.SnitchCaughtComplete;

            if (speedLinesVfx != null) speedLinesVfx.Stop();
            if (snitchCaughtBurstVfx != null && goldenSnitchTransform != null)
            {
                snitchCaughtBurstVfx.transform.position = goldenSnitchTransform.position;
                snitchCaughtBurstVfx.Play();
            }
            if (flightAudioSource != null && sfxSnitchCaught != null) flightAudioSource.PlayOneShot(sfxSnitchCaught);
            spectatorCamera?.TriggerShake(0.25f, 0.04f);

            flightProfessorRig?.PerformAction("ApproveAndStamp");
            reportCard?.AwardStamp(2); // 飞行课第 3 枚 S 级印章（集齐后自动触发下课铃与成绩单飞走）
        }

        private void KeepSnitchInPalm()
        {
            if (goldenSnitchTransform == null || handDetector == null) return;
            Vector3 palmPos = handDetector.IsRightHandTracked
                ? handDetector.RightPalmPose.position
                : (headCamera != null ? headCamera.position + headCamera.forward * 0.45f : goldenSnitchTransform.position);

            goldenSnitchTransform.position = Vector3.Lerp(goldenSnitchTransform.position, palmPos, Time.deltaTime * 18f);
        }

        public void TriggerSwordBoost()
        {
            _boostTimer = boostDuration;
            if (speedLinesVfx != null && !speedLinesVfx.isPlaying) speedLinesVfx.Play();
            if (swordTrailVfx != null && !swordTrailVfx.isPlaying) swordTrailVfx.Play();
            if (flightAudioSource != null && sfxSwordBoost != null) flightAudioSource.PlayOneShot(sfxSwordBoost);
            if (spectatorCamera != null) spectatorCamera.TriggerShake(0.30f, 0.035f);
        }

        public void ResetFlight()
        {
            _playerProgress = 0f;
            _rivalProgress = rivalInitialLeadProgress;
            _currentLateral = 0f;
            _currentVertical = 0f;
            _boostTimer = 0f;
            _overtakeTriggered = false;

            if (speedLinesVfx != null) speedLinesVfx.Stop();
            if (groundSwordFormationCircle != null) groundSwordFormationCircle.SetActive(false);

            if (startDirectlyInFlight)
            {
                if (flyingSwordVisual != null) flyingSwordVisual.gameObject.SetActive(true);
                BeginTakeOff();
            }
            else
            {
                CurrentStage = FlightClassStage.WaitingForSummon;
                if (flyingSwordVisual != null) flyingSwordVisual.gameObject.SetActive(false);
            }
        }
    }
}
