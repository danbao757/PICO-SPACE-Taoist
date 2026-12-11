using System.Collections;
using UnityEngine;
using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.NPC;

namespace TaoistMagicAcademy.Level2
{
    public enum DefenseDuelPhase
    {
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
    public class DefenseDuelController : MonoBehaviour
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

        [Header("音效")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip sfxBaguaUnfold;
        [SerializeField] private AudioClip sfxBaguaReflect;
        [SerializeField] private AudioClip sfxShieldShatterThunder;
        [SerializeField] private AudioClip sfxWandReturned;

        public DefenseDuelPhase CurrentPhase { get; private set; } = DefenseDuelPhase.Round1_DefenseVsClassmate;

        private bool _baguaShieldActive;
        private float _baguaTimer;
        private bool _holdingWand;
        private SpellProjectile _activeThunderTalisman;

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
            CurrentPhase = DefenseDuelPhase.Round1_DefenseVsClassmate;
            _baguaShieldActive = false;
            _holdingWand = false;
            _activeThunderTalisman = null;

            if (baguaShieldVisual != null) baguaShieldVisual.SetActive(false);
            if (professorBarrierShield != null) professorBarrierShield.SetActive(false);
            if (droppedWandTransform != null) droppedWandTransform.gameObject.SetActive(false);
            if (talismanDrawer != null)
            {
                talismanDrawer.SetGuideVisible(false);
                talismanDrawer.SetOverrideHomingTarget(null);
            }
        }

        private void Update()
        {
            if (CurrentPhase == DefenseDuelPhase.Round1_DefenseVsClassmate && _baguaShieldActive)
            {
                UpdateBaguaShield();
            }
            else if (CurrentPhase == DefenseDuelPhase.Round2_OffenseVsProfessor)
            {
                CheckThunderTalismanHitShield();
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
                ResetDuel();
                return;
            }

            if (action == ShotAction.BaguaReflectShield && CurrentPhase == DefenseDuelPhase.Round1_DefenseVsClassmate)
            {
                ActivateBaguaShield();
            }
            else if (action == ShotAction.ThunderSlash && CurrentPhase == DefenseDuelPhase.Round2_OffenseVsProfessor)
            {
                // 脚踏/下劈兜底直接破盾掉魔杖
                StartCoroutine(BreakProfessorShieldAndDropWandRoutine());
            }
        }

        private void ActivateBaguaShield()
        {
            _baguaShieldActive = true;
            _baguaTimer = baguaShieldActiveDuration;
            if (baguaShieldVisual != null) baguaShieldVisual.SetActive(true);
            if (sfxSource != null && sfxBaguaUnfold != null) sfxSource.PlayOneShot(sfxBaguaUnfold);
        }

        private void UpdateBaguaShield()
        {
            _baguaTimer -= Time.deltaTime;
            if (headCamera != null && baguaShieldVisual != null)
            {
                Vector3 flatForward = Vector3.ProjectOnPlane(headCamera.forward, Vector3.up).normalized;
                baguaShieldVisual.transform.position = headCamera.position + flatForward * 0.85f + Vector3.down * 0.12f;
                baguaShieldVisual.transform.rotation = Quaternion.LookRotation(flatForward, Vector3.up);
                baguaShieldVisual.transform.Rotate(Vector3.forward * (90f * Time.deltaTime), Space.Self);
            }

            // 检测并反弹来袭的西式魔咒光弹
            var spells = FindObjectsByType<SpellProjectile>(FindObjectsSortMode.None);
            Vector3 shieldCenter = baguaShieldVisual != null ? baguaShieldVisual.transform.position : headCamera.position;
            for (int i = 0; i < spells.Length; i++)
            {
                var spell = spells[i];
                if (spell.isTaoistTalisman || spell.WasReflected) continue;

                if (Vector3.Distance(spell.transform.position, shieldCenter) <= baguaInterceptRadius)
                {
                    Transform classmateTarget = classmateRig != null ? classmateRig.transform : null;
                    spell.ReflectBackToSender(classmateTarget);
                    if (baguaReflectBurstVfx != null) baguaReflectBurstVfx.Play();
                    if (sfxSource != null && sfxBaguaReflect != null) sfxSource.PlayOneShot(sfxBaguaReflect);
                    spectatorCamera?.TriggerShake(0.25f, 0.04f);

                    StartCoroutine(CompleteRound1AndStartRound2Routine());
                    return;
                }
            }

            if (_baguaTimer <= 0f)
            {
                _baguaShieldActive = false;
                if (baguaShieldVisual != null) baguaShieldVisual.SetActive(false);
            }
        }

