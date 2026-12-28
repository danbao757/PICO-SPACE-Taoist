using System;
using UnityEngine;
using TaoistMagicAcademy.Core;

namespace TaoistMagicAcademy.Level2
{
    // Sample after the hand detector updates. DuelFire consumes this same
    // frame's fingertip in LateUpdate, including on the first stroke.
    [DefaultExecutionOrder(30)]
    public class AirTalismanDrawer : MonoBehaviour
    {
        [Header("核心引用")]
        [SerializeField] private ShotTriggerBus triggerBus;
        [SerializeField] private TaoistHandPoseDetector handDetector;
        [SerializeField] private Transform headCamera;

        [Header("金光画符笔锋与黄符 Prefab")]
        [SerializeField] private TrailRenderer brushTrail;
        [SerializeField] private GameObject talismanGuideOverlay;
        [SerializeField] private GameObject talismanProjectilePrefab;
        [SerializeField] private float requiredDrawLength = 0.18f;
        [SerializeField] private float talismanFloatDistance = 0.52f;

        [Header("v3 发射与锁敌配置")]
        [Tooltip("若指定（例如第 2 轮教授护盾），天雷符优先自动锁向该目标")]
        [SerializeField] private Transform overrideHomingTarget;
        [SerializeField] private bool allowPinchReleaseLaunch = true;

        [Header("音效")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip sfxTalismanFormed;
        [SerializeField] private AudioClip sfxTalismanLaunched;

        public event Action<SpellProjectile> OnTalismanLaunched;

        private bool _isDrawing;
        private float _accumulatedLength;
        private Vector3 _lastTipPos;
        private GameObject _readyTalismanObj;
        private bool _pinchGrabbedReadyTalisman;
        private Vector3 _grabPoint;
        private bool _throwStarted;
        private readonly TalismanTrace _trace = new();
        internal TalismanTrace HandTrace => _trace;
        private bool _settling, _awaitOpen;
        private bool _storyInput;
        private ThunderInk _ink;
        private static readonly int PaperSeal = Shader.PropertyToID("_Seal");
        private Material _paper;
        private Mesh _sheet;
        private Texture2D _sparkMask;
        private Material _sparkMaterial;
        private ParticleSystem _readySparks;
        private float _demoStart = -1f, _formed, _guideStart;
        private const float DrawSeconds = .91f;
        private const float GuideDepth = 1.15f;
        private Vector3 _guideOffset;
        internal Transform ReadyPaper => _readyTalismanObj ? _readyTalismanObj.transform : null;
        internal Transform TracePlane => talismanGuideOverlay && talismanGuideOverlay.activeInHierarchy
            ? talismanGuideOverlay.transform : null;
        internal float Written { get; private set; }
        internal void Energize(float energy) => _ink?.Energize(energy);
        private bool _demonstrating => _demoStart >= 0f;

        internal void DemonstrateCast()
        {
            if (!_storyInput || _demonstrating) return;
            if (_readyTalismanObj != null)
            {
                LaunchReadyTalisman();
                return;
            }
            ResetTrace();
            PositionGuide();
            _demoStart = Time.time;
            StoryPlayback.Active?.Hint("");
        }

        public void SetStoryInput(bool enabledForRound)
        {
            _storyInput = enabledForRound;
            enabled = enabledForRound;
            if (!enabledForRound)
            {
                if (_readyTalismanObj != null) ClearPaperHint();
                _isDrawing = false;
                _pinchGrabbedReadyTalisman = false;
                _demoStart = -1f;
                _settling = _awaitOpen = false;
                ResetTrace();
                if (_readyTalismanObj != null) Destroy(_readyTalismanObj);
                _readyTalismanObj = null;
                if (brushTrail != null)
                {
                    brushTrail.emitting = false;
                    brushTrail.Clear();
                }
            }
        }

        public void SetOverrideHomingTarget(Transform target)
        {
            overrideHomingTarget = target;
        }

        public void SetGuideVisible(bool visible)
        {
            if (talismanGuideOverlay == null) return;
            if (_storyInput && visible)
            {
                PrepareStoryInk();
                PrepareParchment();
            }
            talismanGuideOverlay.SetActive(visible);
            if (_storyInput && visible)
            {
                _guideStart = Time.time;
                ResetTrace();
                PositionGuide();
                _ink.DrawManual(0,0);
            }
        }

        private void OnDestroy()
        {
            _ink?.Dispose();
            if (_paper != null) Destroy(_paper);
            if (_sheet != null) Destroy(_sheet);
            if (_sparkMaterial != null) Destroy(_sparkMaterial);
            if (_sparkMask != null) Destroy(_sparkMask);
        }

        internal void PrepareStoryInk()
        {
            if (_ink != null || !talismanGuideOverlay) return;
            var guide = talismanGuideOverlay.transform;
            foreach (Transform child in guide) child.gameObject.SetActive(false);
            _ink = new ThunderInk(guide);
        }

        private void ResetTrace()
        {
            _trace.Reset();
            _ink?.ClearMarks();
            Written = 0;
        }

        private void PositionGuide()
        {
            if (!headCamera || !talismanGuideOverlay || _trace.Anchored) return;
            // Match the original framing, but put the headset stencil within reach.
            bool xr = UnityEngine.XR.XRSettings.isDeviceActive;
            _guideOffset = xr ? new Vector3(.20f,-.125f,GuideDepth) : new Vector3(.225f,-.076f,GuideDepth);
            float scale = xr ? .50f/GuideDepth : 1f;
            var guide = talismanGuideOverlay.transform;
            guide.localScale = Vector3.one * (1.19f*scale);
            guide.SetPositionAndRotation(headCamera.TransformPoint(_guideOffset*scale), headCamera.rotation);
        }

        internal bool BrushActive => handDetector && handDetector.Right.Fresh &&
            handDetector.IsRightHandTracked && !handDetector.IsRightPinching &&
            (handDetector.IsRightSwordFinger || (!handDetector.IsReplayOverride && handDetector.IsThunderBrush));

        private void DrawFromHand()
        {
            float age = Time.time-_guideStart;
            if (_trace.Abandoned(Time.time))
            {
                ResetTrace();
                PositionGuide();
                StoryPlayback.Active?.Hint("从亮点重画");
            }
            var before = _trace.Next;
            Vector2 last = _trace.Resume;
            if (BrushActive && age>.12f)
                _trace.Sample(headCamera,TracePlane,handDetector.RightIndexTipPose.position,Time.time);
            else _trace.Pause(Time.time);

            // Light precisely the accepted progress. A thin visual brush must
            // neither veto a valid stroke nor suggest an unaccepted completion.
            if (last != _trace.Resume) _ink.Paint(last,_trace.Resume);
            if (before != _trace.Next && _trace.Next == TalismanTrace.Step.Finished)
                StoryPlayback.Active?.Hint("");
            _ink.DrawManual(_trace.Anchored ? Mathf.Max(age,.45f) : age,_trace.Seal);
            if (_trace.Seal>=1f) SpawnReadyTalisman(TracePlane.position);
        }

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
            if (brushTrail != null) brushTrail.emitting = false;
        }

