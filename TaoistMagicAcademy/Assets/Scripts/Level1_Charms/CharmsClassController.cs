using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.NPC;

namespace TaoistMagicAcademy.Level1_Charms
{
    [Serializable]
    public class IconicRestoreItem
    {
        public string itemName;
        public Transform itemTransform;
        [Tooltip("可选：归位轮廓虚影提示物体；若留空则直接按初始位姿归位")]
        public Transform snapTargetOverride;
        public GameObject ghostOutlineVisual;
        public float levitateHeight = 1.45f;
        public float snapRadius = 0.75f;

        [HideInInspector] public Vector3 initialPos;
        [HideInInspector] public Quaternion initialRot;
        [HideInInspector] public bool isRestored;
        [HideInInspector] public float phaseSeed;
    }

    /// <summary>
    /// v3 关卡 1：魔咒课（1 位古典胡须尖帽教授 + 3~4 名学生）：
    /// 1. 旁观学生持杖尝试让羽毛浮起（仅微颤）
    /// 2. 主角掌心朝上快抬（实拍嘴上同步喊“起！”）→ 全屋道具与教授尖帽程序化失重漂浮（零刚体穿模）
    /// 3. 眼动/射线隔空御物：捏合将 3 件高记忆点物件（飞书、课桌、教授巫师帽）磁吸归位
    /// 4. 单手下压（“收！”）或 3 件归位完成后，其余漂浮杂物“唰”地自动回落原位 → 教授点头盖下第 1 枚 S 级印章
    /// </summary>
    public class CharmsClassController : MonoBehaviour
    {
        [Header("核心引用")]
        [SerializeField] private ShotTriggerBus triggerBus;
        [SerializeField] private TaoistHandPoseDetector handDetector;
        [Tooltip("优先拖入 PICO Eye Gaze Transform，若无则默认使用 Main Camera")]
        [SerializeField] private Transform gazeRayOrigin;
        [SerializeField] private SGradeReportCard reportCard;

        [Header("NPC：1 位教授 + 3~4 个学生")]
        [SerializeField] private NpcDirectorRig professorRig;
        [SerializeField] private NpcDirectorRig[] studentRigs;
        [SerializeField] private Transform demoFeatherTransform;

        [Header("3 件需亲手隔空归位的代表物品（如飞书 / 课桌 / 教授尖帽）")]
        [SerializeField] private List<IconicRestoreItem> iconicItems = new List<IconicRestoreItem>();

        [Header("其余满屋随动悬浮杂物（课桌/椅子/书本，收尾一键唰然归位）")]
        [SerializeField] private List<Transform> ambientFloatObjects = new List<Transform>();
        [SerializeField] private float ambientFloatMinHeight = 0.9f;
        [SerializeField] private float ambientFloatMaxHeight = 2.1f;

        [Header("眼动/射线隔空御物参数")]
        [SerializeField] private LineRenderer telekinesisBeam;
        [SerializeField] private float gazeLockMaxAngle = 28f;
        [SerializeField] private float releaseAimAutoFlyAngle = 24f;
        [SerializeField] private float releaseProximityAutoFlyDist = 1.0f;
        [SerializeField] private float telekinesisMoveSpeed = 10f;

        [Header("音效与特效")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip sfxMassLevitateBurst;
        [SerializeField] private AudioClip sfxItemSnapHome;
        [SerializeField] private AudioClip sfxAllSettleWhoosh;
        [SerializeField] private ParticleSystem riseShockwaveVfx;

        private bool _isLevitationActive;
        private bool _levelCompleted;
        private int _restoredCount;
        private IconicRestoreItem _currentlyGrabbed;
        private float _grabHoldDistance = 1.6f;
        private readonly HashSet<IconicRestoreItem> _autoReturningItems = new HashSet<IconicRestoreItem>();

        private readonly List<Vector3> _ambientInitPos = new List<Vector3>();
        private readonly List<Quaternion> _ambientInitRot = new List<Quaternion>();
        private readonly List<float> _ambientTargetHeight = new List<float>();
        private readonly List<float> _ambientSeed = new List<float>();
        private Vector3 _featherInitPos;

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
            if (demoFeatherTransform != null) _featherInitPos = demoFeatherTransform.position;
            if (telekinesisBeam != null) telekinesisBeam.enabled = false;

            CacheInitialTransforms();
        }

