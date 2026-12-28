using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace TaoistMagicAcademy.Core
{
    public enum ShotAction
    {
        None = 0,
        PalmPush,
        PointUpStart,
        PointUpEnd,
        ThunderSlash,
        ForceDropIngredient,
        ForceFinishAlchemy,
        ForceSpawnTalisman,
        EnemyCastSpell,
        FlightBoost,
        ResetLevel,
        ToggleRecording,

        // v3 新大纲扩展动作
        OpenPortalLetter,
        SquatStairAlign,
        PalmLiftRise,
        PalmDownSettle,
        BaguaReflectShield,
        SummonFlyingSword,
        GrabGoldenSnitch,
        AwardSStamp
    }

    [Serializable]
    public struct PedalKeyBinding
    {
        public ShotAction action;
#if ENABLE_INPUT_SYSTEM
        public Key key;
#else
        public KeyCode key;
#endif
    }

    /// <summary>
    /// v3 三路无声触发总线：
    /// 1. 裸手手势 / 头部动作主路径 (TriggerFromGesture)
    /// 2. 蓝牙脚踏 / 翻页笔 / 调试键盘 (Unity 6 新版 Input System)
    /// 3. 超时自动推进 (ScheduleAutoAdvance)
    /// 同时对接 PoseRecorder / PoseReplayer，保证离线 4K 重渲染与实拍完全一致。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class ShotTriggerBus : MonoBehaviour
    {
        [Header("可选：蓝牙脚踏 / 翻页笔 / 键盘映射（新版 Input System）")]
        [SerializeField] private bool enableHardwareKeyFallback = true;
        [SerializeField] private List<PedalKeyBinding> keyBindings = new List<PedalKeyBinding>
        {
#if ENABLE_INPUT_SYSTEM
            new PedalKeyBinding { action = ShotAction.OpenPortalLetter, key = Key.Digit1 },
            new PedalKeyBinding { action = ShotAction.SquatStairAlign, key = Key.Digit2 },
            new PedalKeyBinding { action = ShotAction.ThunderSlash, key = Key.Digit3 },
            new PedalKeyBinding { action = ShotAction.PalmLiftRise, key = Key.Digit4 },
            new PedalKeyBinding { action = ShotAction.PalmDownSettle, key = Key.Digit5 },
            new PedalKeyBinding { action = ShotAction.BaguaReflectShield, key = Key.Digit6 },
            new PedalKeyBinding { action = ShotAction.SummonFlyingSword, key = Key.Digit7 },
            new PedalKeyBinding { action = ShotAction.GrabGoldenSnitch, key = Key.Digit8 },
            new PedalKeyBinding { action = ShotAction.AwardSStamp, key = Key.Digit9 },
            new PedalKeyBinding { action = ShotAction.PalmPush, key = Key.Space },
            new PedalKeyBinding { action = ShotAction.ForceSpawnTalisman, key = Key.F },
            new PedalKeyBinding { action = ShotAction.EnemyCastSpell, key = Key.G },
            new PedalKeyBinding { action = ShotAction.FlightBoost, key = Key.B },
            new PedalKeyBinding { action = ShotAction.ResetLevel, key = Key.R },
            new PedalKeyBinding { action = ShotAction.ToggleRecording, key = Key.F9 }
#else
            new PedalKeyBinding { action = ShotAction.OpenPortalLetter, key = KeyCode.Alpha1 },
            new PedalKeyBinding { action = ShotAction.SquatStairAlign, key = KeyCode.Alpha2 },
            new PedalKeyBinding { action = ShotAction.ThunderSlash, key = KeyCode.Alpha3 },
            new PedalKeyBinding { action = ShotAction.PalmLiftRise, key = KeyCode.Alpha4 },
            new PedalKeyBinding { action = ShotAction.PalmDownSettle, key = KeyCode.Alpha5 },
            new PedalKeyBinding { action = ShotAction.BaguaReflectShield, key = KeyCode.Alpha6 },
            new PedalKeyBinding { action = ShotAction.SummonFlyingSword, key = KeyCode.Alpha7 },
            new PedalKeyBinding { action = ShotAction.GrabGoldenSnitch, key = KeyCode.Alpha8 },
            new PedalKeyBinding { action = ShotAction.AwardSStamp, key = KeyCode.Alpha9 },
            new PedalKeyBinding { action = ShotAction.PalmPush, key = KeyCode.Space },
            new PedalKeyBinding { action = ShotAction.ForceSpawnTalisman, key = KeyCode.F },
            new PedalKeyBinding { action = ShotAction.EnemyCastSpell, key = KeyCode.G },
            new PedalKeyBinding { action = ShotAction.FlightBoost, key = KeyCode.B },
            new PedalKeyBinding { action = ShotAction.ResetLevel, key = KeyCode.R },
            new PedalKeyBinding { action = ShotAction.ToggleRecording, key = KeyCode.F9 }
#endif
        };

        [Header("防连发冷却（秒）")]
        [SerializeField] private float defaultActionCooldown = 0.25f;

        /// <summary>所有关卡脚本统一订阅此事件（参数：动作类型、触发来源）</summary>
        public event Action<ShotAction, string> OnActionTriggered;

        /// <summary>离线回放模式为 true 时，屏蔽实时手势与键盘输入，仅接受回放器事件</summary>
        public bool IsReplayMode { get; set; }

        private readonly Dictionary<ShotAction, float> _lastTriggerTimes = new Dictionary<ShotAction, float>();
        private readonly Dictionary<ShotAction, Coroutine> _autoAdvanceTimers = new Dictionary<ShotAction, Coroutine>();

        private void Awake() => StoryFlow.Attach(this);

        private void Update()
        {
            if (IsReplayMode || !enableHardwareKeyFallback) return;

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return;

            for (int i = 0; i < keyBindings.Count; i++)
            {
                var binding = keyBindings[i];
                if (binding.action == ShotAction.None || binding.key == Key.None) continue;
                if (kb[binding.key].wasPressedThisFrame)
                {
                    Dispatch(binding.action, "PedalOrKey", false);
                }
            }
#else
            for (int i = 0; i < keyBindings.Count; i++)
            {
                var binding = keyBindings[i];
                if (binding.action == ShotAction.None || binding.key == KeyCode.None) continue;
                if (Input.GetKeyDown(binding.key))
                {
                    Dispatch(binding.action, "PedalOrKey", false);
                }
            }
#endif
        }

        public void TriggerFromGesture(ShotAction action)
        {
            if (IsReplayMode) return;
            Dispatch(action, "Gesture", false);
        }

        public void TriggerFromPanel(ShotAction action)
        {
            if (!IsReplayMode) Dispatch(action, "Panel", false);
        }

        public void TriggerFromReplay(ShotAction action)
        {
            Dispatch(action, "Replay", true);
        }

        public void ScheduleAutoAdvance(ShotAction action, float delaySeconds)
        {
            if (IsReplayMode || delaySeconds <= 0f) return;

            CancelAutoAdvance(action);
            _autoAdvanceTimers[action] = StartCoroutine(AutoAdvanceRoutine(action, delaySeconds));
        }

        public void CancelAutoAdvance(ShotAction action)
        {
            if (_autoAdvanceTimers.TryGetValue(action, out var routine) && routine != null)
            {
                StopCoroutine(routine);
            }
            _autoAdvanceTimers.Remove(action);
        }

        public void CancelAllAutoAdvances()
        {
            foreach (var kv in _autoAdvanceTimers)
            {
                if (kv.Value != null) StopCoroutine(kv.Value);
            }
            _autoAdvanceTimers.Clear();
        }

        private IEnumerator AutoAdvanceRoutine(ShotAction action, float delaySeconds)
        {
            yield return new WaitForSeconds(delaySeconds);
            _autoAdvanceTimers.Remove(action);
            if (!IsReplayMode)
            {
                Dispatch(action, "AutoTimeout", false);
            }
        }

        private void Dispatch(ShotAction action, string source, bool bypassCooldown)
        {
            if (action == ShotAction.None) return;

            if (!bypassCooldown && action != ShotAction.PointUpStart && action != ShotAction.PointUpEnd)
            {
                if (_lastTriggerTimes.TryGetValue(action, out float lastTime) &&
                    Time.time - lastTime < defaultActionCooldown)
                {
                    return;
                }
                _lastTriggerTimes[action] = Time.time;
            }

            CancelAutoAdvance(action);
            OnActionTriggered?.Invoke(action, source);
        }
    }
}
