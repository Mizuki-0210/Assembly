using Oculus.Interaction;
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using static System.Net.Mime.MediaTypeNames;
using Debug = UnityEngine.Debug;
using Application = UnityEngine.Application;
/// <summary>
/// 手部相对位姿回放器
/// 核心功能：根据当前物体位置和录制的相对位姿计算手部应处的位置
/// </summary>
public class HandObjectInteractionPlayer : MonoBehaviour
{
    [Header("回放目标")]
    [Tooltip("作为基准的物体（应与录制时为同一物体或同类物体）")]
    public Transform targetObject;
    [Tooltip("用于回放的手部可视化组件")]
    public HandVisual targetHandVisual;

    [Header("文件配置")]
    [Tooltip("数据存储路径（与录制器一致）")]
    public string dataPath = "RelativeHandData";
    [Tooltip("要回放的文件名（不带扩展名）")]
    public string targetFileName;

    [Header("回放控制")]
    [Tooltip("是否自动开始回放")]
    public bool autoPlay = false;
    [Tooltip("回放速度倍率")]
    [Range(0.1f, 3f)] public float playSpeed = 1f;
    [Tooltip("是否循环回放")]
    public bool loopPlayback = true;

    [Header("UI状态显示")]
    public TextMeshProUGUI statusText;

    // 内部变量
    private Vector3 _recordedObjectScale; // 录制时的物体缩放（全局）
    private Vector3 _initialObjectScale; // 回放开始时物体的初始缩放

    // 回放状态
    public enum PlayState
    {
        Idle,
        Playing,
        Paused
    }
    public PlayState CurrentState { get; private set; } = PlayState.Idle;

    // 回放数据
    private List<RelativePlaybackFrame> _playbackFrames = new List<RelativePlaybackFrame>();
    private int _currentFrameIndex = 0;
    private float _frameTimer = 0;
    private float _baseInterval = 0; // 原始录制间隔

    private const string LOG_TAG = "[RelativePlayer]";

