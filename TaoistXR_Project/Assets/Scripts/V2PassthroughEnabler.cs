using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;
#if ENABLE_PICO_OPENXR_SDK
using ByteDance.PICO.OpenXR;
#elif ENABLE_PICO_XR_SDK
using ByteDance.PICO.XR;
#endif

namespace TaoistMagicAcademy.Diagnostics
{
    /// <summary>
    /// Day 0 V2/V3 彩色透视终极测试脚本（适配 PICO Unity SDK 6.3.2 + Unity 6 URP）：
    /// 1. 强制将相机背景设为纯透明 (0,0,0,0) 并关闭 PostProcessing，防止覆盖 Alpha 通道导致透视黑屏
    /// 2. 延迟等待 OpenXR Session 就绪后再开启 PassthroughFeature.EnableVideoSeeThrough = true
    /// 3. 自动在眼前 1.2 米正前方生成一个醒目的金色旋转测试方块，避免低头找方块或场景没保存看不到东西
    /// </summary>
    public class V2PassthroughEnabler : MonoBehaviour
    {
        private Transform _testCube;

        private void Awake()
        {
            var cam = GetComponent<Camera>() ?? Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);

                var urpData = cam.GetComponent<UniversalAdditionalCameraData>();
                if (urpData != null)
                {
                    urpData.renderPostProcessing = false;
                }
            }
        }

        private IEnumerator Start()
        {
            // 等 0.3 秒确保 OpenXR 会话已启动
            yield return new WaitForSeconds(0.3f);

            var cam = GetComponent<Camera>() ?? Camera.main;
            if (cam != null)
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = "V2_AutoTestCube";
                cube.transform.position = cam.transform.position + cam.transform.forward * 1.2f;
                cube.transform.localScale = Vector3.one * 0.22f;
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
                cube.GetComponent<Renderer>().sharedMaterial = new Material(shader) { color = new Color(1f, 0.72f, 0.1f) };
                _testCube = cube.transform;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
#if ENABLE_PICO_OPENXR_SDK
            PassthroughFeature.EnableVideoSeeThrough = true;
            PassthroughFeature.PassthroughStart();
            Debug.Log("[V2诊断] ✅ 已开启 PICO OpenXR VST 彩色透视");
#elif ENABLE_PICO_XR_SDK
            PXR_Manager.EnableVideoSeeThrough = true;
            PXR_MixedReality.EnableVideoSeeThroughEffect(true);
            Debug.Log("[V2诊断] ✅ 已开启 PICO XR VST 彩色透视");
#endif
#endif
        }

        private void Update()
        {
            if (_testCube != null)
            {
                _testCube.Rotate(new Vector3(20f, 45f, 0f) * Time.deltaTime);
            }
        }
    }
}