        private void Update()
        {
            if (headCamera == null) return;
            if (_storyInput && TracePlane)
            {
                PositionGuide();
                if (!_demonstrating)
                {
                    DrawFromHand();
                    return;
                }
                Written = Mathf.SmoothStep(0,1,(Time.time-_demoStart)/DrawSeconds);
                _ink.Draw(Mathf.Max(.45f,Time.time-_guideStart),Written);
            }

            if (_settling && _readyTalismanObj)
            {
                SettlePaper(_readyTalismanObj.transform);
                if (_settling) return;
                if (!_demonstrating && _trace.Next == TalismanTrace.Step.Finished)
                {
                    // The last descending stroke is the cast. No second grip or throw.
                    LaunchReadyTalisman();
                    return;
                }
                _awaitOpen = handDetector && handDetector.IsRightPinching;
                if (!_demonstrating) ShowGrabHint();
            }

            if (_demonstrating)
            {
                if (!_readyTalismanObj && Time.time-_demoStart >= DrawSeconds)
                    SpawnReadyTalisman(headCamera.position+headCamera.forward*talismanFloatDistance);
                if (_readyTalismanObj && Time.time-_formed >= .55f)
                {
                    _demoStart = -1f;
                    LaunchReadyTalisman();
                }
                return;
            }

            if (handDetector == null) return;
            if (_readyTalismanObj != null)
            {
                if (_storyInput && allowPinchReleaseLaunch)
                {
                    UpdateStoryThrow();
                    return;
                }
                Vector3 hoverPos = headCamera.position + headCamera.forward * talismanFloatDistance + Vector3.down * 0.04f;
                _readyTalismanObj.transform.position = Vector3.Lerp(_readyTalismanObj.transform.position, hoverPos, Time.deltaTime * 10f);
                _readyTalismanObj.transform.rotation = Quaternion.LookRotation(headCamera.forward, Vector3.up);

                // v3 大纲适配：画完符后允许“食指拇指一捏再松手/微推”丢出天雷符（自带锁敌，不怕扔歪）
                if (allowPinchReleaseLaunch && handDetector.IsRightHandTracked)
                {
                    if (handDetector.IsRightPinching)
                    {
                        _pinchGrabbedReadyTalisman = true;
                    }
                    else if (_pinchGrabbedReadyTalisman)
                    {
                        _pinchGrabbedReadyTalisman = false;
                        LaunchReadyTalisman();
                    }
                }
                return;
            }

            // Only the original non-story sandbox uses the free-length trail.
            if (_storyInput) return;
            if (handDetector.IsRightSwordFinger)
            {
                Vector3 tipPos = handDetector.SmoothedRightIndexTipPos;
                if (!_isDrawing)
                {
                    _isDrawing = true;
                    _accumulatedLength = 0f;
                    _lastTipPos = tipPos;
                    if (brushTrail != null)
                    {
                        brushTrail.transform.position = tipPos;
                        brushTrail.Clear();
                        brushTrail.emitting = true;
                    }
                }
                else
                {
                    float stepDist = Vector3.Distance(tipPos, _lastTipPos);
                    // 过滤极小噪声与瞬移跳变，保持笔锋丝滑连贯
                    if (stepDist > 0.002f && stepDist < 0.35f)
                    {
                        _accumulatedLength += stepDist;
                    }
                    _lastTipPos = tipPos;
                    if (brushTrail != null) brushTrail.transform.position = tipPos;

                    if (_accumulatedLength >= requiredDrawLength)
                    {
                        SpawnReadyTalisman(tipPos);
                    }
                }
            }
            else if (_isDrawing)
            {
                _isDrawing = false;
                if (brushTrail != null) brushTrail.emitting = false;
            }
        }