        private void CacheInitialTransforms()
        {
            for (int i = 0; i < iconicItems.Count; i++)
            {
                var item = iconicItems[i];
                if (item.itemTransform == null) continue;
                item.initialPos = item.itemTransform.position;
                item.initialRot = item.itemTransform.rotation;
                item.phaseSeed = UnityEngine.Random.Range(0f, 10f);
                item.isRestored = false;
                if (item.ghostOutlineVisual != null) item.ghostOutlineVisual.SetActive(false);
            }

            _ambientInitPos.Clear();
            _ambientInitRot.Clear();
            _ambientTargetHeight.Clear();
            _ambientSeed.Clear();

            for (int i = 0; i < ambientFloatObjects.Count; i++)
            {
                var tr = ambientFloatObjects[i];
                _ambientInitPos.Add(tr != null ? tr.position : Vector3.zero);
                _ambientInitRot.Add(tr != null ? tr.rotation : Quaternion.identity);
                _ambientTargetHeight.Add(UnityEngine.Random.Range(ambientFloatMinHeight, ambientFloatMaxHeight));
                _ambientSeed.Add(UnityEngine.Random.Range(0f, 12f));
            }
        }

        private void Update()
        {
            if (!_isLevitationActive && !_levelCompleted)
            {
                // 开局同学念咒时羽毛轻微抖动
                if (demoFeatherTransform != null)
                {
                    float jitter = Mathf.Sin(Time.time * 7f) * 0.015f;
                    demoFeatherTransform.position = _featherInitPos + Vector3.up * (0.04f + jitter);
                }
                return;
            }

            if (_isLevitationActive)
            {
                UpdateProceduralLevitation();
                UpdateTelekinesisPinch();
            }
        }

        private void HandleBusAction(ShotAction action, string source)
        {
            switch (action)
            {
                case ShotAction.PalmLiftRise:
                    if (!_isLevitationActive && !_levelCompleted)
                    {
                        TriggerMassLevitation();
                    }
                    break;

                case ShotAction.PalmDownSettle:
                    if (_isLevitationActive && !_levelCompleted)
                    {
                        StartCoroutine(SettleAllAndCompleteRoutine());
                    }
                    break;

                case ShotAction.ResetLevel:
                    ResetClass();
                    break;
            }
        }

        public void TriggerMassLevitation()
        {
            _isLevitationActive = true;
            _restoredCount = 0;
            _currentlyGrabbed = null;

            if (riseShockwaveVfx != null) riseShockwaveVfx.Play();
            if (sfxSource != null && sfxMassLevitateBurst != null) sfxSource.PlayOneShot(sfxMassLevitateBurst);

            professorRig?.PerformAction("AngryHatLost");
            if (studentRigs != null)
            {
                for (int i = 0; i < studentRigs.Length; i++)
                {
                    studentRigs[i]?.PerformAction("ShockedLookUp");
                }
            }

            for (int i = 0; i < iconicItems.Count; i++)
            {
                if (iconicItems[i].ghostOutlineVisual != null)
                {
                    iconicItems[i].ghostOutlineVisual.SetActive(true);
                }
            }
        }

        private void UpdateProceduralLevitation()
        {
            float t = Time.time;

            for (int i = 0; i < iconicItems.Count; i++)
            {
                var item = iconicItems[i];
                if (item.itemTransform == null || item.isRestored || item == _currentlyGrabbed || _autoReturningItems.Contains(item)) continue;

                Vector3 hoverTarget = item.initialPos + Vector3.up * (item.levitateHeight + Mathf.Sin(t * 1.8f + item.phaseSeed) * 0.12f);
                item.itemTransform.position = Vector3.Lerp(item.itemTransform.position, hoverTarget, Time.deltaTime * 2.5f);
                item.itemTransform.Rotate(new Vector3(12f, 22f, 8f) * Time.deltaTime, Space.World);
            }

            for (int i = 0; i < ambientFloatObjects.Count; i++)
            {
                var tr = ambientFloatObjects[i];
                if (tr == null) continue;

                Vector3 targetPos = _ambientInitPos[i] + Vector3.up * (_ambientTargetHeight[i] + Mathf.Sin(t * 1.5f + _ambientSeed[i]) * 0.14f);
                tr.position = Vector3.Lerp(tr.position, targetPos, Time.deltaTime * 2.2f);
                tr.Rotate(new Vector3(10f, 18f, 6f) * Time.deltaTime, Space.World);
            }
        }

