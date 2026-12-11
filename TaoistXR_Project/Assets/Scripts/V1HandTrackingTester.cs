using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

namespace TaoistMagicAcademy.Diagnostics
{
    /// <summary>
    /// Day 0 V1 深度诊断脚本（带 OpenXR 运行时与扩展检测）：
    /// 点 Play 后 1 秒内打印当前 OpenXR Runtime、是否支持 XR_EXT_hand_tracking 以及手势状态。
    /// </summary>
    public class V1HandTrackingTester : MonoBehaviour
    {
        private XRHandSubsystem _subsystem;
        private Transform[] _leftJoints;
        private Transform[] _rightJoints;
        private float _logTimer;
        private int _jointCount;
        private bool _printedRuntimeReport;

        private void Start()
        {
            _jointCount = XRHandJointID.EndMarker.ToIndex();
            _leftJoints = CreateJointSpheres("LeftHandJoints", Color.green);
            _rightJoints = CreateJointSpheres("RightHandJoints", new Color(1f, 0.75f, 0.1f));
            TryBindSubsystem();
            PrintRuntimeReport();
        }

        private void Update()
        {
            if (_subsystem == null || !_subsystem.running)
            {
                TryBindSubsystem();
            }

            if (!_printedRuntimeReport && Time.timeSinceLevelLoad > 0.8f)
            {
                PrintRuntimeReport();
            }

            _logTimer += Time.deltaTime;

            if (_subsystem == null)
            {
                if (_logTimer >= 3f)
                {
                    _logTimer = 0f;
                    var loader = XRGeneralSettings.Instance?.Manager?.activeLoader;
                    Debug.LogWarning($"[V1诊断] ❌ 未找到 XRHandSubsystem！activeLoader={(loader != null ? loader.name : "NULL")} | OpenXRRuntime={OpenXRRuntime.name}");
                }
                return;
            }

            _subsystem.TryUpdateHands(XRHandSubsystem.UpdateType.Dynamic);
            bool leftOk = UpdateHandVisual(_subsystem.leftHand, _leftJoints);
            bool rightOk = UpdateHandVisual(_subsystem.rightHand, _rightJoints);

            if (_logTimer >= 2f)
            {
                _logTimer = 0f;
                if (leftOk || rightOk)
                {
                    Debug.Log($"[V1诊断] ✅ 裸手追踪已通！左手={leftOk}，右手={rightOk} | Runtime={OpenXRRuntime.name}");
                }
                else
                {
                    Debug.LogWarning($"[V1诊断] ⚠️ XRHandSubsystem 已启动，但双手未追踪到（left=false, right=false）。Runtime={OpenXRRuntime.name}");
                }
            }
        }

        private void PrintRuntimeReport()
        {
            var loader = XRGeneralSettings.Instance?.Manager?.activeLoader;
            string loaderName = loader != null ? loader.name : "NULL";
            string runtimeName = string.IsNullOrEmpty(OpenXRRuntime.name) ? "未连接/未知" : OpenXRRuntime.name;
            string[] exts = OpenXRRuntime.GetAvailableExtensions() ?? new string[0];
            var handExts = exts.Where(e => e.ToLowerInvariant().Contains("hand")).ToArray();

            var allHandSubsystems = new List<XRHandSubsystem>();
            SubsystemManager.GetSubsystems(allHandSubsystems);

            Debug.Log(
                $"[V1深度报告]\n" +
                $"1. ActiveLoader: {loaderName}\n" +
                $"2. OpenXR Runtime: {runtimeName} (ver: {OpenXRRuntime.version})\n" +
                $"3. 运行时支持的手势扩展 ({handExts.Length}个): {(handExts.Length > 0 ? string.Join(", ", handExts) : "无 XR_EXT_hand_tracking")}\n" +
                $"4. 已加载 XRHandSubsystem 数量: {allHandSubsystems.Count}"
            );

            _printedRuntimeReport = true;
        }

        private void TryBindSubsystem()
        {
            var settings = XRGeneralSettings.Instance;
            if (settings == null || settings.Manager == null || settings.Manager.activeLoader == null)
                return;

            _subsystem = settings.Manager.activeLoader.GetLoadedSubsystem<XRHandSubsystem>();
            if (_subsystem == null)
            {
                var list = new List<XRHandSubsystem>();
                SubsystemManager.GetSubsystems(list);
                if (list.Count > 0) _subsystem = list[0];
            }

            if (_subsystem != null && !_subsystem.running)
            {
                _subsystem.Start();
            }
        }

        private Transform[] CreateJointSpheres(string rootName, Color color)
        {
            var root = new GameObject(rootName).transform;
            var arr = new Transform[_jointCount];
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { color = color };

            for (int i = 0; i < _jointCount; i++)
            {
                var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = $"Joint_{i}";
                sphere.transform.SetParent(root);
                sphere.transform.localScale = Vector3.one * 0.016f;
                Destroy(sphere.GetComponent<Collider>());
                sphere.GetComponent<Renderer>().sharedMaterial = mat;
                sphere.SetActive(false);
                arr[i] = sphere.transform;
            }
            return arr;
        }

        private bool UpdateHandVisual(XRHand hand, Transform[] spheres)
        {
            if (!hand.isTracked)
            {
                for (int i = 0; i < spheres.Length; i++) spheres[i].gameObject.SetActive(false);
                return false;
            }

            for (int i = 0; i < spheres.Length; i++)
            {
                var id = XRHandJointIDUtility.FromIndex(i);
                var joint = hand.GetJoint(id);
                if (joint.TryGetPose(out Pose pose))
                {
                    spheres[i].gameObject.SetActive(true);
                    spheres[i].SetPositionAndRotation(pose.position, pose.rotation);
                }
                else
                {
                    spheres[i].gameObject.SetActive(false);
                }
            }
            return true;
        }
    }
}
