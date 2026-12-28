using System;
using System.Collections.Generic;
using TaoistMagicAcademy.Intro;
using TaoistMagicAcademy.Level2;
using TaoistMagicAcademy.Level3;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR;

namespace TaoistMagicAcademy.Core
{
    // The four story scenes always render tracked hands. The original scene toggle
    // remains available for standalone tools. Debug controls exist only in the editor.
    [DefaultExecutionOrder(110)]
    public class TaoistVRHandHUD : MonoBehaviour
    {
#if UNITY_EDITOR
        private sealed class PokeButtonItem
        {
            public GameObject Root;
            public Transform PlateTransform;
            public Renderer PlateRenderer;
            public Text LabelText;
            public Material RuntimeMat;
            public Color BaseColor;
            public Color HoverColor;
            public Color FlashColor;
            public Vector2 HalfSize;
            public Action OnPressed;
            public bool WasInsidePressZone;
            public float LastPressTime;
            public float FlashTimer;
            public Vector3 BaseLocalPos;
        }

#endif
        [Header("核心引用")]
        [SerializeField] private ShotTriggerBus triggerBus;
        [SerializeField] private TaoistHandPoseDetector handDetector;
#if UNITY_EDITOR
        [SerializeField] private PoseRecorder poseRecorder;
        [SerializeField] private Transform xrOriginTransform;
        [SerializeField] private bool showControlPanel;
#endif
        [SerializeField] private Transform headCamera;

        [Header("显示开关")]
        [SerializeField] private bool showHandVisuals;
        [SerializeField] private bool showGazeReticle = true;
        [Tooltip("离线回放时隐藏虚拟手及准星")]
        [SerializeField] private bool hideDuringReplay = true;

        private SilkHand left, right;
        private HandMagic magic;
        private GameObject hands;
        private HallStoryDirector _hallStory;
        private DefenseDuelStoryDirector _duelStory;
        private FlyingSwordSplineRig _flightRig;
        private SGradeReportCard _reportCard;
        private float filmOpacity = 1f;
        private float leftGate, rightGate;
#if UNITY_EDITOR
        [Header("裸手戳控判定参数（米 / 秒）")]
        [SerializeField] private float pokeTriggerDistance = 0.036f;
        [SerializeField] private float pokeHoverDistance = 0.085f;
        [SerializeField] private float buttonCooldown = 0.55f;

        [Header("浮动面板相对头显偏移")]
        [SerializeField] private Vector3 panelCameraOffset = new Vector3(-0.26f, -0.20f, 0.52f);
        [SerializeField] private Vector3 reopenOrbOffset = new Vector3(-0.34f, -0.34f, 0.42f);

        private readonly List<Material> _ownedMaterials = new List<Material>();

        private Transform _panelRoot;
        private Transform _reopenOrbRoot;
        private PokeButtonItem _reopenOrbButton;
        private PokeButtonItem _recordButton;
        private readonly List<PokeButtonItem> _panelButtons = new List<PokeButtonItem>();
        private Text _statusHeaderText;
        private Text _statusTelemetryText;
        private bool _fallbackRecordingState;
        private bool _lastDisplayedRecordingState;
        private readonly Color _recordIdleColor = new Color(0.46f, 0.34f, 0.14f, 0.95f);
        private readonly Color _recordActiveColor = new Color(0.82f, 0.14f, 0.14f, 0.98f);

        private Font _cnFont;
        private AudioSource _clickAudio;
        private AudioClip _clickClip;

        private bool _panelCollapsed;
        private bool _panelInitializedPose;
        private Vector3 _panelAnchorPos;
        private Quaternion _panelAnchorRot;
        private string _sceneName;
        private string _sceneGuideLine;
        private string _transientToast;
        private float _transientToastTimer;
#endif
        private void Start()
        {
            if (!headCamera && Camera.main) headCamera = Camera.main.transform;
            if (!triggerBus) triggerBus = FindAnyObjectByType<ShotTriggerBus>();
            if (!handDetector) handDetector = FindAnyObjectByType<TaoistHandPoseDetector>();
            if (!headCamera || !handDetector) return;
            var skin = Resources.Load<Shader>("StoryProps/SilkHand");
            var dust = Resources.Load<Shader>("StoryProps/HandMagic");
            if (!skin || !skin.isSupported || !dust || !dust.isSupported)
            {
                Debug.LogError("Missing or unsupported tracked hand shaders.", this);
                return;
            }
            // The skinned hand joints and magic effects use world poses. Parenting under the
            // camera or the moving XR Origin would apply its transform twice.
            hands = new GameObject("Tracked Hands");
            left = new SilkHand(hands.transform, skin, false);
            right = new SilkHand(hands.transform, skin, true);
            magic = new HandMagic(hands.transform, dust);
        }

        private void OnDisable()
        {
            if (hands) hands.SetActive(false);
        }

        private void OnDestroy()
        {
            left?.Dispose();
            right?.Dispose();
            magic?.Dispose();
            if (hands) Destroy(hands);
#if UNITY_EDITOR
            foreach (var mat in _ownedMaterials) if (mat) Destroy(mat);
            if (_clickClip) Destroy(_clickClip);
#endif
        }

