using Oculus.Interaction;
using Oculus.Interaction.Input;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static System.Net.Mime.MediaTypeNames;
using Debug = UnityEngine.Debug;
using Application = UnityEngine.Application;
/// <summary>
/// 手势回放控制器：读取录制的关节数据并驱动HandVisual进行回放
/// 与HandPoseRecorder录制的数据格式完全匹配
/// </summary>
public class GesturePlayer : MonoBehaviour
{
    [Header("回放目标")]
    [Tooltip("用于可视化回放的手模型组件")]
    public HandVisual targetHandVisual;

    [Header("文件配置")]
    [Tooltip("录制数据的存储路径（相对于PersistentDataPath）")]
    public string dataPath = "HandRecords";  // 与录制器默认路径保持一致
    [Tooltip("要回放的文件名（不带扩展名）")]
    public string targetFileName;

    [Header("回放控制")]
    [Tooltip("是否自动开始回放")]
    public bool autoPlay = false;
    [Tooltip("回放速度倍率")]
    [Range(0.1f, 3f)] public float playSpeed = 1f;
    [Tooltip("是否循环回放")]
    public bool loopPlayback = true;
    [Tooltip("回放时是否应用位置偏移（相对于原始录制位置）")]
    public bool applyPositionOffset = false;
    [Tooltip("回放位置偏移量")]
    public Vector3 positionOffset = new Vector3(0, 0, 0);

    // 回放状态
    public enum PlayState
    {
        Idle,
        Playing,
        Paused
    }
    public PlayState CurrentState { get; private set; } = PlayState.Idle;

    // 数据存储
    private List<FrameData> _playbackFrames = new List<FrameData>();
    private int _currentFrameIndex = 0;
    private float _frameTimer = 0;
    private float _baseInterval = 0; // 原始录制间隔
    private string _recordedHandType; // 记录的手型（左手/右手）

    // 日志标识
    private const string LOG_TAG = "[GesturePlayer]";


    private void Start()
    {
        // 验证依赖
        if (targetHandVisual == null)
        {
            Debug.LogError($"{LOG_TAG} 未指定目标HandVisual组件！");
            enabled = false;
            return;
        }

        if (targetHandVisual.Root == null)
        {
            Debug.LogError($"{LOG_TAG} 目标HandVisual没有根节点(Root)！");
            enabled = false;
            return;
        }

        // 尝试加载数据
        if (!string.IsNullOrEmpty(targetFileName))
        {
            LoadRecordedData(targetFileName);
        }

        // 自动播放
        if (autoPlay && _playbackFrames.Count > 0)
        {
            StartPlayback();
        }
    }

    private void Update()
    {
        if (CurrentState != PlayState.Playing || _playbackFrames.Count == 0)
            return;

        // 帧计时（受播放速度影响）
        _frameTimer += Time.deltaTime * playSpeed;
        if (_frameTimer >= _baseInterval)
        {
            _frameTimer -= _baseInterval;
            PlayNextFrame();
        }
    }

