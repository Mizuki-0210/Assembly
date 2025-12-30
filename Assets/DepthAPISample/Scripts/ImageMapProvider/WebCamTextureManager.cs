using Meta.XR.Samples;
using System;
using System.Collections;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Assertions;
using PCD = PassthroughCameraSamples.PassthroughCameraDebugger;
using Debug = UnityEngine.Debug;
using TMPro;

namespace PassthroughCameraSamples
{
    [MetaCodeSample("PassthroughCameraApiSamples-PassthroughCamera")]
    public class WebCamTextureManager : MonoBehaviour, IImageProvider
    {
        [Header("相机设置")]
        [SerializeField] public PassthroughCameraEye Eye = PassthroughCameraEye.Left;
        [SerializeField] private Vector2Int RequestedResolution;
        [SerializeField] public PassthroughCameraPermissions CameraPermissions;

        [Header("裁剪设置")]
        [SerializeField] private Vector2Int cropSize = new(300, 300);
        [SerializeField] private bool enableCropping = true;
        [SerializeField] private Color cropPaddingColor = Color.black;

        [Header("手部位置可视化")]
        [SerializeField] private GameObject handMarkerPrefab;
        [SerializeField] private float markerSize = 0.1f;
        private GameObject handMarker;

        [Header("UI设置")]
        [SerializeField] private TextMeshProUGUI statusText;

        // 图片数据（供外部访问）
        public Texture2D frameTexture; // 原始帧
        public Texture2D croppedTexture; // 裁剪帧
        public OVRHand leftHand; // 手部跟踪

        // 状态标记
        public bool isCameraReady { get; private set; }
        public WebCamTexture WebCamTexture { get; private set; }
        private bool m_hasPermission;

        // 单例实例
        private static WebCamTextureManager _instance;
        public static WebCamTextureManager GetInstance() => _instance;


        private void Awake()
        {
            LogDebug("Awake-----");
            // 单例初始化
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;

            // 初始化纹理
            croppedTexture = new Texture2D(cropSize.x, cropSize.y, TextureFormat.RGBA32, false);
            InitializeHandMarker();
            UpdateUIStatus("初始化中...");
            LogDebug("Awake完成-----");
        }

        /// <summary>
        /// 检查权限并初始化相机（提取为独立方法）
        /// </summary>
        private void CheckAndInitializeCamera()
        {
            LogDebug("CheckAndInitCamera------");
            if (!PassthroughCameraUtils.IsSupported)
            {
                LogDebug("设备不支持透视相机", true);
                enabled = false;
                return;
            }

            m_hasPermission = PassthroughCameraPermissions.HasCameraPermission == true;
            if (!m_hasPermission)
            {
                LogDebug("等待相机权限...");
                //Debug.LogWarning("");
                //return;
            }

            // 权限已授予，初始化相机
            if (WebCamTexture == null || !WebCamTexture.isPlaying)
            {
                StartCoroutine(InitializeWebCamTexture());
            }
            LogDebug("CheckAndInitCamera完成------");
        }

        private void OnEnable()
        {
            LogDebug("Onenable-----");
            //if (!PassthroughCameraUtils.IsSupported)
            //{
            //    Debug.LogError("设备不支持透视相机");
            //    enabled = false;
            //    return;
            //}

            //m_hasPermission = PassthroughCameraPermissions.HasCameraPermission == true;
            //if (!m_hasPermission)
            //{
            //    Debug.LogWarning("等待相机权限...");
            //    return;
            //}

            PassthroughCameraPermissions.HasCameraPermissionChanged += OnCameraPermissionChanged;
            CheckAndInitializeCamera();

            LogDebug("Onenable完成-----");

            //StartCoroutine(InitializeWebCamTexture());
        }

        /// <summary>
        /// 权限变化时触发（例如从拒绝变为授予）
        /// </summary>
        private void OnCameraPermissionChanged(bool hasPermission)
        {
            if (hasPermission)
            {
                CheckAndInitializeCamera(); // 权限授予后重新初始化相机
            }
        }

        private void OnDisable()
        {
            // 停止相机并清理
            if (WebCamTexture != null)
            {
                WebCamTexture.Stop();
                Destroy(WebCamTexture);
                WebCamTexture = null;
            }
            isCameraReady = false;
            handMarker?.SetActive(false);
        }