        private void LateUpdate()
        {
            if (!hands) return;
            var flow = StoryFlow.Active;
            var story = StoryPlayback.Active;
            if (!_hallStory && flow && flow.Chapter == 0) flow.TryGetComponent(out _hallStory);
            if (!_duelStory && flow && flow.Chapter == 2) _duelStory = FindAnyObjectByType<DefenseDuelStoryDirector>();
            if (!_flightRig && flow && flow.Chapter == 3) _flightRig = FindAnyObjectByType<FlyingSwordSplineRig>();
            if (!_reportCard && flow) _reportCard = FindAnyObjectByType<SGradeReportCard>();
            bool visible = headCamera && handDetector && (showHandVisuals || flow) &&
                !(hideDuringReplay && triggerBus && triggerBus.IsReplayMode) &&
                !(flow && (flow.Finished || (flow.ReturningToReality && story && story.ReleaseProgress >= .96f)));
            if (hands.activeSelf != visible) hands.SetActive(visible);
#if UNITY_EDITOR
            if ((!flow || !flow.ReturningToReality) && showControlPanel) UpdateControlPanel();
            else
            {
                if (_panelRoot && _panelRoot.gameObject.activeSelf) _panelRoot.gameObject.SetActive(false);
                if (_reopenOrbRoot && _reopenOrbRoot.gameObject.activeSelf) _reopenOrbRoot.gameObject.SetActive(false);
            }
#endif
            if (!visible)
            {
                leftGate = rightGate = 0f;
                return;
            }

            // Avoid doubling the first-person hands filmed in C03 and C04. During the
            // interactive C03 hold only the lower photographed area fades the real mesh.
            bool c03 = story && story.Visible && story.ShotId == "C03";
            bool filmed = story && story.Visible && story.IsPlaying &&
                (c03 || story.ShotId == "C04_C07");
            float dt = Time.unscaledDeltaTime > 0f ? Mathf.Min(Time.unscaledDeltaTime, .08f) : .016f;
            filmOpacity = Mathf.MoveTowards(filmOpacity, filmed ? 0f : 1f, dt * 8f);

            // Per-hand interaction-window visibility gating (shared identically by Editor Preview & PICO XR):
            // Hide hands cleanly during cutscenes, NPC dialogue, look-around, squats, and report-card views.
            // Smoothly fade in ONLY the participating hand(s) during active interactive windows (~0.20s in, ~0.30s out).
            ResolveInteractionHands(flow, story, out bool wantLeft, out bool wantRight);
            leftGate  = Mathf.MoveTowards(leftGate,  wantLeft  ? 1f : 0f, dt * (wantLeft  ? 5.2f : 3.4f));
            rightGate = Mathf.MoveTowards(rightGate, wantRight ? 1f : 0f, dt * (wantRight ? 5.2f : 3.4f));

            float baseOpacity = filmOpacity;
            if (story && flow && flow.ReturningToReality)
                baseOpacity *= 1 - Mathf.SmoothStep(0,1,Mathf.InverseLerp(.06f,.94f,story.ReleaseProgress));
            float Avoid(HandSample sample, float gate)
            {
                float alpha = baseOpacity * Mathf.SmoothStep(0f, 1f, gate);
                if (alpha <= .002f || !c03 || !sample.Tracked) return alpha;
                Vector3 d = (sample[UnityEngine.XR.Hands.XRHandJointID.Palm].position - headCamera.position).normalized;
                float overlap = Mathf.InverseLerp(-.22f,-.39f,d.y) * Mathf.InverseLerp(.15f,.44f,d.z);
                return alpha * (1-overlap);
            }
            float leftAlpha = Avoid(handDetector.Left, leftGate);
            float rightAlpha = Avoid(handDetector.Right, rightGate);
            left.Render(handDetector.Left, headCamera, leftAlpha);
            right.Render(handDetector.Right, headCamera, rightAlpha);

            bool gaze = showGazeReticle && !KeyboardPreview &&
                !(_hallStory && _hallStory.InArrival) && (!flow || (!flow.ReturningToReality &&
                 !flow.AwaitingChoice && flow.Chapter < 2)) &&
                (!story || (!story.IsPlaying && story.IsActionPrompt));
            bool spell = story && story.IsActionPrompt && SpellGuide.IsHint(story.Prompt);
            magic.Render(headCamera, handDetector, gaze ? (story ? story.Aim : headCamera) : null, leftAlpha, rightAlpha, spell);
        }