        private void UpdateTelekinesisPinch()
        {
            if (handDetector == null || gazeRayOrigin == null) return;

            bool pinching = handDetector.IsRightPinching || handDetector.IsLeftPinching;
            Vector3 handPos = handDetector.IsRightPinching
                ? handDetector.SmoothedRightIndexTipPos
                : (handDetector.IsLeftPinching
                    ? handDetector.LeftIndexTipPose.position
                    : (handDetector.IsRightHandTracked
                        ? handDetector.SmoothedRightIndexTipPos
                        : (handDetector.IsLeftHandTracked
                            ? handDetector.LeftIndexTipPose.position
                            : gazeRayOrigin.position + gazeRayOrigin.forward * 0.35f + Vector3.down * 0.18f)));

            if (pinching)
            {
                if (_currentlyGrabbed == null)
                {
                    _currentlyGrabbed = FindBestGazedIconicItem();
                    if (_currentlyGrabbed != null)
                    {
                        _grabHoldDistance = Mathf.Clamp(
                            Vector3.Distance(gazeRayOrigin.position, _currentlyGrabbed.itemTransform.position),
                            0.85f, 3.2f);
                    }
                }

                if (_currentlyGrabbed != null)
                {
                    // 用视线方向 + 手部牵引偏移实现顺滑隔空御物
                    Vector3 aimPoint = gazeRayOrigin.position + gazeRayOrigin.forward * _grabHoldDistance;
                    Vector3 handOffset = (handPos - (gazeRayOrigin.position + gazeRayOrigin.forward * 0.45f)) * 1.6f;
                    Vector3 desiredPos = aimPoint + handOffset;

                    _currentlyGrabbed.itemTransform.position = Vector3.Lerp(
                        _currentlyGrabbed.itemTransform.position, desiredPos, Time.deltaTime * telekinesisMoveSpeed);

                    UpdateTelekinesisBeam(handPos, _currentlyGrabbed.itemTransform.position, visible: true, isHoverPreview: false);

                    Vector3 snapPos = GetItemSnapPos(_currentlyGrabbed);
                    float effectiveSnapRadius = Mathf.Max(_currentlyGrabbed.snapRadius, 0.75f);

                    if (Vector3.Distance(_currentlyGrabbed.itemTransform.position, snapPos) <= effectiveSnapRadius)
                    {
                        SnapIconicItemHome(_currentlyGrabbed);
                    }
                }
                else
                {
                    UpdateTelekinesisBeam(Vector3.zero, Vector3.zero, visible: false, isHoverPreview: false);
                }
            }
            else
            {
                // 松手瞬间检测：若正看向/指向目标虚影(<=24°)或已拖到目标1m内，自动丝滑飞回归位
                if (_currentlyGrabbed != null)
                {
                    var releasedItem = _currentlyGrabbed;
                    _currentlyGrabbed = null;

                    if (ShouldAutoFlyHomeOnRelease(releasedItem))
                    {
                        StartCoroutine(AutoFlyItemHomeRoutine(releasedItem));
                    }
                }

                // 未捏合时显示轻微悬停瞄准光束，明确提示已锁定可抓目标
                IconicRestoreItem hoverItem = FindBestGazedIconicItem();
                if (hoverItem != null && hoverItem.itemTransform != null)
                {
                    UpdateTelekinesisBeam(handPos, hoverItem.itemTransform.position, visible: true, isHoverPreview: true);
                }
                else
                {
                    UpdateTelekinesisBeam(Vector3.zero, Vector3.zero, visible: false, isHoverPreview: false);
                }
            }
        }

        private Vector3 GetItemSnapPos(IconicRestoreItem item)
        {
            return item.snapTargetOverride != null ? item.snapTargetOverride.position : item.initialPos;
        }

        private Quaternion GetItemSnapRot(IconicRestoreItem item)
        {
            return item.snapTargetOverride != null ? item.snapTargetOverride.rotation : item.initialRot;
        }

