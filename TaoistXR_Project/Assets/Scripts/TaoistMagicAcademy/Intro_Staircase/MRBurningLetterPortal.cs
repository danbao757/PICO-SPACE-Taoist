using System;
using System.Collections;
using UnityEngine;
using TaoistMagicAcademy.Core;

namespace TaoistMagicAcademy.Intro
{
    public enum PortalIntroStage
    {
        WaitingForHandCatch,
        OwlLandingAndLetterRead,
        LetterBurningPortalExpand,
        WaitingToWalkThrough,
        EnteredMagicWorld
    }

    /// <summary>
    /// v3 开场 MR 场景控制器（原生 Android MR 透视 APK）：
    /// 1. 伸手入胸前感应区 → 猫头鹰平滑飞落吸附停在手前锚点（避免物理穿模滑步）
    /// 2. 魔法录取信展开悬停眼前，展示双眼 8K 级清晰文字细节
    /// 3. 信纸飞出并自中间自燃溶解（Shader _DissolveAmount），扩开成墙面魔法光圈 Stencil 传送门
    /// 4. 玩家向前迈步穿过传送门阈值后触发 OnPortalCrossed（剪辑转场切入高画质 PCVR 旋转楼梯，支持回头关闭现实画面）
    /// </summary>
    public class MRBurningLetterPortal : MonoBehaviour
    {
        [Header("核心引用")]
        [SerializeField] private ShotTriggerBus triggerBus;
        [SerializeField] private TaoistHandPoseDetector handDetector;
        [SerializeField] private Transform headCamera;

        [Header("猫头鹰与魔法信道具")]
        [SerializeField] private Transform owlTransform;
        [SerializeField] private Transform owlStartPoint;
        [SerializeField] private Vector3 handCatchOffset = new Vector3(0.18f, -0.18f, 0.50f);
        [SerializeField] private float handCatchRadius = 0.28f;
        [SerializeField] private Transform magicLetterTransform;
        [SerializeField] private Renderer letterRenderer;
        [SerializeField] private string dissolveShaderProperty = "_DissolveAmount";

        [Header("墙面光圈传送门（Stencil Mask）")]
        [SerializeField] private Transform portalRingTransform;
        [SerializeField] private ParticleSystem letterBurnFireVfx;
        [SerializeField] private ParticleSystem portalSparkRingVfx;
        [SerializeField] private float portalDistanceFromHead = 1.65f;
        [SerializeField] private float portalFinalScale = 2.4f;
        [SerializeField] private float readDurationBeforeBurn = 4.0f;
        [SerializeField] private float burnExpandDuration = 2.6f;

        [Header("音效")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip sfxOwlWingFlap;
        [SerializeField] private AudioClip sfxLetterBurn;
        [SerializeField] private AudioClip sfxPortalWhoosh;

        public event Action OnPortalCrossed;
        public PortalIntroStage CurrentStage { get; private set; } = PortalIntroStage.WaitingForHandCatch;

        private Vector3 _portalWorldPos;
        private Vector3 _portalForward;
        private bool _stageRunning;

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
            sfxSource = StoryAudio.EnsureSfxSource(this, sfxSource);
            if (sfxOwlWingFlap == null) sfxOwlWingFlap = StoryAudio.LoadSfx("Sfx_OwlWingFlap");
            if (sfxLetterBurn == null) sfxLetterBurn = StoryAudio.LoadSfx("Sfx_LetterBurn");
            if (sfxPortalWhoosh == null) sfxPortalWhoosh = StoryAudio.LoadSfx("Sfx_PortalWhoosh");
            ResetIntro();
        }

        public void ResetIntro()
        {
            StopAllCoroutines();
            _stageRunning = false;
            CurrentStage = PortalIntroStage.WaitingForHandCatch;

            if (owlTransform != null && owlStartPoint != null)
            {
                owlTransform.position = owlStartPoint.position;
                owlTransform.gameObject.SetActive(true);
            }
            if (magicLetterTransform != null) magicLetterTransform.gameObject.SetActive(false);
            if (portalRingTransform != null)
            {
                portalRingTransform.localScale = Vector3.zero;
                portalRingTransform.gameObject.SetActive(false);
            }
            SetLetterDissolve(0f);
        }

        private void Update()
        {
            if (headCamera == null) return;

            if (CurrentStage == PortalIntroStage.WaitingForHandCatch && !_stageRunning)
            {
                CheckHandCatchZone();
            }
            else if (CurrentStage == PortalIntroStage.WaitingToWalkThrough)
            {
                // 检测玩家物理向前迈步穿过传送门平面
                Vector3 toHead = headCamera.position - _portalWorldPos;
                float signedDepth = Vector3.Dot(toHead, _portalForward);
                if (signedDepth > 0.12f)
                {
                    CompletePortalEntry();
                }
            }
        }

        private void HandleBusAction(ShotAction action, string source)
        {
            if (action == ShotAction.ResetLevel)
            {
                ResetIntro();
                return;
            }

            if (action != ShotAction.OpenPortalLetter) return;

            if (CurrentStage == PortalIntroStage.WaitingForHandCatch && !_stageRunning)
            {
                StartCoroutine(RunOwlAndBurnSequence());
            }
            else if (CurrentStage == PortalIntroStage.WaitingToWalkThrough)
            {
                CompletePortalEntry();
            }
        }

