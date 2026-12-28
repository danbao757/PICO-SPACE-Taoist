using System.Collections;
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
        SummoningSword,
        WaitingToStepOnSword,
        SteppingOnSword,
        FlyingChaseSnitch,
        SnitchCaughtComplete,
        ReturningSnitch,
        SnitchReturned
    }

    /// <summary>
    /// v3 关卡 3：室外飞行课 + 夺取金色飞球控制器：
    /// 1. 任一只手捏合召唤本命飞剑，双掌展开仍可召剑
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
        private float _boostLift, _boostSoundAt = -1f;
        private bool _overtakeTriggered;
        private Vector2 _summonHeadXZ;
        private float _summonHeadY = 1.58f;
        private Vector2 _summonFlatForwardXZ = Vector2.up;
        private bool _storyMode;
        private bool _inFlightFilm;
        private Vector3? _filmedPrizeOffset;
        private readonly WingedChase _chase = new WingedChase();
        public bool DynamicChase { get; private set; }
        public int DodgeCount => _chase.Misses;
        public Vector3 PrizePosition => goldenSnitchTransform ? goldenSnitchTransform.position : default;
        internal float Flurry => _chase.Flurry;
        internal TaoistHandPoseDetector Hands => handDetector;
        private bool _caughtLeft;
        private bool _holdingBall;
        private bool _placeBall;
        private bool _steppedPhysically;
        private Vector3 _ballScale;
        private float _summonedAt;
        private float _approachStartedAt;
        private Pose _groundPose;
        private bool _summonRequested, _releaseSummonGrip;
        private LineRenderer _stepRipple;
        private Texture2D _flightParticleMask;
        private AudioClip _sfxStepLock;
        private Pose _swordStart;
        private Vector3 _swordScale;
        private bool _matchSwordTake;
        private bool _summonRipplePlayed;
        private float _summonRippleAt;
        private Transform _wingL, _wingR;
        private bool _hasHingedWings;
        private float _wingSpread = 1f;
        private GameObject _mountedOrb;
#if UNITY_EDITOR
        private bool _desktopPreviewActive;
        private Quaternion _desktopBaseRot;
        private float _desktopPitch;
        private float _desktopPitchTarget;
        private float _desktopRoll;
        private float _desktopRollTarget;