    private void Start()
    {

        Debug.Log($"player 开始运行--------------------------");
        // 验证必要组件
        if (targetObject == null)
        {
            Debug.Log($"{LOG_TAG} 未指定目标物体！");
            enabled = false;
            return;
        }

        if (targetHandVisual == null)
        {
            Debug.Log($"{LOG_TAG} 未指定目标手部可视化组件！");
            enabled = false;
            return;
        }

        if (targetHandVisual.Root == null)
        {
            UpdateStatusText("hand no root");
            Debug.Log($"{LOG_TAG} 手部可视化组件没有根节点！");
            enabled = false;
            return;
        }

        // 尝试加载数据
        if (!string.IsNullOrEmpty(targetFileName) && autoPlay)
        {
            if (LoadLatestPlaybackData())
            {
                StartPlayback();
            }
        }
        else
        {
            //UpdateStatusText("successful");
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
    /// 加载回放数据
    /// </summary>
    public bool LoadPlaybackData(string fileName)
    {
        try
        {
            string fullPath = Path.Combine(Application.persistentDataPath, dataPath, $"{fileName}.json");

            if (!File.Exists(fullPath))
            {
                Debug.LogError($"{LOG_TAG} 数据文件不存在: {fullPath}");
                UpdateStatusText("file dont exist");
                return false;
            }

            // 读取并解析JSON
            string jsonData = File.ReadAllText(fullPath);
            var frameCollection = JsonUtility.FromJson<RelativeFrameCollection>(jsonData);

            if (frameCollection.frames == null || frameCollection.frames.Count == 0)
            {
                Debug.LogError($"{LOG_TAG} 数据文件为空: {fullPath}");
                UpdateStatusText("data null");
                return false;
            }

            // 转换为内部使用的帧数据
            _playbackFrames.Clear();
            foreach (var serializableFrame in frameCollection.frames)
            {
                _playbackFrames.Add(new RelativePlaybackFrame(serializableFrame));
            }

            // 新增：读取全局缩放（如果是全局记录）
            _recordedObjectScale = new Vector3(
                frameCollection.scaleX,
                frameCollection.scaleY,
                frameCollection.scaleZ
            );

            // 计算基础间隔
            _baseInterval = CalculateBaseInterval(frameCollection);
            _currentFrameIndex = 0;

            Debug.Log($"{LOG_TAG} 数据加载成功 | 帧数: {_playbackFrames.Count} | 间隔: {_baseInterval:F3}秒");
            UpdateStatusText($"filename : {fileName} ({_playbackFrames.Count}fps)");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"{LOG_TAG} 加载失败: {e.Message}");
            UpdateStatusText("failed");
            return false;
        }
    }

    public bool LoadLatestPlaybackData()
    {
        try
        {
            // 构建完整的数据目录路径
            string directoryPath = Path.Combine(Application.persistentDataPath, dataPath);

            // 检查目录是否存在
            if (!Directory.Exists(directoryPath))
            {
                Debug.LogError($"{LOG_TAG} 数据目录不存在: {directoryPath}");
                UpdateStatusText("directory not exist");
                return false;
            }

            // 获取目录下所有.json文件
            string[] jsonFiles = Directory.GetFiles(directoryPath, "*.json");
            if (jsonFiles.Length == 0)
            {
                Debug.LogError($"{LOG_TAG} 没有找到任何JSON文件: {directoryPath}");
                UpdateStatusText("no json files");
                return false;
            }

            // 找出最新修改的文件
            string latestFile = null;
            DateTime latestWriteTime = DateTime.MinValue;

            foreach (string file in jsonFiles)
            {
                DateTime writeTime = File.GetLastWriteTime(file);
                if (writeTime > latestWriteTime)
                {
                    latestWriteTime = writeTime;
                    latestFile = file;
                }
            }

            if (string.IsNullOrEmpty(latestFile))
            {
                Debug.LogError($"{LOG_TAG} 无法确定最新文件");
                UpdateStatusText("cannot find latest file");
                return false;
            }

            // 从最新文件加载数据
            string fileName = Path.GetFileNameWithoutExtension(latestFile);
            string jsonData = File.ReadAllText(latestFile);
            var frameCollection = JsonUtility.FromJson<RelativeFrameCollection>(jsonData);

            if (frameCollection.frames == null || frameCollection.frames.Count == 0)
            {
                Debug.LogError($"{LOG_TAG} 最新数据文件为空: {latestFile}");
                UpdateStatusText("latest data null");
                return false;
            }

            // 转换为内部使用的帧数据
            _playbackFrames.Clear();
            foreach (var serializableFrame in frameCollection.frames)
            {
                _playbackFrames.Add(new RelativePlaybackFrame(serializableFrame));
            }

            // 读取缩放数据
            _recordedObjectScale = new Vector3(
                frameCollection.scaleX,
                frameCollection.scaleY,
                frameCollection.scaleZ
            );

            // 计算基础间隔
            _baseInterval = CalculateBaseInterval(frameCollection);
            _currentFrameIndex = 0;

            Debug.Log($"{LOG_TAG} 最新数据加载成功 | 文件: {latestFile} | 帧数: {_playbackFrames.Count} | 间隔: {_baseInterval:F3}秒");
            UpdateStatusText($"loaded latest: {fileName} ({_playbackFrames.Count} frames)");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"{LOG_TAG} 加载最新文件失败: {e.Message}");
            UpdateStatusText("load latest failed");
            return false;
        }
    }

    /// <summary>
    /// 计算录制时的基础时间间隔
    /// </summary>
    private float CalculateBaseInterval(RelativeFrameCollection collection)
    {
        if (_playbackFrames.Count < 2)
            return 0.05f; // 默认值

        // 使用总时长计算平均间隔
        return collection.totalDuration / (collection.frameCount - 1);
    }