        private bool ShouldAutoFlyHomeOnRelease(IconicRestoreItem item)
        {
            if (item == null || item.itemTransform == null || item.isRestored) return false;

            Vector3 snapPos = GetItemSnapPos(item);
            if (Vector3.Distance(item.itemTransform.position, snapPos) <= releaseProximityAutoFlyDist)
            {
                return true;
            }

            if (gazeRayOrigin != null)
            {
                Vector3 toTarget = (snapPos - gazeRayOrigin.position).normalized;
                if (Vector3.Angle(gazeRayOrigin.forward, toTarget) <= releaseAimAutoFlyAngle)
                {
                    return true;
                }
            }

            if (handDetector != null && handDetector.IsRightHandTracked)
            {
                Vector3 handToTarget = (snapPos - handDetector.SmoothedRightIndexTipPos).normalized;
                if (Vector3.Angle(handDetector.SmoothedRightPointDir, handToTarget) <= releaseAimAutoFlyAngle)
                {
                    return true;
                }
            }

            return false;
        }

        private IEnumerator AutoFlyItemHomeRoutine(IconicRestoreItem item)
        {
            if (item == null || item.itemTransform == null || item.isRestored || _autoReturningItems.Contains(item))
                yield break;

            _autoReturningItems.Add(item);
            Vector3 startPos = item.itemTransform.position;
            Quaternion startRot = item.itemTransform.rotation;
            Vector3 endPos = GetItemSnapPos(item);
            Quaternion endRot = GetItemSnapRot(item);

            float t = 0f;
            const float duration = 0.42f;
            while (t < duration && _isLevitationActive && !item.isRestored)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                item.itemTransform.SetPositionAndRotation(
                    Vector3.Lerp(startPos, endPos, k),
                    Quaternion.Slerp(startRot, endRot, k));
                yield return null;
            }

            _autoReturningItems.Remove(item);
            if (_isLevitationActive && !item.isRestored)
            {
                SnapIconicItemHome(item);
            }
        }

        private IconicRestoreItem FindBestGazedIconicItem()
        {
            IconicRestoreItem best = null;
            float bestAngle = gazeLockMaxAngle;
            bool hasHandRay = handDetector != null && handDetector.IsRightHandTracked;

            for (int i = 0; i < iconicItems.Count; i++)
            {
                var item = iconicItems[i];
                if (item.itemTransform == null || item.isRestored || _autoReturningItems.Contains(item)) continue;

                float angle = float.MaxValue;
                if (gazeRayOrigin != null)
                {
                    Vector3 dir = (item.itemTransform.position - gazeRayOrigin.position).normalized;
                    angle = Mathf.Min(angle, Vector3.Angle(gazeRayOrigin.forward, dir));
                }
                if (hasHandRay)
                {
                    Vector3 handDir = (item.itemTransform.position - handDetector.SmoothedRightIndexTipPos).normalized;
                    angle = Mathf.Min(angle, Vector3.Angle(handDetector.SmoothedRightPointDir, handDir));
                }

                if (angle < bestAngle)
                {
                    bestAngle = angle;
                    best = item;
                }
            }
            return best;
        }

        private void SnapIconicItemHome(IconicRestoreItem item)
        {
            item.isRestored = true;
            _autoReturningItems.Remove(item);
            _currentlyGrabbed = null;
            UpdateTelekinesisBeam(Vector3.zero, Vector3.zero, visible: false, isHoverPreview: false);

            if (item.snapTargetOverride != null)
            {
                item.itemTransform.SetPositionAndRotation(item.snapTargetOverride.position, item.snapTargetOverride.rotation);
            }
            else
            {
                item.itemTransform.SetPositionAndRotation(item.initialPos, item.initialRot);
            }

            if (item.ghostOutlineVisual != null) item.ghostOutlineVisual.SetActive(false);
            if (sfxSource != null && sfxItemSnapHome != null) sfxSource.PlayOneShot(sfxItemSnapHome);

            _restoredCount++;
            if (_restoredCount >= iconicItems.Count)
            {
                StartCoroutine(SettleAllAndCompleteRoutine());
            }
        }

