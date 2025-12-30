using PassthroughCameraSamples;
using System;
using System.Collections;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// 独立的图片发送器：接收原始图、深度图、裁剪图并统一发送
/// </summary>
public class ImageTransmitter : MonoBehaviour
{
    [Header("网络配置")]
    [SerializeField] private string serverIp = "192.168.1.101";
    [SerializeField] private int serverPort = 7788;
    [SerializeField] private int frameInterval = 10; // 发送间隔（帧）

    [Header("图片源引用")]
    [SerializeField] private WebCamTextureManager webCamManager; // 原始图/裁剪图来源
    [SerializeField] private DepthMapCapture depthMapCapture; // 深度图来源

    private TcpClient tcpClient;
    private NetworkStream networkStream;
    private int frameCounter = 0;
    private bool isTransmitting;
    private bool isConnected;

    private void Awake()
    {
        // 自动查找图片源（如果未在Inspector赋值）
        if (webCamManager == null)
            webCamManager = FindObjectOfType<WebCamTextureManager>();
        if (depthMapCapture == null)
            depthMapCapture = FindObjectOfType<DepthMapCapture>();

        // 验证依赖
        if (webCamManager == null)
            LogDebug("ImageTransmitter：未找到WebCamTextureManager实例！", true);
        if (depthMapCapture == null)
            LogDebug("ImageTransmitter：未找到DepthMapCapture实例！", true);

        StartCoroutine(TryConnect());
    }

    private void Update()
    {

        LogDebug("ImageTransmitter update ----------------");

        if (OVRInput.GetDown(OVRInput.RawButton.B) || Input.GetKeyDown(KeyCode.S))
        {
            isTransmitting = true;
            LogDebug("开始发送---------------");
            
        }

        if (!isTransmitting) return;

        // 检查图片源是否就绪
        if (webCamManager == null || !webCamManager.isCameraReady)
        {
            LogDebug("发送器：相机未就绪，暂停发送");
            return;
        }

        LogDebug("准备发送 ----------------");

        // 按间隔发送
        frameCounter++;
        //if (frameCounter >= frameInterval)
        //{
            TransmitAllImages(); // 统一发送所有图片
            frameCounter = 0;
        //}
    }

    /// <summary>
    /// 统一发送三类图片：原始图 + 深度图 + 手部裁剪图
    /// </summary>
    private void TransmitAllImages()
    {
        try
        {
            LogDebug("准备接收三类图片 ----------------");
            // 1. 获取三类图片（PNG编码）
            byte[] rawImage = webCamManager.GetEncodedImageBytes(0); // 0=原始图
            byte[] depthImage = depthMapCapture?.GetDepthImageBytes(); // 深度图
            byte[] croppedImage = webCamManager.GetEncodedImageBytes(1); // 1=裁剪图

            // 校验图片数据
            if (rawImage == null || rawImage.Length == 0)
                throw new Exception("原始图数据为空");
            if (depthImage == null || depthImage.Length == 0)
                throw new Exception("深度图数据为空");
            //if (croppedImage == null || croppedImage.Length == 0)
            //    throw new Exception("裁剪图数据为空");

            // 2. 构建发送协议（头部+数据）
            // 协议格式：[图片数量(1字节)] + [原始图长度(4字节) + 原始图数据] + [深度图长度(4字节) + 深度图数据] + [裁剪图长度(4字节) + 裁剪图数据]
            using (var memoryStream = new System.IO.MemoryStream())
            {
                // 写入图片数量（固定为3）
                memoryStream.WriteByte(2);

                // 写入原始图
                WriteImageToStream(memoryStream, rawImage);
                // 写入深度图
                WriteImageToStream(memoryStream, depthImage);
                // 写入裁剪图
                //WriteImageToStream(memoryStream, croppedImage);

                // 3. 发送全部数据
                byte[] allData = memoryStream.ToArray();
                networkStream.Write(allData, 0, allData.Length);
                networkStream.Flush();
                LogDebug($"发送成功：总大小 {allData.Length / 1024:F2}KB（原始图+深度图+裁剪图）");
            }
        }
        catch (Exception ex)
        {
            LogDebug($"发送失败：{ex.Message}", true);
            CleanupConnection(); // 出错时断开重连
        }
    }

    /// <summary>
    /// 辅助方法：将单张图片写入流（长度+数据）
    /// </summary>
    private void WriteImageToStream(System.IO.MemoryStream stream, byte[] imageData)
    {
        // 写入长度（4字节，大端模式）
        byte[] lengthBytes = BitConverter.GetBytes(IPAddress.HostToNetworkOrder(imageData.Length));
        stream.Write(lengthBytes, 0, lengthBytes.Length);
        // 写入图片数据
        stream.Write(imageData, 0, imageData.Length);
    }

    /// <summary>
    /// 开始传输（外部调用，如按钮点击）
    /// </summary>
    public void StartTransmission()
    {
        if (isTransmitting) return;

        // 检查依赖
        if (webCamManager == null || depthMapCapture == null)
        {
            LogDebug("发送器：缺少图片源引用，无法启动",true);
            return;
        }

        isTransmitting = true;
        frameCounter = 0;

        if (!isConnected)
        {
            LogDebug("发送器：开始连接服务器...");
            StartCoroutine(TryConnect());
        }
    }

    /// <summary>
    /// 停止传输（外部调用）
    /// </summary>
    public void StopTransmission()
    {
        if (!isTransmitting) return;

        isTransmitting = false;
        CleanupConnection();
        LogDebug("发送器：已停止传输");
    }

    /// <summary>
    /// 异步连接服务器
    /// </summary>
    private IEnumerator TryConnect()
    {
        tcpClient = new TcpClient();
        var connectTask = tcpClient.ConnectAsync(serverIp, serverPort);

        // 超时检测（5秒）
        float timeout = 5f;
        while (!connectTask.IsCompleted && timeout > 0)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }

        if (connectTask.IsFaulted)
        {
            LogDebug($"连接失败：{connectTask.Exception?.InnerException?.Message}",true);
            CleanupConnection();
        }
        else if (tcpClient.Connected)
        {
            networkStream = tcpClient.GetStream();
            isConnected = true;
            LogDebug("发送器：连接服务器成功");
        }
        else
        {
            LogDebug("发送器：连接超时",true);
            CleanupConnection();
        }
    }

    /// <summary>
    /// 清理网络连接
    /// </summary>
    private void CleanupConnection()
    {
        isConnected = false;
        networkStream?.Dispose();
        networkStream = null;
        tcpClient?.Close();
        tcpClient = null;
    }

    private void OnDestroy()
    {
        StopTransmission(); // 销毁时停止传输
    }

    private void LogDebug(string msg, bool isError = false)
    {
        //if (!showDebugLogs) return;
        if (isError)
            Debug.LogError($"[ImageTransmitter] {msg}");
        else
            Debug.Log($"[ImageTransmitter] {msg}");
    }
}