    /// <summary>
    /// 开始回放
    /// </summary>
    public void StartPlayback()
    {

        if (LoadLatestPlaybackData())
        {
            Debug.Log($"player 加载数据成功--------------------------");
            UpdateStatusText("load data success");
        }
        else
        {
            Debug.Log($"player 加载数据失败--------------------------");
            UpdateStatusText("load data failed");
        }
        if (_playbackFrames.Count == 0)
        {
            Debug.LogWarning($"{LOG_TAG} 没有可回放的数据，请先加载");
            UpdateStatusText("no useful data");
            return;
        }

        // 新增：记录物体初始缩放（用于回放结束后恢复或计算相对缩放）
        _initialObjectScale = targetObject.lossyScale;

        CurrentState = PlayState.Playing;
        _frameTimer = 0;
        Debug.Log($"{LOG_TAG} 开始回放");
        UpdateStatusText("playing");
    }

    /// <summary>
    /// 暂停回放
    /// </summary>
    public void PausePlayback()
    {
        if (CurrentState == PlayState.Playing)
        {
            CurrentState = PlayState.Paused;
            Debug.Log($"{LOG_TAG} 回放暂停");
            UpdateStatusText("已暂停");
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
        Debug.Log($"{LOG_TAG} 回放停止");
        UpdateStatusText("已停止");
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
            }
            else
            {
                StopPlayback();
                return;
            }
        }

        // 新增：应用缩放（全局缩放或当前帧缩放）
        if (targetObject != null)
        {
            ApplyRecordedScale();
        }

