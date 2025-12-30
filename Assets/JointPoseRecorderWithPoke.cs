using Oculus.Interaction.Input;
using Oculus.Interaction;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Application = UnityEngine.Application;
using TMPro;

/// <summary>
/// 手势录制器：与OVRHand26JointsExtractor配合，录制手部及骨骼位姿
/// </summary>
public class HandPoseRecorder : MonoBehaviour
{
    [Header("录制配置")]
    [Tooltip("录制数据的时间间隔（秒）")]
    public float recordInterval = 0.05f; // 20Hz采样率
    [Tooltip("保存路径（相对于PersistentDataPath）")]
    public string saveFolder = "HandRecords";
    [Tooltip("单个文件最大帧数")]
    public int maxFramesPerFile = 2000;

    [Header("录制控制")]
    [Tooltip("是否自动开始录制")]
    public bool autoStart = false;
    [Tooltip("录制时长限制（0为无限制）")]
    public float recordDuration = 0;

    public string name= "NewRecord";

    [Header("UI设置")]
    [SerializeField] private TextMeshProUGUI statusText;

    // 录制状态
    public bool IsRecording { get; private set; } = false;
    private float _recordTimer = 0;
    private float _totalRecordTime = 0;
    private int _currentFrameCount = 0;

    // 数据存储
    private List<HandFrameData> _recordFrames = new List<HandFrameData>();
    private int _fileIndex = 0;

    // 依赖引用
    private OVRHand26JointsExtractor _jointExtractor;

    // 日志标识
    private const string LOG_TAG = "[HandRecorder]";


    private void Start()
    {
        // 获取关节提取器实例
        _jointExtractor = OVRHand26JointsExtractor.Instance;
        if (_jointExtractor == null)
        {
            Debug.LogError($"{LOG_TAG} 未找到OVRHand26JointsExtractor实例！");
            enabled = false;
            return;
        }

        // 确保保存目录存在
        EnsureDirectoryExists();

        // 自动开始录制
        if (autoStart)
        {
            StartRecording();
        }

        Debug.Log($"{LOG_TAG} 初始化完成 | 目标手：{_jointExtractor.GetTrackedHand()}");
    }

    private void Update()
    {
        if (!IsRecording || _jointExtractor == null) return;

        // 计时控制
        _recordTimer += Time.deltaTime;
        _totalRecordTime += Time.deltaTime;

        // 达到录制间隔
        if (_recordTimer >= recordInterval)
        {
            _recordTimer = 0;
            RecordCurrentFrame();
        }

        // 时长限制检查
        if (recordDuration > 0 && _totalRecordTime >= recordDuration)
        {
            Debug.Log($"{LOG_TAG} 达到录制时长限制（{recordDuration}秒）");
            StopRecording();
        }

        // 文件大小控制
        if (_recordFrames.Count >= maxFramesPerFile)
        {
            SaveFramesToFile();
            _recordFrames.Clear();
            _fileIndex++;
        }
    }

    /// <summary>
    /// 开始录制
    /// </summary>
    public void StartRecording()
    {
        if (IsRecording)
        {
            Debug.LogWarning($"{LOG_TAG} 已处于录制状态");
            return;
        }

        if (!_jointExtractor.IsDataValid())
        {
            statusText.text = "cant record.......";
            Debug.LogError($"{LOG_TAG} 手部数据无效，无法开始录制");
            return;
        }

        // 初始化录制状态
        IsRecording = true;
        _recordTimer = 0;
        _totalRecordTime = 0;
        _recordFrames.Clear();
        _fileIndex = 0;
        _currentFrameCount = 0;

        statusText.text = "recording...";

        Debug.Log($"{LOG_TAG} 开始录制 | 时间间隔：{recordInterval}秒 | 最大文件帧数：{maxFramesPerFile}");
    }

    /// <summary>
    /// 停止录制
    /// </summary>
    public void StopRecording()
    {
        if (!IsRecording) return;

        IsRecording = false;

        // 保存剩余数据
        if (_recordFrames.Count > 0)
        {
            SaveFramesToFile();
            _recordFrames.Clear();
        }

        Debug.Log($"{LOG_TAG} 录制停止 | 总帧数：{_currentFrameCount} | 总时长：{_totalRecordTime:F2}秒");
    }