        private Vector3 PaperRest()
        {
            if (_trace.Anchored) return talismanGuideOverlay.transform.position;
            // Settle along the original sightline instead of jumping to the
            // optical centre. This is also the pickup pose when tracking resumes.
            Vector3 local = _guideOffset * (talismanFloatDistance/GuideDepth);
            local.y -= .029f;
            return headCamera.TransformPoint(local);
        }

        private void SettlePaper(Transform sheet)
        {
            float duration = _trace.Anchored ? .20f : .185f;
            float t = Mathf.SmoothStep(0,1,(Time.time-_formed)/duration);
            var guide = talismanGuideOverlay.transform;
            sheet.position = Vector3.Lerp(guide.position,PaperRest(),t);
            var facing = _trace.Anchored ? guide.rotation : headCamera.rotation;
            sheet.rotation = facing * Quaternion.Euler(0,0,-6*Mathf.Sin(t*Mathf.PI));
            if (_trace.Anchored)
            {
                // The paper is 28 cm tall. Match its first imprint to the
                // floating 432 mm design, then settle to its pickup size.
                float scale = guide.lossyScale.x;
                sheet.localScale = Vector3.Lerp(new Vector3(.268f/.14f*scale,.432f/.28f*scale,1),Vector3.one,t);
                if (_paper) _paper.SetFloat(PaperSeal,t);
                _ink?.Energize(1-t,t);
            }
            _settling = t<1;
        }

        private static void ShowGrabHint()
        {
            if (StoryPlayback.Active) StoryPlayback.Active.RaisedHint = true;
            StoryPlayback.Active?.Hint("捏住符纸上沿");
        }