        private IEnumerator SettleAllAndCompleteRoutine()
        {
            _isLevitationActive = false;
            _levelCompleted = true;
            _currentlyGrabbed = null;
            _autoReturningItems.Clear();
            UpdateTelekinesisBeam(Vector3.zero, Vector3.zero, visible: false, isHoverPreview: false);

            if (sfxSource != null && sfxAllSettleWhoosh != null) sfxSource.PlayOneShot(sfxAllSettleWhoosh);

            // 其余物品与未归位项“唰”一下整齐落回原位
            float t = 0f;
            while (t < 0.75f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / 0.75f);

                for (int i = 0; i < iconicItems.Count; i++)
                {
                    var item = iconicItems[i];
                    if (item.itemTransform == null || item.isRestored) continue;
                    Vector3 targetPos = item.snapTargetOverride != null ? item.snapTargetOverride.position : item.initialPos;
                    Quaternion targetRot = item.snapTargetOverride != null ? item.snapTargetOverride.rotation : item.initialRot;
                    item.itemTransform.SetPositionAndRotation(
                        Vector3.Lerp(item.itemTransform.position, targetPos, k),
                        Quaternion.Slerp(item.itemTransform.rotation, targetRot, k));
                    if (item.ghostOutlineVisual != null) item.ghostOutlineVisual.SetActive(false);
                }

                for (int i = 0; i < ambientFloatObjects.Count; i++)
                {
                    var tr = ambientFloatObjects[i];
                    if (tr == null) continue;
                    tr.SetPositionAndRotation(
                        Vector3.Lerp(tr.position, _ambientInitPos[i], k),
                        Quaternion.Slerp(tr.rotation, _ambientInitRot[i], k));
                }

                yield return null;
            }

            professorRig?.PerformAction("ApproveAndStamp");
            if (studentRigs != null)
            {
                for (int i = 0; i < studentRigs.Length; i++)
                {
                    studentRigs[i]?.PerformAction("ClapCheer");
                }
            }

            yield return new WaitForSeconds(0.6f);
            reportCard?.AwardStamp(0); // 魔咒课第 1 枚 S 级印章
        }

        private void UpdateTelekinesisBeam(Vector3 start, Vector3 end, bool visible, bool isHoverPreview = false)
        {
            if (telekinesisBeam == null) return;
            telekinesisBeam.enabled = visible;
            if (visible)
            {
                telekinesisBeam.positionCount = 2;
                telekinesisBeam.SetPosition(0, start);
                telekinesisBeam.SetPosition(1, end);

                if (isHoverPreview)
                {
                    telekinesisBeam.startWidth = 0.011f;
                    telekinesisBeam.endWidth = 0.005f;
                    telekinesisBeam.startColor = new Color(0.70f, 0.94f, 1.0f, 0.42f);
                    telekinesisBeam.endColor = new Color(1.0f, 0.88f, 0.45f, 0.28f);
                }
                else
                {
                    telekinesisBeam.startWidth = 0.032f;
                    telekinesisBeam.endWidth = 0.014f;
                    telekinesisBeam.startColor = new Color(1.0f, 0.88f, 0.32f, 1.0f);
                    telekinesisBeam.endColor = new Color(1.0f, 0.62f, 0.12f, 0.78f);
                }
            }
        }

        public void ResetClass()
        {
            StopAllCoroutines();
            _isLevitationActive = false;
            _levelCompleted = false;
            _restoredCount = 0;
            _currentlyGrabbed = null;
            _autoReturningItems.Clear();
            UpdateTelekinesisBeam(Vector3.zero, Vector3.zero, visible: false, isHoverPreview: false);

            for (int i = 0; i < iconicItems.Count; i++)
            {
                var item = iconicItems[i];
                if (item.itemTransform == null) continue;
                item.isRestored = false;
                item.itemTransform.SetPositionAndRotation(item.initialPos, item.initialRot);
                if (item.ghostOutlineVisual != null) item.ghostOutlineVisual.SetActive(false);
            }

            for (int i = 0; i < ambientFloatObjects.Count; i++)
            {
                if (ambientFloatObjects[i] != null)
                {
                    ambientFloatObjects[i].SetPositionAndRotation(_ambientInitPos[i], _ambientInitRot[i]);
                }
            }
        }
    }
}