        private void Update()
        {

            LogDebug("WebCamTextureManager update ----------------");
            //Debug.Log("WebCamTextureManager update ----------------");
            // 权限检查
            if (!m_hasPermission)
            {
                m_hasPermission = true;
                StartCoroutine(InitializeWebCamTexture());
            }

            // 更新手部位置
            UpdateHandTracking();
        }

        /// <summary>
        /// 初始化相机纹理
        /// </summary>
        private IEnumerator InitializeWebCamTexture()
        {
            LogDebug("WebCam init------");
            // 等待透视层就绪
            var ptLayer = FindAnyObjectByType<OVRPassthroughLayer>();
            if (ptLayer == null || !PassthroughCameraUtils.IsPassthroughEnabled())
            {
                LogDebug("需启用透视功能",true);
                yield break;
            }

            // 等待相机设备
            while (true)
            {
                var devices = WebCamTexture.devices;
                if (PassthroughCameraUtils.EnsureInitialized()
                    && PassthroughCameraUtils.CameraEyeToCameraIdMap.TryGetValue(Eye, out var cameraData)
                    && cameraData.index < devices.Length)
                {
                    // 初始化相机
                    WebCamTexture = RequestedResolution == Vector2Int.zero
                        ? new WebCamTexture(devices[cameraData.index].name)
                        : new WebCamTexture(devices[cameraData.index].name, RequestedResolution.x, RequestedResolution.y);

                    WebCamTexture.Play();
                    frameTexture = new Texture2D(WebCamTexture.width, WebCamTexture.height, TextureFormat.RGBA32, false);
                    isCameraReady = true;
                    LogDebug("相机就绪");
                    //Debug.Log("相机就绪---------");
                    UpdateUIStatus($"相机就绪：{WebCamTexture.width}x{WebCamTexture.height}");
                    yield break;
                }
                yield return new WaitForSeconds(0.5f);
            }
        }

        /// <summary>
        /// 更新手部跟踪数据
        /// </summary>
        private void UpdateHandTracking()
        {
            if (leftHand == null || !leftHand.IsTracked) return;

            // 计算手部像素坐标（供裁剪使用）
            if (Camera.main != null && frameTexture != null)
            {
                Vector3 worldPos = leftHand.transform.position;
                Vector3 viewportPos = Camera.main.WorldToViewportPoint(worldPos);
                viewportPos.y = WebCamTexture.videoVerticallyMirrored ? 1 - viewportPos.y : viewportPos.y;

                handPixelPos = new Vector2(
                    Mathf.Clamp01(viewportPos.x) * frameTexture.width,
                    Mathf.Clamp01(viewportPos.y) * frameTexture.height
                );
            }
        }

        // ===== 实现IImageProvider接口 =====
        public Texture2D GetRawCameraFrame()
        {
            if (!isCameraReady || frameTexture == null) return null;

            // 刷新原始帧数据
            frameTexture.SetPixels32(WebCamTexture.GetPixels32());
            frameTexture.Apply();
            return frameTexture;
        }

        public Texture2D GetHandCroppedFrame()
        {
            if (!isCameraReady || !enableCropping || leftHand == null || !leftHand.IsTracked)
                return null;

            // 刷新原始数据并裁剪
            GetRawCameraFrame();
            CropFrameAroundHand();
            return croppedTexture;
        }

        public Texture2D GetFrameWithHandMarker()
        {
            if (!isCameraReady || leftHand == null || !leftHand.IsTracked) return null;

            // 绘制手部标记
            GetRawCameraFrame();
            //DrawHandMarker();
            return frameTexture;
        }

        public byte[] GetEncodedImageBytes(int imageType)
        {
            Texture2D target = imageType switch
            {
                0 => GetRawCameraFrame(),
                1 => GetHandCroppedFrame(),
                2 => GetFrameWithHandMarker(),
                _ => null
            };

            return target != null ? target.EncodeToPNG() : null;
        }

        public bool IsHandTracked => leftHand != null && leftHand.IsTracked;