        private void ResolveInteractionHands(StoryFlow flow, StoryPlayback story, out bool wantLeft, out bool wantRight)
        {
            wantLeft = wantRight = false;
            if (!flow)
            {
                wantLeft = wantRight = showHandVisuals;
                return;
            }
            if (flow.Finished || flow.ReturningToReality) return;
            if (_reportCard && _reportCard.IsPresenting) return;

            bool isXR = XRSettings.isDeviceActive;
            string prompt = story ? story.Prompt : "";
            bool isAction = story && story.IsActionPrompt;

            if (isAction && SpellGuide.IsHint(prompt))
            {
                wantLeft = wantRight = true;
                ApplyXRComfortFilter(isXR, ref wantLeft, ref wantRight);
                return;
            }

            if (flow.AwaitingChoice)
            {
                wantRight = true;
                wantLeft = isXR && IsXRHandRaised(handDetector.Left);
                ApplyXRComfortFilter(isXR, ref wantLeft, ref wantRight);
                return;
            }

            switch (flow.Chapter)
            {
                case 0:
                    if (_hallStory && _hallStory.Dragon is { Active: true, Defeated: false })
                    {
                        wantLeft = wantRight = true;
                        break;
                    }
                    if (!story || story.IsPlaying || (_hallStory && _hallStory.InArrival) || !isAction) break;
                    if (ContainsAny(prompt, "环顾", "回正", "左右", "轻蹲", "前往", "集齐")) break;
                    if (ContainsAny(prompt, "双手", "合拢", "站起抬梯", "推掌", "石梯合拢"))
                    {
                        wantLeft = wantRight = true;
                    }
                    else
                    {
                        wantRight = true;
                    }
                    break;

                case 1:
                    if (!story || story.IsPlaying) break;
                    if (ContainsAny(prompt, "左掌托羽", "稳稳托住"))
                    {
                        wantLeft = true;
                    }
                    else if (ContainsAny(prompt, "右掌收屋", "压掌复原"))
                    {
                        wantLeft = wantRight = true;
                    }
                    else if (isAction && !ContainsAny(prompt, "前往", "集齐"))
                    {
                        wantRight = true;
                    }
                    else if (story.ShotId == "C04_C07" && (handDetector.IsRightPinching || handDetector.IsLeftPinching))
                    {
                        // Keep hand visible if player is mid-grasp during the brief hat protest dialogue.
                        wantRight = handDetector.IsRightPinching;
                        wantLeft = handDetector.IsLeftPinching;
                    }
                    break;

                case 2:
                    if (!_duelStory) break;
                    switch (_duelStory.CurrentStage)
                    {
                        case DefenseStoryStage.Waiting_Unity1_BaguaReflect:
                            wantLeft = wantRight = true;
                            break;
                        case DefenseStoryStage.Waiting_Unity2_ThunderBreak:
                            wantRight = true;
                            // Left hand appears only while dispersing the incoming blue wave (or raised in XR).
                            wantLeft = ContainsAny(prompt, "左手", "蓝波") ||
                                       (isXR && IsXRHandRaised(handDetector.Left));
                            break;
                        case DefenseStoryStage.Waiting_Unity3_ReturnWand:
                            wantRight = true;
                            break;
                        case DefenseStoryStage.Playing_D04_ApplauseAndStamp:
                            wantRight = ContainsAny(prompt, "等教授握稳", "松开手指");
                            break;
                    }
                    break;

                case 3:
                    if (!_flightRig || !story) break;
                    switch (_flightRig.CurrentStage)
                    {
                        case FlightClassStage.WaitingToStepOnSword:
                            if (isAction && ContainsAny(prompt, "推掌", "起飞"))
                                wantRight = true;
                            break;
                        case FlightClassStage.FlyingChaseSnitch:
                            if (_flightRig.InSkyway || story.IsPlaying)
                                wantLeft = wantRight = true;
                            else if (isAction && ContainsAny(prompt, "推掌", "抓住", "抓到", "捏住", "放慢"))
                            {
                                wantRight = true;
                            }
                            break;
                        case FlightClassStage.SnitchCaughtComplete:
                        case FlightClassStage.ReturningSnitch:
                            wantRight = true;
                            break;
                    }
                    break;
            }

            ApplyXRComfortFilter(isXR, ref wantLeft, ref wantRight);
        }

        private void ApplyXRComfortFilter(bool isXR, ref bool wantLeft, ref bool wantRight)
        {
            if (!isXR || (!wantLeft && !wantRight)) return;
            // On real PICO hardware inside an active interaction window:
            //  - Allow left-handed players to use their left hand naturally for single-hand pinch/grab tasks
            //  - Hide either hand if lowered down at the waist/outside the forward comfort cone
            if (wantRight && !wantLeft &&
                (handDetector.IsLeftPinching || (IsXRHandRaised(handDetector.Left) && !IsXRHandRaised(handDetector.Right))))
            {
                wantLeft = true;
            }
            if (wantLeft && !IsXRHandInView(handDetector.Left)) wantLeft = false;
            if (wantRight && !IsXRHandInView(handDetector.Right)) wantRight = false;
        }

        private bool IsXRHandRaised(HandSample sample)
        {
            if (!sample.Tracked || !headCamera) return false;
            Vector3 local = headCamera.InverseTransformPoint(sample[UnityEngine.XR.Hands.XRHandJointID.Palm].position);
            return local.z > .16f && local.y > -.34f;
        }

        private bool IsXRHandInView(HandSample sample)
        {
            if (!sample.Tracked || !headCamera) return false;
            if (sample.Pinching) return true;
            Vector3 local = headCamera.InverseTransformPoint(sample[UnityEngine.XR.Hands.XRHandJointID.Palm].position);
            return local.z > .10f && local.y > -.44f;
        }

