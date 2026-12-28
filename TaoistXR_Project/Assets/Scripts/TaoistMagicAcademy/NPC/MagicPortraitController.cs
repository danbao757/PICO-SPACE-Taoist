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
    /// 画框肖像。剧情模式将末帧留在画布上，释放硬件解码器给下一位说话者。
    /// 保留旧版反应接口，兼容独立预览和已有预制体。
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
        private Renderer _surface;
        private int _slot;
        private float _cropCenterX = .5f;
        private Material _paint;
        internal Material CanvasMaterial => _paint;
        private RenderTexture _canvas, _decoder;
        private bool _finished, _frameReady;
        internal bool Busy { get; private set; }

        private void Awake()
        {
            _videoPlayer = GetComponent<VideoPlayer>();
            _videoPlayer.playOnAwake = false;
            _videoPlayer.renderMode = VideoRenderMode.MaterialOverride;
            _videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
            _videoPlayer.loopPointReached += Finish;
            _videoPlayer.errorReceived += Failed;
            _videoPlayer.frameReady += FrameReady;
        }

        private void Start()
        {
            if (!Busy && _surface == null) SetReaction(PortraitReactionState.Idle);
            if (_surface == null && portraitRimLight != null) portraitRimLight.intensity = .2f;
        }

        // 蓝帽画心与已校正轴向的蓝宝石框共用中心，位于内沿后方。
        internal static MagicPortraitController OnGlass(Transform frame)
        {
            var surface = GameObject.CreatePrimitive(PrimitiveType.Quad);
            surface.name = "ElizabethPortraitCanvas";
            Destroy(surface.GetComponent<Collider>());
            surface.transform.SetParent(frame, false);
            surface.transform.localPosition = Vector3.forward * .016f;
            surface.transform.localRotation = Quaternion.Euler(0, 180, 0);
            surface.transform.localScale = new Vector3(.76f, 1.04f, 1f);
            surface.GetComponent<Renderer>().enabled = false;
            return surface.AddComponent<MagicPortraitController>();
        }

        // 金鹿画框的椭圆画心有独立的 0–1 UV，海报和影片取景一致。
        internal static MagicPortraitController Inset(Transform root, float cropCenterX)
        {
            if (root == null) return null;
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null || !materials[i].name.Contains("_artwork")) continue;
                    var portrait = root.gameObject.AddComponent<MagicPortraitController>();
                    portrait._surface = renderer;
                    portrait._slot = i;
                    portrait._cropCenterX = cropCenterX;
                    return portrait;
                }
            }
            Debug.LogWarning($"[肖像] 找不到 {root.name} 的画心材质，沿用原图。");
            return null;
        }

        // 首帧用随包纹理，准备视频时画框无需等待第二个解码器。
        internal void SetPoster(Texture2D poster)
        {
            if (poster == null) return;
            if (_surface == null) _surface = GetComponent<Renderer>();
            if (_surface != null) BindCanvas(poster);
            // Story portraits share one constant lamp, even when the speaker changes.
            SetLight(shockedGoldColor, .35f);
        }

        // Called during the gallery dissolve, before the first spoken line.
        // Preparing never changes the visible poster or starts the audio track.
        internal void PreparePortrait(VideoClip clip)
        {
            if (clip == null || !isActiveAndEnabled || Busy) return;
            if (_decoder != null && _videoPlayer.clip == clip && !_finished) return;
            if (_surface == null) _surface = GetComponent<Renderer>();
            if (_surface == null) return;
            ReleaseDecoder();

            // 保留伯爵方形片的完整宽度，避免先被 FitOutside 居中裁切一次。
            if (_canvas == null)
            {
                // Keep the aspect of each actor's film. The canvas survives decoder shutdown.
                int height = Mathf.Min(1280, (int)clip.height);
                int width = Mathf.RoundToInt((float)height * clip.width / clip.height);
                _canvas = new RenderTexture(width, height, 0) { wrapMode = TextureWrapMode.Clamp };
                _canvas.Create();
            }
            // VideoPlayer 重新 Prepare/Stop 时可能清空解码目标。画框只展示已经复制完成的画面。
            _decoder = RenderTexture.GetTemporary(_canvas.descriptor);
            _videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            _videoPlayer.targetTexture = _decoder;
            _videoPlayer.aspectRatio = VideoAspectRatio.FitOutside;
            _videoPlayer.isLooping = false;
            _videoPlayer.waitForFirstFrame = true;
            _videoPlayer.clip = clip;
            _videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
            if (clip.audioTrackCount > 0)
            {
                if (sfxSource == null)
                {
                    sfxSource = gameObject.AddComponent<AudioSource>();
                    sfxSource.playOnAwake = false;
                    sfxSource.spatialBlend = 0.7f;
                }
                _videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
                _videoPlayer.SetTargetAudioSource(0, sfxSource);
                _videoPlayer.EnableAudioTrack(0, true);
            }
            _finished = _frameReady = false;
#if UNITY_EDITOR
            StoryReviewCapture.SetVideoClock(_videoPlayer);
#endif
            _videoPlayer.Prepare();
        }

        internal IEnumerator Show(VideoClip clip)
        {
            if (clip == null || !isActiveAndEnabled || Busy) yield break;
            PreparePortrait(clip);
            if (_decoder == null) yield break;
            Busy = true;
            float deadline = Time.realtimeSinceStartup + 3f;
            while (!_finished && !_videoPlayer.isPrepared && Time.realtimeSinceStartup < deadline)
                yield return null;
            if (_finished || !_videoPlayer.isPrepared)
            {
                if (!_finished) Debug.LogWarning($"[肖像] {clip.name} 准备超时，保留画心。");
                ReleaseDecoder();
                Busy = false;
                yield break;
            }
            _videoPlayer.sendFrameReadyEvents = true;
            _videoPlayer.Play();
            deadline = Time.realtimeSinceStartup + 3f + (float)clip.length;
            bool readyToCopy = false;
            while (!_finished && Time.realtimeSinceStartup < deadline)
            {
                // frameReady 在视频纹理真正渲染前发出，隔一帧再复制，避免首帧全黑。
                if (readyToCopy)
                {
                    Graphics.Blit(_decoder, _canvas);
                    if (_paint == null || _paint.mainTexture != _canvas) BindCanvas(_canvas);
                }
                readyToCopy = _frameReady;
                _frameReady = false;
                yield return null;
            }
            ReleaseDecoder();
            Busy = false;
        }

        private void ReleaseDecoder()
        {
            // 先解除绑定，避免释放 Android 解码器时一并清空画面。
            _videoPlayer.sendFrameReadyEvents = false;
            _videoPlayer.targetTexture = null;
            _videoPlayer.Stop();
            _videoPlayer.clip = null;
            if (_decoder != null) RenderTexture.ReleaseTemporary(_decoder);
            _decoder = null;
        }

        private void BindCanvas(Texture image)
        {
            if (_paint == null)
            {
                var materials = _surface.sharedMaterials;
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                _paint = shader != null ? new Material(shader) : new Material(materials[_slot]);
                _paint.color = new Color(.91f, .85f, .78f);
                materials[_slot] = _paint;
                _surface.sharedMaterials = materials;
            }
            _paint.mainTexture = image;
            float crop = Mathf.Min(1f, .75f * image.height / image.width);
            float left = Mathf.Clamp(_cropCenterX - crop * .5f, 0, 1 - crop);
            _paint.mainTextureScale = new Vector2(crop, 1);
            _paint.mainTextureOffset = new Vector2(left, 0);
            _surface.enabled = true;
        }

        private void Finish(VideoPlayer source) => _finished = true;
        private void FrameReady(VideoPlayer source, long frame)
        {
            _frameReady = true;
        }

        private void Failed(VideoPlayer source, string message)
        {
            _finished = true;
            Debug.LogWarning($"[肖像] {name}: {message}");
        }

        private void OnDestroy()
        {
            if (_videoPlayer != null)
            {
                _videoPlayer.loopPointReached -= Finish;
                _videoPlayer.errorReceived -= Failed;
                _videoPlayer.frameReady -= FrameReady;
                _videoPlayer.targetTexture = null;
            }
            if (_decoder != null) RenderTexture.ReleaseTemporary(_decoder);
            if (_canvas != null) _canvas.Release();
            if (_canvas != null) Destroy(_canvas);
            if (_paint != null) Destroy(_paint);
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
