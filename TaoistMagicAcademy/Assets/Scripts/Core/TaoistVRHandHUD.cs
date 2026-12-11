using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Management;

namespace TaoistMagicAcademy.Core
{
    /// <summary>
    /// v3 VR 纯裸手可视化 + 视线准星 + 免手柄可戳控浮动控制面板：
    /// 1. 26 关节裸手可视化：左手翠绿 / 右手青金，捏合时拇指与食指尖高亮金白，剑指时食指与中指高亮青金；离线回放自动隐藏。
    /// 2. 轻微中央视线准星：距眼前 2m 的细腻光环，方便魔咒课隔空锁物与防御课天雷锁敌。
    /// 3. 3D 裸手直戳浮动面板（零 EventSystem / XRUIInputModule 依赖，直接用食指尖局部空间距离判定悬停与按压）：
    ///    支持 4 大场景一键切换、当前关卡核心动作快捷触发、重置/盖章与一键折叠为左下角微光球（不遮挡录屏）。
    /// </summary>
    public class TaoistVRHandHUD : MonoBehaviour
    {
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

        [Header("核心引用")]
        [SerializeField] private ShotTriggerBus triggerBus;
        [SerializeField] private TaoistHandPoseDetector handDetector;
        [SerializeField] private PoseRecorder poseRecorder;
        [SerializeField] private Transform xrOriginTransform;
        [SerializeField] private Transform headCamera;

        [Header("显示开关")]
        [SerializeField] private bool showHandVisuals = true;
        [SerializeField] private bool showGazeReticle = true;
        [SerializeField] private bool showControlPanel = true;
        [Tooltip("PoseReplayer 离线 4K 重渲染期间自动隐藏全部手势球、准星与面板")]
        [SerializeField] private bool hideDuringReplay = true;

        [Header("裸手戳控判定参数（米 / 秒）")]
        [SerializeField] private float pokeTriggerDistance = 0.036f;
        [SerializeField] private float pokeHoverDistance = 0.085f;
        [SerializeField] private float buttonCooldown = 0.55f;

        [Header("浮动面板相对头显偏移")]
        [SerializeField] private Vector3 panelCameraOffset = new Vector3(-0.26f, -0.20f, 0.52f);
        [SerializeField] private Vector3 reopenOrbOffset = new Vector3(-0.34f, -0.34f, 0.42f);

        private XRHandSubsystem _handSubsystem;
        private int _jointCount;
        private Transform _handVisualRoot;
        private Transform[] _leftJoints;
        private Transform[] _rightJoints;
        private Renderer[] _leftRenderers;
        private Renderer[] _rightRenderers;

        private Material _matLeftBase;
        private Material _matRightBase;
        private Material _matPinchGlow;
        private Material _matSwordGlow;
        private Material _matReticleIdle;
        private Material _matReticlePinch;
        private readonly List<Material> _ownedMaterials = new List<Material>();

        private Transform _reticleRoot;
        private Renderer[] _reticleRenderers;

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
        private bool _isQuittingOrDisabled;

        private static readonly int IndexThumbTip = XRHandJointID.ThumbTip.ToIndex();
        private static readonly int IndexIndexTip = XRHandJointID.IndexTip.ToIndex();
        private static readonly int IndexMiddleTip = XRHandJointID.MiddleTip.ToIndex();
        private static readonly int IndexIndexDistal = XRHandJointID.IndexDistal.ToIndex();
        private static readonly int IndexMiddleDistal = XRHandJointID.MiddleDistal.ToIndex();
        private static readonly int IndexRingTip = XRHandJointID.RingTip.ToIndex();
        private static readonly int IndexLittleTip = XRHandJointID.LittleTip.ToIndex();
        private static readonly int IndexPalm = XRHandJointID.Palm.ToIndex();

        private void OnEnable()
        {
            _isQuittingOrDisabled = false;
        }

        private void OnDisable()
        {
            _isQuittingOrDisabled = true;
            _handSubsystem = null;
        }

        private void OnApplicationQuit()
        {
            _isQuittingOrDisabled = true;
            _handSubsystem = null;
        }

