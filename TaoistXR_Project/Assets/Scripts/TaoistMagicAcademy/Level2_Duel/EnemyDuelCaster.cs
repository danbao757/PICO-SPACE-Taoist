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
        private DefenseDuelController _duel;
        private float _fired, _flightTime;
        internal const float GuardDepth = .85f;
        public SpellProjectile StoryProjectile { get; private set; }
        public float SecondsToImpact => StoryProjectile ? _flightTime - (Time.time - _fired) : float.PositiveInfinity;
        internal Vector3 StoryLaunchPoint => wandTipPoint != null ? wandTipPoint.position : transform.position;
        internal Vector3 GuardAxis => (StoryLaunchPoint - playerHeadTarget.position).normalized;
        internal Vector3 GuardRight => Vector3.Cross(Vector3.up, GuardAxis).normalized;
        internal Vector3 GuardPoint(float lateral) =>
            playerHeadTarget.position + GuardAxis * GuardDepth + GuardRight * lateral;
        internal Vector3 Contact => GuardPoint(_duel.AttackSide * .325f);
        private bool InStory => _duel != null && _duel.StoryDriven;

        private void Awake()
        {
            _duel = GetComponent<DefenseDuelController>();
        }

        public void PlaceStoryWand(Vector3 position)
        {
            if (wandTipPoint != null) wandTipPoint.position = position;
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
            if (playerHeadTarget == null && Camera.main != null)
            {
                playerHeadTarget = Camera.main.transform;
            }
        }

        private void Update()
        {
            if (InStory)
            {
                if (StoryProjectile != null && !StoryProjectile.WasReflected && playerHeadTarget != null)
                {
                    // Resolve contact in LateUpdate after the shield samples both hands.
                    // The endpoint stays fixed even when a frame straddles impact.
                    PlaceProjectile(Mathf.Clamp01((Time.time - _fired) / _flightTime));
                }
                return;
            }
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
            else if (!InStory && action == ShotAction.EnemyCastSpell)
            {
                CastWesternSpell();
            }
            else if (!InStory && action == ShotAction.ThunderSlash)
            {
                _defeated = true;
            }
        }

        private void PlaceProjectile(float t)
        {
            var bend = GuardRight * (.89f * _duel.AttackSide) +
                       Vector3.up * (_duel.GuardBeats == 2 ? .34f : .11f);
            StoryProjectile.transform.position = Vector3.Lerp(StoryLaunchPoint, Contact, t)
                + bend * Mathf.Sin(Mathf.PI * t);
        }

        public void ResetCaster()
        {
            if (StoryProjectile != null) Destroy(StoryProjectile.gameObject);
            StoryProjectile = null;
            _defeated = false;
            _timer = 0f;
        }

        public void SetProjectileSpeed(float newSpeed)
        {
            projectileSpeed = Mathf.Max(1.0f, newSpeed);
        }

        public void CastWesternSpell()
        {
            if (InStory && (_duel.CurrentPhase != DefenseDuelPhase.Round1_DefenseVsClassmate ||
                            StoryProjectile != null)) return;

            if (_defeated || westernSpellPrefab == null || wandTipPoint == null || playerHeadTarget == null)
                return;

            if (!InStory && enemyNpcRig != null)
            {
                enemyNpcRig.PerformAction("CastSpell", sfxWandFire);
            }

            Vector3 dir = (playerHeadTarget.position - wandTipPoint.position).normalized;
            var obj = Instantiate(westernSpellPrefab, wandTipPoint.position, Quaternion.LookRotation(dir));
            var proj = obj.GetComponent<SpellProjectile>();
            if (proj == null) proj = obj.AddComponent<SpellProjectile>();
            proj.isTaoistTalisman = false;
            proj.speed = projectileSpeed;
            proj.homingStrength = 0f;
            Transform sender = enemyNpcRig != null ? enemyNpcRig.transform : transform;
            if (InStory)
            {
                StoryProjectile = proj;
                sender = wandTipPoint;
                _fired = Time.time;
                _flightTime = _duel.GuardBeats switch
                {
                    0 => Mathf.Max(.95f, (Vector3.Distance(StoryLaunchPoint, playerHeadTarget.position) - GuardDepth) / projectileSpeed),
                    1 => .78f,
                    _ => .86f
                };
                // Only keep projectile identity and lifetime. The story renderer
                // follows its path instead of the green sphere and square sprites.
                foreach (Transform child in obj.transform) child.gameObject.SetActive(false);
                if (obj.TryGetComponent<Collider>(out var hitbox)) hitbox.enabled = false;
                proj.enabled = false;
                _duel.OnSpellCast();
            }
            proj.Launch(dir, null, sender);
        }
    }
}