#endif
        internal const float SummonDuration = .94f;
        internal const float SummonPauseDuration = 1.25f;
        internal const float StepOnDuration = .96f;
        internal Transform SwordVisual => flyingSwordVisual;
        internal Transform PrizeVisual => goldenSnitchTransform;
        internal bool HasHingedWings => _hasHingedWings;
        internal bool AwaitingInput { get; set; }
        internal float Lean => handDetector ? handDetector.HeadLateralLean : 0;
        internal bool Boosting => _boostTimer > 0;
        internal bool InSkyway { get; set; }
        Quaternion _flightBank = Quaternion.identity;
        internal double CaughtAt { get; private set; }
        internal bool WithinReach => _inFlightFilm ? AwaitingInput : _playerProgress >= 0.88f;

        private void Awake()
        {
            if (!swordTrailVfx && !speedLinesVfx) return;
            // Keep the mask local to the particle renderers. The sword outline and
            // the step ripple use the same material but need uninterrupted lines.
            const int side = 32;
            _flightParticleMask = new Texture2D(side, side, TextureFormat.RGBA32, false, true)
            {
                name = "Flight spark falloff", wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[side * side];
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = (i % side + .5f) / (side * .5f) - 1f;
                float y = (i / side + .5f) / (side * .5f) - 1f;
                float a = Mathf.Clamp01(1f - x * x - y * y);
                pixels[i] = new Color32(255, 255, 255, (byte)(255f * a * a));
            }
            _flightParticleMask.SetPixels32(pixels);
            _flightParticleMask.Apply(false, true);
            ConfigureFlightParticles(swordTrailVfx, false);
            ConfigureFlightParticles(speedLinesVfx, true);
        }

        private void ConfigureFlightParticles(ParticleSystem system, bool speedLines)
        {
            if (!system || !system.TryGetComponent<ParticleSystemRenderer>(out var renderer)) return;
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetTexture("_BaseMap", _flightParticleMask);
            renderer.SetPropertyBlock(block);
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = speedLines ? 8f : 2f;
            renderer.velocityScale = 0f;
            renderer.maxParticleSize = .008f;

            // The filmed chase holds the XR origin still. Spherical emissions
            // used to cross the near plane and expand to half an eye's image.
            // Emit behind the blade, and stream boost sparks around the periphery.
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.rotation = speedLines ? Vector3.zero : new Vector3(0f, 180f, 0f);
            shape.angle = speedLines ? 2f : 8f;
            shape.radius = speedLines ? 2.4f : .04f;
            shape.radiusThickness = speedLines ? .1f : 1f;
            var main = system.main;
            main.maxParticles = speedLines ? 64 : 48;
            main.startSize = speedLines ? .014f : .034f;
            main.startLifetime = speedLines ? .22f : .34f;
            if (speedLines) main.simulationSpace = ParticleSystemSimulationSpace.Local;
        }

        private void ClearFlightParticles()
        {
            if (swordTrailVfx) swordTrailVfx.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (speedLinesVfx) speedLinesVfx.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        internal void BeginStory(bool matchSwordTake)
        {
            _storyMode = true;
            _matchSwordTake = matchSwordTake;
            _groundPose = new Pose(transform.position, transform.rotation);
            // The builder parents these effects under the outdoor level. They must
            // also render when the course itself is hidden behind a VR180 take.
            if (groundSwordFormationCircle != null) groundSwordFormationCircle.transform.SetParent(null, true);
            if (snitchCaughtBurstVfx != null) snitchCaughtBurstVfx.transform.SetParent(null, true);
            if (goldenSnitchTransform != null)
            {
                _ballScale = goldenSnitchTransform.localScale;
                // The original point light was tuned for an outdoor chase. At
                // hand distance it washes out the case and both wings.
                var glow = goldenSnitchTransform.GetComponentInChildren<Light>(true);
                if (glow != null)
                {
                    glow.intensity = .008f;
                    glow.range = .32f;
                    glow.shadows = LightShadows.None;
                }
                HideBall();
            }
            CreateStepRipple();
        }

        private void CreateStepRipple()
        {
            if (_stepRipple != null || swordTrailVfx == null) return;
            var renderer = swordTrailVfx.GetComponent<ParticleSystemRenderer>();
            if (renderer == null || renderer.sharedMaterial == null) return;
            _stepRipple = new GameObject("Sword step ripple").AddComponent<LineRenderer>();
            _stepRipple.sharedMaterial = renderer.sharedMaterial;
            _stepRipple.useWorldSpace = true;
            _stepRipple.loop = true;
            _stepRipple.positionCount = 48;
            _stepRipple.widthMultiplier = .016f;
            _stepRipple.enabled = false;
        }

        private void UpdateRingVisual(Vector3 center, float progress, float maxRadius, float peakAlpha)
        {
            if (_stepRipple == null) return;
            if (progress <= 0f || progress >= 1f)
            {
                _stepRipple.enabled = false;
                return;
            }
            _stepRipple.enabled = true;
            float eased = 1f - Mathf.Pow(1f - progress, 2.4f);
            float radius = Mathf.Lerp(.14f, maxRadius, eased);
            float fadeIn = Mathf.SmoothStep(0f, 1f, progress / .14f);
            float fadeOut = 1f - Mathf.SmoothStep(.20f, 1f, progress);
            float alpha = peakAlpha * fadeIn * fadeOut;
            _stepRipple.widthMultiplier = Mathf.Lerp(.024f, .004f, eased);
            var c = new Color(.56f, .96f, 1f, Mathf.Clamp01(alpha));
            _stepRipple.startColor = _stepRipple.endColor = c;
            int count = _stepRipple.positionCount;
            for (int i = 0; i < count; i++)
            {
                float a = (i / (float)count) * Mathf.PI * 2f;
                _stepRipple.SetPosition(i, center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
        }

        internal bool MountHingedOrb(GameObject prefab)
        {
            if (prefab == null || goldenSnitchTransform == null || _mountedOrb != null) return _hasHingedWings;
            Transform host = goldenSnitchTransform.Find("GoldenOrb_AIModel");
            if (host == null) host = goldenSnitchTransform;
            foreach (Transform child in host) child.gameObject.SetActive(false);
            _mountedOrb = Instantiate(prefab, host, false);
            _mountedOrb.name = "SkyPrize";
            _mountedOrb.transform.localPosition = Vector3.zero;
            _mountedOrb.transform.localRotation = Quaternion.identity;
            _mountedOrb.transform.localScale = Vector3.one;
            foreach (Transform node in _mountedOrb.GetComponentsInChildren<Transform>(true))
            {
                if (node.name == "Wing_L") _wingL = node;
                else if (node.name == "Wing_R") _wingR = node;
            }
            _hasHingedWings = _wingL != null && _wingR != null;
            _ballScale = goldenSnitchTransform.localScale;
            ApplyWingPose(1f, false);
            return _hasHingedWings;
        }

        private void ApplyWingPose(float spread, bool flutter, bool tuck = false)
        {
            _wingSpread = Mathf.Clamp01(spread);
            if (!_hasHingedWings) return;
            float flap = flutter ? Mathf.Sin(Time.time * 46f) * 18f * _wingSpread : 0f;
            // Roll the raised tips down as the hinges sweep behind the sphere.
            float fold = tuck ? Mathf.SmoothStep(1f, 0f, _wingSpread / .4f) : 0f;
            float angle = Mathf.Lerp(90f, flap, _wingSpread) + 14f * fold;
            float beat = 27f*fold - .44f*flap;
            SetWingAngles(angle, beat);
        }

        private void SetWingAngles(float angle, float beat)
        {
            _wingL.localRotation = Quaternion.Euler(0f, angle, beat);
            _wingR.localRotation = Quaternion.Euler(0f, -angle, -beat);
        }

        internal void RevealPrize(Vector3 center, float spread)
        {
            if (goldenSnitchTransform == null) return;
            if (!goldenSnitchTransform.gameObject.activeSelf) goldenSnitchTransform.gameObject.SetActive(true);
            goldenSnitchTransform.position = center;
            if (_hasHingedWings)
            {
                goldenSnitchTransform.localScale = _ballScale;
                ApplyWingPose(spread, spread > 0.35f);
            }
            else
            {
                goldenSnitchTransform.localScale = Vector3.Lerp(FoldedScale, _ballScale, spread);
            }
            goldenSnitchTransform.localRotation = Quaternion.Euler(0, spread * Mathf.Sin(Time.time * 3.1f) * 9f,
                spread * Mathf.Sin(Time.time * 4.5f) * 5f);
        }

        private Vector3 FoldedScale => _ballScale * .55f;

        internal void BeginChase(bool filmFinish, bool alreadyAirborne, Vector3? filmedPrizeOffset,
            bool livePrize = false, bool boosted = false)
        {
            DynamicChase = livePrize && filmedPrizeOffset.HasValue;
            if (DynamicChase) _chase.Start(headCamera.position, filmedPrizeOffset.Value, boosted);
            _filmedPrizeOffset = DynamicChase ? null : filmedPrizeOffset;
            _inFlightFilm = filmedPrizeOffset.HasValue || filmFinish || playerFlightSpline == null;
            _approachStartedAt = Time.time;
            if (!_inFlightFilm)
            {
                // Already above the courtyard after the aerial establishing shot.
                _playerProgress = alreadyAirborne ? 0.16f : 0f;
                _rivalProgress = _playerProgress + rivalInitialLeadProgress;
                UpdateFlightAlongSpline();
            }
            AwaitingInput = true;
            if (goldenSnitchTransform != null) goldenSnitchTransform.gameObject.SetActive(!_filmedPrizeOffset.HasValue);
            // The elapsed frame belongs to the film. Draw the matching pose at t = 0.
            UpdateGoldenSnitchAndGrab(0f);
        }

        internal void Land()
        {
            AwaitingInput = false;
            DynamicChase = false;
            ClearDesktopPreviewPose();
            ClearFlightParticles();
            if (_stepRipple != null) _stepRipple.enabled = false;
            if (flyingSwordVisual != null) flyingSwordVisual.gameObject.SetActive(false);
            if (snitchCaughtBurstVfx != null) snitchCaughtBurstVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            transform.SetPositionAndRotation(_groundPose.position, _groundPose.rotation);
            // The ball is a scene root and would otherwise stay at the end of the
            // course while the XR origin travels back to the starting line.
            if (goldenSnitchTransform != null && headCamera != null)
            {
                goldenSnitchTransform.position = ReturnHover;
                goldenSnitchTransform.localScale = _hasHingedWings ? _ballScale : FoldedScale;
                goldenSnitchTransform.localRotation = Quaternion.identity;
                ApplyWingPose(.54f, false);
                goldenSnitchTransform.gameObject.SetActive(true);
            }
            _filmedPrizeOffset = null;
            handDetector?.RecalibrateHeadBaseline();
        }

        private Vector3 ReturnHover => headCamera.position +
            new Vector3(-.045f, -.067f + .005f * Mathf.Sin(Time.time * 3f), .455f);

        // All distances are metres relative to the centre of the seated ball.
        // The folded prize extends 21.35 mm down and 41 mm behind its hinges.
        private const float RimClearance = .043f;

        private void GuideReturn(Vector3 seat)
        {
            if (!goldenSnitchTransform || !handDetector || !headCamera) return;
            if (!_holdingBall)
                _caughtLeft = handDetector.IsLeftPinching && !handDetector.IsRightPinching;
            bool tracked = _caughtLeft ? handDetector.IsLeftHandTracked : handDetector.IsRightHandTracked;
            bool pinch = tracked && (_caughtLeft ? handDetector.IsLeftPinching : handDetector.IsRightPinching);
            Vector3 tip = _caughtLeft ? handDetector.LeftPinchPoint : handDetector.RightPinchPoint;
            Vector3 offset = tip - seat;
            if (!_holdingBall && pinch && (tip-goldenSnitchTransform.position).sqrMagnitude > .18f*.18f)
                pinch = false;
            // Test the actual fingertip before constraining the visual. Tracking loss,
            // the underside of the tray and the far side of the lid are not releases.
            if (_holdingBall && tracked && !pinch && Mathf.Abs(offset.x) <= .095f &&
                offset.z >= -.145f && offset.z <= .03f && offset.y >= 0f && offset.y <= .19f)
            {
                _placeBall = true;
                return;
            }
            if (_holdingBall != pinch)
                StoryPlayback.Active?.Hint(pinch ? "移到木盒松手" : "重新捏住金球");
            _holdingBall = pinch;
            Vector3 target = pinch ? tip - Vector3.up*.018f : ReturnHover;
            target.y = Mathf.Max(target.y, seat.y + RimClearance);
            target.z = Mathf.Clamp(target.z, headCamera.position.z + .24f, seat.z + .008f);
            float follow = pinch ? 1 : 1f - Mathf.Exp(-Time.deltaTime * 12f);
            goldenSnitchTransform.position = Vector3.Lerp(goldenSnitchTransform.position, target, follow);
            if (pinch) HandMagic.Link(target, seat, .48f);
            float spread = pinch ? Mathf.Lerp(.32f, .46f, Mathf.InverseLerp(.06f, .19f, (target - seat).magnitude)) : .54f;
            float struggle = Mathf.Clamp01(1 - (float)(Time.realtimeSinceStartupAsDouble-CaughtAt) / .62f);
            ApplyWingPose(Mathf.MoveTowards(_wingSpread, spread + .24f * struggle, 3.4f * Time.deltaTime),
                struggle > .08f || !pinch);
        }

        internal IEnumerator ReturnBall(Transform box, bool filmedCase)
        {
            // The procedural tray has a recessed floor 28 mm below its pivot.
            float seatHeight = filmedCase || !_hasHingedWings ? 0f : .02135f - .028f * box.lossyScale.y;
            _holdingBall = handDetector && (_caughtLeft ? handDetector.IsLeftPinching : handDetector.IsRightPinching);
            if (!_holdingBall && handDetector && (handDetector.IsLeftHandTracked || handDetector.IsRightHandTracked))
                StoryPlayback.Active?.Hint("重新捏住金球");
            _placeBall = false;
            CurrentStage = FlightClassStage.ReturningSnitch;
            AwaitingInput = true;
            while (!_placeBall)
            {
                GuideReturn(box.position + Vector3.up * seatHeight);
                if (!_placeBall) yield return null;
            }
            AwaitingInput = false;
            _holdingBall = false;
            if (goldenSnitchTransform)
            {
                Vector3 seat = Vector3.up * (seatHeight / box.lossyScale.y);
                Vector3 from = goldenSnitchTransform.localPosition;
                Vector3 above = seat + Vector3.up * (RimClearance / box.lossyScale.y);
                float wings = _wingSpread;
                float duration = Mathf.Clamp(Vector3.Distance(from, above) * box.lossyScale.y / .55f, .17f, .46f);
                for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
                {
                    float align = Mathf.SmoothStep(0f, 1f, t);
                    goldenSnitchTransform.localPosition = Vector3.Lerp(from, above, align);
                    ApplyWingPose(wings * (1f - align), false, filmedCase);
                    yield return null;
                }
                ApplyWingPose(0f, false, filmedCase);
                for (float t = 0f; t < 1f; t += Time.deltaTime / .19f)
                {
                    goldenSnitchTransform.localPosition = Vector3.Lerp(above, seat, t * t * (2f - t));
                    yield return null;
                }
                goldenSnitchTransform.localPosition = seat;
            }
            CurrentStage = FlightClassStage.SnitchReturned;
        }

        internal void HideBall()
        {
            if (goldenSnitchTransform != null) goldenSnitchTransform.gameObject.SetActive(false);
        }

        internal void AwardFlightStamp()
        {
            if (flightProfessorRig != null && flightProfessorRig.isActiveAndEnabled)
                flightProfessorRig.PerformAction("ApproveAndStamp");
            reportCard?.AwardStamp(2);
        }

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
            flightAudioSource = StoryAudio.EnsureSfxSource(this, flightAudioSource);
            if (sfxSwordSummon == null) sfxSwordSummon = StoryAudio.LoadSfx("Sfx_SwordSummon");
            if (sfxSwordBoost == null) sfxSwordBoost = StoryAudio.LoadSfx("Sfx_SwordBoost");
            if (sfxSnitchCaught == null) sfxSnitchCaught = StoryAudio.LoadSfx("Sfx_SnitchCaught");
            _sfxStepLock = StoryAudio.LoadSfx("Sfx_ItemSnapHome");
            ResetFlight();
        }

        private void OnDestroy()
        {
            ClearDesktopPreviewPose();
            if (_flightParticleMask) Destroy(_flightParticleMask);
            if (_stepRipple != null) Destroy(_stepRipple.gameObject);
        }

        internal void SetDesktopPreviewTilt(float pitchDegrees, float rollDegrees = 0f)
        {
#if UNITY_EDITOR
            if (headCamera == null || UnityEngine.XR.XRSettings.isDeviceActive) return;
            if (!_desktopPreviewActive)
            {
                _desktopBaseRot = headCamera.localRotation;
                _desktopPreviewActive = true;
            }
            _desktopPitchTarget = pitchDegrees;
            _desktopRollTarget = rollDegrees;
#endif
        }

        internal void ClearDesktopPreviewPose()
        {
#if UNITY_EDITOR
            if (_desktopPreviewActive && headCamera != null && !UnityEngine.XR.XRSettings.isDeviceActive)
                headCamera.localRotation = _desktopBaseRot;
            _desktopPreviewActive = false;
            _desktopPitch = _desktopPitchTarget = 0f;
            _desktopRoll = _desktopRollTarget = 0f;
#endif
        }

        private void UpdateDesktopPreviewTilt(float speed = 5.5f)
        {
#if UNITY_EDITOR
            if (!_desktopPreviewActive || headCamera == null || UnityEngine.XR.XRSettings.isDeviceActive) return;
            float k = 1f - Mathf.Exp(-Time.deltaTime * speed);
            _desktopPitch = Mathf.Lerp(_desktopPitch, _desktopPitchTarget, k);
            _desktopRoll = Mathf.Lerp(_desktopRoll, _desktopRollTarget, k);
            headCamera.localRotation = _desktopBaseRot * Quaternion.Euler(_desktopPitch, 0f, _desktopRoll);
#endif
        }

        private void Update()
        {
            if (CurrentStage != FlightClassStage.SteppingOnSword) UpdateDesktopPreviewTilt();
            switch (CurrentStage)
            {
                case FlightClassStage.WaitingForSummon:
                    return;

                case FlightClassStage.SummoningSword:
                    if (_storyMode && flyingSwordVisual != null && flyingSwordVisual.gameObject.activeSelf)
                    {
                        AnimateSummon();
                    }
                    return;

                case FlightClassStage.WaitingToStepOnSword:
                    // Right-hand push uses palm velocity. A tracking gap can clear the
                    // detector's pinch flag even when the two tips are still together.
                    if (_releaseSummonGrip && handDetector &&
                        handDetector.Right.TryPose(UnityEngine.XR.Hands.XRHandJointID.ThumbTip, out var thumb) &&
                        Vector3.Distance(thumb.position, handDetector.RightIndexTipPose.position) > handDetector.spellThresholds.pinch.z)
                    {
                        _releaseSummonGrip = false;
                        handDetector.ResetSummonInput();
                    }
                    if (_storyMode && flyingSwordVisual != null && flyingSwordVisual.gameObject.activeSelf)
                    {
                        AnimateSummon();
                    }
                    if (!_storyMode || AwaitingInput) CheckStepIntoSwordCircle();
                    return;

                case FlightClassStage.SteppingOnSword:
                    return;

                case FlightClassStage.FlyingChaseSnitch:
                    if (_inFlightFilm) UpdateSwordInFilm();
                    else UpdateFlightAlongSpline();
                    if (!_storyMode || AwaitingInput) UpdateGoldenSnitchAndGrab(Time.unscaledDeltaTime);
                    return;

                case FlightClassStage.SnitchCaughtComplete:
                    if (!_storyMode || AwaitingInput) KeepSnitchInPalm();
                    return;
            }
        }

        private void HandleBusAction(ShotAction action, string source)
        {
            // Disallow premature takeoff or a catch while the orb is still in the film.
            if (_storyMode && !AwaitingInput &&
                !(CurrentStage == FlightClassStage.FlyingChaseSnitch &&
                  (action == ShotAction.PalmPush || action == ShotAction.FlightBoost))) return;
            switch (action)
            {
                case ShotAction.SummonFlyingSword:
                    if (CurrentStage == FlightClassStage.WaitingForSummon)
                    {
                        // The optional two-palm action must obey the same pause and
                        // headset-presence gate as a pinch. Consume it on the next tick.
                        if (_storyMode) _summonRequested = true;
                        else SummonSwordToFormation();
                    }
                    break;

                case ShotAction.PalmPush:
                case ShotAction.FlightBoost:
                    if (CurrentStage == FlightClassStage.WaitingToStepOnSword)
                    {
                        if (_releaseSummonGrip && source == "Gesture") break;
                        TriggerStepOn(false);
                    }
                    else if (CurrentStage == FlightClassStage.FlyingChaseSnitch && (!_storyMode || !AwaitingInput))
                    {
                        TriggerSwordBoost();
                    }
                    break;

                case ShotAction.GrabGoldenSnitch:
                    if (CurrentStage == FlightClassStage.FlyingChaseSnitch)
                    {
                        CatchGoldenSnitch();
                    }
                    else if (CurrentStage == FlightClassStage.ReturningSnitch)
                    {
                        _placeBall = true;
                    }
                    break;

                case ShotAction.ResetLevel:
                    ResetFlight();
                    break;
            }
        }

        internal bool TrySummonFromSeal(SpellAssist assist, Pose seal)
        {
            bool requested = _summonRequested;
            _summonRequested = false;
            if (CurrentStage != FlightClassStage.WaitingForSummon || !AwaitingInput ||
                !assist.Tick(seal.position, SpellDemo.Pinch)) return false;
            if (!requested && !assist.Pinch && !assist.Expired) return false;
            // Record the one-shot in the same input stream as the advanced gesture.
            if (assist.Pinch && !requested && triggerBus)
                triggerBus.TriggerFromGesture(ShotAction.SummonFlyingSword);
            _releaseSummonGrip = assist.RightPinch;
            SummonSwordToFormation(seal);
            return true;
        }

        public void SummonSwordToFormation() => SummonSwordToFormation(null);

        private void SummonSwordToFormation(Pose? seal)
        {
            if (CurrentStage != FlightClassStage.WaitingForSummon || (_storyMode && !AwaitingInput)) return;
            AwaitingInput = false;
            _summonRequested = false;
            if (_storyMode && handDetector) handDetector.ResetSummonInput();
            _summonedAt = Time.time;
            _summonRipplePlayed = false;
            CurrentStage = _storyMode ? FlightClassStage.SummoningSword : FlightClassStage.WaitingToStepOnSword;
            if (flyingSwordVisual != null) flyingSwordVisual.gameObject.SetActive(true);

            if (headCamera != null)
            {
                Vector3 flatFwd = Vector3.ProjectOnPlane(headCamera.forward, Vector3.up);
                if (flatFwd.sqrMagnitude < 0.001f) flatFwd = transform.forward;
                flatFwd.Normalize();

                _summonHeadXZ = new Vector2(headCamera.position.x, headCamera.position.z);
                _summonHeadY = headCamera.position.y;
                _summonFlatForwardXZ = new Vector2(flatFwd.x, flatFwd.z).normalized;
                if (_storyMode && flyingSwordVisual != null)
                {
                    if (_swordScale.sqrMagnitude < 0.001f) _swordScale = flyingSwordVisual.localScale;
                    Vector3 origin = seal?.position ?? (headCamera.position + flatFwd * .68f + Vector3.down * .09f);
                    _swordStart = new Pose(origin, Quaternion.LookRotation(Vector3.Cross(seal?.forward ?? flatFwd, Vector3.up)));
                    SetDesktopPreviewTilt(23f);
                    AnimateSummon();
                }

                if (groundSwordFormationCircle != null)
                {
                    groundSwordFormationCircle.transform.position = new Vector3(
                        headCamera.position.x + flatFwd.x * 0.42f,
                        0.04f,
                        headCamera.position.z + flatFwd.z * 0.42f);
                }
            }

            if (groundSwordFormationCircle != null) groundSwordFormationCircle.SetActive(!_matchSwordTake);
            if (flightAudioSource != null && sfxSwordSummon != null) flightAudioSource.PlayOneShot(sfxSwordSummon);
        }

        private Pose ComputeHoverPose(out Vector3 direction)
        {
            direction = new Vector3(_summonFlatForwardXZ.x, 0f, _summonFlatForwardXZ.y);
            if (direction.sqrMagnitude < 0.001f) direction = Vector3.forward;
            direction.Normalize();
            float bob = .008f * Mathf.Sin((Time.time - _summonedAt) * 2.8f);
            if (_matchSwordTake && headCamera != null)
            {
                // Keep the straight 3D blade anchored in world space over the grass right where
                // the professor kneels to admire it in E06_E08, one natural step ahead of the rider.
                float height = Mathf.Max(.42f, _summonHeadY - .17f);
                Vector3 anchor = new Vector3(_summonHeadXZ.x, _summonHeadY, _summonHeadXZ.y);
                Vector3 target = anchor + Vector3.forward * (.54f * height) + Vector3.down * height + Vector3.up * bob;
                return new Pose(target, Quaternion.LookRotation(Vector3.left));
            }
            Vector3 fallback = new Vector3(_summonHeadXZ.x, .16f + bob, _summonHeadXZ.y) + direction * .52f;
            return new Pose(fallback, Quaternion.LookRotation(direction));
        }

        private void AnimateSummon()
        {
            float elapsed = Time.time - _summonedAt;
            float t = Mathf.Clamp01(elapsed / SummonDuration);
            Pose hover = ComputeHoverPose(out Vector3 direction);
            float settle = Mathf.SmoothStep(0f, 1f, (t - .26f) / .74f);
            float arc = Mathf.Sin(Mathf.PI * t);
            flyingSwordVisual.position = Vector3.Lerp(_swordStart.position, hover.position, settle) +
                direction * (.42f * arc) + Vector3.up * (.07f * arc);
            flyingSwordVisual.rotation = Quaternion.Slerp(_swordStart.rotation, hover.rotation, settle) *
                Quaternion.AngleAxis(44f * arc, Vector3.forward);
            flyingSwordVisual.localScale = _swordScale * Mathf.SmoothStep(.38f, 1f, t);

            if (t >= .88f && !_summonRipplePlayed)
            {
                _summonRipplePlayed = true;
                _summonRippleAt = Time.time;
            }
            if (_summonRipplePlayed && _stepRipple != null)
            {
                float rp = (Time.time - _summonRippleAt) / .85f;
                UpdateRingVisual(hover.position + Vector3.down * .04f, rp, .92f, .52f);
            }
        }

        private Vector2 _stepStart;

        internal void SetFilmedSword(bool filmed)
        {
            if (!filmed)
            {
                _matchSwordTake = false;
                if (flyingSwordVisual != null && CurrentStage == FlightClassStage.FlyingChaseSnitch &&
                    !flyingSwordVisual.gameObject.activeSelf)
                {
                    flyingSwordVisual.localPosition = new Vector3(0, .14f, .25f);
                    flyingSwordVisual.localRotation = Quaternion.identity;
                    if (_swordScale.sqrMagnitude > 0.001f) flyingSwordVisual.localScale = _swordScale;
                }
            }
            if (flyingSwordVisual != null) flyingSwordVisual.gameObject.SetActive(!filmed);
            if (groundSwordFormationCircle != null)
                groundSwordFormationCircle.SetActive(!filmed && CurrentStage == FlightClassStage.WaitingToStepOnSword);
        }

        internal void ArmTakeOff()
        {
            if (handDetector) handDetector.ResetSummonInput();
            // Leaning forward to watch the box open must not count as a step.
            if (headCamera != null) _stepStart = new Vector2(headCamera.position.x, headCamera.position.z);
            CurrentStage = FlightClassStage.WaitingToStepOnSword;
            SetDesktopPreviewTilt(21f);
        }

        private void TriggerStepOn(bool physicalStep)
        {
            _steppedPhysically = physicalStep;
            AwaitingInput = false;
            if (!_storyMode)
            {
                BeginTakeOff();
                return;
            }
            CurrentStage = FlightClassStage.SteppingOnSword;
        }

        internal IEnumerator PlayStepOnSword(StoryPlayback player)
        {
            if (flyingSwordVisual != null && !flyingSwordVisual.gameObject.activeSelf)
                flyingSwordVisual.gameObject.SetActive(true);

            Vector3 stepDir = _matchSwordTake ? Vector3.forward : new Vector3(_summonFlatForwardXZ.x, 0f, _summonFlatForwardXZ.y);
            if (stepDir.sqrMagnitude < 0.001f) stepDir = Vector3.forward;
            stepDir.Normalize();
            Vector3 rightDir = Vector3.Cross(Vector3.up, stepDir).normalized;

            Vector3 rigStartPos = transform.position;
            Pose startHover = ComputeHoverPose(out _);
            Vector3 swordStartPos = flyingSwordVisual != null ? flyingSwordVisual.position : startHover.position;
            Quaternion swordStartRot = flyingSwordVisual != null ? flyingSwordVisual.rotation : startHover.rotation;
            Quaternion swordFlightRot = Quaternion.LookRotation(stepDir, Vector3.up);

            bool xrActive = UnityEngine.XR.XRSettings.isDeviceActive;
            float distToSword = headCamera != null
                ? Vector3.Dot(new Vector3(swordStartPos.x - headCamera.position.x, 0f, swordStartPos.z - headCamera.position.z), stepDir)
                : .58f;

            float strideDist = xrActive
                ? (_steppedPhysically ? 0f : Mathf.Clamp(distToSword * .65f, .30f, .48f))
                : Mathf.Clamp(distToSword, .46f, .74f);
            float domeShiftMax = xrActive
                ? (_steppedPhysically ? .75f : 2.0f)
                : 3.1f;

            if (groundSwordFormationCircle != null) groundSwordFormationCircle.SetActive(false);

#if UNITY_EDITOR
            float previewStartPitch = _desktopPitch;
#endif
            const float plantTime = .42f;
            bool planted = false;
            bool boostCued = false;
            Vector3 rippleCenter = swordStartPos + Vector3.down * .03f;
            Vector3 plantSwordPos = swordStartPos;

            for (float elapsed = 0f; elapsed < StepOnDuration; elapsed += Time.deltaTime)
            {
                float t = Mathf.Clamp01(elapsed / StepOnDuration);
                if (t < plantTime)
                {
                    // Phase 1: First-person single step forward onto the hovering straight sword.
                    float u = t / plantTime;
                    float stride = Mathf.Pow(Mathf.SmoothStep(0f, 1f, u), .88f);
                    float gaitArc = Mathf.Sin(Mathf.PI * u) * (xrActive ? (_steppedPhysically ? .012f : .030f) : .052f);
                    float swayX = xrActive ? 0f : Mathf.Sin(Mathf.PI * u) * .026f;

                    transform.position = rigStartPos + stepDir * (strideDist * stride) + rightDir * swayX + Vector3.up * gaitArc;
                    player?.SetDomeOffset(-stepDir * (domeShiftMax * stride) + Vector3.down * (gaitArc * 1.4f));

                    if (flyingSwordVisual != null)
                    {
                        Vector3 worldTarget = swordStartPos;
                        if (_steppedPhysically && headCamera != null)
                        {
                            Vector3 underFoot = new Vector3(headCamera.position.x, swordStartPos.y, headCamera.position.z);
                            worldTarget = Vector3.Lerp(swordStartPos, underFoot, stride);
                        }
                        flyingSwordVisual.position = worldTarget;
                        flyingSwordVisual.rotation = swordStartRot;
                    }
#if UNITY_EDITOR
                    if (!xrActive && headCamera != null && _desktopPreviewActive)
                    {
                        float lookDown = Mathf.Lerp(previewStartPitch, 30f, Mathf.SmoothStep(0f, 1f, u));
                        float stepRoll = Mathf.Sin(Mathf.PI * u) * 1.5f;
                        _desktopPitch = lookDown;
                        _desktopRoll = stepRoll;
                        headCamera.localRotation = _desktopBaseRot * Quaternion.Euler(_desktopPitch, 0f, _desktopRoll);
                    }
#endif
                }
                else
                {
                    if (!planted)
                    {
                        planted = true;
                        plantSwordPos = flyingSwordVisual != null ? flyingSwordVisual.position : swordStartPos;
                        rippleCenter = plantSwordPos + Vector3.down * .03f;
                        if (flightAudioSource != null)
                        {
                            if (_sfxStepLock != null) flightAudioSource.PlayOneShot(_sfxStepLock, .56f);
                            else if (sfxSwordSummon != null) flightAudioSource.PlayOneShot(sfxSwordSummon, .36f);
                        }
                        if (swordTrailVfx != null && swordTrailVfx.gameObject.activeInHierarchy && !swordTrailVfx.isPlaying)
                            swordTrailVfx.Play();
                    }

                    // Phase 2: Foot plants on blade -> weight dip & spring rebound, qi ripple, pivot forward & hover lift.
                    float v = (t - plantTime) / (1f - plantTime);
                    if (!boostCued && v >= .42f)
                    {
                        boostCued = true;
                        if (flightAudioSource != null && sfxSwordBoost != null)
                            flightAudioSource.PlayOneShot(sfxSwordBoost, .52f);
                    }

                    float plantDip = -Mathf.Sin(Mathf.PI * Mathf.Clamp01(v / .38f)) * (xrActive ? .022f : .042f);
                    float hoverLift = Mathf.SmoothStep(0f, 1f, (v - .28f) / .72f) * (xrActive ? .07f : .11f);
                    transform.position = rigStartPos + stepDir * strideDist + Vector3.up * (plantDip + hoverLift);
                    player?.SetDomeOffset(-stepDir * domeShiftMax + Vector3.down * (plantDip * 1.3f + hoverLift * 2.0f));

                    float bladeSpring = -0.072f * Mathf.Sin(v * Mathf.PI * 2.2f) * Mathf.Exp(-2.8f * v) * (1f - v);
                    float turnT = Mathf.SmoothStep(0f, 1f, (v - .10f) / .78f);
                    if (flyingSwordVisual != null)
                    {
                        Vector3 underfoot = headCamera != null
                            ? new Vector3(headCamera.position.x, plantSwordPos.y, headCamera.position.z) + stepDir * .24f
                            : plantSwordPos;
                        Vector3 bladePos = Vector3.Lerp(plantSwordPos, underfoot, Mathf.SmoothStep(0f, 1f, v / .55f));
                        bladePos.y = plantSwordPos.y + bladeSpring + hoverLift;
                        flyingSwordVisual.position = bladePos;
                        flyingSwordVisual.rotation = Quaternion.Slerp(swordStartRot, swordFlightRot, turnT);
                    }

                    UpdateRingVisual(rippleCenter, v, 1.15f, .88f);

#if UNITY_EDITOR
                    if (!xrActive && headCamera != null && _desktopPreviewActive)
                    {
                        float nod = Mathf.Sin(Mathf.PI * Mathf.Clamp01(v / .34f)) * 3.8f;
                        float levelBack = Mathf.SmoothStep(30f, 0f, (v - .20f) / .80f);
                        _desktopPitch = levelBack + nod;
                        _desktopRoll = Mathf.Lerp(_desktopRoll, 0f, Time.deltaTime * 10f);
                        headCamera.localRotation = _desktopBaseRot * Quaternion.Euler(_desktopPitch, 0f, _desktopRoll);
                    }
#endif
                }
                yield return null;
            }

            if (_stepRipple != null) _stepRipple.enabled = false;
            BeginTakeOff();
        }

        internal void FinishStepForFlight(StoryPlayback player)
        {
            player?.SetDomeOffset(Vector3.zero);
            ClearDesktopPreviewPose();
            if (_stepRipple != null) _stepRipple.enabled = false;
            _matchSwordTake = false;
            transform.SetPositionAndRotation(_groundPose.position, _groundPose.rotation);
            if (flyingSwordVisual != null)
            {
                flyingSwordVisual.localPosition = new Vector3(0f, .14f, .25f);
                flyingSwordVisual.localRotation = Quaternion.identity;
                if (_swordScale.sqrMagnitude > 0.001f) flyingSwordVisual.localScale = _swordScale;
                flyingSwordVisual.gameObject.SetActive(true);
            }
            if (groundSwordFormationCircle != null) groundSwordFormationCircle.SetActive(false);
        }

        private void CheckStepIntoSwordCircle()
        {
            if (headCamera == null) return;

            Vector2 headXZ = new Vector2(headCamera.position.x, headCamera.position.z);
            Vector2 deltaXZ = headXZ - (_storyMode ? _stepStart : _summonHeadXZ);
            float forwardDisplacement = Vector2.Dot(deltaXZ, _summonFlatForwardXZ);

            if (forwardDisplacement >= stepForwardTakeOffDistance)
            {
                TriggerStepOn(true);
                return;
            }

            if (groundSwordFormationCircle != null && forwardDisplacement >= 0.14f)
            {
                Vector2 circleXZ = new Vector2(
                    groundSwordFormationCircle.transform.position.x,
                    groundSwordFormationCircle.transform.position.z);

                if (Vector2.Distance(headXZ, circleXZ) <= stepOnCircleRadius)
                {
                    TriggerStepOn(true);
                }
            }
        }

        public void BeginTakeOff()
        {
            AwaitingInput = false;
            _inFlightFilm = _storyMode;
            _flightBank = Quaternion.identity;
            CurrentStage = FlightClassStage.FlyingChaseSnitch;
            _boostTimer = Mathf.Max(_boostTimer, 0.9f);
            if (groundSwordFormationCircle != null) groundSwordFormationCircle.SetActive(false);
            if (swordTrailVfx != null && swordTrailVfx.gameObject.activeInHierarchy && !swordTrailVfx.isPlaying) swordTrailVfx.Play();
            if (speedLinesVfx != null && !speedLinesVfx.isPlaying) speedLinesVfx.Play();
            handDetector?.RecalibrateHeadBaseline();
        }

        // Never move the XR origin on the spline while the film provides motion.
        // Body lean, crouch and boost still drive the live sword and trail.
        private void UpdateSwordInFilm()
        {
            if (_boostTimer > 0f)
            {
                _boostTimer -= Time.deltaTime;
                if (_boostTimer <= 0f && speedLinesVfx != null) speedLinesVfx.Stop();
            }
            // LateUpdate layers an absolute roll over this base pose. Never feed
            // the previous frame's twist back into the steering interpolation.
            if (flyingSwordVisual == null || handDetector == null) return;
            float bank = Mathf.Clamp(-handDetector.HeadLateralLean * 116f, -maxSwordVisualBankAngle, maxSwordVisualBankAngle);
            float pitch = Mathf.Clamp(-handDetector.HeadHeightDelta * 38f, -6f, 6f);
            // Keep the blade just below the action, on the launch heading even when
            // the rider looks sideways. Only the sword follows the rider's lean.
            if (_storyMode && headCamera)
            {
                _boostLift = Mathf.MoveTowards(_boostLift, Boosting ? 1f : 0f, Time.deltaTime * 3.4f);
                flyingSwordVisual.position = headCamera.position + new Vector3(.38f * Lean,
                    -.96f - .45f * handDetector.HeadHeightDelta, Mathf.SmoothStep(.58f,.68f,_boostLift));
            }
            _flightBank = Quaternion.Slerp(_flightBank, Quaternion.Euler(pitch, 0f, bank), Time.deltaTime * 8f);
            flyingSwordVisual.localRotation = _flightBank;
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
            float3 tangent = math.normalizesafe(playerFlightSpline.EvaluateTangent(_playerProgress));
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
                float3 rTan = math.normalizesafe(broomRivalSpline.EvaluateTangent(_rivalProgress));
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

        private void UpdateGoldenSnitchAndGrab(float chaseDelta)
        {
            if (goldenSnitchTransform == null) return;
            if (DynamicChase)
            {
                _chase.Move(headCamera.position, chaseDelta);
                var heading = Quaternion.LookRotation(_chase.Position - headCamera.position, Vector3.up);
                goldenSnitchTransform.SetPositionAndRotation(_chase.Position, heading * _chase.Rotation);
                goldenSnitchTransform.localScale = _ballScale * _chase.Scale;
                _wingSpread = 1f;
                if (_hasHingedWings) SetWingAngles(_chase.WingSweep, _chase.WingBeat);
                if (_chase.TryCatch(handDetector, headCamera.position, out _caughtLeft)) CatchGoldenSnitch();
                return;
            }
            if (_filmedPrizeOffset.HasValue && headCamera != null)
            {
                goldenSnitchTransform.position = headCamera.position + _filmedPrizeOffset.Value;
            }
            else if (_inFlightFilm && headCamera != null)
            {
                // A take without a filmed prize needs the live model to fly into reach.
                float t = Mathf.SmoothStep(0f, 1f, (Time.time - _approachStartedAt) / 1.15f);
                var start = headCamera.position + Vector3.forward * 1.6f;
                goldenSnitchTransform.position = Vector3.Lerp(start, ReachableBallPosition(), t);
            }
            else if (playerFlightSpline != null) PositionBallOnCourse();
            else return;

            goldenSnitchTransform.Rotate(Vector3.up * (220f * Time.deltaTime));
            ApplyWingPose(1f, true);
            if (handDetector == null) return;
            bool Matches(Vector3 tip) => _filmedPrizeOffset.HasValue && headCamera
                ? HitsFilmedPrize(tip - headCamera.position, _filmedPrizeOffset.Value, snitchMagneticGrabRadius)
                : Vector3.Distance(tip, goldenSnitchTransform.position) <= snitchMagneticGrabRadius;
            bool rightGrab = handDetector.IsRightHandTracked && handDetector.IsRightPinching &&
                             Matches(handDetector.RightPinchPoint);
            bool leftGrab = handDetector.IsLeftHandTracked && handDetector.IsLeftPinching &&
                            Matches(handDetector.LeftPinchPoint);
            if (!rightGrab && !leftGrab) return;
            _caughtLeft = leftGrab && !rightGrab;
            CatchGoldenSnitch();
        }

        // A filmed prize has no binocular depth. Keep the 20 cm magnetic sphere;
        // also accept a fingertip directly over the visible ball at natural arm reach.
        // Both vectors are offsets from the headset, in the film's world axes.
        public static bool HitsFilmedPrize(Vector3 tip, Vector3 prize, float magneticRadius)
        {
            float radius = Mathf.Min(.2f, magneticRadius);
            if (radius <= 0 || prize.sqrMagnitude < .001f) return false;
            if ((tip - prize).sqrMagnitude <= radius * radius) return true;
            float depth = Vector3.Dot(tip, prize.normalized);
            if (depth < .30f || depth > .80f) return false;
            float projectedRadius = Mathf.Min(.095f, radius);
            return (tip * (prize.magnitude / depth) - prize).sqrMagnitude <= projectedRadius * projectedRadius;
        }

        private Vector3 ReachableBallPosition()
        {
            return headCamera.position + transform.forward * 0.58f
                + transform.right * (0.05f * Mathf.Sin(Time.time * 2.4f))
                + Vector3.up * (-0.15f + 0.035f * Mathf.Cos(Time.time * 3.1f));
        }

        private void PositionBallOnCourse()
        {
            // 橡皮筋领飞：随着航程推进到 65% 后逐渐拉近至触手可及距离，确保 100% 追得上
            float dynamicLead = Mathf.Lerp(snitchLeadProgress, 0.0045f, Mathf.InverseLerp(0.45f, 0.85f, _playerProgress));
            float snitchT = Mathf.Clamp01(_playerProgress + dynamicLead);
            float3 sPos = playerFlightSpline.EvaluatePosition(snitchT);
            float3 sTan = math.normalizesafe(playerFlightSpline.EvaluateTangent(snitchT));
            Vector3 sForward = ((Vector3)sTan).normalized;
            Vector3 sRight = Vector3.Cross(Vector3.up, sForward).normalized;

            float weaveScale = Mathf.Lerp(1f, 0.25f, Mathf.InverseLerp(0.55f, 0.88f, _playerProgress));
            float offsetX = Mathf.Sin(Time.time * 2.4f) * snitchWeaveAmplitudeX * weaveScale;
            float offsetY = 1.15f + Mathf.Cos(Time.time * 3.1f) * snitchWeaveAmplitudeY * weaveScale;

            Vector3 lead = (Vector3)sPos + sRight * offsetX + Vector3.up * offsetY;
            // At t=1 the spline ends underneath the rider. Keep the ball in
            // front even if the rider has steered several metres off the rail.
            goldenSnitchTransform.position = headCamera == null ? lead :
                Vector3.Lerp(lead, ReachableBallPosition(), Mathf.InverseLerp(0.74f, 0.92f, _playerProgress));
        }

        public void CatchGoldenSnitch()
        {
            if (CurrentStage != FlightClassStage.FlyingChaseSnitch) return;
            CaughtAt = Time.realtimeSinceStartupAsDouble;
            CurrentStage = FlightClassStage.SnitchCaughtComplete;
            if (DynamicChase)
                HandMagic.Burst(PrizePosition);
            else if (_filmedPrizeOffset.HasValue && headCamera)
                HandMagic.Burst(headCamera.position + _filmedPrizeOffset.Value);
            if (goldenSnitchTransform != null && !_hasHingedWings) _ballScale = goldenSnitchTransform.localScale;

            ClearFlightParticles();
            // The outdoor burst fills the close-up with square particles at arm's length.
            if (!_storyMode && !_filmedPrizeOffset.HasValue && snitchCaughtBurstVfx != null && goldenSnitchTransform != null)
            {
                snitchCaughtBurstVfx.transform.position = goldenSnitchTransform.position;
                snitchCaughtBurstVfx.Play();
            }
            if (flightAudioSource != null && sfxSnitchCaught != null) flightAudioSource.PlayOneShot(sfxSnitchCaught);
            if (!_storyMode) spectatorCamera?.TriggerShake(0.25f, 0.04f);

            if (!_storyMode) AwardFlightStamp();
        }

        private void KeepSnitchInPalm()
        {
            if (goldenSnitchTransform == null || handDetector == null) return;
            bool tracked = _caughtLeft ? handDetector.IsLeftHandTracked : handDetector.IsRightHandTracked;
            Vector3 palmPos = _caughtLeft ? handDetector.LeftPalmPose.position : handDetector.RightPalmPose.position;
            if (!tracked && headCamera != null)
                palmPos = headCamera.position + headCamera.forward * 0.45f + Vector3.down * 0.1f;
            goldenSnitchTransform.position = Vector3.Lerp(goldenSnitchTransform.position, palmPos,
                1f - Mathf.Exp(-Time.deltaTime * 15f));
            goldenSnitchTransform.localRotation = Quaternion.Slerp(goldenSnitchTransform.localRotation, Quaternion.identity, Time.deltaTime * 14f);
            if (_hasHingedWings)
            {
                goldenSnitchTransform.localScale = _ballScale;
                ApplyWingPose(Mathf.MoveTowards(_wingSpread, 0f, Time.deltaTime * 3.8f), false);
            }
            else
            {
                goldenSnitchTransform.localScale = Vector3.Lerp(goldenSnitchTransform.localScale, FoldedScale, Time.deltaTime * 12f);
            }
        }

        public void TriggerSwordBoost()
        {
            _boostTimer = boostDuration;
            if (speedLinesVfx != null && !speedLinesVfx.isPlaying) speedLinesVfx.Play();
            if (swordTrailVfx != null && !swordTrailVfx.isPlaying) swordTrailVfx.Play();
            // The fast right palm can trigger the shared input bus slightly
            // before the two-palm detector confirms the same thrust.
            if (flightAudioSource && sfxSwordBoost && Time.unscaledTime - _boostSoundAt > .48f)
            {
                _boostSoundAt = Time.unscaledTime;
                flightAudioSource.PlayOneShot(sfxSwordBoost);
            }
            if (!_storyMode && spectatorCamera != null) spectatorCamera.TriggerShake(0.30f, 0.035f);
        }

        public void ResetFlight()
        {
            _summonRequested = _releaseSummonGrip = false;
            _playerProgress = 0f;
            _rivalProgress = rivalInitialLeadProgress;
            _currentLateral = 0f;
            _currentVertical = 0f;
            _boostTimer = 0f;
            _boostLift = 0;
            _boostSoundAt = -1f;
            _overtakeTriggered = false;
            _caughtLeft = false;
            DynamicChase = false;
            _inFlightFilm = false;
            _filmedPrizeOffset = null;
            _steppedPhysically = false;
            _summonRipplePlayed = false;
            ClearDesktopPreviewPose();
            if (_stepRipple != null) _stepRipple.enabled = false;
            if (goldenSnitchTransform != null && _ballScale.sqrMagnitude > 0f)
                goldenSnitchTransform.localScale = _ballScale;
            ApplyWingPose(1f, false);

            ClearFlightParticles();
            if (groundSwordFormationCircle != null) groundSwordFormationCircle.SetActive(false);

            if (startDirectlyInFlight && !_storyMode)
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
