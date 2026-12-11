using UnityEngine;
using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.NPC;

namespace TaoistMagicAcademy.Level2
{
    /// <summary>
    /// v2 第二关黑袍兜帽对手施法控制器：
    /// 统一接入 ShotTriggerBus (EnemyCastSpell) 或自动间隔发射翠绿/猩红魔咒光弹，零旧版键盘 API。
    /// </summary>
    public class EnemyDuelCaster : MonoBehaviour
    {
        [Header("核心引用")]
        [SerializeField] private ShotTriggerBus triggerBus;
        [SerializeField] private NpcDirectorRig enemyNpcRig;
        [SerializeField] private Transform wandTipPoint;
        [SerializeField] private Transform playerHeadTarget;

        [Header("西式魔咒光弹")]
        [SerializeField] private GameObject westernSpellPrefab;
        [SerializeField] private float projectileSpeed = 5.0f;
        [SerializeField] private float autoCastInterval = 5.5f;
        [SerializeField] private bool enableAutoCast = false;

        [Header("施法音效")]
        [SerializeField] private AudioClip sfxWandFire;

        private float _timer;
        private bool _defeated;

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
            if (playerHeadTarget == null && Camera.main != null)
            {
                playerHeadTarget = Camera.main.transform;
            }
        }

        private void Update()
        {
            if (_defeated || !enableAutoCast) return;

            _timer += Time.deltaTime;
            if (_timer >= autoCastInterval)
            {
                _timer = 0f;
                CastWesternSpell();
            }
        }

        private void HandleBusAction(ShotAction action, string source)
        {
            if (action == ShotAction.ResetLevel)
            {
                _defeated = false;
                _timer = 0f;
            }
            else if (action == ShotAction.EnemyCastSpell)
            {
                CastWesternSpell();
            }
            else if (action == ShotAction.ThunderSlash)
            {
                _defeated = true;
            }
        }

        public void CastWesternSpell()
        {
            if (_defeated || westernSpellPrefab == null || wandTipPoint == null || playerHeadTarget == null)
                return;

            if (enemyNpcRig != null)
            {
                enemyNpcRig.PerformAction("CastSpell", sfxWandFire);
            }

            Vector3 dir = (playerHeadTarget.position - wandTipPoint.position).normalized;
            var obj = Instantiate(westernSpellPrefab, wandTipPoint.position, Quaternion.LookRotation(dir));
            var proj = obj.GetComponent<SpellProjectile>();
            if (proj != null)
            {
                proj.isTaoistTalisman = false;
                proj.speed = projectileSpeed;
                proj.homingStrength = 0f;
                proj.Launch(dir, null, enemyNpcRig != null ? enemyNpcRig.transform : transform);
            }
        }
    }
}
