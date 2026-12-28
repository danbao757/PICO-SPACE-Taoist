using System;
using System.Collections;
using UnityEngine;

namespace TaoistMagicAcademy.Core
{
    /// <summary>
    /// v3 跨关卡 3 枚 S 级印章成绩单控制器：
    /// - 在旋转楼梯大厅解锁今日任务（集齐三位教授 S 级印章）
    /// - 每通关一节魔法课弹出羊皮纸成绩单并盖下金红 S 级火漆/朱砂章
    /// - 集齐 3 枚后交给 F04 演出飞离；独立演示或缺片时使用场景动画
    /// </summary>
    public class SGradeReportCard : MonoBehaviour
    {
        [Header("核心引用")]
        [SerializeField] private ShotTriggerBus triggerBus;
        [SerializeField] private Transform headCamera;
        [SerializeField] private GameObject cardVisualRoot;

        [Header("3 枚 S 级印章物体（0=魔咒课, 1=防御课, 2=飞行课）")]
        [SerializeField] private GameObject[] stampVisuals = new GameObject[3];
        [SerializeField] private ParticleSystem flyAwayTrailVfx;

        [Header("可选：高清黑底实拍成绩单贴图（0=空白, 1=魔咒S, 2=防御S, 3=飞行S）")]
        [SerializeField] private MeshRenderer hdCardRenderer;
        [SerializeField] private Texture2D[] hdCardTextures = new Texture2D[4];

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
        public bool IsPresenting { get; private set; }
        public bool IsFlyingAway { get; private set; }
        public bool HasFlownAway { get; private set; }
        public bool HasStamp(int index) => index >= 0 && index < _awarded.Length && _awarded[index];
        private bool storyMode;
        private MaterialPropertyBlock cardImage;
        private Material parchment;
        private Mesh paperMesh;
        private AudioClip generatedBell, generatedStamp;

        internal void BindStory(StoryCatalog catalog, int earned)
        {
            storyMode = true;
            sfxSource = StoryAudio.EnsureSfxSource(this, sfxSource);
            if (sfxSchoolBell == null) sfxSchoolBell = StoryAudio.LoadSfx("Sfx_SchoolBell") ?? (generatedBell = MakeCue(true));
            if (sfxStampSlam == null) sfxStampSlam = StoryAudio.LoadSfx("Sfx_StampSlam") ?? (generatedStamp = MakeCue(false));
            for (int i = 0; i < _awarded.Length; i++)
            {
                _awarded[i] = (earned & (1 << i)) != 0;
                if (_awarded[i]) CollectedStampCount++;
            }
            // Composite artwork depicts consecutive stamps. In a single-lesson preview,
            // use individual seals instead of falsely showing previous accomplishments.
            bool sequential = CollectedStampCount == Mathf.Max(0, StoryFlow.Active.Chapter - 1);
            if (cardVisualRoot == null) return;
            hdCardTextures = catalog.reportCards;
            bool useHd = sequential && hdCardTextures?.Length == 4 && Array.TrueForAll(hdCardTextures, t => t != null);
            if (useHd && hdCardRenderer == null)
            {
                var face = GameObject.CreatePrimitive(PrimitiveType.Quad);
                face.name = "HD_ReportCardQuad";
                face.transform.SetParent(cardVisualRoot.transform, false);
                face.transform.localScale = new Vector3(.42f, .56f, 1f);
                Destroy(face.GetComponent<Collider>());
                hdCardRenderer = face.GetComponent<MeshRenderer>();
                hdCardRenderer.sharedMaterial = catalog.unlit;
                hdCardRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            foreach (string part in new[] { "ParchmentBacking", "ScrollRoller_Top", "ScrollRoller_Bottom" })
                cardVisualRoot.transform.Find(part)?.gameObject.SetActive(!useHd);
            if (hdCardRenderer != null) hdCardRenderer.gameObject.SetActive(useHd);
            if (!useHd) hdCardRenderer = null;
            else ApplyHdCardTexture(hdCardTextures[CollectedStampCount]);
        }

        // Small procedural cues for the empty sound slots. Assigned recordings take precedence.
        private static AudioClip MakeCue(bool bell)
        {
            const int rate = 24000;
            var samples = new float[bell ? rate * 3 : rate / 3];
            var noise = new System.Random(47);
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                float phase = 2f * Mathf.PI * t;
                float signal = bell
                    ? .32f * Mathf.Sin(phase * 523.25f) * Mathf.Exp(-1.9f * t)
                      + .15f * Mathf.Sin(phase * 1049f) * Mathf.Exp(-3.4f * t)
                      + .09f * Mathf.Sin(phase * 1408f) * Mathf.Exp(-5f * t)
                    : .48f * Mathf.Sin(phase * (100f + 64f * Mathf.Exp(-36f * t))) * Mathf.Exp(-26f * t)
                      + .27f * (float)(noise.NextDouble() * 2 - 1) * Mathf.Exp(-64f * t);
                samples[i] = signal * Mathf.Clamp01(t * 500);
            }
            var sound = AudioClip.Create(bell ? "School bell" : "Seal press", samples.Length, 1, rate, false);
            sound.SetData(samples, 0);
            return sound;
        }

