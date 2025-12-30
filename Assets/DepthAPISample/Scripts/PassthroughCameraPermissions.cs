// Copyright (c) Meta Platforms, Inc. and affiliates.

using System.Collections.Generic;
using System.Linq;
using Meta.XR.Samples;
using UnityEngine;
using Debug = UnityEngine.Debug;
#if UNITY_ANDROID
using UnityEngine.Android;
using PCD = PassthroughCameraSamples.PassthroughCameraDebugger;

#endif 

namespace PassthroughCameraSamples
{
    [MetaCodeSample("PassthroughCameraApiSamples-PassthroughCamera")]
    public class PassthroughCameraPermissions : MonoBehaviour
    {
        [SerializeField] public List<string> PermissionRequestsOnStartup = new() { OVRPermissionsRequester.ScenePermission };
        public static event System.Action<bool> HasCameraPermissionChanged;

        public static readonly string[] CameraPermissions =
        {
            "android.permission.CAMERA",          // 基础相机权限
            "horizonos.permission.HEADSET_CAMERA" // 头显相机权限
        };

        public static bool? HasCameraPermission { get; private set; }
        private static bool s_askedOnce;

        private void LogDebug(string msg, bool isError = false)
        {
            if (isError)
                Debug.LogError($"[Passthrough] {msg}");
            else
                Debug.Log($"[Passthrough] {msg}");
        }

        private void Awake()
        {
            LogDebug("=== 开始初始化权限管理器 ===");
            LogDebug($"脚本状态: 激活={enabled}, 游戏对象激活={gameObject.activeSelf}");
#if UNITY_ANDROID
            LogDebug("检测到Android平台，准备请求权限");
            AskCameraPermissions();
#else
            LogDebug("非Android平台，直接标记权限为已授予");
            HasCameraPermission = true;
            HasCameraPermissionChanged?.Invoke(true);
#endif
        }

        private void Start()
        {
            LogDebug("Start() 执行 - 权限管理器就绪");
            LogDebug($"当前权限状态: {GetPermissionStatusText()}");
        }

#if UNITY_ANDROID
        public void AskCameraPermissions()
        {
            LogDebug("=== 进入权限请求流程 ===");
            
            // 检查是否已请求过权限
            if (s_askedOnce)
            {
                LogDebug("已请求过权限，本次跳过");
                return;
            }
            s_askedOnce = true;

            // 检查现有权限状态
            LogDebug("开始检查现有权限...");
            LogPermissionStatus();

            if (IsAllCameraPermissionsGranted())
            {
                LogDebug("✅ 所有相机权限已授予");
                HasCameraPermission = true;
                HasCameraPermissionChanged?.Invoke(true);
                LogDebug("触发权限已授予事件");
            }
            else
            {
                LogDebug("❌ 缺少必要权限，准备发起请求");
                var allPermissions = CameraPermissions.Concat(PermissionRequestsOnStartup).ToArray();
                LogDebug($"请求的权限列表: {string.Join(", ", allPermissions)}");

                var callbacks = new PermissionCallbacks();
                callbacks.PermissionDenied += PermissionCallbacksPermissionDenied;
                callbacks.PermissionGranted += PermissionCallbacksPermissionGranted;
                callbacks.PermissionDeniedAndDontAskAgain += PermissionCallbacksPermissionDenied;

                LogDebug("调用系统权限请求接口");
                Permission.RequestUserPermissions(allPermissions, callbacks);
            }
        }

        private void LogPermissionStatus()
        {
            // 逐个输出权限状态
            foreach (var perm in CameraPermissions)
            {
                bool granted = Permission.HasUserAuthorizedPermission(perm);
                LogDebug($"权限 [{perm}] 状态: {(granted ? "已授予" : "未授予")}");
            }
        }

        private static void PermissionCallbacksPermissionGranted(string permissionName)
        {
            LogDebugStatic($"📥 权限回调: 权限 [{permissionName}] 已授予");
            
            // 检查是否所有权限都已授予
            if (IsAllCameraPermissionsGranted())
            {
                LogDebugStatic("📌 所有相机权限均已授予，更新全局状态");
                HasCameraPermission = true;
                HasCameraPermissionChanged?.Invoke(true);
                LogDebugStatic("触发权限已授予事件");
            }
            else
            {
                LogDebugStatic("ℹ️ 部分权限已授予，但未满足全部要求");
                LogPermissionStatusStatic();
            }
        }

        private static void PermissionCallbacksPermissionDenied(string permissionName)
        {
            LogDebugStatic($"❌ 权限回调: 权限 [{permissionName}] 被拒绝", true);
            HasCameraPermission = false;
            HasCameraPermissionChanged?.Invoke(false);
            s_askedOnce = false; // 允许重新请求
            LogDebugStatic("触发权限被拒绝事件，允许重新请求");

        }

        private static bool IsAllCameraPermissionsGranted()
        {
            bool result = CameraPermissions.All(Permission.HasUserAuthorizedPermission);
            LogDebugStatic($"检查是否所有权限都已授予: {result}");
            return result;
        }

        // 静态日志辅助方法
        private static void LogDebugStatic(string msg, bool isError = false)
        {
            if (isError)
                Debug.LogError($"[Passthrough] {msg}");
            else
                Debug.Log($"[Passthrough] {msg}");
        }

        private static void LogPermissionStatusStatic()
        {
            foreach (var perm in CameraPermissions)
            {
                bool granted = Permission.HasUserAuthorizedPermission(perm);
                LogDebugStatic($"权限 [{perm}] 状态: {(granted ? "已授予" : "未授予")}");
            }
        }
#endif

        // 获取权限状态的文本描述
        private string GetPermissionStatusText()
        {
            if (HasCameraPermission == null)
                return "未初始化";
            return HasCameraPermission.Value ? "已授予" : "已拒绝";
        }

        private void OnEnable()
        {
            LogDebug("OnEnable() 被调用 - 权限管理器启用");
        }

        private void OnDisable()
        {
            LogDebug("OnDisable() 被调用 - 权限管理器禁用");
        }
    }
}
