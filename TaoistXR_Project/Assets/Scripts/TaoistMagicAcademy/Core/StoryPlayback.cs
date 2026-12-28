using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.Video;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using System.Collections.Generic;
using TaoistMagicAcademy.Level2;
#if UNITY_ANDROID && !UNITY_EDITOR && ENABLE_PICO_OPENXR_SDK
using ByteDance.PICO.OpenXR;
#endif

namespace TaoistMagicAcademy.Core
{
    // Scene-local playback. The view translates with the headset but does not turn with it.
    [DefaultExecutionOrder(-80)]
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class StoryPlayback : MonoBehaviour
    {
        public static StoryPlayback Active { get; private set; }

        // Offline capture advances video by one frame per render, regardless of
        // how long the encoder blocks. Preparation and device timeouts stay real-time.
        internal static double PlaybackClock
        {
            get
            {
#if UNITY_EDITOR
                if (StoryReviewCapture.UsesFrameClock) return StoryReviewCapture.Clock;
#endif
                return Time.realtimeSinceStartupAsDouble;
            }
        }

        public Transform Head { get; private set; }
        public Transform Aim { get; private set; }
        private readonly List<InputDevice> gazeDevices = new List<InputDevice>();
        private InputDevice gaze;
        private float nextScan;
        public bool Visible => dome != null && dome.activeSelf;
        public bool IsPlaying { get; private set; }
        public double PlaybackTime => active != null && active.player != null ? active.player.time : -1.0;
        public string ShotId { get; private set; }
        public string Prompt => captions?.Current ?? "";
        internal bool IsActionPrompt => captions != null && captions.IsAction;
        public StoryCatalog Catalog { get; private set; }
        private Camera eye;
        private CameraClearFlags previousClear;
        private Color previousBackground;
        private bool previousPost, previousHdr, transparentCamera;
#if UNITY_ANDROID && !UNITY_EDITOR && ENABLE_PICO_OPENXR_SDK
        private bool ownsPassthrough;
#endif
        public bool PassthroughRequested { get; private set; }
        public float ReleaseProgress { get; private set; }
        private GameObject dome;
        private Material front, back, hallPoster, frontOverride;
        private Vector3 domeOffset;
        private bool classroom, flight;
        private static readonly int VideoDetail = Shader.PropertyToID("_VideoDetail");
        private Mesh frontMesh, backMesh;
        private bool previousFog;
        private Image curtain;
        private StoryCaptions captions;
        private Decoder a, b, active, queued;
        private Material transition;
        private MeshRenderer domeFront, domeBack;
        private int fadeVersion;
        public bool RaisedHint { get; set; }
        private bool paused;
        private void OnApplicationPause(bool value) => paused = value;
        internal bool AcceptsSpellInput => !paused && !IsPlaying && isActiveAndEnabled &&
            Time.timeScale > 0 && !(curtain && curtain.enabled && curtain.color.a > .01f);
        internal void Guide(Vector3 target, SpellDemo demo, float seconds, bool enhanced)
            => captions?.Guide(target, demo, seconds, enhanced);
        internal void HideGuide() => captions?.HideGuide();

        public void Init(Camera camera, StoryCatalog catalog)
        {
            Active = this;
            Catalog = catalog;
            eye = camera;
            Head = camera.transform;
            classroom = StoryFlow.Active && StoryFlow.Active.Chapter == 1;
            flight = StoryFlow.Active && StoryFlow.Active.Chapter == 3;
            Aim = new GameObject("Story aim").transform;
            Aim.SetParent(Head, false);
            previousFog = RenderSettings.fog;
            // World-space UI is visible to both eyes. Screen Space Overlay is not.
            captions = new StoryCaptions(camera);
            var cover = new GameObject("Transition", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            cover.transform.SetParent(Head, false);
            cover.renderMode = RenderMode.WorldSpace;
            cover.sortingOrder = 999;
            cover.worldCamera = camera;
            cover.transform.localPosition = Vector3.forward * Mathf.Max(0.08f, camera.nearClipPlane + 0.015f);
            curtain = new GameObject("Curtain", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            curtain.transform.SetParent(cover.transform, false);
            curtain.rectTransform.sizeDelta = Vector2.one * 4;
            curtain.raycastTarget = false;
            curtain.color = Color.clear;
            curtain.enabled = false;
        }

        public void Hint(string text) => captions?.Show(text, false, RaisedHint);
        public void ContinueHint(string text) => captions?.Show(text, false, true, keepSpeech:true);
        public void Dialogue(string text) => captions?.Show(text, true, false);
        public void Course(string name) => captions?.Show("捏合选课", false, false, name);
        public void ChoiceProgress(float fraction) => captions?.Progress(fraction);

        public void CoverUntilFirstFrame()
        {
            curtain.color = Color.black;
            curtain.enabled = true;
        }

        public IEnumerator Fade(bool dark, float seconds = 0.25f)
        {
            int version = ++fadeVersion;
            float start = curtain.color.a;
            float end = dark ? 1f : 0f;
            curtain.enabled = true;
            if (Mathf.Abs(start - end) > 0.001f)
            {
                for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
                {
                    if (version != fadeVersion) yield break;
                    curtain.color = new Color(0, 0, 0, Mathf.SmoothStep(start, end, t / seconds));
                    yield return null;
                }
            }
            if (version != fadeVersion) yield break;
            curtain.color = new Color(0, 0, 0, end);
            curtain.enabled = dark;
        }

        public VideoClip Clip(string id) => Catalog.Find(id).clip;
        public Texture2D Tail(string id) => Catalog.Find(id).tail;
        public bool Has(string id) => Clip(id) != null;
        public IEnumerator Play(string id) => Play(id, 0, null);

        public Texture2D Poster(string id) => Catalog.Find(id).poster;
        public bool HoldPoster(string id) => Hold(Poster(id));

        // Keep the arch, stairs and railings visible under the incoming classroom.
        // Both scenes use the same world-oriented hemisphere, even when the head turns.
        internal IEnumerator EnterClassroom(Texture poster)
        {
            var overlay = Instantiate(domeFront, dome.transform);
            overlay.name = "Classroom handoff";
            transition.mainTexture = poster;
            transition.SetTexture("_Previous", poster);
            transition.SetFloat("_ZTest", (float)CompareFunction.Always);
            transition.SetFloat("_ZWrite", 0);
            transition.renderQueue = (int)RenderQueue.Overlay;
            overlay.sharedMaterial = transition;
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .52f)
            {
                transition.SetFloat("_Opacity", Mathf.SmoothStep(0, 1, t));
                yield return null;
            }
            transition.SetFloat("_Opacity", 1);
            yield return null;
        }

        internal bool CanEnterClassroom => Visible && transition && domeFront && Poster("C01_C02");

        public bool HoldTail(string id, Texture hallExtension = null)
        {
            if (!Hold(Tail(id))) return false;
            if (hallPoster && hallExtension)
            {
                hallPoster.SetTexture("_HallLanding", hallExtension);
                hallPoster.SetFloat("_Rear", -1);
                back.SetTexture("_HallLanding", hallExtension);
                back.SetFloat("_Rear", 3);
            }
            return true;
        }

        // Only the hall invites a wide look before playback. Match both
        // edges with the same frame, leaving the actual 180° view intact.
        public void SetHallLighting()
        {
            var shader = Resources.Load<Shader>("StoryProps/HallSurround");
            if (!Visible || !shader || !shader.isSupported) return;
            // Prepare the first-use effects behind the entry curtain. The gallery
            // and duel need these shader variants in the middle of moving shots.
            // Use the actual first pass. These custom shaders don't all declare
            // a LightMode and do not share a ShaderVariantCollection pass type.
            var saved = RenderTexture.active;
            var target = RenderTexture.GetTemporary(4, 4, 16);
            void Prime(Shader pass)
            {
                if (!pass || !pass.isSupported) return;
                var material = new Material(pass);
                Graphics.Blit(null, target, material, 0);
                Destroy(material);
            }
            try
            {
                Prime(shader);
                Prime(Resources.Load<Shader>("StoryProps/HallGallery"));
                Prime(Resources.Load<Shader>("StoryProps/HallLimestone"));
                Prime(Catalog.transition);
                Prime(Resources.Load<Shader>("StoryProps/WorldRelease"));
                foreach (string effect in new[] { "DuelFire", "BaguaLacquer", "ProfessorWard", "ThunderInk", "ThunderPaper", "FlightReturn", "FlightFinish", "WandWalnut" })
                    Prime(Resources.Load<Shader>("StoryProps/" + effect));
            }
            finally
            {
                RenderTexture.active = saved;
                RenderTexture.ReleaseTemporary(target);
            }
            back.shader = shader;
            back.SetFloat("_Rear", 1);
            back.mainTexture = front.mainTexture;
            hallPoster = new Material(shader) { mainTexture = front.mainTexture };
            domeFront.sharedMaterial = hallPoster;
        }

        // Fade both halves on the same clock. Rebinding the rear immediately
        // left an abrupt cut at 90 degrees while the front still showed the wall.
        public IEnumerator ReturnToLanding(Texture2D landing, float duration)
        {
            if (!landing || !Visible) yield break;
            if (hallPoster && back.GetFloat("_Rear") == 3)
            {
                for (float t = 0; t < duration; t += Time.deltaTime)
                {
                    float blend = Mathf.SmoothStep(0, 1, t / duration);
                    hallPoster.SetFloat("_HallBlend", blend);
                    back.SetFloat("_HallBlend", blend);
                    yield return null;
                }
            }
            Show(landing);
        }

        // Temporarily swap the front hemisphere shader (e.g. to erase a filmed prop
        // while keeping the live VideoPlayer texture bound) without altering other shots.
        public void SetFrontOverride(Material material)
        {
            frontOverride = material;
            if (domeFront == null || front == null) return;
            if (frontOverride != null)
            {
                BindFrame(frontOverride, front.mainTexture);
                domeFront.sharedMaterial = frontOverride;
            }
            else
            {
                domeFront.sharedMaterial = front;
            }
        }

        public void SetDomeOffset(Vector3 offset)
        {
            domeOffset = offset;
            if (Visible && Head != null && dome != null) dome.transform.position = Head.position + domeOffset;
        }
        private bool Hold(Texture texture)
        {
            if (texture == null) return false;
            if (dome == null) BuildDome();
            Show(texture);
            return true;
        }

        // Each decoder owns its surface and events. Preparing a second clip must
        // never clear the last visible frame or advance the current shot's cue.
        private sealed class Decoder
        {
            public readonly VideoPlayer player;
            public RenderTexture surface;
            public bool finished, failed, hasFrame;

            public Decoder(Transform parent, string name)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                player = go.AddComponent<VideoPlayer>();
                player.playOnAwake = false;
                player.isLooping = false;
                player.renderMode = VideoRenderMode.RenderTexture;
#if UNITY_EDITOR
                StoryReviewCapture.SetVideoClock(player);
#endif
                player.audioOutputMode = VideoAudioOutputMode.Direct;
                player.waitForFirstFrame = true;
                player.frameReady += (_, frame) => hasFrame = true;
                player.loopPointReached += _ => finished = true;
                player.errorReceived += (_, message) =>
                {
                    failed = true;
                    Debug.LogWarning($"[Story] {player.clip?.name}: {message}");
                };
            }

            public void Prepare(VideoClip clip)
            {
                Clear();
                failed = finished = hasFrame = false;
                if (!surface || surface.width != clip.width || surface.height != clip.height)
                {
                    Release(surface);
                    surface = new RenderTexture((int)clip.width, (int)clip.height, 0, RenderTextureFormat.ARGB32)
                        { wrapMode = TextureWrapMode.Clamp, useMipMap = false };
                }
                if (!surface.IsCreated()) surface.Create();
                player.clip = clip;
                player.targetTexture = surface;
                player.Prepare();
            }

            public void Clear()
            {
                if (!player || !player.clip) return;
                player.sendFrameReadyEvents = false;
                player.targetTexture = null;
                player.Stop();
                player.clip = null;
            }

            public void Dispose()
            {
                Clear();
                Release(surface);
            }
        }

        // Prepare only. No audio or playback until the player triggers this shot.
        public void Preload(string id)
        {
            var clip = Clip(id);
            if (!clip || (queued != null && queued.player.clip == clip && !queued.failed)) return;
            if (dome == null) BuildDome();
            var next = active == a || (active == null && a.surface && a.surface == front.mainTexture) ? b : a;
            if (next == null) next = b = new Decoder(transform, "Story decoder B");
            if (Visible && next.surface && next.surface == front.mainTexture) return;
            queued = next;
            next.Prepare(clip);
        }

        public IEnumerator Play(string id, float cueSeconds, Action cue, double holdPreviousSeconds = 0,
            Action onReveal = null)
        {
            var shot = Catalog.Find(id);
            if (!shot.clip)
            {
                onReveal?.Invoke();
                cue?.Invoke();
                yield break;
            }
            Hint("");
            IsPlaying = true;
            ShotId = id;
#if UNITY_EDITOR
            double requestTime = Time.realtimeSinceStartupAsDouble;
            bool warm = queued != null && queued.player.clip == shot.clip && queued.player.isPrepared;
#endif
            Preload(id);
            var decoder = active = queued;
            queued = null;
            var video = decoder.player;
            float deadline = Time.realtimeSinceStartup + 8f;
            while (!decoder.failed && !video.isPrepared && Time.realtimeSinceStartup < deadline) yield return null;
            if (!decoder.failed && video.isPrepared)
            {
                video.sendFrameReadyEvents = true;
                video.Play();
                deadline = Time.realtimeSinceStartup + 4f;
                while (!decoder.hasFrame && !decoder.failed && !decoder.finished && Time.realtimeSinceStartup < deadline)
                    yield return null;
            }
            video.sendFrameReadyEvents = false;
#if UNITY_EDITOR
            if (Application.isBatchMode && decoder.hasFrame)
                Debug.Log($"[Latency] {id} first={(Time.realtimeSinceStartupAsDouble-requestTime)*1000:F0}ms warm={warm}");
#endif
            // Let the professor's voice begin over the last live action of C08.
            while (decoder.hasFrame && !decoder.failed && !decoder.finished && video.time < holdPreviousSeconds &&
                   Time.realtimeSinceStartup < deadline) yield return null;
            onReveal?.Invoke();
            if (decoder.hasFrame && !decoder.failed)
            {
                // Only unmatched cuts need a dissolve. Matched cuts continue at
                // the exact framing and timing of the last rendered image.
                bool blend = Visible && !curtain.enabled && transition != null && (id == "E11_Temp" || id == "F04");
                var previous = front.mainTexture;
                Show(decoder.surface);
                if (curtain.enabled) yield return Fade(false);
                else if (blend && previous != null) yield return Dissolve(previous, id == "F04" ? .68f : .28f, id == "F04");
                double endDeadline = PlaybackClock + shot.clip.length + 4;
                while (!decoder.finished && !decoder.failed && PlaybackClock < endDeadline)
                {
                    if (cue != null && video.time >= cueSeconds)
                    {
                        cue();
                        cue = null;
                    }
                    yield return null;
                }
            }
            bool complete = decoder.finished && !decoder.failed && decoder.hasFrame;
            if (!complete) Debug.LogWarning($"[Story] {id} 播放未完成，使用尾帧或实时场景。");
            if (shot.tail) Show(shot.tail);
            else if (!complete) Hide();
            // Detach first, then let interactions render before tearing down the
            // codec. A decoder reused in the meantime belongs to the next take.
            video.targetTexture = null;
            active = null;
            StartCoroutine(Retire(decoder));
            if (curtain.enabled) yield return Fade(false);
            IsPlaying = false;
            cue?.Invoke();
        }

        private IEnumerator Retire(Decoder decoder)
        {
            yield return null;
            yield return null;
            if (decoder != queued && decoder != active) decoder.Clear();
        }

        private IEnumerator Dissolve(Texture previous, float duration, bool courtyard = false)
        {
            transition.SetTexture("_Previous", previous);
            transition.mainTexture = front.mainTexture;
            domeFront.sharedMaterial = transition;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                // Keep the seals on the outgoing paper legible until it has faded.
                // The sunlit courtyard takes over as the bell rings.
                float phase = t / duration;
                if (courtyard)
                {
                    transition.SetFloat("_Sunlight", Mathf.Sin(Mathf.PI * phase));
                    phase = Mathf.InverseLerp(SGradeReportCard.FilmFadeSeconds, duration, t);
                }
                transition.SetFloat("_Progress", Mathf.SmoothStep(0, 1, phase));
                yield return null;
            }
            if (courtyard) transition.SetFloat("_Sunlight", 0);
            domeFront.sharedMaterial = frontOverride != null ? frontOverride : front;
            transition.SetTexture("_Previous", null);
            transition.mainTexture = null;
        }

