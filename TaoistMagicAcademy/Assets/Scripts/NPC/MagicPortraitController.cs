using System.Collections;
using UnityEngine;
using UnityEngine.Video;

namespace TaoistMagicAcademy.NPC
{
    public enum PortraitReactionState
    {
        Idle,
        Shocked,
        Coughing
    }

    /// <summary>
    /// v2 第一关魔法肖像画控制器（零恐怖谷替代写实 3D 人脸）：
    /// 挂在古典油画框上的 VideoPlayer 物体，按炼丹进度在 3 段 AI 视频间平滑切换，
    /// 并配合画框边缘补光做出被金光映亮 / 被黑烟笼罩的电影感反馈。
    /// </summary>
    [RequireComponent(typeof(VideoPlayer))]
    public class MagicPortraitController : MonoBehaviour
    {
        [Header("3 段 AI 肖像反应视频 (MP4)")]
        [SerializeField] private VideoClip idleClip;
        [SerializeField] private VideoClip shockedClip;
        [SerializeField] private VideoClip coughingClip;

        [Header("可选：极简音效与画框映光")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip sfxCoughReaction;
        [SerializeField] private Light portraitRimLight;
        [SerializeField] private Color idleLightColor = new Color(0.55f, 0.72f, 0.85f);
        [SerializeField] private Color shockedGoldColor = new Color(1.0f, 0.78f, 0.3f);
        [SerializeField] private Color smokeGreenColor = new Color(0.28f, 0.65f, 0.35f);

        private VideoPlayer _videoPlayer;
        private PortraitReactionState _currentState = PortraitReactionState.Idle;

        private void Awake()
        {
            _videoPlayer = GetComponent<VideoPlayer>();
            _videoPlayer.playOnAwake = false;
            _videoPlayer.renderMode = VideoRenderMode.MaterialOverride;
            _videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
        }

        private void Start()
        {
            SetReaction(PortraitReactionState.Idle);
        }

        public void SetReaction(PortraitReactionState state)
        {
            _currentState = state;
            StopAllCoroutines();

            switch (state)
            {
                case PortraitReactionState.Idle:
                    PlayClip(idleClip, loop: true);
                    SetLight(idleLightColor, 0.8f);
                    break;

                case PortraitReactionState.Shocked:
                    PlayClip(shockedClip, loop: false);
                    SetLight(shockedGoldColor, 2.2f);
                    break;

                case PortraitReactionState.Coughing:
                    PlayClip(coughingClip, loop: false);
                    SetLight(smokeGreenColor, 1.5f);
                    if (sfxSource != null && sfxCoughReaction != null)
                    {
                        sfxSource.PlayOneShot(sfxCoughReaction);
                    }
                    break;
            }
        }

        private void PlayClip(VideoClip clip, bool loop)
        {
            if (clip == null) return;
            _videoPlayer.isLooping = loop;
            _videoPlayer.clip = clip;
            _videoPlayer.Play();
        }

        private void SetLight(Color color, float intensity)
        {
            if (portraitRimLight == null) return;
            portraitRimLight.color = color;
            portraitRimLight.intensity = intensity;
        }
    }
}
