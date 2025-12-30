using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using static System.Net.Mime.MediaTypeNames;

public class FileReceiver : MonoBehaviour
{
    [SerializeField] private int listenPort = 7787;  // 监听端口
    [SerializeField] private string saveDirectory = "ReceivedModels";  // 保存目录
    [SerializeField] private UnityEngine.UI.Text statusText;  // 用于显示状态的UI Text组件

    private TcpListener server;
    private bool isListening = false;
    private CancellationTokenSource cancellationTokenSource;
    private string logMessages = "";

    private void Start()
    {
        // 初始化UI文本
        if (statusText != null)
        {
            statusText.text = "init server...";
        }
        else
        {
            UnityEngine.Debug.LogError("请分配statusText组件！");
        }

        StartServer();
    }

    public void StartServer()
    {
        if (isListening) return;

        isListening = true;
        cancellationTokenSource = new CancellationTokenSource();

        // 在后台线程启动服务器
        _ = StartListeningAsync(cancellationTokenSource.Token);
        LogMessage($"server started，port {listenPort}...");
    }

    private async Task StartListeningAsync(CancellationToken cancellationToken)
    {
        try
        {
            // 创建TCP监听器，监听所有网络接口
            server = new TcpListener(IPAddress.Any, listenPort);
            server.Start();

            while (!cancellationToken.IsCancellationRequested)
            {
                LogMessage("waiting for connect...");

                // 等待客户端连接（可取消）
                var clientTask = server.AcceptTcpClientAsync();
                var completedTask = await Task.WhenAny(clientTask, Task.Delay(-1, cancellationToken));

                if (completedTask == clientTask)
                {
                    // 有客户端连接，处理文件传输
                    using (TcpClient client = clientTask.Result)
                    using (NetworkStream stream = client.GetStream())
                    {
                        LogMessage($"client {client.Client.RemoteEndPoint} connected");
                        await HandleClientAsync(stream, cancellationToken);
                        LogMessage($"client {client.Client.RemoteEndPoint} shut down");
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            LogMessage("server stop");
        }
        catch (Exception e)
        {
            LogError($"server error: {e.Message}");
        }
        finally
        {
            server?.Stop();
            isListening = false;
        }
    }

    private async Task HandleClientAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        try
        {
            // 读取要接收的文件数量
            int fileCount = await ReadIntAsync(stream, cancellationToken);
            LogMessage($"将接收 {fileCount} 个文件");

            for (int i = 0; i < fileCount; i++)
            {
                // 读取文件名
                int fileNameLength = await ReadIntAsync(stream, cancellationToken);
                byte[] fileNameBytes = new byte[fileNameLength];
                await stream.ReadAsync(fileNameBytes, 0, fileNameLength, cancellationToken);
                string fileName = Encoding.UTF8.GetString(fileNameBytes);

                // 读取文件大小
                long fileSize = await ReadLongAsync(stream, cancellationToken);
                LogMessage($"receive {fileName}，size: {FormatFileSize(fileSize)}");

                // 创建保存路径
                string savePath = Path.Combine(GetSaveRootPath(), saveDirectory);
                Directory.CreateDirectory(savePath);
                string fullPath = Path.Combine(savePath, fileName);

                // 接收文件内容
                using (FileStream fileStream = new FileStream(fullPath, FileMode.Create))
                {
                    byte[] buffer = new byte[4096];
                    long totalBytesRead = 0;

                    while (totalBytesRead < fileSize)
                    {
                        int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken);
                        if (bytesRead == 0)
                            break;

                        await fileStream.WriteAsync(buffer, 0, bytesRead, cancellationToken);
                        totalBytesRead += bytesRead;

                        // 显示进度
                        float progress = (float)totalBytesRead / fileSize * 100;
                        LogMessage($"receive {fileName}: {progress:F2}% ({FormatFileSize(totalBytesRead)}/{FormatFileSize(fileSize)})");
                    }
                }

                LogMessage($"{fileName} 已保存到: {fullPath}");
            }
        }
        catch (Exception e)
        {
            LogError($"error: {e.Message}");
        }
    }

    // 格式化文件大小显示（B, KB, MB）
    private string FormatFileSize(long bytes)
    {
        if (bytes < 1024)
            return $"{bytes} B";
        else if (bytes < 1024 * 1024)
            return $"{bytes / 1024.0:F2} KB";
        else
            return $"{bytes / (1024.0 * 1024):F2} MB";
    }

    private string GetSaveRootPath()
    {
        // Quest上的应用私有目录（无需额外权限）
        return UnityEngine.Application.persistentDataPath;
    }

    private async Task<int> ReadIntAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[4];
        await stream.ReadAsync(buffer, 0, 4, cancellationToken);
        return BitConverter.ToInt32(buffer, 0);
    }

    private async Task<long> ReadLongAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[8];
        await stream.ReadAsync(buffer, 0, 8, cancellationToken);
        return BitConverter.ToInt64(buffer, 0);
    }

    // 记录普通消息并更新UI
    private void LogMessage(string message)
    {
        UnityEngine.Debug.Log(message);

        // 在主线程更新UI
        UnityMainThreadDispatcher.Instance().Enqueue(() =>
        {
            if (statusText != null)
            {
                // 限制显示的消息数量，保持UI清爽
                logMessages += $"{DateTime.Now:HH:mm:ss} - {message}\n";
                string[] lines = logMessages.Split('\n');

                if (lines.Length > 20) // 只显示最后20行
                {
                    logMessages = string.Join("\n", lines, lines.Length - 20, 20);
                }

                statusText.text = logMessages;
            }
        });
    }

    // 记录错误消息（红色显示）
    private void LogError(string message)
    {
        UnityEngine.Debug.LogError(message);

        // 在主线程更新UI
        UnityMainThreadDispatcher.Instance().Enqueue(() =>
        {
            if (statusText != null)
            {
                // 错误消息用红色标记
                logMessages += $"{DateTime.Now:HH:mm:ss} - <color=red>error: {message}</color>\n";
                string[] lines = logMessages.Split('\n');

                if (lines.Length > 20)
                {
                    logMessages = string.Join("\n", lines, lines.Length - 20, 20);
                }

                statusText.text = logMessages;
            }
        });
    }

    private void OnDestroy()
    {
        // 停止服务器
        cancellationTokenSource?.Cancel();
        server?.Stop();
        LogMessage("server stop");
    }
}