        private void UpdateStoryThrow()
        {
            Transform paper = _readyTalismanObj.transform;
            if (_awaitOpen)
            {
                if (!handDetector.IsRightHandTracked || handDetector.IsRightPinching) return;
                _awaitOpen = false;
            }
            paper.rotation = _trace.Anchored ? talismanGuideOverlay.transform.rotation : headCamera.rotation;
            Vector3 gripOffset = paper.up * 0.11f;
            Vector3 tip = handDetector.RightPinchPoint;
            bool tracked = handDetector.IsRightHandTracked;
            if (tracked && handDetector.IsRightPinching)
            {
                if (!_pinchGrabbedReadyTalisman && Vector3.Distance(tip, paper.position + gripOffset) < 0.18f)
                {
                    _pinchGrabbedReadyTalisman = true;
                    _grabPoint = tip;
                    _throwStarted = false;
                    StoryPlayback.Active?.Hint("挥向蓝盾松手");
                }
                if (_pinchGrabbedReadyTalisman)
                {
                    paper.position = tip - gripOffset;
                    Vector3 aim = overrideHomingTarget != null ?
                        (overrideHomingTarget.position - _grabPoint).normalized : headCamera.forward;
                    Vector3 motion = tip - _grabPoint;
                    _throwStarted |= Vector3.Dot(motion, aim) >= 0.05f ||
                                     Vector3.Dot(motion, headCamera.forward) >= 0.075f;
                    return;
                }
            }
            else if (_pinchGrabbedReadyTalisman)
            {
                _pinchGrabbedReadyTalisman = false;
                if (tracked && _throwStarted)
                {
                    LaunchReadyTalisman();
                    return;
                }
                ShowGrabHint();
            }
            Vector3 hover = PaperRest();
            paper.position = Vector3.Lerp(paper.position, hover, 1f - Mathf.Exp(-5f * Time.deltaTime));
        }

        private void HandleBusAction(ShotAction action, string source)
        {
            if (_demonstrating) return;
            if (action == ShotAction.ForceSpawnTalisman && _readyTalismanObj == null && headCamera != null)
            {
                SpawnReadyTalisman(headCamera.position + headCamera.forward * talismanFloatDistance);
            }
            else if (action == ShotAction.PalmPush && _readyTalismanObj != null &&
                     (!_storyInput || (source != "Gesture" && !(source == "Replay" && _trace.Anchored))))
            {
                _pinchGrabbedReadyTalisman = false;
                LaunchReadyTalisman();
            }
        }

        private void SpawnReadyTalisman(Vector3 spawnPos)
        {
            _isDrawing = false;
            _pinchGrabbedReadyTalisman = false;
            if (brushTrail != null) brushTrail.emitting = false;
            SetGuideVisible(false);
            if (talismanProjectilePrefab == null) return;

            _readyTalismanObj = Instantiate(talismanProjectilePrefab, spawnPos, Quaternion.LookRotation(headCamera.forward));
            if (_storyInput)
            {
                _formed = Time.time;
                ApplyStoryPaper(_readyTalismanObj.transform);
                if (talismanGuideOverlay) SettlePaper(_readyTalismanObj.transform);
                else _readyTalismanObj.transform.position -= headCamera.up * 0.11f;
                PrepareThrowTrail(_readyTalismanObj.transform);
                if (!_demonstrating && !_settling) ShowGrabHint();
            }
            if (sfxSource != null && sfxTalismanFormed != null) sfxSource.PlayOneShot(sfxTalismanFormed);
        }

        private static void ClearPaperHint()
        {
            var player = StoryPlayback.Active;
            if (!player || !player.RaisedHint) return;
            player.RaisedHint = false;
            player.Hint("");
        }

        // The prefab's untextured six-centimetre billboards obscure a held
        // sheet. Emit small, feathered sparks only along the flight path.
        private void PrepareThrowTrail(Transform root)
        {
            _readySparks = root.GetComponentInChildren<ParticleSystem>();
            if (!_readySparks) return;
            _readySparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _readySparks.main;
            main.startSize = new ParticleSystem.MinMaxCurve(.004f, .013f);
            main.startLifetime = .18f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var renderer = _readySparks.GetComponent<ParticleSystemRenderer>();
            if (!renderer || !renderer.sharedMaterial) return;
            if (!_sparkMaterial)
            {
                const int n = 32;
                _sparkMask = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[n*n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var pos = new Vector2((x+.5f)/n-.5f, (y+.5f)/n-.5f);
                    float a = Mathf.Max(0, 1-4*pos.sqrMagnitude);
                    pixels[y*n+x] = new Color(1, 1, 1, a*a*a);
                }
                _sparkMask.SetPixels32(pixels);
                _sparkMask.Apply(false, true);
                _sparkMaterial = new Material(renderer.sharedMaterial);
                _sparkMaterial.SetTexture("_BaseMap", _sparkMask);
            }
            renderer.sharedMaterial = _sparkMaterial;
        }

        // Slight roll away from the grip. Use the same surface for the ink so
        // the strokes don't float free of the sheet when viewed from the side.
        internal static Vector3 PaperPoint(float u, float v)
        {
            float bow = .004f * Mathf.Sin(4.7f * v + .7f*u) * (1-v);
            return new Vector3(.14f*(u-.5f) + bow, .28f*(v-.5f),
                .013f*(u-.5f)*(u-.5f) + .018f*(1-v)*(1-v) + bow);
        }