        private void OnDestroy()
        {
            if (parchment != null) Destroy(parchment);
            if (paperMesh) Destroy(paperMesh);
            if (generatedBell != null) Destroy(generatedBell);
            if (generatedStamp != null) Destroy(generatedStamp);
        }

        private readonly bool[] _awarded = new bool[3];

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
            sfxSource = StoryAudio.EnsureSfxSource(this, sfxSource);
            if (sfxSchoolBell == null) sfxSchoolBell = StoryAudio.LoadSfx("Sfx_SchoolBell");
            if (sfxStampSlam == null) sfxStampSlam = StoryAudio.LoadSfx("Sfx_StampSlam");
            // Legacy, untextured billboard particles would cover the paper at arm's length.
            if (flyAwayTrailVfx != null && flyAwayTrailVfx.gameObject != cardVisualRoot)
                flyAwayTrailVfx.gameObject.SetActive(false);

            for (int i = 0; i < stampVisuals.Length; i++)
            {
                if (stampVisuals[i] != null) stampVisuals[i].SetActive(hdCardRenderer == null && HasStamp(i));
            }
            if (cardVisualRoot != null) cardVisualRoot.SetActive(false);
        }

        private void HandleBusAction(ShotAction action, string source)
        {
            if (storyMode) return;
            if (action == ShotAction.ResetLevel)
            {
                ResetCardState();
                return;
            }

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

        public void ResetCardState()
        {
            StopAllCoroutines();
            IsPresenting = false;
            IsFlyingAway = HasFlownAway = false;
            CollectedStampCount = 0;
            for (int i = 0; i < _awarded.Length; i++)
            {
                _awarded[i] = false;
                if (i < stampVisuals.Length && stampVisuals[i] != null)
                {
                    stampVisuals[i].SetActive(false);
                }
            }
            if (cardVisualRoot != null) cardVisualRoot.SetActive(false);
            if (parchment != null) parchment.SetFloat("_PaperOpacity", 1f);
            if (hdCardTextures != null && hdCardTextures.Length > 0) ApplyHdCardTexture(hdCardTextures[0]);
        }

        public void ShowQuestScrollBrief(float seconds = 3.2f)
        {
            if (IsPresenting || HasFlownAway) return;
            StopAllCoroutines();
            StartCoroutine(ShowCardRoutine(seconds));
        }

        public void AwardStamp(int classIndex)
        {
            if (classIndex < 0 || classIndex >= _awarded.Length) return;
            if (_awarded[classIndex]) return;

            _awarded[classIndex] = true;
            CollectedStampCount++;
            IsPresenting = true;

            StopAllCoroutines();
            StartCoroutine(AwardStampRoutine(classIndex));
        }

        private IEnumerator AwardStampRoutine(int classIndex)
        {
            PositionCardInFrontOfCamera(classIndex);
            bool useHdCard = hdCardRenderer != null && hdCardTextures != null && hdCardTextures.Length >= 4 && hdCardTextures[classIndex + 1] != null;
            if (useHdCard)
            {
                // 先展示盖章前的状态（例如进入防御课结课时先显示魔咒课 1 枚 S 章）
                Texture2D beforeTex = hdCardTextures[Mathf.Clamp(classIndex, 0, hdCardTextures.Length - 1)];
                ApplyHdCardTexture(beforeTex);
            }

            if (cardVisualRoot != null) cardVisualRoot.SetActive(true);

            yield return new WaitForSeconds(0.45f);

            if (useHdCard)
            {
                Texture2D afterTex = hdCardTextures[Mathf.Clamp(classIndex + 1, 0, hdCardTextures.Length - 1)];
                ApplyHdCardTexture(afterTex);
                StartCoroutine(PopScaleRoutine(hdCardRenderer.transform, 1.16f));
            }
            else if (classIndex < stampVisuals.Length && stampVisuals[classIndex] != null)
            {
                stampVisuals[classIndex].SetActive(true);
                StartCoroutine(PopScaleRoutine(stampVisuals[classIndex].transform));
            }

            if (sfxSource != null && sfxStampSlam != null) sfxSource.PlayOneShot(sfxStampSlam);

            bool allDone = CollectedStampCount >= 3;
            bool filmed = allDone && storyMode && StoryPlayback.Active && StoryPlayback.Active.Has("F04");
            if (filmed) StoryPlayback.Active.Preload("F04");
            yield return new WaitForSeconds(allDone ? displaySeconds : displaySeconds * 1.15f);

            // Leave the stamped paper in place until F04 actually has a decoded frame.
            if (filmed)
            {
                IsPresenting = false;
                yield break;
            }
            if (allDone)
            {
                yield return FlyAwayToRealityRoutine();
            }
            else if (cardVisualRoot != null)
            {
                cardVisualRoot.SetActive(false);
            }
            IsPresenting = false;
            if (HasFlownAway) OnAllStampsCompletedAndFlown?.Invoke();
        }

        internal const float FilmFadeSeconds = .20f;

        internal void BeginFilmedDeparture()
        {
            IsFlyingAway = true;
            if (sfxSource && sfxSchoolBell) sfxSource.PlayOneShot(sfxSchoolBell);
            StartCoroutine(FadeIntoFilm());
        }

        private IEnumerator FadeIntoFilm()
        {
            if (!cardVisualRoot) yield break;
            // Fade the scene card early in the shot dissolve so the two sets of seals never linger together.
            if (parchment)
                for (float t = 0; t < FilmFadeSeconds; t += Time.unscaledDeltaTime)
                {
                    parchment.SetFloat("_PaperOpacity", Mathf.SmoothStep(1f, 0f, t / FilmFadeSeconds));
                    yield return null;
                }
            cardVisualRoot.SetActive(false);
        }

        internal void EndFilmedDeparture()
        {
            if (cardVisualRoot) cardVisualRoot.SetActive(false);
            IsFlyingAway = false;
            HasFlownAway = true;
            OnAllStampsCompletedAndFlown?.Invoke();
        }

        // A shallow bow keeps the ink plane legible. Draw the darker ply first in the
        // same mesh so its cut edge follows the alpha of the original scanned sheet.
        private static Mesh PaperSurface()
        {
            const int nx=16, ny=14, count=(nx+1)*(ny+1);
            var vertices=new Vector3[count*2];
            var uv=new Vector2[vertices.Length];
            var lighting=new Vector2[vertices.Length];
            var indices=new int[nx*ny*12];
            int n=0, t=0;
            for(int ply=0;ply<2;ply++)
            for(int y=0;y<=ny;y++)
            for(int x=0;x<=nx;x++,n++)
            {
                float u=x/(float)nx, v=y/(float)ny;
                float a=2*u-1, b=2*v-1;
                float curl=.012f*a*a+.009f*b*b*b*b+.0025f*a*b;
                float back=1-ply;
                vertices[n]=new Vector3(u-.5f+.002f*back,v-.5f-.004f*back,curl+.0028f*back);
                uv[n]=new Vector2(u,v);
                lighting[n]=new Vector2(.995f-.073f*a+.048f*b-.10f*b*b*b*b,back);
                if(x==nx || y==ny)continue;
                indices[t++]=n; indices[t++]=n+nx+1; indices[t++]=n+1;
                indices[t++]=n+1; indices[t++]=n+nx+1; indices[t++]=n+nx+2;
            }
            return new Mesh { name="Curled parchment", vertices=vertices, uv=uv, uv2=lighting, triangles=indices };
        }

        private void ApplyHdCardTexture(Texture2D tex)
        {
            if (hdCardRenderer == null || tex == null) return;
            // The authored defense quad and the runtime quads share the same
            // silhouette. Leave the video dome's shared unlit material alone.
            if (parchment == null)
            {
                var shader = Resources.Load<Shader>("StoryProps/ReportParchment");
                if (shader != null && shader.isSupported)
                {
                    parchment = new Material(shader) { name = "Report card parchment" };
                    hdCardRenderer.sharedMaterial = parchment;
                    paperMesh = PaperSurface();
                    hdCardRenderer.GetComponent<MeshFilter>().sharedMesh = paperMesh;
                }
            }
            cardImage ??= new MaterialPropertyBlock();
            cardImage.SetTexture("_BaseMap", tex);
            cardImage.SetTexture("_MainTex", tex);
            hdCardRenderer.SetPropertyBlock(cardImage);
        }

        private IEnumerator ShowCardRoutine(float seconds)
        {
            PositionCardInFrontOfCamera();
            if (cardVisualRoot != null) cardVisualRoot.SetActive(true);
            yield return new WaitForSeconds(seconds);

            if (cardVisualRoot != null) cardVisualRoot.SetActive(false);
        }

        private IEnumerator FlyAwayToRealityRoutine()
        {
            if (IsFlyingAway || HasFlownAway) yield break;
            if (!cardVisualRoot)
            {
                Debug.LogError("[成绩单] 缺少成绩单物体，无法完成飞走动画。", this);
                yield break;
            }
            IsFlyingAway = true;
            if (sfxSource != null && sfxSchoolBell != null) sfxSource.PlayOneShot(sfxSchoolBell);

            // Freeze the card's own launch axes so turning the headset never steers it.
            Transform paper = cardVisualRoot.transform;
            Vector3 origin = paper.position;
            Quaternion facing = paper.rotation;
            Vector3 scale = paper.localScale;
            const float duration = 2.35f;
            float distance = Mathf.Max(.5f, flyAwaySpeed) * duration * .45f;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                float t = elapsed / duration;
                float lift = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 2f));
                float progress = t * t * (.45f + .55f * t);
                float arc = Mathf.Sin(Mathf.PI * t);
                float sway = Mathf.Sin(2f * Mathf.PI * t);
                var offset = new Vector3(.07f * progress + .13f * t * arc, .41f * progress, progress) * distance;
                offset.y += .17f * lift;
                var bank = Quaternion.Euler(-18f * lift + 6f * sway, 16f * arc, -18f * sway * lift);
                paper.SetPositionAndRotation(origin + facing * offset, facing * bank);