        private void BuildDome()
        {
            dome = new GameObject("Story VR180");
            dome.transform.SetParent(transform, false);
            dome.SetActive(false);
            front = new Material(Catalog.unlit);
            back = new Material(Catalog.unlit) { mainTexture = null, color = new Color(.017f, .023f, .035f) };
            if (classroom || flight)
            {
                var surround = Resources.Load<Shader>("StoryProps/HallSurround");
                if (surround && surround.isSupported)
                {
                    // Sample only the front hemisphere without the hall's lamp modulation.
                    // Flight keeps its unlit rear colour for the passthrough dissolve.
                    front.shader = surround;
                    front.SetFloat("_Rear", -2);
                    if (classroom)
                    {
                        back.shader = surround;
                        back.SetFloat("_Rear", 2);
                    }
                }
            }
            if (Catalog.transition && Catalog.transition.isSupported) transition = new Material(Catalog.transition);
            frontMesh = Hemisphere(true, front);
            backMesh = Hemisphere(false, back);
            a = new Decoder(transform, "Story decoder A");
        }

        private Mesh Hemisphere(bool forward, Material material)
        {
            var half = new GameObject(forward ? "VR180" : "Backdrop", typeof(MeshFilter), typeof(MeshRenderer));
            half.transform.SetParent(dome.transform, false);
            // Matching latitude rings give both eyes the exact same rim geometry.
            var mesh = DefenseDuelStoryDirector.CreateInwardHemisphereMesh(
                Mathf.Min(35f, eye.farClipPlane * .85f), forward ? 72 : 32, 48, forward);
            half.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = half.GetComponent<MeshRenderer>();
            if (forward) domeFront = renderer;
            else domeBack = renderer;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return mesh;
        }

