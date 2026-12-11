using System;
using UnityEngine;
using TaoistMagicAcademy.Core;

namespace TaoistMagicAcademy.Level2
{
    /// <summary>
    /// 挂在黄符飞弹或对手魔杖光弹上的轻量化投射物组件：
    /// 支持轻微磁吸追踪与 v3 八卦盾反弹（ReflectBackToSender）。
    /// </summary>
    public class SpellProjectile : MonoBehaviour
    {
        public bool isTaoistTalisman = true;
        public float speed = 11f;
        public float homingStrength = 5.0f;
        public float lifeTime = 5f;
        public GameObject impactVfxPrefab;
        public AudioClip impactSfx;

        public Transform SenderRoot { get; set; }
        public bool WasReflected { get; private set; }

        private Transform _homingTarget;
        private Vector3 _moveDir;

        public void Launch(Vector3 direction, Transform homingTarget = null, Transform senderRoot = null)
        {
            _moveDir = direction.normalized;
            _homingTarget = homingTarget;
            if (senderRoot != null) SenderRoot = senderRoot;
            Destroy(gameObject, lifeTime);
        }

        public void ReflectBackToSender(Transform fallbackTarget = null, float reflectedSpeedMultiplier = 1.45f)
        {
            if (WasReflected) return;
            WasReflected = true;
            isTaoistTalisman = true;
            speed *= reflectedSpeedMultiplier;
            homingStrength = 9.0f;

            Transform target = SenderRoot != null ? SenderRoot : fallbackTarget;
            _homingTarget = target;
            _moveDir = target != null
                ? (target.position + Vector3.up * 1.1f - transform.position).normalized
                : -_moveDir;
        }

        private void Update()
        {
            if (_homingTarget != null)
            {
                Vector3 toTarget = (_homingTarget.position - transform.position).normalized;
                _moveDir = Vector3.Slerp(_moveDir, toTarget, Time.deltaTime * homingStrength).normalized;
            }

            transform.position += _moveDir * (speed * Time.deltaTime);
            if (_moveDir.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(_moveDir);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            var otherSpell = other.GetComponent<SpellProjectile>();
            if (otherSpell != null && otherSpell.isTaoistTalisman != isTaoistTalisman)
            {
                SpawnImpact((transform.position + other.transform.position) * 0.5f);
                Destroy(otherSpell.gameObject);
                Destroy(gameObject);
            }
        }

        public void SpawnImpact(Vector3 pos)
        {
            if (impactVfxPrefab != null)
            {
                var vfx = Instantiate(impactVfxPrefab, pos, Quaternion.identity);
                Destroy(vfx, 3.5f);
            }
            if (impactSfx != null)
            {
                AudioSource.PlayClipAtPoint(impactSfx, pos, 1f);
            }
        }
    }

    /// <summary>
    /// v3 第二关空中引导画符 + 推掌/捏推自动锁敌发射天雷符：
    /// - 保留 v2 剑指空中画符与推掌发射
    /// - 新增 v3 特性：可显示空中半透明符箓引导轨；支持锁定教授护盾目标；支持画符后“捏合松手前推”或“推掌”双方式发射防丢帧
    /// </summary>
    public class AirTalismanDrawer : MonoBehaviour
    {
        [Header("核心引用")]
        [SerializeField] private ShotTriggerBus triggerBus;
        [SerializeField] private TaoistHandPoseDetector handDetector;
        [SerializeField] private Transform headCamera;

        [Header("金光画符笔锋与黄符 Prefab")]
        [SerializeField] private TrailRenderer brushTrail;
        [SerializeField] private GameObject talismanGuideOverlay;
        [SerializeField] private GameObject talismanProjectilePrefab;
        [SerializeField] private float requiredDrawLength = 0.18f;
        [SerializeField] private float talismanFloatDistance = 0.52f;

        [Header("v3 发射与锁敌配置")]
        [Tooltip("若指定（例如第 2 轮教授护盾），天雷符优先自动锁向该目标")]
        [SerializeField] private Transform overrideHomingTarget;
        [SerializeField] private bool allowPinchReleaseLaunch = true;

