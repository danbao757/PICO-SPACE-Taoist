using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace TaoistMagicAcademy.Core
{
    /// <summary>
    /// v2 离线 4K 重渲染回放器：
    /// 在 Unity Editor 中加载 PoseRecorder 导出的 JSON，将真实头手位姿与法术触发事件一帧不改地驱动回场景，
    /// 配合 Unity Recorder 固定 60fps 导出无抖动 4K 影视级高光画面。
    /// </summary>
    public class PoseReplayer : MonoBehaviour
    {
        [Header("核心引用")]
        [SerializeField] private ShotTriggerBus triggerBus;
        [SerializeField] private TaoistHandPoseDetector handDetector;
        [SerializeField] private Transform replayHeadTransform;

        [Header("可选：同步打点复现（便于与右下角 PiP 视频对齐）")]
        [SerializeField] private Image syncSlateFlashImage;

        [Header("回放文件设置")]
        [Tooltip("填完整路径，或只填 persistentDataPath/Recordings 下的文件名")]
        [SerializeField] private string takeFilePath;
        [SerializeField] private bool playOnStart = false;
        [SerializeField] private float playbackSpeed = 1f;

        public bool IsPlaying { get; private set; }

        private RecordedTakeData _takeData;
        private float _playTime;
        private int _frameCursor;
        private int _eventCursor;

        private void Start()
        {
            if (syncSlateFlashImage != null)
            {
                syncSlateFlashImage.enabled = false;
            }

            if (playOnStart && !string.IsNullOrEmpty(takeFilePath))
            {
                StartReplay(takeFilePath);
            }
        }

        public void StartReplay(string pathOrFileName)
        {
            string resolvedPath = File.Exists(pathOrFileName)
                ? pathOrFileName
                : Path.Combine(Application.persistentDataPath, "Recordings", pathOrFileName);

            if (!File.Exists(resolvedPath))
            {
                Debug.LogError($"[PoseReplayer] 找不到录制文件：{resolvedPath}");
                return;
            }

            _takeData = JsonUtility.FromJson<RecordedTakeData>(File.ReadAllText(resolvedPath));
            if (_takeData == null || _takeData.frames.Count == 0)
            {
                Debug.LogError("[PoseReplayer] 录制文件为空或解析失败。");
                return;
            }

            _playTime = 0f;
            _frameCursor = 0;
            _eventCursor = 0;
            IsPlaying = true;

            if (triggerBus != null) triggerBus.IsReplayMode = true;
            if (handDetector != null) handDetector.IsReplayOverride = true;

            StartCoroutine(FlashSyncSlateOnce());
            Debug.Log($"[PoseReplayer] 开始离线重渲染回放：{_takeData.takeName}（时长 {_takeData.duration:F2}s）");
        }

        public void StopReplay()
        {
            IsPlaying = false;
            if (triggerBus != null) triggerBus.IsReplayMode = false;
            if (handDetector != null) handDetector.IsReplayOverride = false;
        }

        private void Update()
        {
            if (!IsPlaying || _takeData == null) return;

            _playTime += Time.deltaTime * playbackSpeed;

            // 1. 插值驱动头显与双手位姿
            while (_frameCursor < _takeData.frames.Count - 2 &&
                   _takeData.frames[_frameCursor + 1].time <= _playTime)
            {
                _frameCursor++;
            }

            PoseFrameSample a = _takeData.frames[_frameCursor];
            PoseFrameSample b = _takeData.frames[Mathf.Min(_frameCursor + 1, _takeData.frames.Count - 1)];
            float span = Mathf.Max(0.0001f, b.time - a.time);
            float alpha = Mathf.Clamp01((_playTime - a.time) / span);

            if (replayHeadTransform != null)
            {
                replayHeadTransform.SetPositionAndRotation(
                    Vector3.Lerp(a.headPos, b.headPos, alpha),
                    Quaternion.Slerp(a.headRot, b.headRot, alpha));
            }

            if (handDetector != null)
            {
                handDetector.ApplyReplayHandState(
                    a.rightTracked,
                    new Pose(Vector3.Lerp(a.rightPalmPos, b.rightPalmPos, alpha), Quaternion.Slerp(a.rightPalmRot, b.rightPalmRot, alpha)),
                    new Pose(Vector3.Lerp(a.rightIndexTipPos, b.rightIndexTipPos, alpha), Quaternion.Slerp(a.rightPalmRot, b.rightPalmRot, alpha)),
                    a.rightSwordFinger,
                    a.leftTracked,
                    new Pose(Vector3.Lerp(a.leftPalmPos, b.leftPalmPos, alpha), Quaternion.Slerp(a.leftPalmRot, b.leftPalmRot, alpha)),
                    new Pose(Vector3.Lerp(a.leftIndexTipPos, b.leftIndexTipPos, alpha), Quaternion.Slerp(a.leftPalmRot, b.leftPalmRot, alpha)),
                    a.rightPinching, a.leftPinching);
            }

            // 2. 按精确时间戳重放全部法术与关卡事件
            while (_eventCursor < _takeData.events.Count &&
                   _takeData.events[_eventCursor].time <= _playTime)
            {
                triggerBus?.TriggerFromReplay(_takeData.events[_eventCursor].action);
                _eventCursor++;
            }

            if (_playTime >= _takeData.duration + 0.5f)
            {
                StopReplay();
                Debug.Log("[PoseReplayer] 离线回放结束，可停止 Unity Recorder 导出。");
            }
        }

        private IEnumerator FlashSyncSlateOnce()
        {
            if (syncSlateFlashImage != null)
            {
                syncSlateFlashImage.enabled = true;
                yield return new WaitForSeconds(0.08f);
                syncSlateFlashImage.enabled = false;
            }
        }
    }
}