        private static void BindFrame(Material surface, Texture texture)
        {
            surface.mainTexture = texture;
            // Still plates are processed at import. Only the moving decoder needs the extra taps.
            if (surface.HasProperty(VideoDetail))
                surface.SetFloat(VideoDetail, texture is RenderTexture ? 1 : 0);
        }

        private void Show(Texture texture)
        {
            BindFrame(front, texture);
            if (frontOverride != null)
            {
                BindFrame(frontOverride, texture);
                domeFront.sharedMaterial = frontOverride;
            }
            else if (hallPoster)
            {
                BindFrame(hallPoster, texture);
                hallPoster.SetTexture("_HallLanding", null);
                hallPoster.SetFloat("_HallBlend", 0);
                hallPoster.SetFloat("_Rear", -2);
                domeFront.sharedMaterial = hallPoster;
                back.SetTexture("_HallLanding", null);
                back.SetFloat("_HallBlend", 0);
                back.SetFloat("_Rear", 1);
                back.mainTexture = texture;
            }
            else if (classroom && back.HasProperty("_Rear")) back.mainTexture = texture;
            RenderSettings.fog = false;
            dome.transform.position = Head.position + domeOffset;
            dome.SetActive(true);
        }

        public void Hide()
        {
            if (dome == null) return;
            dome.SetActive(false);
            RenderSettings.fog = previousFog;
        }