                // The initial shrink is perspective alone. Fade only the last half-second.
                float fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.76f, 1f, t));
                paper.localScale = scale * (1f - .95f * fade);
                if (parchment != null) parchment.SetFloat("_PaperOpacity", 1f - fade);
                yield return null;
            }
            cardVisualRoot.SetActive(false);
            IsFlyingAway = false;
            HasFlownAway = true;
        }

        private void PositionCardInFrontOfCamera(int lesson = -1)
        {
            if (cardVisualRoot == null || headCamera == null) return;
            Vector3 flatForward = Vector3.ProjectOnPlane(headCamera.forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = headCamera.forward;

            // Keep the lower dialogue line clear during the defense stamp. In
            // the courtyard the speaker stands centrally, between two students.
            float yaw = storyMode && lesson == 2 ? -24f : 0;
            float height = storyMode && lesson == 1 ? .06f : storyMode && lesson == 2 ? .025f : -.08f;
            var normal = Quaternion.AngleAxis(yaw,Vector3.up)*flatForward;
            cardVisualRoot.transform.position = headCamera.position + normal * displayDistance + Vector3.up * height;
            cardVisualRoot.transform.rotation = Quaternion.LookRotation(normal, Vector3.up);
            cardVisualRoot.transform.localScale = Vector3.one;
        }

        private IEnumerator PopScaleRoutine(Transform target, float startMultiplier = 2.1f)
        {
            Vector3 baseScale = target.localScale;
            float t = 0f;
            while (t < 0.25f)
            {
                t += Time.deltaTime;
                float k = Mathf.Lerp(startMultiplier, 1.0f, t / 0.25f);
                target.localScale = baseScale * k;
                yield return null;
            }
            target.localScale = baseScale;
        }
    }
}
