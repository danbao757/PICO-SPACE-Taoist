using System;
using System.Collections;
using UnityEngine;
using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.NPC;

namespace TaoistMagicAcademy.Level2
{
    public enum DefenseDuelPhase
    {
        WaitingForIntro,
        Round1_DefenseVsClassmate,
        Round2_OffenseVsProfessor,
        ReturnProfessorWand,
        Completed
    }

    /// <summary>
    /// v3 关卡 2：黑魔法防御课两轮对决编排器（复用哥特大礼堂切冷暗调）：
    /// - 第 1 轮（防守）：马同学（傲娇同学）施放缴械咒 → 主角双掌胸前向外画弧（BaguaReflectShield）展开立体八卦盾反弹击退对手
    /// - 第 2 轮（进攻）：教授登场开启魔法护盾 → 显示空中画符引导轨 → 虚空画符并捏推/推掌放出自动锁敌天雷符破盾击落魔杖
    /// - 收尾：主角裸手捏合捡起掉落的魔杖递还到教授手边 → 教授点头盖下第 2 枚 S 级印章
    /// </summary>
    public partial class DefenseDuelController : MonoBehaviour
    {
        [Header("核心引用")]
        [SerializeField] private ShotTriggerBus triggerBus;
        [SerializeField] private TaoistHandPoseDetector handDetector;
        [SerializeField] private Transform headCamera;
        [SerializeField] private SmoothSpectatorCamera spectatorCamera;
        [SerializeField] private SGradeReportCard reportCard;

        [Header("第 1 轮：八卦盾反弹马同学缴械咒")]
        [SerializeField] private NpcDirectorRig classmateRig;
        [SerializeField] private GameObject baguaShieldVisual;
        [SerializeField] private ParticleSystem baguaReflectBurstVfx;
        [SerializeField] private float baguaShieldActiveDuration = 4.5f;
        [SerializeField] private float baguaInterceptRadius = 2.8f;

        [Header("第 2 轮：天雷符打破教授护盾 & 魔杖掉落")]
        [SerializeField] private AirTalismanDrawer talismanDrawer;
        [SerializeField] private NpcDirectorRig professorRig;
        [SerializeField] private GameObject professorBarrierShield;
        [SerializeField] private GameObject thunderBreakVfxPrefab;
        [SerializeField] private Transform droppedWandTransform;
        [SerializeField] private Transform wandDropLandingSpot;
        [SerializeField] private Transform professorHandReceiveTarget;
        [SerializeField] private float wandGrabRadius = 0.26f;
        [SerializeField] private float wandReturnRadius = 0.45f;

        [Header("双引擎 Story 视频导演联动")]
        [Tooltip("启用后由 DefenseDuelStoryDirector 控制阶段切换与成绩单弹出，避免与 180° 视频时间线冲突")]
        [SerializeField] private bool storyDrivenMode = false;