        private void Update()
        {
            captions?.Tick();
            if (!Head || !Aim) return;
            if (!gaze.isValid && Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 2f;
                InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.EyeTracking, gazeDevices);
                foreach (var candidate in gazeDevices)
                    if (candidate.TryGetFeatureValue(EyeTrackingUsages.gazeRotation, out _))
                    {
                        gaze = candidate;
                        break;
                    }
            }
            if (gaze.isValid && Head.parent && gaze.TryGetFeatureValue(CommonUsages.isTracked, out var tracked) &&
                tracked && gaze.TryGetFeatureValue(EyeTrackingUsages.gazeRotation, out var rotation))
            {
                Aim.rotation = Head.parent.rotation * rotation;
            }
            else Aim.localRotation = Quaternion.identity;
        }

        private void LateUpdate()
        {
            if (Visible && Head != null) dome.transform.position = Head.position + domeOffset;
        }

        // The PICO compositor owns the camera image. Leave holes in both halves
        // of the projection layer rather than sampling or recording the room.
        internal IEnumerator RevealReality()
        {
            var shader = Resources.Load<Shader>("StoryProps/WorldRelease");
            bool dissolve = Visible && shader && shader.isSupported;
            if (dissolve)
            {
                // front and back belong to this scene, never to the shared catalog.
                var image = front.mainTexture;
                var rearTint = back.color;
                front.shader = back.shader = shader;
                front.mainTexture = image;
                front.color = Color.white;
                back.mainTexture = Texture2D.whiteTexture;
                back.color = rearTint;
                domeFront.sharedMaterial = front;
                domeBack.sharedMaterial = back;
            }
            else
            {
                while (IsPlaying) yield return null;
                yield return Fade(true, .45f);
            }

            // Start the underlay while the virtual world is still fully opaque.
            SetPassthrough(true);
            Debug.Log("[Story] 成绩单已飞离，开始消散。" +
                (PassthroughRequested ? "已请求 PICO 实时透视。" : "未连接支持透视的头显。"));
            yield return new WaitForSecondsRealtime(.14f);
            if (dissolve)
            {
                int amount = Shader.PropertyToID("_Release");
                const float duration = 2.9f;
                for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
                {
                    ReleaseProgress = t / duration;
                    front.SetFloat(amount, ReleaseProgress);
                    back.SetFloat(amount, ReleaseProgress);
                    yield return null;
                }
            }
            // A slow decoder may still have its last frame pending. Do not let
            // Play's tail assignment reactivate the dome after the handoff.
            while (IsPlaying) yield return null;
            ReleaseProgress = 1f;
            Hide();
            if (!dissolve) yield return Fade(false, .6f);
        }

        internal void SetPassthrough(bool enabled)
        {
            if (transparentCamera == enabled) return;
#if UNITY_ANDROID && !UNITY_EDITOR && ENABLE_PICO_OPENXR_SDK
            if (enabled && PassthroughFeature.isExtensionEnable && PassthroughFeature.IsPassthroughSupported())
            {
                ownsPassthrough = !PassthroughFeature.EnableVideoSeeThrough;
                if (ownsPassthrough) PassthroughFeature.EnableVideoSeeThrough = true;
                PassthroughRequested = PassthroughFeature.EnableVideoSeeThrough;
            }
            else if (!enabled && ownsPassthrough)
            {
                PassthroughFeature.EnableVideoSeeThrough = false;
                ownsPassthrough = false;
            }
#endif
            if (!enabled) PassthroughRequested = false;
            transparentCamera = enabled;
            if (!eye) return;
            var urp = eye.GetComponent<UniversalAdditionalCameraData>();
            if (enabled)
            {
                previousClear = eye.clearFlags;
                previousBackground = eye.backgroundColor;
                previousPost = urp != null && urp.renderPostProcessing;
                previousHdr = eye.allowHDR;
            }
            eye.clearFlags = enabled ? CameraClearFlags.SolidColor : previousClear;
            eye.backgroundColor = enabled ? Color.clear : previousBackground;
            eye.allowHDR = !enabled && previousHdr;
            if (urp) urp.renderPostProcessing = !enabled && previousPost;
        }

        private static void Release(RenderTexture rt)
        {
            if (rt == null) return;
            rt.Release();
            Destroy(rt);
        }

        private void OnDestroy()
        {
            captions?.Dispose();
            if (Active == this) Active = null;
            SetPassthrough(false);
            a?.Dispose();
            b?.Dispose();
            Destroy(transition);
            Destroy(hallPoster);
            Destroy(front);
            Destroy(back);
            Destroy(frontMesh);
            Destroy(backMesh);
        }
    }
}