        private static bool ContainsAny(string text, params string[] needles)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < needles.Length; i++)
                if (text.IndexOf(needles[i], StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        // Desktop keyboard preview has neither a gaze ray nor a fingertip
        // with which to use the floating orb. Keep both available in XR.
        private bool KeyboardPreview => StoryFlow.Active != null &&
            !UnityEngine.XR.XRSettings.isDeviceActive &&
            (handDetector == null || (!handDetector.IsRightHandTracked && !handDetector.IsLeftHandTracked));

#if UNITY_EDITOR
        private void CreateFloatingControlPanel()
        {
            if (poseRecorder == null) poseRecorder = FindAnyObjectByType<PoseRecorder>();
            _sceneName = SceneManager.GetActiveScene().name;
            _sceneGuideLine = ResolveSceneGuideText(_sceneName);
            _cnFont = CreateChineseSafeFont(28);
            InitClickAudio();

            // Main Panel Root
            var panelGo = new GameObject("VR_BareHandControlPanel");
            panelGo.transform.SetParent(transform, false);
            _panelRoot = panelGo.transform;

            Material bgMat = CreateUnlitMaterial(new Color(0.07f, 0.09f, 0.14f, 0.84f), transparent: true);
            Material borderMat = CreateUnlitMaterial(new Color(0.88f, 0.72f, 0.28f, 0.75f), transparent: true);

            // Backing plate (local -Z faces the user)
            var backPlate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backPlate.name = "PanelBackdrop";
            backPlate.transform.SetParent(_panelRoot, false);
            backPlate.transform.localPosition = new Vector3(0f, 0f, 0.012f);
            backPlate.transform.localScale = new Vector3(0.52f, 0.34f, 0.010f);
            Destroy(backPlate.GetComponent<Collider>());
            var backR = backPlate.GetComponent<Renderer>();
            backR.sharedMaterial = bgMat;
            backR.shadowCastingMode = ShadowCastingMode.Off;

            // Top & Bottom thin gold accent bars
            CreateUnlitPlate("GoldBar_Top", _panelRoot, new Vector3(0f, 0.168f, 0.008f), new Vector3(0.52f, 0.006f, 0.012f), borderMat);
            CreateUnlitPlate("GoldBar_Bottom", _panelRoot, new Vector3(0f, -0.168f, 0.008f), new Vector3(0.52f, 0.006f, 0.012f), borderMat);

            // World-Space Canvas for Status Readout Header (no EventSystem/GraphicRaycaster needed!)
            var headerCanvasGo = new GameObject("PanelStatusCanvas");
            headerCanvasGo.transform.SetParent(_panelRoot, false);
            headerCanvasGo.transform.localPosition = new Vector3(0f, 0.118f, 0.004f);
            headerCanvasGo.transform.localRotation = Quaternion.identity;
            headerCanvasGo.transform.localScale = Vector3.one * 0.0005f;
            var headerCanvas = headerCanvasGo.AddComponent<Canvas>();
            headerCanvas.renderMode = RenderMode.WorldSpace;
            var headerRect = headerCanvasGo.GetComponent<RectTransform>();
            headerRect.sizeDelta = new Vector2(980f, 150f);

            _statusHeaderText = CreateCanvasText("StatusGuideLine", headerCanvasGo.transform, new Vector2(0f, 34f), new Vector2(960f, 70f), 32, new Color(1f, 0.90f, 0.45f), _sceneGuideLine);
            _statusTelemetryText = CreateCanvasText("StatusTelemetryLine", headerCanvasGo.transform, new Vector2(0f, -34f), new Vector2(960f, 64f), 26, new Color(0.76f, 0.92f, 1f), "等待裸手追踪...");

            // Row 1: 4 Scene Switch Buttons
            float row1Y = 0.042f;
            Color sceneBtnColor = new Color(0.16f, 0.24f, 0.38f, 0.94f);
            Color activeSceneColor = new Color(0.56f, 0.42f, 0.14f, 0.96f);

            AddPokeButton("楼梯大厅", new Vector3(-0.186f, row1Y, 0f), new Vector2(0.114f, 0.048f),
                _sceneName == "Scene0_StaircaseHall" ? activeSceneColor : sceneBtnColor,
                () => LoadSceneSafe("Scene0_StaircaseHall"));
            AddPokeButton("魔咒课", new Vector3(-0.062f, row1Y, 0f), new Vector2(0.114f, 0.048f),
                _sceneName == "Scene1_CharmsClass" ? activeSceneColor : sceneBtnColor,
                () => LoadSceneSafe("Scene1_CharmsClass"));
            AddPokeButton("防御课", new Vector3(0.062f, row1Y, 0f), new Vector2(0.114f, 0.048f),
                _sceneName == "Scene2_DefenseDuel" ? activeSceneColor : sceneBtnColor,
                () => LoadSceneSafe("Scene2_DefenseDuel"));
            AddPokeButton("飞行课", new Vector3(0.186f, row1Y, 0f), new Vector2(0.114f, 0.048f),
                _sceneName == "Scene3_FlyingClass" ? activeSceneColor : sceneBtnColor,
                () => LoadSceneSafe("Scene3_FlyingClass"));

            // Row 2: Scene-Specific Quick Trigger Buttons
            float row2Y = -0.028f;
            Color actionBtnColor = new Color(0.14f, 0.42f, 0.36f, 0.95f);
            BuildSceneSpecificActionRow(row2Y, actionBtnColor);

            // Row 3: Utility Buttons (Reset, Stamp S, Record Take, Hide Panel)
            float row3Y = -0.104f;
            AddPokeButton("重置本关", new Vector3(-0.186f, row3Y, 0f), new Vector2(0.114f, 0.048f),
                new Color(0.42f, 0.20f, 0.18f, 0.95f),
                () => TriggerActionWithToast(ShotAction.ResetLevel, "已重置本关"));
            AddPokeButton(_sceneName.Contains("Defense") ? "递还魔杖" : "成绩单", new Vector3(-0.062f, row3Y, 0f), new Vector2(0.114f, 0.048f),
                new Color(0.62f, 0.22f, 0.16f, 0.95f),
                () =>
                {
                    if (_sceneName.Contains("Defense")) TriggerActionWithToast(ShotAction.AwardSStamp, "递还魔杖");
                    else FindAnyObjectByType<SGradeReportCard>()?.ShowQuestScrollBrief();
                });
            _recordButton = AddPokeButton("录制动作", new Vector3(0.062f, row3Y, 0f), new Vector2(0.114f, 0.048f),
                _recordIdleColor,
                ToggleRecordingFromPanel);
            AddPokeButton("隐藏面板", new Vector3(0.186f, row3Y, 0f), new Vector2(0.114f, 0.048f),
                new Color(0.22f, 0.24f, 0.30f, 0.95f),
                () => SetPanelCollapsed(true));

            // Collapsed Reopen Floating Orb (unobtrusive tiny orb at lower-left)
            var orbRootGo = new GameObject("VR_PanelReopenOrb");
            orbRootGo.transform.SetParent(transform, false);
            _reopenOrbRoot = orbRootGo.transform;

            var orbMat = CreateUnlitMaterial(new Color(0.24f, 0.88f, 0.92f, 0.65f), transparent: true);
            var orbMesh = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orbMesh.name = "ReopenOrbVisual";
            orbMesh.transform.SetParent(_reopenOrbRoot, false);
            orbMesh.transform.localScale = Vector3.one * 0.056f;
            Destroy(orbMesh.GetComponent<Collider>());
            var orbR = orbMesh.GetComponent<Renderer>();
            orbR.sharedMaterial = orbMat;
            orbR.shadowCastingMode = ShadowCastingMode.Off;

            var orbCanvasGo = new GameObject("OrbLabelCanvas");
            orbCanvasGo.transform.SetParent(_reopenOrbRoot, false);
            orbCanvasGo.transform.localPosition = new Vector3(0f, 0f, -0.032f);
            orbCanvasGo.transform.localScale = Vector3.one * 0.00045f;
            var orbCanvas = orbCanvasGo.AddComponent<Canvas>();
            orbCanvas.renderMode = RenderMode.WorldSpace;
            orbCanvasGo.GetComponent<RectTransform>().sizeDelta = new Vector2(160f, 80f);
            CreateCanvasText("OrbLabel", orbCanvasGo.transform, Vector2.zero, new Vector2(160f, 70f), 34, Color.white, "面板");

            _reopenOrbButton = new PokeButtonItem
            {
                Root = orbRootGo,
                PlateTransform = orbMesh.transform,
                PlateRenderer = orbR,
                RuntimeMat = orbMat,
                BaseColor = new Color(0.24f, 0.88f, 0.92f, 0.65f),
                HoverColor = new Color(1.0f, 0.86f, 0.28f, 0.90f),
                FlashColor = Color.white,
                HalfSize = new Vector2(0.042f, 0.042f),
                OnPressed = () => SetPanelCollapsed(false),
                LastPressTime = -10f,
                BaseLocalPos = Vector3.zero
            };

            SetPanelCollapsed(StoryFlow.Active != null);
        }

        private void BuildSceneSpecificActionRow(float rowY, Color btnColor)
        {
            if (_sceneName.IndexOf("Staircase", StringComparison.OrdinalIgnoreCase) >= 0 ||
                _sceneName.IndexOf("Scene0", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                bool storyHall = StoryFlow.Active != null;
                var size = new Vector2(storyHall ? 0.20f : 0.146f, 0.052f);
                if (!storyHall)
                {
                    AddPokeButton("接信 / 入门", new Vector3(-0.162f, rowY, 0f), size, btnColor,
                        () => TriggerActionWithToast(ShotAction.OpenPortalLetter, "接信 / 入门"));
                }
                AddPokeButton("挂画 / 换位", new Vector3(storyHall ? -0.115f : 0f, rowY, 0f), size, btnColor,
                    () => TriggerActionWithToast(ShotAction.PalmPush, "挂画 / 换位"));
                AddPokeButton("对接断梯", new Vector3(storyHall ? 0.115f : 0.162f, rowY, 0f), size, btnColor,
                    () => TriggerActionWithToast(ShotAction.SquatStairAlign, "触发：对接旋转断梯"));
            }
            else if (_sceneName.IndexOf("Charms", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     _sceneName.IndexOf("Scene1", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                AddPokeButton("起!全屋飞", new Vector3(-0.115f, rowY, 0f), new Vector2(0.20f, 0.052f), btnColor,
                    () => TriggerActionWithToast(ShotAction.PalmLiftRise, "触发：起! 全屋漂浮"));
                AddPokeButton("归位 / 收", new Vector3(0.115f, rowY, 0f), new Vector2(0.20f, 0.052f), btnColor,
                    () => TriggerActionWithToast(ShotAction.PalmDownSettle, "逐件归位 / 收尾"));
            }
            else if (_sceneName.IndexOf("Defense", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     _sceneName.IndexOf("Duel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     _sceneName.IndexOf("Scene2", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                AddPokeButton("对手发咒", new Vector3(-0.162f, rowY, 0f), new Vector2(0.146f, 0.052f), btnColor,
                    () => TriggerActionWithToast(ShotAction.EnemyCastSpell, "触发：对手施放魔咒"));
                AddPokeButton("八卦盾", new Vector3(0.0f, rowY, 0f), new Vector2(0.146f, 0.052f), btnColor,
                    () => TriggerActionWithToast(ShotAction.BaguaReflectShield, "触发：展开立体八卦盾"));
                AddPokeButton("天雷破盾", new Vector3(0.162f, rowY, 0f), new Vector2(0.146f, 0.052f), btnColor,
                    () => TriggerActionWithToast(ShotAction.ThunderSlash, "触发：天雷破盾击落魔杖"));
            }
            else if (_sceneName.IndexOf("Flying", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     _sceneName.IndexOf("Flight", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     _sceneName.IndexOf("Scene3", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                AddPokeButton("召飞剑", new Vector3(-0.162f, rowY, 0f), new Vector2(0.146f, 0.052f), btnColor,
                    () => TriggerActionWithToast(ShotAction.SummonFlyingSword, "触发：召唤本命飞剑"));
                AddPokeButton("起飞/加速", new Vector3(0.0f, rowY, 0f), new Vector2(0.146f, 0.052f), btnColor,
                    () => TriggerActionWithToast(ShotAction.FlightBoost, "触发：御剑起飞 / 音爆加速"));
                AddPokeButton("抓球 / 交还", new Vector3(0.162f, rowY, 0f), new Vector2(0.146f, 0.052f), btnColor,
                    () => TriggerActionWithToast(ShotAction.GrabGoldenSnitch, "抓球 / 交还"));
            }
            else
            {
                // Generic fallback if tested in another scene
                AddPokeButton("推掌触发", new Vector3(0f, rowY, 0f), new Vector2(0.22f, 0.052f), btnColor,
                    () => TriggerActionWithToast(ShotAction.PalmPush, "触发：推掌"));
            }
        }

        private PokeButtonItem AddPokeButton(string label, Vector3 localPos, Vector2 size, Color baseColor, Action onPressed)
        {
            var btnRoot = new GameObject($"Btn_{label}");
            btnRoot.transform.SetParent(_panelRoot, false);
            btnRoot.transform.localPosition = localPos;

            Material mat = CreateUnlitMaterial(baseColor, transparent: true);
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "Plate";
            plate.transform.SetParent(btnRoot.transform, false);
            plate.transform.localScale = new Vector3(size.x, size.y, 0.014f);
            Destroy(plate.GetComponent<Collider>());

            var rend = plate.GetComponent<Renderer>();
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = ShadowCastingMode.Off;

            var canvasGo = new GameObject("LabelCanvas");
            canvasGo.transform.SetParent(plate.transform, false);
            canvasGo.transform.localPosition = new Vector3(0f, 0f, -0.58f);
            // Undo parent non-uniform scale so canvas text stays crisp & unstretched
            canvasGo.transform.localScale = new Vector3(0.0005f / size.x, 0.0005f / size.y, 0.0005f / 0.014f);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rect = canvasGo.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(size.x * 2000f, size.y * 2000f);

            Text labelText = CreateCanvasText("LabelText", canvasGo.transform, Vector2.zero, rect.sizeDelta, 32, Color.white, label);

            var item = new PokeButtonItem
            {
                Root = btnRoot,
                PlateTransform = plate.transform,
                PlateRenderer = rend,
                LabelText = labelText,
                RuntimeMat = mat,
                BaseColor = baseColor,
                HoverColor = Color.Lerp(baseColor, new Color(1f, 0.86f, 0.34f, 1f), 0.52f),
                FlashColor = new Color(1f, 0.96f, 0.65f, 1f),
                HalfSize = size * 0.5f,
                OnPressed = onPressed,
                LastPressTime = -10f,
                BaseLocalPos = Vector3.zero
            };
            _panelButtons.Add(item);
            return item;
        }

        private void UpdateControlPanel()
        {
            if (headCamera == null) return;
            if (_panelRoot == null)
            {
                if (!showControlPanel) return;
                CreateFloatingControlPanel();
            }

            if (!showControlPanel || (KeyboardPreview && _panelCollapsed))
            {
                if (_panelRoot.gameObject.activeSelf) _panelRoot.gameObject.SetActive(false);
                if (_reopenOrbRoot != null && _reopenOrbRoot.gameObject.activeSelf) _reopenOrbRoot.gameObject.SetActive(false);
                return;
            }

            UpdateLazyPanelPose();

            // Gather tracked fingertip world positions (direct bare-hand proximity poke)
            bool hasRightTip = handDetector != null && handDetector.IsRightHandTracked;
            bool hasLeftTip = handDetector != null && handDetector.IsLeftHandTracked;
            Vector3 rightTip = hasRightTip ? handDetector.RightIndexTipPose.position : Vector3.zero;
            Vector3 leftTip = hasLeftTip ? handDetector.LeftIndexTipPose.position : Vector3.zero;

            if (_panelCollapsed)
            {
                if (_panelRoot.gameObject.activeSelf) _panelRoot.gameObject.SetActive(false);
                if (_reopenOrbRoot != null)
                {
                    if (!_reopenOrbRoot.gameObject.activeSelf) _reopenOrbRoot.gameObject.SetActive(true);
                    UpdateSinglePokeButton(_reopenOrbButton, hasRightTip, rightTip, hasLeftTip, leftTip);
                }
            }
            else
            {
                if (!_panelRoot.gameObject.activeSelf) _panelRoot.gameObject.SetActive(true);
                if (_reopenOrbRoot != null && _reopenOrbRoot.gameObject.activeSelf) _reopenOrbRoot.gameObject.SetActive(false);

                for (int i = 0; i < _panelButtons.Count; i++)
                {
                    UpdateSinglePokeButton(_panelButtons[i], hasRightTip, rightTip, hasLeftTip, leftTip);
                }

                UpdateStatusReadoutText();
            }
        }

        private void UpdateLazyPanelPose()
        {
            Vector3 flatForward = Vector3.ProjectOnPlane(headCamera.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
            flatForward.Normalize();
            Vector3 flatRight = Vector3.Cross(Vector3.up, flatForward).normalized;

            Vector3 desiredPos = headCamera.position
                                 + flatForward * panelCameraOffset.z
                                 + flatRight * panelCameraOffset.x
                                 + Vector3.up * panelCameraOffset.y;

            Vector3 lookToHead = (desiredPos - headCamera.position).normalized;
            Quaternion desiredRot = Quaternion.LookRotation(lookToHead, Vector3.up);

            if (!_panelInitializedPose)
            {
                _panelAnchorPos = desiredPos;
                _panelAnchorRot = desiredRot;
                _panelInitializedPose = true;
            }
            else
            {
                // Lazy follow: smoothly recenter if player walks/rides spline (>0.38m) or turns >38 deg
                float dist = Vector3.Distance(_panelAnchorPos, desiredPos);
                float yawDiff = Quaternion.Angle(_panelAnchorRot, desiredRot);
                if (dist > 0.38f || yawDiff > 38f)
                {
                    float followT = 1f - Mathf.Exp(-3.5f * Time.deltaTime);
                    _panelAnchorPos = Vector3.Lerp(_panelAnchorPos, desiredPos, followT);
                    _panelAnchorRot = Quaternion.Slerp(_panelAnchorRot, desiredRot, followT);
                }
            }

            _panelRoot.SetPositionAndRotation(_panelAnchorPos, _panelAnchorRot);

            if (_reopenOrbRoot != null)
            {
                Vector3 orbDesiredPos = headCamera.position
                                        + flatForward * reopenOrbOffset.z
                                        + flatRight * reopenOrbOffset.x
                                        + Vector3.up * reopenOrbOffset.y;
                _reopenOrbRoot.position = Vector3.Lerp(_reopenOrbRoot.position, orbDesiredPos, 1f - Mathf.Exp(-5.0f * Time.deltaTime));
                _reopenOrbRoot.rotation = Quaternion.LookRotation((_reopenOrbRoot.position - headCamera.position).normalized, Vector3.up);
            }
        }

        private void UpdateSinglePokeButton(
            PokeButtonItem btn, bool hasRightTip, Vector3 rightTip, bool hasLeftTip, Vector3 leftTip)
        {
            if (btn == null || btn.Root == null) return;

            bool hovered = false;
            bool insidePress = false;

            if (hasRightTip)
            {
                EvaluateTipAgainstButton(btn, rightTip, ref hovered, ref insidePress);
            }
            if (hasLeftTip)
            {
                EvaluateTipAgainstButton(btn, leftTip, ref hovered, ref insidePress);
            }

            if (insidePress && !btn.WasInsidePressZone && Time.time - btn.LastPressTime >= buttonCooldown)
            {
                btn.LastPressTime = Time.time;
                btn.FlashTimer = 0.24f;
                PlayClickFeedback();
                btn.OnPressed?.Invoke();
            }
            btn.WasInsidePressZone = insidePress;

            if (btn.FlashTimer > 0f)
            {
                btn.FlashTimer -= Time.deltaTime;
            }

            // Visual color & press-in depression feedback
            Color targetColor = btn.FlashTimer > 0f
                ? btn.FlashColor
                : (hovered ? btn.HoverColor : btn.BaseColor);

            SetMaterialColor(btn.RuntimeMat, targetColor);

            float targetDepth = insidePress ? 0.006f : (hovered ? 0.002f : 0f);
            Vector3 desiredLocal = btn.BaseLocalPos + new Vector3(0f, 0f, targetDepth);
            btn.PlateTransform.localPosition = Vector3.Lerp(btn.PlateTransform.localPosition, desiredLocal, Time.deltaTime * 18f);
        }

        private void EvaluateTipAgainstButton(PokeButtonItem btn, Vector3 tipWorldPos, ref bool hovered, ref bool insidePress)
        {
            Vector3 local = btn.Root.transform.InverseTransformPoint(tipWorldPos);
            float absX = Mathf.Abs(local.x);
            float absY = Mathf.Abs(local.y);

            // Button face faces local -Z (toward the player)
            if (absX <= btn.HalfSize.x + 0.014f && absY <= btn.HalfSize.y + 0.014f &&
                local.z >= -pokeHoverDistance && local.z <= 0.045f)
            {
                hovered = true;
            }

            if (absX <= btn.HalfSize.x + 0.007f && absY <= btn.HalfSize.y + 0.007f &&
                local.z >= -pokeTriggerDistance && local.z <= 0.030f)
            {
                insidePress = true;
            }
        }

        private void UpdateStatusReadoutText()
        {
            if (_statusHeaderText != null)
            {
                if (_transientToastTimer > 0f)
                {
                    _transientToastTimer -= Time.deltaTime;
                    _statusHeaderText.text = $"★ {_transientToast}";
                }
                else
                {
                    _statusHeaderText.text = _sceneGuideLine;
                }
            }

            if (_statusTelemetryText != null)
            {
                if (handDetector == null)
                {
                    _statusTelemetryText.text = "未绑定 TaoistHandPoseDetector";
                    return;
                }

                string lState = handDetector.IsLeftHandTracked
                    ? (handDetector.IsLeftPinching ? "追踪[捏合]" : "追踪")
                    : "未追踪";
                string rTag = handDetector.IsRightPinching
                    ? "[捏合]"
                    : (handDetector.IsRightSwordFinger ? "[剑指]" : "");
                string rState = handDetector.IsRightHandTracked ? $"追踪{rTag}" : "未追踪";

                _statusTelemetryText.text =
                    $"左手:{lState}  |  右手:{rState}  |  蹲差:{handDetector.HeadHeightDelta:+0.00;-0.00}m";
            }

            UpdateRecordButtonVisual();
        }

        private void ToggleRecordingFromPanel()
        {
            if (poseRecorder == null)
            {
                _fallbackRecordingState = !_fallbackRecordingState;
            }
            bool willRecord = poseRecorder != null ? !poseRecorder.IsRecording : _fallbackRecordingState;
            ShowToast(willRecord ? "开始录制动作 JSON（请合掌同步）" : "录制已保存至 Recordings/");
            triggerBus?.TriggerFromGesture(ShotAction.ToggleRecording);
            UpdateRecordButtonVisual();
        }

        private void UpdateRecordButtonVisual()
        {
            if (_recordButton == null) return;
            bool isRecording = poseRecorder != null ? poseRecorder.IsRecording : _fallbackRecordingState;
            if (isRecording == _lastDisplayedRecordingState) return;
            _lastDisplayedRecordingState = isRecording;

            if (_recordButton.LabelText != null)
            {
                _recordButton.LabelText.text = isRecording ? "● 停止录制" : "录制动作";
            }
            _recordButton.BaseColor = isRecording ? _recordActiveColor : _recordIdleColor;
            _recordButton.HoverColor = Color.Lerp(_recordButton.BaseColor, new Color(1f, 0.86f, 0.34f, 1f), 0.45f);
        }

        private void SetPanelCollapsed(bool collapsed)
        {
            _panelCollapsed = collapsed;
            if (_panelRoot != null) _panelRoot.gameObject.SetActive(!collapsed);
            if (_reopenOrbRoot != null) _reopenOrbRoot.gameObject.SetActive(collapsed);
        }

        private void TriggerActionWithToast(ShotAction action, string toast)
        {
            ShowToast(toast);
            triggerBus?.TriggerFromPanel(action);
        }

        private void LoadSceneSafe(string targetScene)
        {
            if (Application.CanStreamedLevelBeLoaded(targetScene))
            {
                ShowToast($"正在切换：{targetScene}");
                if (StoryFlow.Active != null) StoryFlow.Active.GoTo(targetScene);
                else SceneManager.LoadScene(targetScene);
            }
            else
            {
                ShowToast($"场景未加入 BuildSettings：{targetScene}");
                Debug.LogWarning($"[TaoistVRHandHUD] 无法加载场景 '{targetScene}'，请先运行菜单 TaoistMagicAcademy/一键生成全部 4 个 v3 可玩场景 将其注册至 Build Settings。");
            }
        }

        private void ShowToast(string msg, float seconds = 2.0f)
        {
            _transientToast = msg;
            _transientToastTimer = seconds;
        }

        private static string ResolveSceneGuideText(string sceneName)
        {
            if (sceneName.IndexOf("Staircase", StringComparison.OrdinalIgnoreCase) >= 0 ||
                sceneName.IndexOf("Scene0", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return StoryFlow.Active != null
                    ? "左右各看一次再回正 → 挂画换位 → 领成绩单 → 蹲起对接"
                    : "接信入门 → 挂画换位 → 领成绩单 → 蹲起对接";
            }
            if (sceneName.IndexOf("Charms", StringComparison.OrdinalIgnoreCase) >= 0 ||
                sceneName.IndexOf("Scene1", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "翻掌起物 → 假发、尖帽、古书归位 → 压掌留下羽毛";
            }
            if (sceneName.IndexOf("Defense", StringComparison.OrdinalIgnoreCase) >= 0 ||
                sceneName.IndexOf("Duel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                sceneName.IndexOf("Scene2", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "双掌描弧反弹 → 并指画闪电破盾 → 递还魔杖";
            }
            if (sceneName.IndexOf("Flying", StringComparison.OrdinalIgnoreCase) >= 0 ||
                sceneName.IndexOf("Flight", StringComparison.OrdinalIgnoreCase) >= 0 ||
                sceneName.IndexOf("Scene3", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "捏合手指，召唤飞剑 → 推掌起飞 → 抓球 → 放回木盒";
            }
            return $"【道士魔法学院 v3】当前场景：{sceneName}";
        }

        // =====================================================================
        // Helpers: Chinese Font, URP Unlit Material, Procedural Click Beep
        // =====================================================================

#endif
        internal static Font CreateChineseSafeFont(int size)
        {
            try
            {
                string[] installed = Font.GetOSInstalledFontNames();
                if (installed != null && installed.Length > 0)
                {
                    string[] preferredPatterns =
                    {
                        "Microsoft YaHei",
                        "SimHei",
                        "NotoSansCJK",
                        "Noto Sans CJK",
                        "NotoSansSC",
                        "SourceHanSans",
                        "DroidSansFallback",
                        "PingFang",
                        "Heiti",
                        "FangSong",
                        "Songti",
                        "CJK",
                        "Han",
                        "SC"
                    };

                    var matched = new List<string>();
                    for (int p = 0; p < preferredPatterns.Length; p++)
                    {
                        string pattern = preferredPatterns[p];
                        for (int i = 0; i < installed.Length; i++)
                        {
                            string fontName = installed[i];
                            if (string.IsNullOrEmpty(fontName)) continue;
                            if (fontName.IndexOf(pattern, StringComparison.OrdinalIgnoreCase) >= 0 &&
                                !matched.Contains(fontName))
                            {
                                matched.Add(fontName);
                            }
                        }
                    }

                    if (matched.Count > 0)
                    {
                        Font dynamicCjk = Font.CreateDynamicFontFromOSFont(matched.ToArray(), size);
                        if (dynamicCjk != null) return dynamicCjk;
                    }
                }

                // Direct fallback if GetOSInstalledFontNames is empty on a device
                Font directOsFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei", "SimHei", "NotoSansCJK", "Noto Sans CJK SC", "DroidSansFallback" }, size);
                if (directOsFont != null) return directOsFont;
            }
            catch
            {
                // Safe fallback below
            }

            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

#if UNITY_EDITOR
        private Text CreateCanvasText(string name, Transform parent, Vector2 anchoredPos, Vector2 sizeDelta, int fontSize, Color color, string initialText)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = sizeDelta;

            var txt = go.AddComponent<Text>();
            txt.font = _cnFont;
            txt.fontSize = fontSize;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = color;
            txt.text = initialText;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }

        private void CreateUnlitPlate(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        private Material CreateUnlitMaterial(Color color, bool transparent)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader);

            if (transparent)
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }

            SetMaterialColor(mat, color);
            _ownedMaterials.Add(mat);
            return mat;
        }

        private static void SetMaterialColor(Material mat, Color color)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        }

        private void InitClickAudio()
        {
            _clickAudio = gameObject.AddComponent<AudioSource>();
            _clickAudio.playOnAwake = false;
            _clickAudio.spatialBlend = 0f;
            _clickAudio.volume = 0.25f;

            // Generate a tiny 45ms tactile wooden-chime click (no external wav dependency)
            const int sampleRate = 22050;
            int sampleCount = (int)(sampleRate * 0.045f);
            float[] samples = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Exp(-t * 65f);
                samples[i] = Mathf.Sin(2f * Mathf.PI * 880f * t) * env * 0.5f;
            }
            _clickClip = AudioClip.Create("VRPokeClick", sampleCount, 1, sampleRate, false);
            _clickClip.SetData(samples, 0);
        }

        private void PlayClickFeedback()
        {
            if (_clickAudio != null && _clickClip != null)
            {
                _clickAudio.PlayOneShot(_clickClip);
            }
        }
#endif
    }
}