    /// <summary>
    /// 录制当前帧数据
    /// </summary>
    private void RecordCurrentFrame()
    {
        if (!_jointExtractor.IsDataValid())
        {
            Debug.LogWarning($"{LOG_TAG} 跳过无效帧 | 时间：{_totalRecordTime:F2}秒");
            return;
        }

        // 创建帧数据
        HandFrameData frame = new HandFrameData
        {
            timestamp = _totalRecordTime,
            handType = _jointExtractor.GetTrackedHand(),
            rootPose = _jointExtractor.followHandVisual != null
                ? _jointExtractor.followHandVisual.Root.GetPose()
                : Pose.identity,
            jointPoses = _jointExtractor.GetAllJointPoses()
        };

        // 验证数据完整性
        if (frame.jointPoses == null || frame.jointPoses.Length != OVRHand26JointsExtractor.TOTAL_JOINTS)
        {
            Debug.LogError($"{LOG_TAG} 关节数据不完整，跳过该帧");
            return;
        }

        _recordFrames.Add(frame);
        _currentFrameCount++;

        // 每100帧输出一次进度
        if (_currentFrameCount % 100 == 0)
        {
            Debug.Log($"{LOG_TAG} 录制中 | 总帧数：{_currentFrameCount} | 时长：{_totalRecordTime:F2}秒");
        }
    }

    /// <summary>
    /// 将帧数据保存到文件
    /// </summary>
    private void SaveFramesToFile()
    {
        if (_recordFrames.Count == 0) return;

        try
        {
            // 生成文件名（包含时间戳和手型）
            string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            //string fileName = $"Hand_{_jointExtractor.GetTrackedHand()}_{timestamp}_{_fileIndex}.json";
            string fileName = $"{name}.json";
            string fullPath = Path.Combine(Application.persistentDataPath, saveFolder, fileName);

            // 转换为可序列化格式
            List<SerializableFrame> serializableFrames = new List<SerializableFrame>();
            foreach (var frame in _recordFrames)
            {
                serializableFrames.Add(new SerializableFrame(frame));
            }

            // 序列化并保存
            string jsonData = JsonUtility.ToJson(new FrameCollection(serializableFrames), true);
            File.WriteAllText(fullPath, jsonData);

            statusText.text = $"save name: {fileName} (fps: {_recordFrames.Count})";


            Debug.Log($"{LOG_TAG} 保存文件 | 路径：{fullPath} | 帧数：{_recordFrames.Count}");
        }
        catch (Exception e)
        {
            Debug.LogError($"{LOG_TAG} 保存失败：{e.Message}");
        }
    }


    /// <summary>
    /// 帧数据结构（内存中）
    /// </summary>
    private struct HandFrameData
    {
        public float timestamp;
        public Handedness handType;
        public Pose rootPose;
        public Pose[] jointPoses;
    }

    #region 可序列化数据结构
    [Serializable]
    private class FrameCollection
    {
        public List<SerializableFrame> frames;
        public string handType;
        public string recordTime;

        public FrameCollection(List<SerializableFrame> frames)
        {
            this.frames = frames;
            this.handType = OVRHand26JointsExtractor.Instance.GetTrackedHand().ToString();
            this.recordTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        }
    }

    [Serializable]
    private class SerializableFrame
    {
        public float timestamp;
        public SerializablePose rootPose;
        public List<SerializablePose> jointPoses;

        public SerializableFrame(HandFrameData frame)
        {
            timestamp = frame.timestamp;
            rootPose = new SerializablePose(frame.rootPose);

            jointPoses = new List<SerializablePose>();
            foreach (var pose in frame.jointPoses)
            {
                jointPoses.Add(new SerializablePose(pose));
            }
        }
    }

    [Serializable]
    private class SerializablePose
    {
        public float posX, posY, posZ;
        public float rotX, rotY, rotZ, rotW;

        public SerializablePose(Pose pose)
        {
            posX = pose.position.x;
            posY = pose.position.y;
            posZ = pose.position.z;

            rotX = pose.rotation.x;
            rotY = pose.rotation.y;
            rotZ = pose.rotation.z;
            rotW = pose.rotation.w;
        }
    }
    #endregion

    #region 辅助方法
    private void OnDestroy()
    {
        // 退出时保存数据
        if (IsRecording)
        {
            StopRecording();
        }
    }

    [ContextMenu("开始录制")]
    public void StartRecordingContext() => StartRecording();

    [ContextMenu("停止录制")]
    public void StopRecordingContext() => StopRecording();

    [ContextMenu("打开保存目录")]
    public void OpenSaveDirectory()
    {
        string path = Path.Combine(Application.persistentDataPath, saveFolder);
        Application.OpenURL(path);
    }

    private void EnsureDirectoryExists()
    {
        string fullPath = Path.Combine(Application.persistentDataPath, saveFolder);
        if (!Directory.Exists(fullPath))
        {
            Directory.CreateDirectory(fullPath);
        }
    }
    #endregion
}