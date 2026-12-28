using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace TaoistMagicAcademy.Core
{
    [Serializable]
    public struct PoseFrameSample
    {
        public float time;
        public Vector3 headPos;
        public Quaternion headRot;
        public bool rightTracked;
        public Vector3 rightPalmPos;
        public Quaternion rightPalmRot;
        public Vector3 rightIndexTipPos;
        public bool rightSwordFinger;
        public bool rightPinching;
        public bool leftPinching;
        public bool leftTracked;
        public Vector3 leftPalmPos;
        public Quaternion leftPalmRot;
        public Vector3 leftIndexTipPos;
    }

    [Serializable]
    public struct RecordedShotEvent
    {
        public float time;
        public ShotAction action;
    }

    [Serializable]
    public class RecordedTakeData
    {
        public string takeName;
        public string recordedAtUtc;
        public float duration;
        public List<PoseFrameSample> frames = new List<PoseFrameSample>();
        public List<RecordedShotEvent> events = new List<RecordedShotEvent>();
    }

    /// <summary>
    /// v2 真机动作数据录制器：
    /// 1. 实拍时记录头显与双手关键位姿 + ShotTriggerBus 全部事件，导出为 JSON 供电脑端 4K 离线重渲染。
    /// 2. 开始录制瞬间触发「同步白闪 + 滴声」打点（配合真人对着固定 PiP 机位合掌 1 下），确保后期右下角画中画逐帧对齐。
    /// </summary>
    public class PoseRecorder : MonoBehaviour
    {
        [Header("核心引用")]
        [SerializeField] private ShotTriggerBus triggerBus;
        [SerializeField] private TaoistHandPoseDetector handDetector;
        [SerializeField] private Transform headCamera;

        [Header("录制设置")]
        [SerializeField] private string takePrefix = "Level2_Duel";
        [SerializeField] private float sampleRateHz = 60f;
        [SerializeField] private bool startRecordingOnStart = false;

        [Header("PiP 音画同步打点（强烈建议配置）")]
        [Tooltip("可选：全屏白色 UI Image，开拍瞬间闪 1 帧作为同步场记板")]
        [SerializeField] private Image syncSlateFlashImage;
        [SerializeField] private AudioSource syncSlateAudio;
        [SerializeField] private AudioClip syncSlateBeep;

        public bool IsRecording { get; private set; }
        public string LastSavedFilePath { get; private set; }

        private RecordedTakeData _currentTake;
        private float _recordStartTime;
        private float _sampleAccumulator;

        private void OnEnable()
        {
            if (triggerBus != null)
            {
                triggerBus.OnActionTriggered += HandleBusAction;
            }
        }

        private void OnDisable()
        {
            if (triggerBus != null)
            {
                triggerBus.OnActionTriggered -= HandleBusAction;
            }
            if (IsRecording)
            {
                StopAndSave();
            }
        }

        private void Start()
        {
            if (headCamera == null && Camera.main != null)
            {
                headCamera = Camera.main.transform;
            }

            if (syncSlateFlashImage != null)
            {
                syncSlateFlashImage.enabled = false;
            }

            if (startRecordingOnStart)
            {
                StartRecording();
            }
        }

        private void Update()
        {
            if (!IsRecording || headCamera == null) return;

            float interval = 1f / Mathf.Max(15f, sampleRateHz);
            _sampleAccumulator += Time.deltaTime;
            if (_sampleAccumulator < interval) return;
            _sampleAccumulator -= interval;

            float t = Time.time - _recordStartTime;
            var sample = new PoseFrameSample
            {
                time = t,
                headPos = headCamera.position,
                headRot = headCamera.rotation
            };

            if (handDetector != null)
            {
                sample.rightTracked = handDetector.IsRightHandTracked;
                sample.rightPalmPos = handDetector.RightPalmPose.position;
                sample.rightPalmRot = handDetector.RightPalmPose.rotation;
                sample.rightIndexTipPos = handDetector.RightIndexTipPose.position;
                sample.rightSwordFinger = handDetector.IsRightSwordFinger;
                sample.rightPinching = handDetector.IsRightPinching;
                sample.leftPinching = handDetector.IsLeftPinching;

                sample.leftTracked = handDetector.IsLeftHandTracked;
                sample.leftPalmPos = handDetector.LeftPalmPose.position;
                sample.leftPalmRot = handDetector.LeftPalmPose.rotation;
                sample.leftIndexTipPos = handDetector.LeftIndexTipPose.position;
            }

            _currentTake.frames.Add(sample);
        }

        public void StartRecording()
        {
            if (IsRecording) return;

            _currentTake = new RecordedTakeData
            {
                takeName = $"{takePrefix}_{DateTime.Now:yyyyMMdd_HHmmss}",
                recordedAtUtc = DateTime.UtcNow.ToString("O")
            };

            _recordStartTime = Time.time;
            _sampleAccumulator = 0f;
            IsRecording = true;

            StartCoroutine(PlaySyncSlateFlash());
            Debug.Log($"[PoseRecorder] 开始录制真机动作：{_currentTake.takeName}（请同步合掌对齐 PiP）");
        }

        public void StopAndSave()
        {
            if (!IsRecording || _currentTake == null) return;

            IsRecording = false;
            _currentTake.duration = Time.time - _recordStartTime;

            string dir = Path.Combine(Application.persistentDataPath, "Recordings");
            Directory.CreateDirectory(dir);

            string filePath = Path.Combine(dir, $"{_currentTake.takeName}.json");
            File.WriteAllText(filePath, JsonUtility.ToJson(_currentTake, false));
            LastSavedFilePath = filePath;

            Debug.Log($"[PoseRecorder] 录制完成，共 {_currentTake.frames.Count} 帧 / {_currentTake.events.Count} 个事件，已保存至：{filePath}");
        }

        private void HandleBusAction(ShotAction action, string source)
        {
            if (action == ShotAction.ToggleRecording)
            {
                if (IsRecording) StopAndSave();
                else StartRecording();
                return;
            }

            if (!IsRecording || source == "Replay") return;

            _currentTake.events.Add(new RecordedShotEvent
            {
                time = Time.time - _recordStartTime,
                action = action
            });
        }

        private IEnumerator PlaySyncSlateFlash()
        {
            if (syncSlateAudio != null && syncSlateBeep != null)
            {
                syncSlateAudio.PlayOneShot(syncSlateBeep);
            }

            if (syncSlateFlashImage != null)
            {
                syncSlateFlashImage.enabled = true;
                yield return new WaitForSeconds(0.08f);
                syncSlateFlashImage.enabled = false;
            }
        }
    }
}