        /// <summary>核心修改：以左下角为起点裁剪，不足区域自动填充</summary>
        private bool CropFrameAroundHand()
        {
            if (frameTexture == null || croppedTexture == null)
                return false;

            // 1. 计算裁剪区域的原始起点（左下角）
            int startX = (int)handPixelPos.x; // 左下角 X
            int startY = (int)handPixelPos.y; // 左下角 Y（注意：图像 Y 轴向下为正）

            // 2. 计算有效区域（在原始图像内的部分）
            int validStartX = Mathf.Max(0, startX); // 有效区域起始 X（不小于 0）
            int validStartY = Mathf.Max(0, startY); // 有效区域起始 Y（不小于 0）

            // 有效宽度：不超过原始图像宽度，且不超过裁剪尺寸
            int validWidth = Mathf.Min(cropSize.x, frameTexture.width - validStartX);
            // 有效高度：不超过原始图像高度，且不超过裁剪尺寸
            int validHeight = Mathf.Min(cropSize.y, frameTexture.height - validStartY);

            // 3. 计算填充区域（超出原始图像的部分）
            int paddingLeft = validStartX - startX; // 左侧填充宽度（如果 startX 为负）
            int paddingTop = validStartY - startY; // 顶部填充高度（如果 startY 为负）

            // 4. 初始化裁剪纹理（先填充默认颜色）
            Color32[] croppedPixels = new Color32[cropSize.x * cropSize.y];
            Color32 paddingColor32 = cropPaddingColor;
            for (int i = 0; i < croppedPixels.Length; i++)
            {
                croppedPixels[i] = paddingColor32; // 先全部填充为指定颜色
            }

            // 5. 复制原始图像中的有效区域到裁剪纹理
            if (validWidth > 0 && validHeight > 0)
            {
                // 获取原始图像的像素数据
                Color32[] originalPixels = frameTexture.GetPixels32();

                // 逐行复制有效区域
                for (int y = 0; y < validHeight; y++)
                {
                    // 原始图像中当前行的起始索引
                    int originalRowStart = (validStartY + y) * frameTexture.width + validStartX;
                    // 裁剪纹理中当前行的起始索引（考虑顶部填充）
                    int cropRowStart = (paddingTop + y) * cropSize.x + paddingLeft;

                    // 复制一行像素（确保不越界）
                    int copyLength = Mathf.Min(validWidth, cropSize.x - paddingLeft);
                    Array.Copy(originalPixels, originalRowStart, croppedPixels, cropRowStart, copyLength);
                }
            }

            // 6. 应用裁剪结果（始终保持指定大小）
            croppedTexture.SetPixels32(croppedPixels);
            croppedTexture.Apply();

            return true;
        }

        private void DrawHandMarker()
        {
            // 绘制手部标记（复用原有代码）
            if (frameTexture == null) return;
            // ... 绘制细节省略 ...
        }

        // 新增：初始化手部标记物
        private void InitializeHandMarker()
        {
            // 如果没有指定预制体，创建一个简单的球体作为默认标记
            if (handMarkerPrefab == null)
            {
                handMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                handMarker.name = "HandPositionMarker";
                // 设置颜色为红色以便识别
                Renderer renderer = handMarker.GetComponent<Renderer>();
                if (renderer != null)
                {
                    renderer.material = new Material(Shader.Find("Unlit/Color"));
                    renderer.material.color = Color.red;
                }
            }
            else
            {
                // 使用用户提供的预制体
                handMarker = Instantiate(handMarkerPrefab);
                handMarker.name = "HandPositionMarker";
            }

            // 设置标记物大小
            handMarker.transform.localScale = Vector3.one * markerSize;
            // 初始隐藏，手部跟踪后再显示
            handMarker.SetActive(false);
        }

        private void UpdateUIStatus(string msg)
        {
            if (statusText != null) statusText.text = msg;
        }

        public Vector2 handPixelPos { get; private set; } // 手部像素坐标

        private void LogDebug(string msg, bool isError = false)
        {
            //if (!showDebugLogs) return;
            if (isError)
                Debug.LogError($"[WebCamManager] {msg}");
            else
                Debug.Log($"[WebCamManager] {msg}");
        }
    }

    public interface IImageProvider
    {
        Texture2D GetRawCameraFrame();
        Texture2D GetHandCroppedFrame();
        Texture2D GetFrameWithHandMarker();
        byte[] GetEncodedImageBytes(int imageType);
        bool isCameraReady { get; }
        bool IsHandTracked { get; }
    }

    public enum PassthroughCameraEye { Left, Right }
}