        private static Mesh Parchment()
        {
            const int cols = 16, rows = 32;
            var pos = new Vector3[(cols+1)*(rows+1)];
            var uv = new Vector2[pos.Length];
            var color = new Color[pos.Length];
            var indices = new int[6*cols*rows];
            int k = 0;
            for (int j=0; j<=rows; j++)
            for (int i=0; i<=cols; i++)
            {
                float u = (float)i/cols, v = (float)j/rows;
                int a = j*(cols+1)+i;
                pos[a] = PaperPoint(u, v);
                // Rotate the desk parchment to portrait. Leave the hand and
                // the dark curved desk edge outside this part of C04.
                uv[a] = new Vector2((154+376*v)/1440, 1-(1128+180*u)/1440);
                bool side = i==0 || i==cols, end = j==0 || j==rows;
                if (side) pos[a].x += .0006f*Mathf.Sin(a*37);
                if (end) pos[a].y += .001f*Mathf.Cos(a*21);
                float light = .90f + .10f*u - .22f*(1-v)*(1-v);
                color[a] = side || end ? new Color(.57f,.43f,.34f) : new Color(light,light,light);
                if (i == cols || j == rows) continue;
                indices[k++]=a; indices[k++]=a+cols+1; indices[k++]=a+1;
                indices[k++]=a+1; indices[k++]=a+cols+1; indices[k++]=a+cols+2;
            }
            return new Mesh { name = "C04 · Parchment", vertices = pos, uv = uv, colors = color, triangles = indices };
        }

        private void PrepareParchment()
        {
            if (_sheet) return;
            var frame = StoryPlayback.Active?.Tail("C04_C07");
            var grain = Resources.Load<Shader>("StoryProps/ThunderPaper");
            if (frame == null || grain == null) return;
            _sheet = Parchment();
            _paper = new Material(grain) { name = "C04 · Paper grain" };
            _paper.SetTexture("_BaseMap", frame);
        }

        private void ApplyStoryPaper(Transform root)
        {
            // Only dress the spawned projectile. Its root collider and trail stay intact.
            var body = root.Find("PaperBody");
            var stripe = root.Find("RuneStripe");
            if (_ink == null || body == null || stripe == null ||
                !body.TryGetComponent<MeshFilter>(out var filter) ||
                !body.TryGetComponent<MeshRenderer>(out var surface)) return;
            PrepareParchment();
            if (!_paper) return;
            _paper.SetFloat(PaperSeal,1f);
            body.localScale = Vector3.one;
            filter.sharedMesh = _sheet;
            surface.sharedMaterial = _paper;
            stripe.gameObject.SetActive(false);
            _ink.Print(root);
        }

        private void LaunchReadyTalisman()
        {
            if (_storyInput)
            {
                ClearPaperHint();
                if (_settling)
                {
                    _settling = false;
                    _readyTalismanObj.transform.localScale = Vector3.one;
                    if (_paper) _paper.SetFloat(PaperSeal,1f);
                    Energize(0);
                }
                if (_readySparks) _readySparks.Play();
                _readySparks = null;
            }
            var proj = _readyTalismanObj.GetComponent<SpellProjectile>();
            if (proj == null) proj = _readyTalismanObj.AddComponent<SpellProjectile>();
            proj.isTaoistTalisman = true;
            Transform target = overrideHomingTarget != null ? overrideHomingTarget : FindNearestIncomingWesternSpell();

            proj.Launch(headCamera.forward, target, lockOnTarget: overrideHomingTarget != null);
            _readyTalismanObj = null;
            if (!_storyInput && sfxSource != null && sfxTalismanLaunched != null) sfxSource.PlayOneShot(sfxTalismanLaunched);
            OnTalismanLaunched?.Invoke(proj);
        }

        private Transform FindNearestIncomingWesternSpell()
        {
            var allSpells = FindObjectsByType<SpellProjectile>();
            Transform best = null;
            float bestDist = float.MaxValue;

            for (int i = 0; i < allSpells.Length; i++)
            {
                if (allSpells[i].isTaoistTalisman) continue;
                float d = Vector3.Distance(headCamera.position, allSpells[i].transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = allSpells[i].transform;
                }
            }
            return best;
        }
    }
}