    /// <summary>
    /// 加载指定的录制数据
    /// </summary>
    public bool LoadRecordedData(string fileName)
    {
        try
        {
            // 构建文件路径（与录制器保持一致）
            string fullPath = Path.Combine(Application.persistentDataPath, dataPath, $"{fileName}.json");

            if (!File.Exists(fullPath))
            {
                Debug.LogError($"{LOG_TAG} 数据文件不存在：{fullPath}");
                return false;
            }

            // 读取并解析JSON（与录制器的FrameCollection结构匹配）
            string jsonData = File.ReadAllText(fullPath);
            var frameCollection = JsonUtility.FromJson<FrameCollection>(jsonData);

            if (frameCollection.frames == null || frameCollection.frames.Count == 0)
            {
                Debug.LogError($"{LOG_TAG} 数据文件为空：{fullPath}");
                return false;
            }

            // 转换为内部使用的帧数据结构
            _playbackFrames.Clear();
            foreach (var serializableFrame in frameCollection.frames)
            {
                _playbackFrames.Add(new FrameData(serializableFrame));
            }

            // 存储录制信息
            _recordedHandType = frameCollection.handType;
            _currentFrameIndex = 0;
            _baseInterval = CalculateBaseInterval();

            Debug.Log($"{LOG_TAG} 数据加载成功 | 手型：{_recordedHandType} | 帧数：{_playbackFrames.Count} | 间隔：{_baseInterval:F3}秒");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"{LOG_TAG} 数据加载失败：{e.Message}");
            return false;
        }
    }

    /// <summary>
    /// 计算录制时的基础时间间隔
    /// </summary>
    private float CalculateBaseInterval()
    {
        if (_playbackFrames.Count < 2)
            return 0.05f; // 默认使用录制器的默认间隔

        // 计算平均时间间隔（更精确的方法）
        float totalTime = _playbackFrames[_playbackFrames.Count - 1].timestamp - _playbackFrames[0].timestamp;
        return totalTime / (_playbackFrames.Count - 1);
    }

    /// <summary>
    /// 开始回放
    /// </summary>
    public void StartPlayback()
    {
        if (_playbackFrames.Count == 0)
        {
            Debug.LogWarning($"{LOG_TAG} 没有可回放的数据，请先加载文件");
            return;
        }

        CurrentState = PlayState.Playing;
        _frameTimer = 0;
        Debug.Log($"{LOG_TAG} 开始回放 | 起始帧：{_currentFrameIndex} | 速度：{playSpeed}x");
    }

    /// <summary>
    /// 暂停回放
    /// </summary>
    public void PausePlayback()
    {
        if (CurrentState == PlayState.Playing)
        {
            CurrentState = PlayState.Paused;
            Debug.Log($"{LOG_TAG} 回放暂停 | 当前帧：{_currentFrameIndex}");
        }
    }

    /// <summary>
    /// 停止回放
    /// </summary>
    public void StopPlayback()
    {
        CurrentState = PlayState.Idle;
        _currentFrameIndex = 0;
        _frameTimer = 0;
        Debug.Log($"{LOG_TAG} 回放停止 | 已重置到起始帧");
    }

    /// <summary>
    /// 播放下一帧
    /// </summary>
    private void PlayNextFrame()
    {
        if (_currentFrameIndex >= _playbackFrames.Count)
        {
            if (loopPlayback)
            {
                _currentFrameIndex = 0;
                Debug.Log($"{LOG_TAG} 回放完成，循环播放");
            }
            else
            {
                StopPlayback();
                return;
            }
        }

        // 应用当前帧数据
        ApplyFrameData(_playbackFrames[_currentFrameIndex]);
        _currentFrameIndex++;
    }

    /// <summary>
    /// 将帧数据应用到目标HandVisual
    /// </summary>
    private void ApplyFrameData(FrameData frameData)
    {
        // 1. 更新根节点位姿
        ApplyRootPose(frameData.rootPose);

        // 2. 更新所有关节位姿
        ApplyJointPoses(frameData.jointPoses);
    }

    /// <summary>
    /// 应用根节点位姿
    /// </summary>
    private void ApplyRootPose(Pose rootPose)
    {
        if (targetHandVisual.Root == null) return;

        // 计算最终位置（可选应用偏移）
        Vector3 finalPosition = applyPositionOffset
            ? rootPose.position + positionOffset
            : rootPose.position;

        // 应用根节点位姿
        targetHandVisual.Root.SetPositionAndRotation(finalPosition, rootPose.rotation);
    }

    /// <summary>
    /// 应用所有关节位姿
    /// </summary>
    private void ApplyJointPoses(Pose[] jointPoses)
    {
        if (jointPoses == null) return;

        // 遍历所有关节并应用位姿
        for (int i = 0; i < Mathf.Min(jointPoses.Length, targetHandVisual.Joints.Count); i++)
        {
            Transform joint = targetHandVisual.Joints[i];
            if (joint == null) continue;

            // 计算最终位置（可选应用偏移）
            Vector3 finalPosition = applyPositionOffset
                ? jointPoses[i].position + positionOffset
                : jointPoses[i].position;

            joint.SetPositionAndRotation(finalPosition, jointPoses[i].rotation);
        }
    }

    /// <summary>
    /// 内部帧数据结构（内存中使用）
    /// </summary>
    private class FrameData
    {
        public float timestamp;
        public Pose rootPose;
        public Pose[] jointPoses;

        public FrameData(SerializableFrame serializableFrame)
        {
            timestamp = serializableFrame.timestamp;
            rootPose = new Pose(
                new Vector3(serializableFrame.rootPose.posX, serializableFrame.rootPose.posY, serializableFrame.rootPose.posZ),
                new Quaternion(serializableFrame.rootPose.rotX, serializableFrame.rootPose.rotY,
                               serializableFrame.rootPose.rotZ, serializableFrame.rootPose.rotW)
            );

            // 转换关节数据
            jointPoses = new Pose[serializableFrame.jointPoses.Count];
            for (int i = 0; i < serializableFrame.jointPoses.Count; i++)
            {
                var poseData = serializableFrame.jointPoses[i];
                jointPoses[i] = new Pose(
                    new Vector3(poseData.posX, poseData.posY, poseData.posZ),
                    new Quaternion(poseData.rotX, poseData.rotY, poseData.rotZ, poseData.rotW)
                );
            }
        }
    }

    #region 与录制器匹配的可序列化数据结构
    [Serializable]
    private class FrameCollection
    {
        public List<SerializableFrame> frames;
        public string handType;
        public string recordTime;
    }

    [Serializable]
    private class SerializableFrame
    {
        public float timestamp;
        public SerializablePose rootPose;
        public List<SerializablePose> jointPoses;
    }

    [Serializable]
    private class SerializablePose
    {
        public float posX, posY, posZ;
        public float rotX, rotY, rotZ, rotW;
    }
    #endregion

    #region 编辑器辅助功能
    [ContextMenu("列出所有数据文件")]
    public void ListDataFiles()
    {
        string fullPath = Path.Combine(Application.persistentDataPath, dataPath);
        if (!Directory.Exists(fullPath))
        {
            Debug.Log($"{LOG_TAG} 数据目录不存在：{fullPath}");
            return;
        }

        string[] files = Directory.GetFiles(fullPath, "*.json");
        Debug.Log($"{LOG_TAG} 找到 {files.Length} 个数据文件：");
        foreach (var file in files)
        {
            Debug.Log($" - {Path.GetFileNameWithoutExtension(file)}");
        }
    }

    [ContextMenu("播放/暂停")]
    public void TogglePlayPause()
    {
        if (CurrentState == PlayState.Playing)
            PausePlayback();
        else if (CurrentState == PlayState.Paused || CurrentState == PlayState.Idle)
            StartPlayback();
    }

    [ContextMenu("打开数据目录")]
    public void OpenDataDirectory()
    {
        string path = Path.Combine(Application.persistentDataPath, dataPath);
        Application.OpenURL(path);
    }
    #endregion
}
