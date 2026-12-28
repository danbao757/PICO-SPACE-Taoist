using UnityEngine;

namespace TaoistMagicAcademy.Level2
{
    /// <summary>
    /// 挂在黄符飞弹或对手魔杖光弹上的轻量化投射物组件（独立文件以保证 Unity Prefab 正确序列化 MonoScript GUID）：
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
        private bool _locked;

        public void Launch(Vector3 direction, Transform homingTarget = null, Transform senderRoot = null,
            bool lockOnTarget = false)
        {
            _moveDir = direction.normalized;
            _homingTarget = homingTarget;
            _locked = lockOnTarget;
            if (senderRoot != null) SenderRoot = senderRoot;
            Destroy(gameObject, lifeTime);
        }

        public void ReflectBackToSender(Transform fallbackTarget = null, float reflectedSpeedMultiplier = 1.45f,
            float returnSeconds = 0f)
        {
            if (WasReflected) return;
            WasReflected = true;
            isTaoistTalisman = true;
            speed *= reflectedSpeedMultiplier;
            homingStrength = 9.0f;

            Transform target = SenderRoot != null ? SenderRoot : fallbackTarget;
            _homingTarget = target;
            if (target != null && returnSeconds > 0f)
            {
                _locked = true;
                speed = Vector3.Distance(transform.position, target.position) / returnSeconds;
            }
            _moveDir = target != null
                ? (target.position + Vector3.up * 1.1f - transform.position).normalized
                : -_moveDir;
        }

        private void Update()
        {
            // 明确锁定护盾或原发射点时不能因转向不足绕飞，也不能在低帧率下穿过目标。
            if (_locked && _homingTarget != null)
            {
                Vector3 delta = _homingTarget.position - transform.position;
                if (delta.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(delta);
                transform.position = Vector3.MoveTowards(transform.position, _homingTarget.position, speed * Time.deltaTime);
                return;
            }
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
}
