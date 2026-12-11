using System.Collections;
using UnityEngine;
using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.NPC;

namespace TaoistMagicAcademy.Intro
{
    /// <summary>
    /// v3 场景 0：旋转楼梯大厅（教学关 + 串门壁画 + 胖夫人 + 蹲起单次对接断梯）：
    /// - 墙壁串门壁画与胖夫人全部使用 AI 视频画框（MagicPortraitController），零 3D 恐怖谷
    /// - 动作教学：捏合捡地板物件 → 保持捏合将倾斜画框拖到目标磁吸位（防松手弹飞）
    /// - 防眩晕楼梯控制：玩家蹲起一次（SquatStairAlign）触发前方断梯平稳对接教室门口，玩家脚下不高速自转
    /// - 对接完成后触发 SGradeReportCard 解锁今日任务（集齐 3 枚 S 级印章）
    /// </summary>
    public class RotatingStaircaseHallController : MonoBehaviour
    {
        [Header("核心引用")]
        [SerializeField] private ShotTriggerBus triggerBus;
        [SerializeField] private TaoistHandPoseDetector handDetector;
        [SerializeField] private SGradeReportCard reportCard;

        [Header("串门 AI 视频壁画 & 胖夫人画框")]
        [SerializeField] private MagicPortraitController frameAPortrait;
        [SerializeField] private MagicPortraitController frameBPortrait;
        [SerializeField] private MagicPortraitController fatLadyPortrait;
        [SerializeField] private float portraitVisitInterval = 9.0f;

        [Header("手势教学：捏合捡物 & 磁吸挂画框")]
        [SerializeField] private Transform tutorialFloorProp;
        [SerializeField] private Transform tiltPaintingFrame;
        [SerializeField] private Transform paintingSnapTarget;
        [SerializeField] private GameObject paintingGhostGuide;
        [SerializeField] private float pinchGrabRadius = 0.22f;
        [SerializeField] private float paintingSnapDistance = 0.28f;

        [Header("防眩晕移动断梯（仅平稳对接，不高速旋转玩家）")]
        [SerializeField] private Transform movableStairBridge;
        [SerializeField] private Transform stairDockedPose;
        [SerializeField] private float stairMoveDuration = 2.6f;
        [SerializeField] private GameObject classroomDoorGlowGuide;

        [Header("音效")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip sfxSnapSuccess;
        [SerializeField] private AudioClip sfxStoneStairGrind;
        [SerializeField] private AudioClip sfxQuestUnlock;

        private bool _propPickedUp;
        private bool _holdingFrame;
        private bool _frameSnapped;
        private bool _stairDocked;
        private bool _stairMoving;
        private float _visitTimer;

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
            if (classroomDoorGlowGuide != null) classroomDoorGlowGuide.SetActive(false);
            if (paintingGhostGuide != null) paintingGhostGuide.SetActive(true);
        }

        private void Update()
        {
            UpdatePortraitVisitCycle();

            if (handDetector == null) return;

            bool pinching = handDetector.IsRightPinching || handDetector.IsLeftPinching;
            Vector3 pinchPos = handDetector.IsRightPinching
                ? handDetector.RightIndexTipPose.position
                : handDetector.LeftIndexTipPose.position;

            // 步骤 1：捏合捡起地板教学物品
            if (!_propPickedUp && tutorialFloorProp != null && pinching)
            {
                if (Vector3.Distance(pinchPos, tutorialFloorProp.position) <= pinchGrabRadius)
                {
                    _propPickedUp = true;
                    tutorialFloorProp.gameObject.SetActive(false);
                    if (sfxSource != null && sfxSnapSuccess != null) sfxSource.PlayOneShot(sfxSnapSuccess);
                }
            }

            // 步骤 2：保持捏合移动倾斜画框至目标位置自动磁吸
            if (!_frameSnapped && tiltPaintingFrame != null)
            {
                if (pinching)
                {
                    if (!_holdingFrame && Vector3.Distance(pinchPos, tiltPaintingFrame.position) <= pinchGrabRadius + 0.08f)
                    {
                        _holdingFrame = true;
                    }

                    if (_holdingFrame)
                    {
                        tiltPaintingFrame.position = Vector3.Lerp(tiltPaintingFrame.position, pinchPos, Time.deltaTime * 14f);
                        if (paintingSnapTarget != null &&
                            Vector3.Distance(tiltPaintingFrame.position, paintingSnapTarget.position) <= paintingSnapDistance)
                        {
                            SnapPaintingToWall();
                        }
                    }
                }
                else
                {
                    _holdingFrame = false;
                }
            }
        }

        private void HandleBusAction(ShotAction action, string source)
        {
            if (action == ShotAction.SquatStairAlign && !_stairDocked && !_stairMoving)
            {
                StartCoroutine(DockStaircaseRoutine());
            }
        }

        private void SnapPaintingToWall()
        {
            _holdingFrame = false;
            _frameSnapped = true;

            if (tiltPaintingFrame != null && paintingSnapTarget != null)
            {
                tiltPaintingFrame.SetPositionAndRotation(paintingSnapTarget.position, paintingSnapTarget.rotation);
            }
            if (paintingGhostGuide != null) paintingGhostGuide.SetActive(false);
            if (sfxSource != null && sfxSnapSuccess != null) sfxSource.PlayOneShot(sfxSnapSuccess);

            fatLadyPortrait?.SetReaction(PortraitReactionState.Shocked);
        }

        private IEnumerator DockStaircaseRoutine()
        {
            _stairMoving = true;
            if (sfxSource != null && sfxStoneStairGrind != null) sfxSource.PlayOneShot(sfxStoneStairGrind);

            if (movableStairBridge != null && stairDockedPose != null)
            {
                Vector3 startPos = movableStairBridge.position;
                Quaternion startRot = movableStairBridge.rotation;
                float t = 0f;

                while (t < stairMoveDuration)
                {
                    t += Time.deltaTime;
                    float k = Mathf.SmoothStep(0f, 1f, t / stairMoveDuration);
                    movableStairBridge.SetPositionAndRotation(
                        Vector3.Lerp(startPos, stairDockedPose.position, k),
                        Quaternion.Slerp(startRot, stairDockedPose.rotation, k));
                    yield return null;
                }
            }

            _stairMoving = false;
            _stairDocked = true;

            if (classroomDoorGlowGuide != null) classroomDoorGlowGuide.SetActive(true);
            if (sfxSource != null && sfxQuestUnlock != null) sfxSource.PlayOneShot(sfxQuestUnlock);
            reportCard?.ShowQuestScrollBrief(3.5f);
        }

        private void UpdatePortraitVisitCycle()
        {
            if (frameAPortrait == null || frameBPortrait == null) return;
            _visitTimer += Time.deltaTime;
            if (_visitTimer >= portraitVisitInterval)
            {
                _visitTimer = 0f;
                StartCoroutine(PlayCrossFrameVisitRoutine());
            }
        }

        private IEnumerator PlayCrossFrameVisitRoutine()
        {
            frameAPortrait.SetReaction(PortraitReactionState.Shocked);
            yield return new WaitForSeconds(0.45f);
            frameBPortrait.SetReaction(PortraitReactionState.Coughing);
            yield return new WaitForSeconds(3.2f);
            frameAPortrait.SetReaction(PortraitReactionState.Idle);
            frameBPortrait.SetReaction(PortraitReactionState.Idle);
        }
    }
}