        private IEnumerator CompleteRound1AndStartRound2Routine()
        {
            _baguaShieldActive = false;
            yield return new WaitForSeconds(0.55f);

            classmateRig?.PerformAction("Knockback", disableLookAt: true);
            if (baguaShieldVisual != null) baguaShieldVisual.SetActive(false);

            yield return new WaitForSeconds(1.2f);

            // 进入第 2 轮：教授上场开盾 + 显示空中画符引导轨
            CurrentPhase = DefenseDuelPhase.Round2_OffenseVsProfessor;
            professorRig?.PerformAction("RaiseShield");
            if (professorBarrierShield != null) professorBarrierShield.SetActive(true);

            if (talismanDrawer != null)
            {
                talismanDrawer.SetOverrideHomingTarget(
                    professorBarrierShield != null ? professorBarrierShield.transform : professorRig?.transform);
                talismanDrawer.SetGuideVisible(true);
            }
        }

        private void HandleTalismanLaunched(SpellProjectile talisman)
        {
            if (CurrentPhase == DefenseDuelPhase.Round2_OffenseVsProfessor)
            {
                _activeThunderTalisman = talisman;
            }
        }

        private void CheckThunderTalismanHitShield()
        {
            if (_activeThunderTalisman == null) return;

            Vector3 shieldPos = professorBarrierShield != null
                ? professorBarrierShield.transform.position
                : (professorRig != null ? professorRig.transform.position + Vector3.up * 1.2f : Vector3.zero);

            if (Vector3.Distance(_activeThunderTalisman.transform.position, shieldPos) <= 0.95f)
            {
                _activeThunderTalisman.SpawnImpact(shieldPos);
                Destroy(_activeThunderTalisman.gameObject);
                _activeThunderTalisman = null;
                StartCoroutine(BreakProfessorShieldAndDropWandRoutine());
            }
        }

        private IEnumerator BreakProfessorShieldAndDropWandRoutine()
        {
            CurrentPhase = DefenseDuelPhase.ReturnProfessorWand;

            Vector3 breakPos = professorBarrierShield != null
                ? professorBarrierShield.transform.position
                : (professorRig != null ? professorRig.transform.position + Vector3.up * 1.2f : transform.position);

            if (professorBarrierShield != null) professorBarrierShield.SetActive(false);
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

            // 魔杖飞落至玩家前方地面，方便裸手捡起递还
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
            if (handDetector == null || droppedWandTransform == null) return;

            bool pinching = handDetector.IsRightPinching || handDetector.IsLeftPinching;
            Vector3 pinchPos = handDetector.IsRightPinching
                ? handDetector.RightIndexTipPose.position
                : handDetector.LeftIndexTipPose.position;

            if (pinching)
            {
                if (!_holdingWand && Vector3.Distance(pinchPos, droppedWandTransform.position) <= wandGrabRadius)
                {
                    _holdingWand = true;
                }

                if (_holdingWand)
                {
                    droppedWandTransform.position = Vector3.Lerp(droppedWandTransform.position, pinchPos, Time.deltaTime * 16f);

                    Vector3 receivePos = professorHandReceiveTarget != null
                        ? professorHandReceiveTarget.position
                        : (professorRig != null ? professorRig.transform.position + Vector3.up * 1.1f : Vector3.zero);

                    if (Vector3.Distance(droppedWandTransform.position, receivePos) <= wandReturnRadius)
                    {
                        CompleteWandReturn();
                    }
                }
            }
            else
            {
                _holdingWand = false;
            }
        }

        private void CompleteWandReturn()
        {
            CurrentPhase = DefenseDuelPhase.Completed;
            _holdingWand = false;
            if (droppedWandTransform != null) droppedWandTransform.gameObject.SetActive(false);

            if (sfxSource != null && sfxWandReturned != null) sfxSource.PlayOneShot(sfxWandReturned);
            professorRig?.PerformAction("ReceiveWandAndStamp");
            reportCard?.AwardStamp(1); // 防御课第 2 枚 S 级印章
        }
    }
}