        [Header("音效")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip sfxBaguaUnfold;
        [SerializeField] private AudioClip sfxBaguaReflect;
        [SerializeField] private AudioClip sfxShieldShatterThunder;
        [SerializeField] private AudioClip sfxWandReturned;

        public event Action OnRound1Reflected;
        public event Action OnRound2ShieldBroken;
        public event Action OnWandReturned;
        internal event Action OnWandOffered;
        public event Action OnBaguaShieldRaisedWithoutSpell;

#if UNITY_EDITOR
        public void TriggerDebugActionForCurrentPhase()
        {
            if (CurrentPhase == DefenseDuelPhase.Round1_DefenseVsClassmate)
            {
                ActivateBaguaShield(true);
            }
            else if (CurrentPhase == DefenseDuelPhase.Round2_OffenseVsProfessor)
            {
                RequestThunder();
            }
            else if (CurrentPhase == DefenseDuelPhase.ReturnProfessorWand)
            {
                OfferWand(false);
            }
        }

#endif
        public DefenseDuelPhase CurrentPhase { get; private set; } = DefenseDuelPhase.Round1_DefenseVsClassmate;
        public bool StoryDriven => storyDrivenMode;
        internal Transform StoryWand => droppedWandTransform;
        internal bool HoldingStoryWand => _holdingWand;

        private EnemyDuelCaster _caster;
        private SkyThunderStrike _thunder;
        private bool _baguaShieldActive;
        private float _baguaTimer;
        private bool _holdingWand;
        private bool _rightHoldsWand;
        private float _handoffDuration;
        private bool _offered;
        private Vector3 _pinchStart;
        private float _untracked;
        internal bool WaitingForRelease => _offered && _holdingWand;
        internal Vector3? OfferedPinch => WaitingForRelease && handDetector &&
            (_rightHoldsWand ? handDetector.IsRightHandTracked : handDetector.IsLeftHandTracked) && HandPinching()
                ? (_rightHoldsWand ? handDetector.RightPinchPoint : handDetector.LeftPinchPoint) : (Vector3?)null;
        internal bool ReleasedDuringReach => WaitingForRelease && handDetector &&
            (_rightHoldsWand ? handDetector.IsRightHandTracked : handDetector.IsLeftHandTracked) && !HandPinching();
        private BaguaTrace _trace;
        internal const float ReturnFlight = .49f;
        internal const float ChargeSeconds = .86f;
        private const float DischargeHold = .12f;

        // The front of the curved pane is 12 cm in front of the transform.
        // Both the contact ripple and the bolt terminate at the printed seal.
        internal static Vector3 WardContact(Transform shield) =>
            shield.position + shield.forward * .14f;
        private DuelFire _fire;
        private ProfessorWard _ward;
        private DuelSound _sound;
        private float _fired, _opened, _hit = -1f;
        private float _heatAt = -1f;
        public bool PreciseGuard { get; private set; }
        public Vector3 WandPickup => wandDropLandingSpot ? wandDropLandingSpot.position : droppedWandTransform.position;
        public Vector3 WandRecipient => professorHandReceiveTarget ? professorHandReceiveTarget.position : WandPickup;

        private bool _throwing;
        private Vector3 _wandTip;
        private SpellProjectile _activeThunderTalisman;

        private void Awake()
        {
            _caster = GetComponent<EnemyDuelCaster>();
            _thunder = GetComponent<SkyThunderStrike>();
        }

        internal void BindHall(Material hall)
        {
            _sound ??= new DuelSound(transform);
            _fire ??= new DuelFire(hall);
            _trace ??= new BaguaTrace(transform, baguaShieldVisual);
            if (professorBarrierShield) _ward ??= new ProfessorWard(professorBarrierShield.transform);
            if (talismanDrawer) talismanDrawer.PrepareStoryInk();
        }

        internal void OnSpellCast()
        {
            _heatAt = -1f;
            _fired = Time.time;
            _fire?.Clear();
            _sound?.Cast();
        }

        private void LateUpdate()
        {
            if (storyDrivenMode && CurrentPhase == DefenseDuelPhase.ReturnProfessorWand &&
                headCamera && droppedWandTransform && !_offered)
            {
                if (!_holdingWand)
                    _fire?.Focus(headCamera, droppedWandTransform.position, Time.time, false);
                else
                    _fire?.Focus(headCamera, WandRecipient, Time.time, false);
                return;
            }
            if (CurrentPhase == DefenseDuelPhase.Round2_OffenseVsProfessor &&
                storyDrivenMode && professorBarrierShield)
            {
                // Read the just-finished stroke after the hand and ink updates.
                // Keep the same motion sampler across the paper launch.
                if (!_throwing) UpdateCounterWave();
                if (_penFinished) SampleThunderBoost();
                if (!_throwing) RenderWard(null,-1f,-1f);
                return;
            }
            if (!storyDrivenMode || !headCamera || !_caster || _hit >= 0f ||
                CurrentPhase != DefenseDuelPhase.Round1_DefenseVsClassmate) return;
            UpdateExchange();
        }

        private void OnDestroy()
        {
            _trace?.Dispose();
            _ward?.Dispose();
            _fire?.Dispose();
            _sound?.Dispose();
        }

        internal bool IsStoryProp(Transform child)
        {
            return (droppedWandTransform != null && child.IsChildOf(droppedWandTransform)) ||
                   (professorHandReceiveTarget != null && child.IsChildOf(professorHandReceiveTarget)) ||
                   (professorBarrierShield != null && child.IsChildOf(professorBarrierShield.transform));
        }

        internal void PlaceStoryShield(Vector3 position, Vector3 wandTip)
        {
            _wandTip = wandTip;
            if (professorBarrierShield == null || headCamera == null) return;
            professorBarrierShield.transform.SetPositionAndRotation(position,
                Quaternion.LookRotation(headCamera.position - position, Vector3.up));
        }

        internal void PlaceStoryWandTargets(Vector3 landing, Vector3 receive)
        {
            if (professorHandReceiveTarget != null) professorHandReceiveTarget.position = receive;
            if (wandDropLandingSpot != null) wandDropLandingSpot.position = landing;
            if (!_holdingWand && droppedWandTransform != null)
            {
                droppedWandTransform.position = landing;
                if (headCamera != null)
                    droppedWandTransform.rotation = Quaternion.LookRotation(
                        Vector3.ProjectOnPlane(landing - headCamera.position, Vector3.up), Vector3.up);
            }
        }

        private void OnEnable()
        {
            if (triggerBus != null) triggerBus.OnActionTriggered += HandleBusAction;
            if (talismanDrawer != null) talismanDrawer.OnTalismanLaunched += HandleTalismanLaunched;
        }

        private void OnDisable()
        {
            if (triggerBus != null) triggerBus.OnActionTriggered -= HandleBusAction;
            if (talismanDrawer != null) talismanDrawer.OnTalismanLaunched -= HandleTalismanLaunched;
        }

        private void Start()
        {
            if (headCamera == null && Camera.main != null) headCamera = Camera.main.transform;
            ResetDuel();
        }

        public void ResetDuel()
        {
            StopAllCoroutines();
            CurrentPhase = storyDrivenMode
                ? DefenseDuelPhase.WaitingForIntro
                : DefenseDuelPhase.Round1_DefenseVsClassmate;
            _baguaShieldActive = false;
            _holdingWand = false;
            _trace?.Hide();
            _sound?.Stop();
            _fire?.Clear();
            _throwing = false;
            _hit = -1f;
            _heatAt = -1f;
            ResetExchange();
            if (storyDrivenMode && StoryPlayback.Active) StoryPlayback.Active.RaisedHint = false;
            _handoffDuration = 0f;
            _offered = false;
            if (_activeThunderTalisman != null) Destroy(_activeThunderTalisman.gameObject);
            _activeThunderTalisman = null;
            if (storyDrivenMode)
            {
                // 旧版自动瞄准会在播放中显示地面阵法，甚至对已经离场的同学降雷。
                if (_thunder != null) _thunder.enabled = false;
                talismanDrawer?.SetStoryInput(false);
            }

            if (baguaShieldVisual != null) baguaShieldVisual.SetActive(false);
            if (professorBarrierShield != null) professorBarrierShield.SetActive(false);
            if (droppedWandTransform != null) droppedWandTransform.gameObject.SetActive(false);
            if (professorHandReceiveTarget != null) professorHandReceiveTarget.gameObject.SetActive(false);
            if (talismanDrawer != null)
            {
                talismanDrawer.SetGuideVisible(false);
                talismanDrawer.SetOverrideHomingTarget(null);
            }
        }

        public void BeginWaitingForIntro()
        {
            storyDrivenMode = true;
            ResetDuel();
        }

        public void EnterRound1Defense()
        {
            CurrentPhase = DefenseDuelPhase.Round1_DefenseVsClassmate;
            _baguaShieldActive = false;
            if (storyDrivenMode) _trace ??= new BaguaTrace(transform, baguaShieldVisual);
            if (baguaShieldVisual != null) baguaShieldVisual.SetActive(false);
        }

        public void EnterRound2Offense()
        {
            CurrentPhase = DefenseDuelPhase.Round2_OffenseVsProfessor;
            if (!storyDrivenMode) professorRig?.PerformAction("RaiseShield");
            if (professorBarrierShield != null) professorBarrierShield.SetActive(true);
            _opened = Time.time;
            _ward?.Render(0f,-1f,-1f);

            if (talismanDrawer != null)
            {
                if (storyDrivenMode) talismanDrawer.SetStoryInput(true);
                talismanDrawer.SetOverrideHomingTarget(
                    professorBarrierShield != null ? professorBarrierShield.transform : professorRig?.transform);
                talismanDrawer.SetGuideVisible(true);
            }
        }

        private void RequestThunder()
        {
            if (!storyDrivenMode || talismanDrawer == null)
            {
                StartCoroutine(BreakProfessorShieldAndDropWandRoutine());
                return;
            }
            if (!_throwing && !_activeThunderTalisman) talismanDrawer.DemonstrateCast();
        }

        public void EnterReturnWandPhase(bool skipDropArc, bool useFilmedWand = false)
        {
            CurrentPhase = DefenseDuelPhase.ReturnProfessorWand;
            _offered = false;
            _holdingWand = false;

            if (professorBarrierShield != null) professorBarrierShield.SetActive(false);
            if (talismanDrawer != null)
            {
                talismanDrawer.SetGuideVisible(false);
                talismanDrawer.SetOverrideHomingTarget(null);
            }
            if (professorHandReceiveTarget != null)
            {
                professorHandReceiveTarget.gameObject.SetActive(true);
                var glow = professorHandReceiveTarget.Find("HandReceiveHintGlow");
                if (glow) glow.gameObject.SetActive(!useFilmedWand);
            }

            if (droppedWandTransform != null)
            {
                // The filmed version follows the same pickup transform. Don't draw
                // its fallback GLB on top of D03's actual prop and contact shadow.
                droppedWandTransform.gameObject.SetActive(!useFilmedWand);
                if (skipDropArc && wandDropLandingSpot != null)
                {
                    droppedWandTransform.position = wandDropLandingSpot.position;
                    droppedWandTransform.rotation = wandDropLandingSpot.rotation;
                }
            }
        }

        private void Update()
        {
            if (CurrentPhase == DefenseDuelPhase.Round1_DefenseVsClassmate)
            {
                if (_baguaShieldActive) UpdateBaguaShield();
                else if (storyDrivenMode && _trace != null && _trace.Trace(headCamera, handDetector))
                {
                    if (triggerBus != null) triggerBus.TriggerFromGesture(ShotAction.BaguaReflectShield);
                    else ActivateBaguaShield();
                }
            }
            else if (CurrentPhase == DefenseDuelPhase.Round2_OffenseVsProfessor)
            {
                if (!storyDrivenMode || !professorBarrierShield) CheckThunderTalismanHitShield();
            }
            else if (CurrentPhase == DefenseDuelPhase.ReturnProfessorWand)
            {
                UpdateWandPickAndReturn();
            }
        }

        private void HandleBusAction(ShotAction action, string source)
        {
            if (action == ShotAction.ResetLevel)
            {
                if (!storyDrivenMode) ResetDuel();
                return;
            }

            if (action == ShotAction.BaguaReflectShield && CurrentPhase == DefenseDuelPhase.Round1_DefenseVsClassmate)
            {
                ActivateBaguaShield(source != "Gesture");
            }
            else if (action == ShotAction.ThunderSlash && CurrentPhase == DefenseDuelPhase.Round2_OffenseVsProfessor &&
                     (!storyDrivenMode || (source != "Gesture" &&
                      !(source == "Replay" && talismanDrawer && talismanDrawer.HandTrace.Anchored))))
            {
                // A keyboard or pedal substitutes for the hand movement only.
                RequestThunder();
            }
            else if (CurrentPhase == DefenseDuelPhase.ReturnProfessorWand &&
                     (action == ShotAction.AwardSStamp ||
                      (action == ShotAction.PalmPush && (source == "PedalOrKey" || source == "Replay"))))
            {
                // 面板、脚踏和回放只代替递棒，印章仍由 D04 统一发放。
                OfferWand(false);
            }
        }

        private void ActivateBaguaShield(bool simulated = false)
        {
            if (storyDrivenMode && simulated) _keyboardGuard = true;
            if (_baguaShieldActive) return;
            _trace?.Hide();
            _baguaShieldActive = true;
            _baguaTimer = baguaShieldActiveDuration;
            if (baguaShieldVisual != null) baguaShieldVisual.SetActive(true);
            if (storyDrivenMode)
            {
                StartGuard();
                StoryPlayback.Active?.ContinueHint("稳住双掌");
                _sound?.Seal();
                UpdateShieldPose();
            }
            if (!storyDrivenMode && sfxSource != null && sfxBaguaUnfold != null) sfxSource.PlayOneShot(sfxBaguaUnfold);

            // The story director owns the cadence. Raising early never fires an extra shot.
            if (storyDrivenMode) return;
            var spells = FindObjectsByType<SpellProjectile>();
            bool hasIncoming = false;
            for (int i = 0; i < spells.Length; i++)
            {
                if (!spells[i].isTaoistTalisman && !spells[i].WasReflected)
                {
                    hasIncoming = true;
                    break;
                }
            }
            if (!hasIncoming)
            {
                OnBaguaShieldRaisedWithoutSpell?.Invoke();
            }
        }

        private void UpdateShieldPose()
        {
            if (headCamera != null && baguaShieldVisual != null)
            {
                Vector3 flatForward = Vector3.ProjectOnPlane(headCamera.forward, Vector3.up).normalized;
                if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
                var shield = baguaShieldVisual.transform;
                float age = baguaShieldActiveDuration - _baguaTimer;
                if (storyDrivenMode && _caster != null)
                {
                    shield.SetPositionAndRotation(_caster.GuardPoint(_shieldOffset),Quaternion.LookRotation(_caster.GuardAxis));
                    _trace?.Illuminate(Time.time-_guardOpened, Time.time-_lastContact, hold:true, missed:_missed);
                    return;
                }
                shield.position = headCamera.position + flatForward * EnemyDuelCaster.GuardDepth +
                    (storyDrivenMode ? Vector3.zero : Vector3.down * 0.12f);
                shield.rotation = Quaternion.LookRotation(flatForward, Vector3.up);
                if (storyDrivenMode) _trace?.Illuminate(age);
                else shield.Rotate(Vector3.forward * (90f * age), Space.Self);
            }
        }

        private void UpdateBaguaShield()
        {
            if (storyDrivenMode) return; // Sample and resolve together in LateUpdate.
            _baguaTimer -= Time.deltaTime;
            UpdateShieldPose();

            Vector3 shieldCenter = baguaShieldVisual != null ? baguaShieldVisual.transform.position :
                (headCamera != null ? headCamera.position : transform.position);
            foreach (var spell in FindObjectsByType<SpellProjectile>())
                if (TryReflect(spell, shieldCenter, baguaInterceptRadius)) return;

            if (_baguaTimer <= 0f)
            {
                _baguaShieldActive = false;
                if (baguaShieldVisual != null) baguaShieldVisual.SetActive(false);
            }
        }

        private bool TryReflect(SpellProjectile spell, Vector3 center, float radius)
        {
            if (spell == null || spell.isTaoistTalisman || spell.WasReflected ||
                Vector3.Distance(spell.transform.position, center) > radius) return false;
            spell.ReflectBackToSender(classmateRig != null ? classmateRig.transform : null,
                returnSeconds: storyDrivenMode ? ReflectionSeconds : 0f);
            if (storyDrivenMode)
            {
                _hit = Time.time;
                _sound?.Reflect();
                _sound?.Impact(center, PreciseGuard);
                HandMagic.Burst(center);
                StartCoroutine(CompleteRound1AndStartRound2Routine());
                return true;
            }
            if (baguaReflectBurstVfx != null) baguaReflectBurstVfx.Play();
            if (sfxSource != null && sfxBaguaReflect != null) sfxSource.PlayOneShot(sfxBaguaReflect);
            spectatorCamera?.TriggerShake(0.25f, 0.04f);
            StartCoroutine(CompleteRound1AndStartRound2Routine());
            return true;
        }

        private IEnumerator CompleteRound1AndStartRound2Routine()
        {
            _baguaShieldActive = false;
            if (storyDrivenMode)
            {
                // 由 DefenseDuelStoryDirector 播完 D02 后再开启第 2 轮
                CurrentPhase = DefenseDuelPhase.WaitingForIntro;
                OnRound1Reflected?.Invoke();
                StoryPlayback.Active?.Hint(PreciseGuard ? "精准反弹" : "格挡成功");
                float age = _hit - _guardOpened;
                while (Time.time - _hit < ReflectionSeconds + .11f)
                {
                    float t = Time.time - _hit;
                    float f = Mathf.Clamp01(t / ReflectionSeconds);
                    var target = _caster.StoryLaunchPoint;
                    var axis = (target-headCamera.position).normalized;
                    var center = headCamera.position+axis*EnemyDuelCaster.GuardDepth;
                    if (baguaShieldVisual) baguaShieldVisual.transform.position = _caster.GuardPoint(_shieldOffset);
                    _trace?.Illuminate(age+t, t, PreciseGuard);
                    var pos = Vector3.Lerp(center,target,f) +
                        (Vector3.Cross(Vector3.up,axis)*.56f - Vector3.up*.22f)*Mathf.Sin(f*Mathf.PI);
                    if (_caster.StoryProjectile) _caster.StoryProjectile.transform.position = pos;
                    _fire?.Spell(headCamera,target,center,pos,Time.time-_fired,t,PreciseGuard);
                    yield return null;
                }
                _fire?.Clear();
                if (baguaShieldVisual != null) baguaShieldVisual.SetActive(false);
                yield break;
            }

            yield return new WaitForSeconds(0.55f);

            classmateRig?.PerformAction("Knockback", disableLookAt: true);
            if (baguaShieldVisual != null) baguaShieldVisual.SetActive(false);

            yield return new WaitForSeconds(1.2f);

            // 进入第 2 轮：教授上场开盾 + 显示空中画符引导轨
            EnterRound2Offense();
        }

        private void HandleTalismanLaunched(SpellProjectile talisman)
        {
            if (CurrentPhase == DefenseDuelPhase.Round2_OffenseVsProfessor)
            {
                _activeThunderTalisman = talisman;
                if (storyDrivenMode)
                {
                    _wave = default;
                    talismanDrawer.SetStoryInput(false);
                    if (professorBarrierShield) StartCoroutine(ThrowAndStrike(talisman));
                }
            }
        }

        private void RenderWard(Transform paper, float charge, float strike)
        {
            float age = Time.time - _opened;
            // Keep the charged paper legible for the first part of the discharge.
            float fracture = strike < DischargeHold ? -1 : strike - DischargeHold;
            _ward?.Render(Mathf.Max(0,age-.42f),charge,fracture);
            _fire?.Thunder(headCamera, professorBarrierShield.transform, _wandTip, paper,
                age,charge,strike,talismanDrawer,_wave,ThunderBoosted);
        }

        private IEnumerator ThrowAndStrike(SpellProjectile talisman)
        {
            _throwing = true;
            _sound?.Throw();
            talisman.enabled = false;
            var sheet = talisman.transform;
            var shield = professorBarrierShield.transform;
            var from = sheet.position;
            var attitude = sheet.rotation;
            float duration = Mathf.Clamp(Vector3.Distance(from,shield.position)/5.4f, .36f,.59f);
            float start = Time.time;
            // Ease into contact without letting the projectile overshoot the curved glass.
            while (Time.time - start < duration)
            {
                float t = (Time.time-start)/duration;
                float lift = Mathf.Sin(t*Mathf.PI);
                sheet.position = Vector3.Lerp(from,WardContact(shield), t*(1.3f-.3f*t))
                    + (Vector3.up*.27f+shield.right*.087f)*lift;
                sheet.rotation = Quaternion.Slerp(attitude,Quaternion.LookRotation(-shield.forward),t)
                    * Quaternion.Euler(-16f*lift, 28f*lift, -26f*lift);
                RenderWard(sheet,-1,-1);
                yield return null;
            }
            _sound?.Charge();
            float contact = Time.time;
            var sparks = sheet.GetComponentInChildren<ParticleSystem>();
            if (sparks) sparks.Stop(true,ParticleSystemStopBehavior.StopEmitting);
            while (Time.time-contact < ChargeSeconds)
            {
                sheet.SetPositionAndRotation(WardContact(shield),Quaternion.LookRotation(-shield.forward));
                talismanDrawer.Energize((Time.time-contact)/ChargeSeconds);
                RenderWard(sheet,Time.time-contact,-1);
                yield return null;
            }
            _sound?.Strike();
            _sound?.Shatter(WardContact(shield));
            HandMagic.Burst(WardContact(shield));
            float strike = Time.time;
            talismanDrawer.Energize(1f);
            while (Time.time-strike < DischargeHold)
            {
                sheet.SetPositionAndRotation(WardContact(shield),Quaternion.LookRotation(-shield.forward));
                RenderWard(sheet,Time.time-contact,Time.time-strike);
                yield return null;
            }
            Destroy(talisman.gameObject);
            _activeThunderTalisman = null;
            while (Time.time-strike < DischargeHold+.24f)
            {
                RenderWard(null,Time.time-contact,Time.time-strike);
                yield return null;
            }

            // Let the professor react through the opening as the last shards
            // drift away. The D03 video and the splinters share the same pan.
            CurrentPhase = DefenseDuelPhase.WaitingForIntro;
            OnRound2ShieldBroken?.Invoke();
            while (Time.time-strike < DischargeHold+.85f)
            {
                RenderWard(null,Time.time-contact,Time.time-strike);
                yield return null;
            }
            _fire?.Clear();
            _throwing = false;
            professorBarrierShield.SetActive(false);
            talismanDrawer.SetGuideVisible(false);
            talismanDrawer.SetOverrideHomingTarget(null);
        }

        private void CheckThunderTalismanHitShield()
        {
            if (_activeThunderTalisman == null) return;

            Vector3 shieldPos = professorBarrierShield != null
                ? professorBarrierShield.transform.position
                : (professorRig != null ? professorRig.transform.position + Vector3.up * 1.2f : Vector3.zero);

            if (Vector3.Distance(_activeThunderTalisman.transform.position, shieldPos) <= (storyDrivenMode ? 0.35f : 0.95f))
            {
                StartCoroutine(BreakProfessorShieldAndDropWandRoutine());
            }
        }

        private IEnumerator BreakProfessorShieldAndDropWandRoutine()
        {
            CurrentPhase = storyDrivenMode
                ? DefenseDuelPhase.WaitingForIntro
                : DefenseDuelPhase.ReturnProfessorWand;

            Vector3 breakPos = professorBarrierShield != null
                ? professorBarrierShield.transform.position
                : (professorRig != null ? professorRig.transform.position + Vector3.up * 1.2f : transform.position);

            if (storyDrivenMode)
            {
                // Missing scene references must not strand a replay.
                _fire?.Clear();
                if (professorBarrierShield) professorBarrierShield.SetActive(false);
                if (_activeThunderTalisman) Destroy(_activeThunderTalisman.gameObject);
                talismanDrawer?.SetGuideVisible(false);
                talismanDrawer?.SetStoryInput(false);
                OnRound2ShieldBroken?.Invoke();
                yield break;
            }
            if (professorBarrierShield != null) professorBarrierShield.SetActive(false);
            if (_activeThunderTalisman != null) Destroy(_activeThunderTalisman.gameObject);
            _activeThunderTalisman = null;
            if (thunderBreakVfxPrefab != null)
            {
                var vfx = Instantiate(thunderBreakVfxPrefab, breakPos, Quaternion.identity);
                Destroy(vfx, 3.5f);
            }

            if (sfxSource != null && sfxShieldShatterThunder != null) sfxSource.PlayOneShot(sfxShieldShatterThunder);
            spectatorCamera?.TriggerShake(0.40f, 0.08f);
            professorRig?.PerformAction("WandDisarmed");
            if (talismanDrawer != null)
            {
                talismanDrawer.SetGuideVisible(false);
                talismanDrawer.SetOverrideHomingTarget(null);
            }

            // 非 Story 模式下：魔杖飞落至玩家前方地面，方便裸手捡起递还
            if (professorHandReceiveTarget != null) professorHandReceiveTarget.gameObject.SetActive(true);
            if (droppedWandTransform != null)
            {
                droppedWandTransform.gameObject.SetActive(true);
                Vector3 targetLand = wandDropLandingSpot != null
                    ? wandDropLandingSpot.position
                    : (headCamera != null ? headCamera.position + headCamera.forward * 1.1f + Vector3.down * 1.0f : breakPos);

                Vector3 start = breakPos;
                float t = 0f;
                while (t < 0.6f)
                {
                    t += Time.deltaTime;
                    float k = t / 0.6f;
                    Vector3 arc = Vector3.Lerp(start, targetLand, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.65f);
                    droppedWandTransform.position = arc;
                    droppedWandTransform.Rotate(Vector3.right * (420f * Time.deltaTime));
                    yield return null;
                }
            }
        }

        private void UpdateWandPickAndReturn()
        {
            if (_offered || handDetector == null || droppedWandTransform == null) return;

            if (!_holdingWand)
            {
                bool right = handDetector.IsRightPinching && handDetector.IsRightHandTracked &&
                    Vector3.Distance(handDetector.RightPinchPoint, droppedWandTransform.position) <= wandGrabRadius;
                bool left = handDetector.IsLeftPinching && handDetector.IsLeftHandTracked &&
                    Vector3.Distance(handDetector.LeftPinchPoint, droppedWandTransform.position) <= wandGrabRadius;
                if (!right && !left) return;
                _rightHoldsWand = right;
                _holdingWand = true;
                _handoffDuration = 0f;
                _untracked = 0f;
                _pinchStart = right ? handDetector.RightPinchPoint : handDetector.LeftPinchPoint;
                if (storyDrivenMode) StoryPlayback.Active?.Hint("抬手向右递");
            }

            bool tracked = _rightHoldsWand ? handDetector.IsRightHandTracked : handDetector.IsLeftHandTracked;
            if (!tracked && (_untracked += Time.deltaTime) < .18f) return;
            _untracked = 0f;
            if (!tracked || !HandPinching())
            {
                _holdingWand = false;
                if (storyDrivenMode) StoryPlayback.Active?.Hint("重新捏住魔杖");
                return;
            }

            Vector3 pinch = _rightHoldsWand ? handDetector.RightPinchPoint : handDetector.LeftPinchPoint;
            Vector3 receive = professorHandReceiveTarget != null ? professorHandReceiveTarget.position :
                (professorRig != null ? professorRig.transform.position + Vector3.up * 1.1f : Vector3.zero);
            float smooth = 1f - Mathf.Exp(-20f * Time.deltaTime);
            if (!storyDrivenMode)
            {
                droppedWandTransform.position = Vector3.Lerp(droppedWandTransform.position, pinch, smooth);
                if (Vector3.Distance(receive, droppedWandTransform.position) <= wandReturnRadius) CompleteWandReturn();
                return;
            }

            // Use displacement from the actual pinch, even for a distant grab.
            // A stationary pinch anywhere in the pickup radius cannot offer the wand.
            Vector3 move = pinch - _pinchStart;
            Vector3 landing = wandDropLandingSpot ? wandDropLandingSpot.position : _pinchStart;
            Vector3 toward = Vector3.ProjectOnPlane(receive - landing, Vector3.up).normalized;
            float reach = Vector3.Dot(move, toward);
            // Keep the model gripped at the pinch, even when the reach is short.
            // Limit descent into the filmed table, independent of the grab radius.
            droppedWandTransform.position = new Vector3(pinch.x, Mathf.Max(pinch.y,landing.y),pinch.z);
            HandMagic.Link(pinch, receive, .48f);
            Vector3 handle = receive - droppedWandTransform.position;
            if (handle.sqrMagnitude > .001f)
                droppedWandTransform.rotation = Quaternion.Slerp(droppedWandTransform.rotation,
                    Quaternion.LookRotation(handle), smooth * Mathf.Clamp01(move.magnitude / .12f));

            _handoffDuration = reach >= .10f && move.y >= .055f ? _handoffDuration + Time.deltaTime : 0f;
            if (_handoffDuration >= .13f) OfferWand(true);
        }

        private bool HandPinching() => _rightHoldsWand ? handDetector.IsRightPinching : handDetector.IsLeftPinching;

        private void OfferWand(bool byHand)
        {
            if (!storyDrivenMode) { CompleteWandReturn(); return; }
            if (_offered) return;
            _offered = true;
            _fire?.Clear();
            if (byHand) HandMagic.Burst(droppedWandTransform.position);
            _holdingWand = byHand;
            OnWandOffered?.Invoke();
        }

        internal bool StillHoldingWand()
        {
            if (!WaitingForRelease || !handDetector) return false;
            bool tracked = _rightHoldsWand ? handDetector.IsRightHandTracked : handDetector.IsLeftHandTracked;
            // Once the professor has closed his hand it is safe to finish if tracking is lost.
            _untracked = tracked ? 0f : _untracked + Time.unscaledDeltaTime;
            return tracked ? HandPinching() : _untracked < .65f;
        }

        internal void CompleteWandReturn()
        {
            if (CurrentPhase != DefenseDuelPhase.ReturnProfessorWand) return;
            CurrentPhase = DefenseDuelPhase.Completed;
            _holdingWand = false;
            if (droppedWandTransform != null) droppedWandTransform.gameObject.SetActive(false);
            if (storyDrivenMode && StoryPlayback.Active) StoryPlayback.Active.RaisedHint = false;
            if (professorHandReceiveTarget != null) professorHandReceiveTarget.gameObject.SetActive(false);

            if (sfxSource != null && sfxWandReturned != null) sfxSource.PlayOneShot(sfxWandReturned);
            if (!storyDrivenMode) professorRig?.PerformAction("ReceiveWandAndStamp");

            if (storyDrivenMode)
            {
                // 由 DefenseDuelStoryDirector 播放 D04（教授接棒赞许鼓掌）并在结尾触发高清成绩单盖章
                OnWandReturned?.Invoke();
            }
            else
            {
                reportCard?.AwardStamp(1); // 防御课第 2 枚 S 级印章
            }
        }
    }
}
