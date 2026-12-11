using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TaoistMagicAcademy.Core;
using TaoistMagicAcademy.NPC;

namespace TaoistMagicAcademy.Level1
{
    /// <summary>
    /// 挂在每味药材（朱砂瓶、千年灵芝）上的轻量抓取组件，防裸手抓握穿模。
    /// </summary>
    public class AlchemyIngredientItem : MonoBehaviour
    {
        public string ingredientName = "朱砂";
        public bool IsConsumed { get; set; }
    }

    /// <summary>
    /// v2 第一关精简版：MR 桌面「东方炼丹 vs 西式魔药」（12 天大片版）
    /// 流程：1. 裸手捏合投 2 味药材（22cm 自动磁吸入炉）→ 2. 起始推掌开炉成丹 + 震炸西式坩埚黑烟 → 3. 联动油画教授 3 段 AI 视频反应。
    /// 接入 ShotTriggerBus（支持手势 / 蓝牙脚踏 / 超时自动推进，零旧版键盘 API）。
    /// </summary>
    public class MRAlchemyController : MonoBehaviour
    {
        public enum AlchemyStage
        {
            AddingIngredients,
            ReadyToOpen,
            Finished
        }

        [Header("核心引用")]
        [SerializeField] private ShotTriggerBus triggerBus;
        [SerializeField] private TaoistHandPoseDetector handDetector;
        [SerializeField] private MagicPortraitController portraitProfessor;

        [Header("炼丹炉与 2 味核心药材")]
        [SerializeField] private Transform furnaceMouthPoint;
        [SerializeField] private Transform furnaceLid;
        [SerializeField] private Transform elixirPillVisual;
        [SerializeField] private List<AlchemyIngredientItem> ingredients = new List<AlchemyIngredientItem>();
        [SerializeField] private float grabRadius = 0.12f;
        [SerializeField] private float magnetDropRadius = 0.22f;

        [Header("特效与西式坩埚联动")]
        [SerializeField] private ParticleSystem ingredientDropSparkVfx;
        [SerializeField] private ParticleSystem pillAscendGoldVfx;
        [SerializeField] private ParticleSystem cauldronBlackSmokeVfx;
        [SerializeField] private Light furnaceFireLight;

        [Header("超时自动推进兜底（秒，0 表示关闭）")]
        [SerializeField] private float readyToOpenAutoBlastTimeout = 7f;

        [Header("大片音效")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip sfxDropPing;
        [SerializeField] private AudioClip sfxFurnaceBlast;
        [SerializeField] private AudioClip sfxCauldronBoom;

        private AlchemyStage _stage = AlchemyStage.AddingIngredients;
        private AlchemyIngredientItem _heldItem;
        private int _droppedCount;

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
            if (elixirPillVisual != null) elixirPillVisual.gameObject.SetActive(false);
            if (portraitProfessor != null) portraitProfessor.SetReaction(PortraitReactionState.Idle);
        }

        private void Update()
        {
            if (_stage != AlchemyStage.AddingIngredients || handDetector == null) return;

            UpdateIngredientGrab();
        }

        private void HandleBusAction(ShotAction action, string source)
        {
            switch (action)
            {
                case ShotAction.ForceDropIngredient:
                    if (_stage == AlchemyStage.AddingIngredients) ForceDropAllRemaining();
                    break;

                case ShotAction.PalmPush:
                case ShotAction.ForceFinishAlchemy:
                    if (_stage == AlchemyStage.ReadyToOpen || action == ShotAction.ForceFinishAlchemy)
                    {
                        StartCoroutine(FinishAlchemySequence());
                    }
                    break;
            }
        }

        private void UpdateIngredientGrab()
        {
            bool pinching = handDetector.IsRightPinching;
            Vector3 pinchPos = handDetector.RightIndexTipPose.position;

            if (pinching && _heldItem == null)
            {
                for (int i = 0; i < ingredients.Count; i++)
                {
                    var item = ingredients[i];
                    if (item == null || item.IsConsumed) continue;

                    if (Vector3.Distance(pinchPos, item.transform.position) <= grabRadius)
                    {
                        _heldItem = item;
                        break;
                    }
                }
            }

            if (_heldItem != null)
            {
                _heldItem.transform.position = Vector3.Lerp(_heldItem.transform.position, pinchPos, Time.deltaTime * 18f);

                if (furnaceMouthPoint != null &&
                    Vector3.Distance(_heldItem.transform.position, furnaceMouthPoint.position) <= magnetDropRadius)
                {
                    StartCoroutine(MagnetSnapIntoFurnace(_heldItem));
                    _heldItem = null;
                }
                else if (!pinching)
                {
                    _heldItem = null;
                }
            }
        }

