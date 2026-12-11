using System.Collections;
using UnityEngine;
using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.NPC;

namespace TaoistMagicAcademy.Level2
{
    /// <summary>
    /// v2 第二关 Part 2：视线/眼动锁敌八卦阵 + 额前举剑指压暗礼堂聚雷 + 起始下劈降下五雷正法。
    /// 统一接入 ShotTriggerBus（零旧版键盘 API），联动 SmoothSpectatorCamera 震屏与黑袍对手击飞。
    /// </summary>
    public class SkyThunderStrike : MonoBehaviour
    {
        [Header("核心引用")]
        [SerializeField] private ShotTriggerBus triggerBus;
        [SerializeField] private TaoistHandPoseDetector handDetector;
        [Tooltip("若有 PICO Eye Gaze Transform 可直接拖入，否则拖入 Main Camera")]
        [SerializeField] private Transform gazeRayOrigin;
        [SerializeField] private SmoothSpectatorCamera spectatorCamera;

        [Header("对手锁定与八卦阵")]
        [SerializeField] private Transform enemyTargetRoot;
        [SerializeField] private NpcDirectorRig enemyNpcRig;
        [SerializeField] private Transform baguaReticleDecal;
        [SerializeField] private float lockMaxAngleDegrees = 42f;

        [Header("聚雷与天雷特效")]
        [SerializeField] private ParticleSystem handChargeLightningVfx;
        [SerializeField] private GameObject skyThunderBoltPrefab;
        [SerializeField] private Light hallAmbientDirectionalLight;
        [SerializeField] private Light thunderFlashLight;
        [SerializeField] private float requiredChargeDuration = 0.20f;

        [Header("大片音效")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip sfxThunderCharge;
        [SerializeField] private AudioClip sfxThunderBoom;
        [SerializeField] private AudioClip sfxEnemyKnockback;

        private bool _isTargetLocked;
        private bool _isCharging;
        private float _chargeTimer;
        private float _originalLightIntensity = 1f;
        private bool _strikeInProgress;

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
            if (gazeRayOrigin == null && Camera.main != null) gazeRayOrigin = Camera.main.transform;
            if (hallAmbientDirectionalLight != null) _originalLightIntensity = hallAmbientDirectionalLight.intensity;
            if (thunderFlashLight != null) thunderFlashLight.intensity = 0f;
            if (baguaReticleDecal != null) baguaReticleDecal.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_strikeInProgress) return;

            UpdateGazeTargetLock();
            UpdateChargeVisuals();
        }

        private void HandleBusAction(ShotAction action, string source)
        {
            if (_strikeInProgress) return;

            switch (action)
            {
                case ShotAction.PointUpStart:
                    BeginCharging();
                    break;

                case ShotAction.PointUpEnd:
                    EndChargingVisuals();
                    break;

                case ShotAction.ThunderSlash:
                    // 脚踏/回放直接劈雷，或手势满足最短蓄力时长即劈雷
                    if (source != "Gesture" || _chargeTimer >= requiredChargeDuration)
                    {
                        StartCoroutine(ExecuteThunderStrike());
                    }
                    break;
            }
        }

        private void UpdateGazeTargetLock()
        {
            if (enemyTargetRoot == null) return;

            Vector3 enemyAimPoint = enemyTargetRoot.position + Vector3.up * 1.1f;
            bool lockedByGaze = false;
            if (gazeRayOrigin != null)
            {
                Vector3 toEnemy = (enemyAimPoint - gazeRayOrigin.position).normalized;
                lockedByGaze = Vector3.Angle(gazeRayOrigin.forward, toEnemy) <= lockMaxAngleDegrees;
            }

            bool lockedByHandPoint = false;
            if (handDetector != null && handDetector.IsRightHandTracked &&
                (handDetector.IsRightSwordFinger || handDetector.IsRightPointingUp))
            {
                Vector3 handToEnemy = (enemyAimPoint - handDetector.SmoothedRightIndexTipPos).normalized;
                lockedByHandPoint = Vector3.Angle(handDetector.SmoothedRightPointDir, handToEnemy) <= lockMaxAngleDegrees;
            }

            _isTargetLocked = lockedByGaze || lockedByHandPoint;

            if (baguaReticleDecal != null)
            {
                baguaReticleDecal.gameObject.SetActive(_isTargetLocked || _isCharging);
                if (baguaReticleDecal.gameObject.activeSelf)
                {
                    baguaReticleDecal.position = enemyTargetRoot.position + Vector3.up * 0.03f;
                    baguaReticleDecal.Rotate(Vector3.up * (55f * Time.deltaTime));
                }
            }
        }

        private void BeginCharging()
        {
            _isCharging = true;
            _chargeTimer = 0f;
            if (handChargeLightningVfx != null && !handChargeLightningVfx.isPlaying)
            {
                handChargeLightningVfx.Play();
            }
            if (sfxSource != null && sfxThunderCharge != null)
            {
                sfxSource.PlayOneShot(sfxThunderCharge);
            }
        }

        private void EndChargingVisuals()
        {
            _isCharging = false;
            if (handChargeLightningVfx != null && handChargeLightningVfx.isPlaying)
            {
                handChargeLightningVfx.Stop();
            }
        }

        private void UpdateChargeVisuals()
        {
            if (_isCharging)
            {
                _chargeTimer += Time.deltaTime;
                if (handChargeLightningVfx != null && handDetector != null)
                {
                    handChargeLightningVfx.transform.position = handDetector.SmoothedRightIndexTipPos;
                }
                if (hallAmbientDirectionalLight != null)
                {
                    hallAmbientDirectionalLight.intensity = Mathf.Lerp(
                        hallAmbientDirectionalLight.intensity, _originalLightIntensity * 0.20f, Time.deltaTime * 4f);
                }
            }
            else if (hallAmbientDirectionalLight != null)
            {
                hallAmbientDirectionalLight.intensity = Mathf.Lerp(
                    hallAmbientDirectionalLight.intensity, _originalLightIntensity, Time.deltaTime * 2.5f);
            }
        }

        private IEnumerator ExecuteThunderStrike()
        {
            _strikeInProgress = true;
            EndChargingVisuals();

            Vector3 strikePos = enemyTargetRoot != null ? enemyTargetRoot.position : transform.position + transform.forward * 6f;

            if (skyThunderBoltPrefab != null)
            {
                var bolt = Instantiate(skyThunderBoltPrefab, strikePos, Quaternion.identity);
                Destroy(bolt, 4f);
            }

            if (sfxSource != null && sfxThunderBoom != null) sfxSource.PlayOneShot(sfxThunderBoom);
            if (spectatorCamera != null) spectatorCamera.TriggerShake(0.45f, 0.09f);

            // 天雷瞬间爆闪
            if (thunderFlashLight != null)
            {
                thunderFlashLight.transform.position = strikePos + Vector3.up * 3f;
                thunderFlashLight.intensity = 10f;
            }

            // 触发黑袍兜帽对手被雷劈飞动作（无多余台词）
            if (enemyNpcRig != null)
            {
                enemyNpcRig.PerformAction("Knockback", sfxEnemyKnockback, disableLookAt: true);
            }

            float t = 0f;
            while (t < 0.7f)
            {
                t += Time.deltaTime;
                if (thunderFlashLight != null)
                {
                    thunderFlashLight.intensity = Mathf.Lerp(10f, 0f, t / 0.7f);
                }
                yield return null;
            }

            if (hallAmbientDirectionalLight != null)
            {
                hallAmbientDirectionalLight.intensity = _originalLightIntensity;
            }

            _chargeTimer = 0f;
            _strikeInProgress = false;
        }
    }
}
