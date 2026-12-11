using UnityEngine;

namespace TaoistMagicAcademy.Core
{
    /// <summary>
    /// PCVR 端 OBS 4K 录屏专用防抖副相机。
    /// 挂在独立 Camera 上（Stereo Target Eye 设为 None，Depth 高于主相机），
    /// 通过指数阻尼跟随 HMD 主相机，彻底消除头显高频微抖，并支持天雷/炸炉镜头震动。
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class SmoothSpectatorCamera : MonoBehaviour
    {
        [Header("跟随目标")]
        [SerializeField] private Transform hmdCamera;

        [Header("防抖平滑参数")]
        [Tooltip("位置跟随速度，越大越贴合，推荐 10~14")]
        [SerializeField] private float positionFollowSpeed = 12f;
        [Tooltip("旋转平滑速度，越小越稳像云台，推荐 6~9")]
        [SerializeField] private float rotationFollowSpeed = 7.5f;
        [Tooltip("抑制歪头滚动角（Roll），让成片地平线更稳")]
        [Range(0f, 1f)]
        [SerializeField] private float rollStabilizeStrength = 0.65f;

        [Header("电影感广角 FOV")]
        [SerializeField] private float spectatorFov = 86f;

        private Camera _cam;
        private float _shakeTimer;
        private float _shakeIntensity;

        private void Awake()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            gameObject.SetActive(false);
            return;
#else
            _cam = GetComponent<Camera>();
            _cam.stereoTargetEye = StereoTargetEyeMask.None;
            _cam.fieldOfView = spectatorFov;
#endif
        }

        private void Start()
        {
            if (hmdCamera == null && Camera.main != null)
            {
                hmdCamera = Camera.main.transform;
            }

            if (hmdCamera != null)
            {
                transform.SetPositionAndRotation(hmdCamera.position, hmdCamera.rotation);
            }
        }

        private void LateUpdate()
        {
            if (hmdCamera == null) return;

            float posT = 1f - Mathf.Exp(-positionFollowSpeed * Time.deltaTime);
            float rotT = 1f - Mathf.Exp(-rotationFollowSpeed * Time.deltaTime);

            Vector3 targetPos = hmdCamera.position;
            Quaternion targetRot = hmdCamera.rotation;

            // 削弱头部细微侧倾（Roll），避免录屏地平线频繁歪斜
            if (rollStabilizeStrength > 0.01f)
            {
                Vector3 fwd = targetRot * Vector3.forward;
                Quaternion levelRot = Quaternion.LookRotation(fwd, Vector3.up);
                targetRot = Quaternion.Slerp(targetRot, levelRot, rollStabilizeStrength);
            }

            Vector3 smoothedPos = Vector3.Lerp(transform.position, targetPos, posT);
            Quaternion smoothedRot = Quaternion.Slerp(transform.rotation, targetRot, rotT);

            // 叠加天雷/炸炉镜头震动
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.deltaTime;
                smoothedPos += Random.insideUnitSphere * _shakeIntensity;
            }

            transform.SetPositionAndRotation(smoothedPos, smoothedRot);
        }

        /// <summary>触发高光镜头震动（如五雷正法落地、破盾、音爆加速）</summary>
        public void TriggerCameraShake(float intensity = 0.045f, float duration = 0.35f)
        {
            _shakeIntensity = intensity;
            _shakeTimer = duration;
        }

        /// <summary>兼容调用签名：(duration, intensity)</summary>
        public void TriggerShake(float duration = 0.35f, float intensity = 0.045f)
        {
            TriggerCameraShake(intensity, duration);
        }
    }
}