        // 应用当前帧数据
        ApplyFrameData(_playbackFrames[_currentFrameIndex]);
        _currentFrameIndex++;
    }

    // 新增：应用录制的缩放
    private void ApplyRecordedScale()
    {
        Vector3 targetScale;

        // 方式1：应用全局缩放（录制时物体的固定缩放）
        targetScale = _recordedObjectScale;



        // 平滑过渡到目标缩放
        targetObject.localScale = targetScale;

        // 处理父对象影响（转换为本地缩放）
        if (targetObject.parent != null)
        {
            Vector3 parentScale = targetObject.parent.lossyScale;
            targetObject.localScale = new Vector3(
                targetScale.x / parentScale.x,
                targetScale.y / parentScale.y,
                targetScale.z / parentScale.z
            );
        }
    }

    /// <summary>
    /// 应用帧数据：根据当前物体位置计算手部位置
    /// </summary>
    private void ApplyFrameData(RelativePlaybackFrame frameData)
    {
        // 1. 获取当前物体的世界位姿（基准）
        Pose currentObjectPose = targetObject.GetPose();

        // 2. 计算手部根节点的世界位姿
        Pose handRootWorldPose = CalculateWorldPose(
            currentObjectPose,
            frameData.handRelativeToObject
        );

        // 3. 应用手部根节点位姿
        targetHandVisual.Root.SetPositionAndRotation(
            handRootWorldPose.position,
            handRootWorldPose.rotation
        );

        // 4. 应用所有关节位姿
        ApplyJointsPose(currentObjectPose, frameData.jointsRelativeToObject);
    }

    /// <summary>
    /// 计算世界位姿：基于基准位姿和相对位姿
    /// </summary>
    /// <param name="basePose">基准物体的当前世界位姿</param>
    /// <param name="relativePose">相对于基准的位姿（录制的）</param>
    /// <returns>目标的世界位姿</returns>
    private Pose CalculateWorldPose(Pose basePose, Pose relativePose)
    {
        // 计算世界位置：基准位置 + 基准旋转 * 相对位置
        Vector3 worldPosition = basePose.position +
                               basePose.rotation * relativePose.position;

        // 计算世界旋转：基准旋转 * 相对旋转
        Quaternion worldRotation = basePose.rotation * relativePose.rotation;

        return new Pose(worldPosition, worldRotation);
    }

    /// <summary>
    /// 应用所有关节的位姿
    /// </summary>
    private void ApplyJointsPose(Pose currentObjectPose, List<Pose> relativeJoints)
    {
        if (relativeJoints == null) return;

        for (int i = 0; i < Mathf.Min(relativeJoints.Count, targetHandVisual.Joints.Count); i++)
        {
            Transform joint = targetHandVisual.Joints[i];
            if (joint == null) continue;

            // 计算关节的世界位姿
            Pose jointWorldPose = CalculateWorldPose(
                currentObjectPose,
                relativeJoints[i]
            );

            // 应用关节位姿
            joint.SetPositionAndRotation(jointWorldPose.position, jointWorldPose.rotation);
        }
    }

    /// <summary>
    /// 更新状态文本
    /// </summary>
    private void UpdateStatusText(string text)
    {
        if (statusText != null)
        {
            statusText.text = text;
        }
    }

    #region 上下文菜单（编辑器中右键调用）
    [ContextMenu("开始/继续回放")]
    public void StartPlaybackContext() => StartPlayback();

    [ContextMenu("暂停回放")]
    public void PausePlaybackContext() => PausePlayback();

    [ContextMenu("停止回放")]
    public void StopPlaybackContext() => StopPlayback();

    [ContextMenu("列出所有数据文件")]
    public void ListDataFiles()
    {
        string fullPath = Path.Combine(Application.persistentDataPath, dataPath);
        if (!Directory.Exists(fullPath))
        {
            Debug.Log($"{LOG_TAG} 数据目录不存在: {fullPath}");
            UpdateStatusText("data dont exist");
            return;
        }

        string[] files = Directory.GetFiles(fullPath, "*.json");
        Debug.Log($"{LOG_TAG} 找到 {files.Length} 个数据文件:");
        foreach (var file in files)
        {
            Debug.Log($" - {Path.GetFileNameWithoutExtension(file)}");
        }
    }

    [ContextMenu("打开数据目录")]
    public void OpenDataDirectory()
    {
        string path = Path.Combine(Application.persistentDataPath, dataPath);
        Application.OpenURL(path);
    }
    #endregion

    #region 数据结构
    /// <summary>
    /// 回放用的帧数据（内存中）
    /// </summary>
    private class RelativePlaybackFrame
    {
        public float timestamp;
        public Pose handRelativeToObject;
        public List<Pose> jointsRelativeToObject;

        public RelativePlaybackFrame(SerializableRelativeFrame serializableFrame)
        {
            timestamp = serializableFrame.timestamp;
            handRelativeToObject = serializableFrame.handRelativeToObject.ToPose();

            jointsRelativeToObject = new List<Pose>();
            foreach (var joint in serializableFrame.jointsRelativeToObject)
            {
                jointsRelativeToObject.Add(joint.ToPose());
            }
        }
    }

    // 以下数据结构与录制器保持一致，用于反序列化
    [Serializable]
    private class RelativeFrameCollection
    {
        public List<SerializableRelativeFrame> frames;
        public string objectName;
        public string recordTime;
        public int frameCount;
        public float totalDuration;
        // 新增：录制时物体的缩放（如果是每帧记录则不需要，这里假设是全局记录）
        public float scaleX, scaleY, scaleZ;
    }

    [Serializable]
    private class SerializableRelativeFrame
    {
        public float timestamp;
        public SerializablePose handRelativeToObject;
        public List<SerializablePose> jointsRelativeToObject;
    }

    [Serializable]
    private class SerializablePose
    {
        public float posX, posY, posZ;
        public float rotX, rotY, rotZ, rotW;

        public Pose ToPose()
        {
            return new Pose(
                new Vector3(posX, posY, posZ),
                new Quaternion(rotX, rotY, rotZ, rotW)
            );
        }
    }
    #endregion
}