        private IEnumerator MagnetSnapIntoFurnace(AlchemyIngredientItem item)
        {
            item.IsConsumed = true;
            Vector3 startPos = item.transform.position;
            Vector3 endPos = furnaceMouthPoint != null ? furnaceMouthPoint.position : startPos;

            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime * 5.5f;
                Vector3 pos = Vector3.Lerp(startPos, endPos, t);
                pos.y += Mathf.Sin(t * Mathf.PI) * 0.10f;
                item.transform.position = pos;
                item.transform.localScale = Vector3.Lerp(Vector3.one, Vector3.one * 0.15f, t);
                yield return null;
            }

            item.gameObject.SetActive(false);
            if (ingredientDropSparkVfx != null) ingredientDropSparkVfx.Play();
            if (sfxSource != null && sfxDropPing != null) sfxSource.PlayOneShot(sfxDropPing);
            if (furnaceFireLight != null) furnaceFireLight.intensity = 2.4f;

            _droppedCount++;
            if (_droppedCount >= ingredients.Count)
            {
                EnterReadyToOpenStage();
            }
        }

        private void ForceDropAllRemaining()
        {
            for (int i = 0; i < ingredients.Count; i++)
            {
                var item = ingredients[i];
                if (item != null && !item.IsConsumed)
                {
                    item.IsConsumed = true;
                    item.gameObject.SetActive(false);
                    _droppedCount++;
                }
            }
            if (ingredientDropSparkVfx != null) ingredientDropSparkVfx.Play();
            EnterReadyToOpenStage();
        }

        private void EnterReadyToOpenStage()
        {
            _stage = AlchemyStage.ReadyToOpen;
            if (readyToOpenAutoBlastTimeout > 0f && triggerBus != null)
            {
                triggerBus.ScheduleAutoAdvance(ShotAction.ForceFinishAlchemy, readyToOpenAutoBlastTimeout);
            }
        }

        private IEnumerator FinishAlchemySequence()
        {
            if (_stage == AlchemyStage.Finished) yield break;
            _stage = AlchemyStage.Finished;

            // 1. 炉盖顶飞 + 筑基丹升空 + 油画教授震惊
            if (sfxSource != null && sfxFurnaceBlast != null) sfxSource.PlayOneShot(sfxFurnaceBlast);
            if (pillAscendGoldVfx != null) pillAscendGoldVfx.Play();
            if (portraitProfessor != null) portraitProfessor.SetReaction(PortraitReactionState.Shocked);

            if (elixirPillVisual != null)
            {
                elixirPillVisual.gameObject.SetActive(true);
                elixirPillVisual.position = furnaceMouthPoint != null ? furnaceMouthPoint.position : transform.position;
            }

            Vector3 lidStart = furnaceLid != null ? furnaceLid.position : Vector3.zero;
            Vector3 pillStart = elixirPillVisual != null ? elixirPillVisual.position : Vector3.zero;

            float elapsed = 0f;
            while (elapsed < 1.35f)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / 1.35f);

                if (furnaceLid != null)
                {
                    furnaceLid.position = lidStart + new Vector3(0.18f * u, 0.55f * Mathf.Sin(u * Mathf.PI), -0.1f * u);
                    furnaceLid.Rotate(Vector3.right * (220f * Time.deltaTime));
                }

                if (elixirPillVisual != null)
                {
                    elixirPillVisual.position = pillStart + Vector3.up * (0.36f * Mathf.SmoothStep(0f, 1f, u));
                    elixirPillVisual.Rotate(Vector3.up * (140f * Time.deltaTime));
                }
                yield return null;
            }

            // 2. 气浪余波震炸西式坩埚 + 油画教授黑烟呛咳
            if (cauldronBlackSmokeVfx != null) cauldronBlackSmokeVfx.Play();
            if (sfxSource != null && sfxCauldronBoom != null) sfxSource.PlayOneShot(sfxCauldronBoom);
            if (portraitProfessor != null) portraitProfessor.SetReaction(PortraitReactionState.Coughing);
        }
    }
}