        [Header("音效")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip sfxTalismanFormed;
        [SerializeField] private AudioClip sfxTalismanLaunched;

        public event Action<SpellProjectile> OnTalismanLaunched;

        private bool _isDrawing;
        private float _accumulatedLength;
        private Vector3 _lastTipPos;
        private GameObject _readyTalismanObj;
        private bool _pinchGrabbedReadyTalisman;

        public void SetOverrideHomingTarget(Transform target)
        {
            overrideHomingTarget = target;
        }

        public void SetGuideVisible(bool visible)
        {
            if (talismanGuideOverlay != null) talismanGuideOverlay.SetActive(visible);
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
            if (brushTrail != null) brushTrail.emitting = false;
        }

        private void Update()
        {
            if (handDetector == null || headCamera == null) return;

            if (_readyTalismanObj != null)
            {
                Vector3 hoverPos = headCamera.position + headCamera.forward * talismanFloatDistance + Vector3.down * 0.04f;
                _readyTalismanObj.transform.position = Vector3.Lerp(_readyTalismanObj.transform.position, hoverPos, Time.deltaTime * 10f);
                _readyTalismanObj.transform.rotation = Quaternion.LookRotation(headCamera.forward, Vector3.up);

                // v3 大纲适配：画完符后允许“食指拇指一捏再松手/微推”丢出天雷符（自带锁敌，不怕扔歪）
                if (allowPinchReleaseLaunch)
                {
                    if (handDetector.IsRightPinching)
                    {
                        _pinchGrabbedReadyTalisman = true;
                    }
                    else if (_pinchGrabbedReadyTalisman)
                    {
                        _pinchGrabbedReadyTalisman = false;
                        LaunchReadyTalisman();
                    }
                }
                return;
            }

            if (handDetector.IsRightSwordFinger)
            {
                Vector3 tipPos = handDetector.SmoothedRightIndexTipPos;
                if (!_isDrawing)
                {
                    _isDrawing = true;
                    _accumulatedLength = 0f;
                    _lastTipPos = tipPos;
                    if (brushTrail != null)
                    {
                        brushTrail.transform.position = tipPos;
                        brushTrail.Clear();
                        brushTrail.emitting = true;
                    }
                }
                else
                {
                    float stepDist = Vector3.Distance(tipPos, _lastTipPos);
                    // 过滤极小噪声与瞬移跳变，保持笔锋丝滑连贯
                    if (stepDist > 0.002f && stepDist < 0.35f)
                    {
                        _accumulatedLength += stepDist;
                    }
                    _lastTipPos = tipPos;
                    if (brushTrail != null) brushTrail.transform.position = tipPos;

                    if (_accumulatedLength >= requiredDrawLength)
                    {
                        SpawnReadyTalisman(tipPos);
                    }
                }
            }
            else if (_isDrawing)
            {
                _isDrawing = false;
                if (brushTrail != null) brushTrail.emitting = false;
            }
        }

        private void HandleBusAction(ShotAction action, string source)
        {
            if (action == ShotAction.ForceSpawnTalisman && _readyTalismanObj == null && headCamera != null)
            {
                SpawnReadyTalisman(headCamera.position + headCamera.forward * talismanFloatDistance);
            }
            else if (action == ShotAction.PalmPush && _readyTalismanObj != null)
            {
                _pinchGrabbedReadyTalisman = false;
                LaunchReadyTalisman();
            }
        }

        private void SpawnReadyTalisman(Vector3 spawnPos)
        {
            _isDrawing = false;
            _pinchGrabbedReadyTalisman = false;
            if (brushTrail != null) brushTrail.emitting = false;
            SetGuideVisible(false);
            if (talismanProjectilePrefab == null) return;

            _readyTalismanObj = Instantiate(talismanProjectilePrefab, spawnPos, Quaternion.LookRotation(headCamera.forward));
            if (sfxSource != null && sfxTalismanFormed != null) sfxSource.PlayOneShot(sfxTalismanFormed);
        }

        private void LaunchReadyTalisman()
        {
            var proj = _readyTalismanObj.GetComponent<SpellProjectile>();
            Transform target = overrideHomingTarget != null ? overrideHomingTarget : FindNearestIncomingWesternSpell();

            if (proj != null)
            {
                proj.Launch(headCamera.forward, target);
                OnTalismanLaunched?.Invoke(proj);
            }
            else
            {
                Destroy(_readyTalismanObj, 3f);
            }

            _readyTalismanObj = null;
            if (sfxSource != null && sfxTalismanLaunched != null) sfxSource.PlayOneShot(sfxTalismanLaunched);
        }

        private Transform FindNearestIncomingWesternSpell()
        {
            var allSpells = FindObjectsByType<SpellProjectile>(FindObjectsSortMode.None);
            Transform best = null;
            float bestDist = float.MaxValue;

            for (int i = 0; i < allSpells.Length; i++)
            {
                if (allSpells[i].isTaoistTalisman) continue;
                float d = Vector3.Distance(headCamera.position, allSpells[i].transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = allSpells[i].transform;
                }
            }
            return best;
        }
    }
}
