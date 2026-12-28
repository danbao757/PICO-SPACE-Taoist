using UnityEngine;

namespace TaoistMagicAcademy.NPC
{
    /// <summary>
    /// v2 精简版大片 NPC 导演控制器（服务第二关兜帽决斗者 & 第三关远景扫帚同学）：
    /// 彻底移除 ARKit 52 Blendshapes、眨眼与 uLipSync 依赖，
    /// 专注：头部/身体 LookAt 盯人 + Mixamo 动作切换 + 简短音效/施法声播放。
    /// 注意：在 Animator Controller 的 Base Layer 勾选 IK Pass 才能生效 OnAnimatorIK。
    /// </summary>
    [RequireComponent(typeof(Animator))]
    [RequireComponent(typeof(AudioSource))]
    public class NpcDirectorRig : MonoBehaviour
    {
        [Header("盯人追踪目标")]
        [SerializeField] private Transform playerHead;
        [Range(0f, 1f)] [SerializeField] private float lookAtWeight = 0.85f;
        [Range(0f, 1f)] [SerializeField] private float bodyLookWeight = 0.25f;
        [Range(0f, 1f)] [SerializeField] private float headLookWeight = 0.85f;

        private Animator _animator;
        private AudioSource _audioSource;
        private bool _lookAtEnabled = true;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _audioSource = GetComponent<AudioSource>();
            _audioSource.spatialBlend = 1f;
        }

        private void Start()
        {
            if (playerHead == null && Camera.main != null)
            {
                playerHead = Camera.main.transform;
            }
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (_animator == null || playerHead == null || !_lookAtEnabled) return;

            _animator.SetLookAtWeight(lookAtWeight, bodyLookWeight, headLookWeight, 0f, 0.5f);
            _animator.SetLookAtPosition(playerHead.position);
        }

        /// <summary>一键触发 Mixamo 动作与可选短音效（如魔杖破空声、重摔声）</summary>
        public void PerformAction(string animatorTrigger, AudioClip sfxClip = null, bool disableLookAt = false)
        {
            if (disableLookAt) _lookAtEnabled = false;

            if (!string.IsNullOrEmpty(animatorTrigger) && _animator != null &&
                _animator.isActiveAndEnabled && _animator.runtimeAnimatorController != null)
            {
                _animator.SetTrigger(animatorTrigger);
            }

            if (sfxClip != null && _audioSource != null && _audioSource.isActiveAndEnabled)
            {
                _audioSource.PlayOneShot(sfxClip);
            }
        }

        public void SetLookAtEnabled(bool enabled)
        {
            _lookAtEnabled = enabled;
        }
    }
}
