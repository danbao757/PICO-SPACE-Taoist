using System;
using System.Collections;
using UnityEngine;

namespace TaoistMagicAcademy.Core
{
    /// <summary>
    /// v3 跨关卡 3 枚 S 级印章成绩单控制器：
    /// - 在旋转楼梯大厅解锁今日任务（集齐三位教授 S 级印章）
    /// - 每通关一节魔法课弹出羊皮纸成绩单并盖下金红 S 级火漆/朱砂章
    /// - 集齐 3 枚后触发“下课铃响 → 成绩单化光飞走 → 回归现实房间”收尾演出
    /// </summary>
    public class SGradeReportCard : MonoBehaviour
    {
        [Header("核心引用")]
        [SerializeField] private ShotTriggerBus triggerBus;
        [SerializeField] private Transform headCamera;
        [SerializeField] private GameObject cardVisualRoot;

        [Header("3 枚 S 级印章物体（0=魔咒课, 1=防御课, 2=飞行课）")]
        [SerializeField] private GameObject[] stampVisuals = new GameObject[3];
        [SerializeField] private ParticleSystem stampBurstVfx;
        [SerializeField] private ParticleSystem flyAwayTrailVfx;

        [Header("展示与飞走参数")]
        [SerializeField] private float displayDistance = 0.72f;
        [SerializeField] private float displaySeconds = 3.0f;
        [SerializeField] private float flyAwaySpeed = 4.5f;

        [Header("音效")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip sfxStampSlam;
        [SerializeField] private AudioClip sfxSchoolBell;

        public event Action OnAllStampsCompletedAndFlown;
        public int CollectedStampCount { get; private set; }

        private readonly bool[] _awarded = new bool[3];
        private bool _isFlyingAway;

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

            for (int i = 0; i < stampVisuals.Length; i++)
            {
                if (stampVisuals[i] != null) stampVisuals[i].SetActive(false);
            }
            if (cardVisualRoot != null) cardVisualRoot.SetActive(false);
        }

        private void HandleBusAction(ShotAction action, string source)
        {
            if (action == ShotAction.AwardSStamp)
            {
                for (int i = 0; i < _awarded.Length; i++)
                {
                    if (!_awarded[i])
                    {
                        AwardStamp(i);
                        return;
                    }
                }
            }
        }

        public void ShowQuestScrollBrief(float seconds = 3.2f)
        {
            StopAllCoroutines();
            StartCoroutine(ShowCardRoutine(seconds, triggerFlyAwayAfter: false));
        }

        public void AwardStamp(int classIndex)
        {
            if (classIndex < 0 || classIndex >= _awarded.Length) return;
            if (_awarded[classIndex]) return;

            _awarded[classIndex] = true;
            CollectedStampCount++;

            StopAllCoroutines();
            StartCoroutine(AwardStampRoutine(classIndex));
        }

        private IEnumerator AwardStampRoutine(int classIndex)
        {
            PositionCardInFrontOfCamera();
            if (cardVisualRoot != null) cardVisualRoot.SetActive(true);

            yield return new WaitForSeconds(0.45f);

            if (classIndex < stampVisuals.Length && stampVisuals[classIndex] != null)
            {
                stampVisuals[classIndex].SetActive(true);
                StartCoroutine(PopScaleRoutine(stampVisuals[classIndex].transform));
            }

            if (stampBurstVfx != null) stampBurstVfx.Play();
            if (sfxSource != null && sfxStampSlam != null) sfxSource.PlayOneShot(sfxStampSlam);

            bool allDone = CollectedStampCount >= 3;
            yield return new WaitForSeconds(allDone ? displaySeconds : displaySeconds * 0.85f);

            if (allDone)
            {
                yield return StartCoroutine(FlyAwayToRealityRoutine());
            }
            else if (cardVisualRoot != null)
            {
                cardVisualRoot.SetActive(false);
            }
        }

        private IEnumerator ShowCardRoutine(float seconds, bool triggerFlyAwayAfter)
        {
            PositionCardInFrontOfCamera();
            if (cardVisualRoot != null) cardVisualRoot.SetActive(true);
            yield return new WaitForSeconds(seconds);

            if (triggerFlyAwayAfter)
            {
                yield return StartCoroutine(FlyAwayToRealityRoutine());
            }
            else if (cardVisualRoot != null)
            {
                cardVisualRoot.SetActive(false);
            }
        }

        private IEnumerator FlyAwayToRealityRoutine()
        {
            if (_isFlyingAway) yield break;
            _isFlyingAway = true;

            if (sfxSource != null && sfxSchoolBell != null) sfxSource.PlayOneShot(sfxSchoolBell);
            if (flyAwayTrailVfx != null) flyAwayTrailVfx.Play();

            Vector3 flyDir = headCamera != null
                ? (headCamera.forward + Vector3.up * 0.35f).normalized
                : (transform.forward + Vector3.up * 0.35f).normalized;

            float elapsed = 0f;
            while (elapsed < 2.2f)
            {
                elapsed += Time.deltaTime;
                if (cardVisualRoot != null)
                {
                    cardVisualRoot.transform.position += flyDir * (flyAwaySpeed * Time.deltaTime);
                    cardVisualRoot.transform.Rotate(Vector3.up * (160f * Time.deltaTime));
                    cardVisualRoot.transform.localScale = Vector3.Lerp(cardVisualRoot.transform.localScale, Vector3.one * 0.1f, Time.deltaTime * 1.4f);
                }
                yield return null;
            }

            if (cardVisualRoot != null) cardVisualRoot.SetActive(false);
            _isFlyingAway = false;
            OnAllStampsCompletedAndFlown?.Invoke();
        }

        private void PositionCardInFrontOfCamera()
        {
            if (cardVisualRoot == null || headCamera == null) return;
            Vector3 flatForward = Vector3.ProjectOnPlane(headCamera.forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = headCamera.forward;

            cardVisualRoot.transform.position = headCamera.position + flatForward * displayDistance + Vector3.down * 0.08f;
            cardVisualRoot.transform.rotation = Quaternion.LookRotation(flatForward, Vector3.up);
            cardVisualRoot.transform.localScale = Vector3.one;
        }

        private IEnumerator PopScaleRoutine(Transform target)
        {
            Vector3 baseScale = target.localScale;
            float t = 0f;
            while (t < 0.25f)
            {
                t += Time.deltaTime;
                float k = Mathf.Lerp(2.1f, 1.0f, t / 0.25f);
                target.localScale = baseScale * k;
                yield return null;
            }
            target.localScale = baseScale;
        }
    }
}