        private void Start()
        {
            if (headCamera == null && Camera.main != null)
            {
                headCamera = Camera.main.transform;
            }
            if (triggerBus == null)
            {
                triggerBus = FindFirstObjectByType<ShotTriggerBus>();
            }
            if (handDetector == null)
            {
                handDetector = FindFirstObjectByType<TaoistHandPoseDetector>();
            }
            if (poseRecorder == null)
            {
                poseRecorder = FindFirstObjectByType<PoseRecorder>();
            }

            _sceneName = SceneManager.GetActiveScene().name;
            _sceneGuideLine = ResolveSceneGuideText(_sceneName);
            _cnFont = CreateChineseSafeFont(28);
            InitClickAudio();

            CreateHandVisuals();
            CreateGazeReticle();
            CreateFloatingControlPanel();
            TryBindHandSubsystem();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null)
                {
                    Destroy(_ownedMaterials[i]);
                }
            }
            _ownedMaterials.Clear();

            if (_clickClip != null)
            {
                Destroy(_clickClip);
            }
        }

        private void Update()
        {
            if (_isQuittingOrDisabled) return;

            bool replayHidden = hideDuringReplay &&
                                ((triggerBus != null && triggerBus.IsReplayMode) ||
                                 (handDetector != null && handDetector.IsReplayOverride));

            if (replayHidden)
            {
                SetAllVisualsVisible(false);
                return;
            }

            UpdateHandVisuals();
            UpdateGazeReticle();
            UpdateControlPanel();
        }

        private void SetAllVisualsVisible(bool visible)
        {
            if (_handVisualRoot != null && _handVisualRoot.gameObject.activeSelf != visible)
                _handVisualRoot.gameObject.SetActive(visible);
            if (_reticleRoot != null && _reticleRoot.gameObject.activeSelf != visible)
                _reticleRoot.gameObject.SetActive(visible);
            if (_panelRoot != null && _panelRoot.gameObject.activeSelf != visible)
                _panelRoot.gameObject.SetActive(visible);
            if (_reopenOrbRoot != null && _reopenOrbRoot.gameObject.activeSelf != visible)
                _reopenOrbRoot.gameObject.SetActive(visible);
        }

        // =====================================================================
        // 1. 26-Joint Bare-Hand Visualizer
        // =====================================================================

        private void CreateHandVisuals()
        {
            _jointCount = XRHandJointID.EndMarker.ToIndex();
            _handVisualRoot = new GameObject("VR_BareHandVisuals").transform;
            _handVisualRoot.SetParent(transform, false);

            _matLeftBase = CreateUnlitMaterial(new Color(0.18f, 0.92f, 0.52f, 0.92f), transparent: true);
            _matRightBase = CreateUnlitMaterial(new Color(0.24f, 0.88f, 1.0f, 0.92f), transparent: true);
            _matPinchGlow = CreateUnlitMaterial(new Color(1.0f, 0.96f, 0.58f, 1.0f), transparent: false);
            _matSwordGlow = CreateUnlitMaterial(new Color(1.0f, 0.82f, 0.22f, 1.0f), transparent: false);

            BuildHandJointSpheres("LeftHand_26Joints", _matLeftBase, out _leftJoints, out _leftRenderers);
            BuildHandJointSpheres("RightHand_26Joints", _matRightBase, out _rightJoints, out _rightRenderers);
        }

        private void BuildHandJointSpheres(string groupName, Material baseMat, out Transform[] joints, out Renderer[] renderers)
        {
            var group = new GameObject(groupName).transform;
            group.SetParent(_handVisualRoot, false);

            joints = new Transform[_jointCount];
            renderers = new Renderer[_jointCount];

            for (int i = 0; i < _jointCount; i++)
            {
                var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = $"Joint_{i:00}";
                sphere.transform.SetParent(group, false);
                Destroy(sphere.GetComponent<Collider>());

                float size = GetBaseJointDiameter(i);
                sphere.transform.localScale = Vector3.one * size;

                var r = sphere.GetComponent<Renderer>();
                r.sharedMaterial = baseMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;

                sphere.SetActive(false);
                joints[i] = sphere.transform;
                renderers[i] = r;
            }
        }

        private float GetBaseJointDiameter(int jointIndex)
        {
            if (jointIndex == IndexPalm) return 0.024f;
            if (jointIndex == IndexThumbTip || jointIndex == IndexIndexTip ||
                jointIndex == IndexMiddleTip || jointIndex == IndexRingTip || jointIndex == IndexLittleTip)
            {
                return 0.017f;
            }
            return 0.0125f;
        }

        private void UpdateHandVisuals()
        {
            if (_handVisualRoot == null) return;
            if (!showHandVisuals)
            {
                if (_handVisualRoot.gameObject.activeSelf) _handVisualRoot.gameObject.SetActive(false);
                return;
            }
            if (!_handVisualRoot.gameObject.activeSelf) _handVisualRoot.gameObject.SetActive(true);

            if (_handSubsystem == null || !_handSubsystem.running)
            {
                TryBindHandSubsystem();
                if (_handSubsystem == null || !_handSubsystem.running)
                {
                    HideHandSpheres(_leftJoints);
                    HideHandSpheres(_rightJoints);
                    return;
                }
            }

            try
            {
                _handSubsystem.TryUpdateHands(XRHandSubsystem.UpdateType.Dynamic);

                bool leftPinch = handDetector != null && handDetector.IsLeftPinching;
                bool rightPinch = handDetector != null && handDetector.IsRightPinching;
                bool rightSword = handDetector != null && handDetector.IsRightSwordFinger;

                UpdateSingleHandSpheres(_handSubsystem.leftHand, _leftJoints, _leftRenderers, _matLeftBase, leftPinch, isSwordFinger: false);
                UpdateSingleHandSpheres(_handSubsystem.rightHand, _rightJoints, _rightRenderers, _matRightBase, rightPinch, rightSword);
            }
            catch (ObjectDisposedException)
            {
                _handSubsystem = null;
                HideHandSpheres(_leftJoints);
                HideHandSpheres(_rightJoints);
            }
            catch (ArgumentNullException)
            {
                _handSubsystem = null;
                HideHandSpheres(_leftJoints);
                HideHandSpheres(_rightJoints);
            }
        }

        private static void HideHandSpheres(Transform[] joints)
        {
            if (joints == null) return;
            for (int i = 0; i < joints.Length; i++)
            {
                if (joints[i] != null && joints[i].gameObject.activeSelf)
                {
                    joints[i].gameObject.SetActive(false);
                }
            }
        }

        private void UpdateSingleHandSpheres(
            XRHand hand, Transform[] joints, Renderer[] renderers,
            Material baseMat, bool isPinching, bool isSwordFinger)
        {
            if (_isQuittingOrDisabled || !hand.isTracked)
            {
                HideHandSpheres(joints);
                return;
            }

            bool hasOrigin = xrOriginTransform != null;
            Pose originPose = hasOrigin ? new Pose(xrOriginTransform.position, xrOriginTransform.rotation) : Pose.identity;

            try
            {
                for (int i = 0; i < joints.Length; i++)
                {
                    var id = XRHandJointIDUtility.FromIndex(i);
                    var joint = hand.GetJoint(id);
                    if (joint.trackingState == XRHandJointTrackingState.None || !joint.TryGetPose(out Pose localPose))
                    {
                        if (joints[i].gameObject.activeSelf) joints[i].gameObject.SetActive(false);
                        continue;
                    }

                    Pose worldPose = hasOrigin ? localPose.GetTransformedBy(originPose) : localPose;
                    if (!joints[i].gameObject.activeSelf) joints[i].gameObject.SetActive(true);
                    joints[i].SetPositionAndRotation(worldPose.position, worldPose.rotation);

                    float baseDiameter = GetBaseJointDiameter(i);
                    Material targetMat = baseMat;
                    float scaleMul = 1f;

                    if (isPinching && (i == IndexThumbTip || i == IndexIndexTip))
                    {
                        targetMat = _matPinchGlow;
                        scaleMul = 1.48f;
                    }
                    else if (isSwordFinger && (i == IndexIndexTip || i == IndexMiddleTip || i == IndexIndexDistal || i == IndexMiddleDistal))
                    {
                        targetMat = _matSwordGlow;
                        scaleMul = 1.36f;
                    }

                    if (renderers[i].sharedMaterial != targetMat)
                    {
                        renderers[i].sharedMaterial = targetMat;
                    }
                    joints[i].localScale = Vector3.one * (baseDiameter * scaleMul);
                }
            }
            catch (ObjectDisposedException)
            {
                _handSubsystem = null;
                HideHandSpheres(joints);
            }
        }

        private void TryBindHandSubsystem()
        {
            if (_isQuittingOrDisabled)
            {
                _handSubsystem = null;
                return;
            }

            var settings = XRGeneralSettings.Instance;
            if (settings == null || settings.Manager == null || settings.Manager.activeLoader == null)
            {
                _handSubsystem = null;
                return;
            }

            try
            {
                var loaded = settings.Manager.activeLoader.GetLoadedSubsystem<XRHandSubsystem>();
                if (loaded == null || !loaded.running)
                {
                    _handSubsystem = null;
                    return;
                }
                _handSubsystem = loaded;
            }
            catch (ObjectDisposedException)
            {
                _handSubsystem = null;
            }
            catch (ArgumentNullException)
            {
                _handSubsystem = null;
            }
        }

        // =====================================================================
        // 2. Subtle Center Gaze Reticle
        // =====================================================================

        private void CreateGazeReticle()
        {
            _reticleRoot = new GameObject("VR_CenterGazeReticle").transform;
            _reticleRoot.SetParent(transform, false);

            _matReticleIdle = CreateUnlitMaterial(new Color(0.75f, 0.95f, 1.0f, 0.58f), transparent: true);
            _matReticlePinch = CreateUnlitMaterial(new Color(1.0f, 0.88f, 0.30f, 0.90f), transparent: true);

            var rendList = new List<Renderer>(9);

            // Subtle inner dot
            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dot.name = "ReticleDot";
            dot.transform.SetParent(_reticleRoot, false);
            dot.transform.localScale = Vector3.one * 0.011f;
            Destroy(dot.GetComponent<Collider>());
            var dotRend = dot.GetComponent<Renderer>();
            dotRend.sharedMaterial = _matReticleIdle;
            dotRend.shadowCastingMode = ShadowCastingMode.Off;
            rendList.Add(dotRend);

            // Thin octagonal halo ring around dot
            var ringHolder = new GameObject("ReticleHaloRing").transform;
            ringHolder.SetParent(_reticleRoot, false);
            const int segs = 8;
            float r = 0.022f;
            for (int i = 0; i < segs; i++)
            {
                float a = i * (360f / segs);
                float rad = a * Mathf.Deg2Rad;
                var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seg.name = $"RingSeg_{i}";
                seg.transform.SetParent(ringHolder, false);
                seg.transform.localPosition = new Vector3(Mathf.Cos(rad) * r, Mathf.Sin(rad) * r, 0f);
                seg.transform.localRotation = Quaternion.Euler(0f, 0f, a);
                seg.transform.localScale = new Vector3(0.0028f, 0.017f, 0.002f);
                Destroy(seg.GetComponent<Collider>());
                var rend = seg.GetComponent<Renderer>();
                rend.sharedMaterial = _matReticleIdle;
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rendList.Add(rend);
            }

            _reticleRenderers = rendList.ToArray();
        }

        private void UpdateGazeReticle()
        {
            if (_reticleRoot == null || headCamera == null) return;
            if (!showGazeReticle)
            {
                if (_reticleRoot.gameObject.activeSelf) _reticleRoot.gameObject.SetActive(false);
                return;
            }
            if (!_reticleRoot.gameObject.activeSelf) _reticleRoot.gameObject.SetActive(true);

            _reticleRoot.position = headCamera.position + headCamera.forward * 2.0f;
            _reticleRoot.rotation = Quaternion.LookRotation(headCamera.forward, headCamera.up);

            bool anyPinch = handDetector != null && (handDetector.IsLeftPinching || handDetector.IsRightPinching);
            Material targetMat = anyPinch ? _matReticlePinch : _matReticleIdle;
            if (_reticleRenderers != null && _reticleRenderers.Length > 0 && _reticleRenderers[0].sharedMaterial != targetMat)
            {
                for (int i = 0; i < _reticleRenderers.Length; i++)
                {
                    if (_reticleRenderers[i] != null) _reticleRenderers[i].sharedMaterial = targetMat;
                }
            }
        }

        // =====================================================================
        // 3. In-VR Bare-Hand Pokeable Floating Control Panel
        // =====================================================================

        private void CreateFloatingControlPanel()
        {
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
            AddPokeButton("盖S章", new Vector3(-0.062f, row3Y, 0f), new Vector2(0.114f, 0.048f),
                new Color(0.62f, 0.22f, 0.16f, 0.95f),
                () => TriggerActionWithToast(ShotAction.AwardSStamp, "已触发盖下 S 级印章"));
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

            SetPanelCollapsed(false);
        }

        private void BuildSceneSpecificActionRow(float rowY, Color btnColor)
        {
            if (_sceneName.IndexOf("Staircase", StringComparison.OrdinalIgnoreCase) >= 0 ||
                _sceneName.IndexOf("Scene0", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                AddPokeButton("对接断梯", new Vector3(0f, rowY, 0f), new Vector2(0.24f, 0.052f), btnColor,
                    () => TriggerActionWithToast(ShotAction.SquatStairAlign, "触发：对接旋转断梯"));
            }
            else if (_sceneName.IndexOf("Charms", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     _sceneName.IndexOf("Scene1", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                AddPokeButton("起!全屋飞", new Vector3(-0.115f, rowY, 0f), new Vector2(0.20f, 0.052f), btnColor,
                    () => TriggerActionWithToast(ShotAction.PalmLiftRise, "触发：起! 全屋漂浮"));
                AddPokeButton("收!全归位", new Vector3(0.115f, rowY, 0f), new Vector2(0.20f, 0.052f), btnColor,
                    () => TriggerActionWithToast(ShotAction.PalmDownSettle, "触发：收! 全部归位"));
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
                AddPokeButton("抓飞球", new Vector3(0.162f, rowY, 0f), new Vector2(0.146f, 0.052f), btnColor,
                    () => TriggerActionWithToast(ShotAction.GrabGoldenSnitch, "触发：捕获金色飞球"));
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
            if (_panelRoot == null || headCamera == null) return;

            if (!showControlPanel)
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
            triggerBus?.TriggerFromGesture(action);
        }

        private void LoadSceneSafe(string targetScene)
        {
            if (Application.CanStreamedLevelBeLoaded(targetScene))
            {
                ShowToast($"正在切换：{targetScene}");
                SceneManager.LoadScene(targetScene);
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
                return "【旋转楼梯大厅】捏合捡球 → 拖画框磁吸 → 蹲起或戳[对接断梯]";
            }
            if (sceneName.IndexOf("Charms", StringComparison.OrdinalIgnoreCase) >= 0 ||
                sceneName.IndexOf("Scene1", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "魔咒课：掌心上抬全屋起飞 → 准星/手指瞄准飞书·课桌·教授帽捏合抓起 → 拖向或看向发光虚影松手归位 → 掌心下压收尾";
            }
            if (sceneName.IndexOf("Defense", StringComparison.OrdinalIgnoreCase) >= 0 ||
                sceneName.IndexOf("Duel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                sceneName.IndexOf("Scene2", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "【防御课】戳[对手发咒] → 双掌外展[八卦盾] → 剑指画符/天雷破盾";
            }
            if (sceneName.IndexOf("Flying", StringComparison.OrdinalIgnoreCase) >= 0 ||
                sceneName.IndexOf("Flight", StringComparison.OrdinalIgnoreCase) >= 0 ||
                sceneName.IndexOf("Scene3", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "【飞行课】双臂摊平[召飞剑] → 迈步起飞 → 推掌加速 → 捏合抓飞球";
            }
            return $"【道士魔法学院 v3】当前场景：{sceneName}";
        }

        // =====================================================================
        // Helpers: Chinese Font, URP Unlit Material, Procedural Click Beep
        // =====================================================================

        private static Font CreateChineseSafeFont(int size)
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
    }
}