        private void CheckHandCatchZone()
        {
            if (handDetector == null) return;
            Vector3 catchWorldCenter = headCamera.TransformPoint(handCatchOffset);

            bool rightIn = handDetector.IsRightHandTracked &&
                           Vector3.Distance(handDetector.RightPalmPose.position, catchWorldCenter) <= handCatchRadius;
            bool leftIn = handDetector.IsLeftHandTracked &&
                          Vector3.Distance(handDetector.LeftPalmPose.position, catchWorldCenter) <= handCatchRadius;

            if (rightIn || leftIn)
            {
                StartCoroutine(RunOwlAndBurnSequence());
            }
        }

        private IEnumerator RunOwlAndBurnSequence()
        {
            _stageRunning = true;
            CurrentStage = PortalIntroStage.OwlLandingAndLetterRead;

            if (sfxSource != null && sfxOwlWingFlap != null) sfxSource.PlayOneShot(sfxOwlWingFlap);

            // 1. 猫头鹰飞向手前稳定锚点（避免跟随高频手抖穿模）
            Vector3 dockPos = headCamera.TransformPoint(handCatchOffset);
            Vector3 startPos = owlTransform != null ? owlTransform.position : dockPos + Vector3.up * 2f;
            float t = 0f;
            while (t < 1.15f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / 1.15f);
                if (owlTransform != null)
                {
                    owlTransform.position = Vector3.Lerp(startPos, dockPos, k);
                    owlTransform.LookAt(headCamera.position);
                }
                yield return null;
            }

            // 2. 展开魔法信悬停眼前阅读
            if (magicLetterTransform != null)
            {
                magicLetterTransform.gameObject.SetActive(true);
                Vector3 flatForward = Vector3.ProjectOnPlane(headCamera.forward, Vector3.up).normalized;
                magicLetterTransform.position = headCamera.position + flatForward * 0.58f + Vector3.down * 0.06f;
                magicLetterTransform.rotation = Quaternion.LookRotation(flatForward, Vector3.up);
            }

            yield return new WaitForSeconds(readDurationBeforeBurn);

            // 3. 信纸向前飞出并自燃溶解，同时在正前方墙面扩开 Stencil 光圈传送门
            CurrentStage = PortalIntroStage.LetterBurningPortalExpand;
            _portalForward = Vector3.ProjectOnPlane(headCamera.forward, Vector3.up).normalized;
            if (_portalForward.sqrMagnitude < 0.001f) _portalForward = headCamera.forward;
            _portalWorldPos = headCamera.position + _portalForward * portalDistanceFromHead;
            _portalWorldPos.y = headCamera.position.y - 0.15f;

            if (portalRingTransform != null)
            {
                portalRingTransform.position = _portalWorldPos;
                portalRingTransform.rotation = Quaternion.LookRotation(_portalForward, Vector3.up);
                portalRingTransform.gameObject.SetActive(true);
            }

            if (letterBurnFireVfx != null)
            {
                letterBurnFireVfx.transform.position = _portalWorldPos;
                letterBurnFireVfx.Play();
            }
            if (portalSparkRingVfx != null) portalSparkRingVfx.Play();
            if (sfxSource != null && sfxLetterBurn != null) sfxSource.PlayOneShot(sfxLetterBurn);

            Vector3 letterStart = magicLetterTransform != null ? magicLetterTransform.position : _portalWorldPos;
            t = 0f;
            while (t < burnExpandDuration)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / burnExpandDuration);

                if (magicLetterTransform != null)
                {
                    magicLetterTransform.position = Vector3.Lerp(letterStart, _portalWorldPos, k);
                    magicLetterTransform.localScale = Vector3.one * Mathf.Lerp(1f, 2.2f, k);
                }
                SetLetterDissolve(k);

                if (portalRingTransform != null)
                {
                    portalRingTransform.localScale = Vector3.one * Mathf.Lerp(0.05f, portalFinalScale, k);
                }
                yield return null;
            }

            if (magicLetterTransform != null) magicLetterTransform.gameObject.SetActive(false);
            if (owlTransform != null) owlTransform.gameObject.SetActive(false);

            CurrentStage = PortalIntroStage.WaitingToWalkThrough;
            _stageRunning = false;
        }

        private void CompletePortalEntry()
        {
            if (CurrentStage == PortalIntroStage.EnteredMagicWorld) return;
            CurrentStage = PortalIntroStage.EnteredMagicWorld;

            if (sfxSource != null && sfxPortalWhoosh != null) sfxSource.PlayOneShot(sfxPortalWhoosh);
            StartCoroutine(CloseRealityPortalBehindRoutine());
            OnPortalCrossed?.Invoke();
        }

        private IEnumerator CloseRealityPortalBehindRoutine()
        {
            if (portalRingTransform == null) yield break;
            yield return new WaitForSeconds(0.6f);

            Vector3 initialScale = portalRingTransform.localScale;
            float t = 0f;
            while (t < 0.7f)
            {
                t += Time.deltaTime;
                portalRingTransform.localScale = Vector3.Lerp(initialScale, Vector3.zero, t / 0.7f);
                yield return null;
            }
            portalRingTransform.gameObject.SetActive(false);
        }

        private void SetLetterDissolve(float amount)
        {
            if (letterRenderer == null) return;
            var mat = letterRenderer.material;
            if (mat != null && mat.HasProperty(dissolveShaderProperty))
            {
                mat.SetFloat(dissolveShaderProperty, amount);
            }
        }
    }
}
