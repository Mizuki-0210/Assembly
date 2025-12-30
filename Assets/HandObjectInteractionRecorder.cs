using Oculus.Interaction;
using Oculus.Interaction.Input;
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using static System.Net.Mime.MediaTypeNames;
using Debug = UnityEngine.Debug;
using Application = UnityEngine.Application;
/// <summary>
/// 录制手部相对于物体的相对位姿
/// 记录手部在物体局部坐标系中的位置和旋转
/// </summary>
public class HandRelativeToObjectRecorder : MonoBehaviour
{
    [Header("录制目标")]
    [Tooltip("作为基准的物体")]
    public Transform targetObject;

    [Header("录制配置")]
    [Tooltip("录制时间间隔（秒）")]
    public float recordInterval = 0.05f; // 20Hz采样率
    [Tooltip("保存路径（相对于PersistentDataPath）")]
    public string saveFolder = "RelativeHandData";
    [Tooltip("录制名称（文件名）")]
    public string recordName = "NewInteraction";
    [Tooltip("录制时长限制（0为无限制）")]
    public float maxRecordTime = 0;

    [Header("UI状态显示")]
    public TextMeshProUGUI statusText;

    // 录制状态
    public bool IsRecording { get; private set; } = false;
    private float _recordTimer = 0;
    private float _totalRecordTime = 0;
    private int _frameCount = 0;

    // 录制数据
    private List<RelativeHandFrame> _recordFrames = new List<RelativeHandFrame>();

    // 依赖组件
    public OVRHand26JointsExtractor _jointExtractor;

    private const string LOG_TAG = "[RelativeRecorder]";

    private void Start()
    {
        // 获取关节提取器
        _jointExtractor = OVRHand26JointsExtractor.Instance;
        if (_jointExtractor == null)
        {
            Debug.LogError($"{LOG_TAG} 未找到OVRHand26JointsExtractor实例！");
            enabled = false;
            return;
        }

        // 验证必要组件
        if (targetObject == null)
        {
            Debug.LogError($"{LOG_TAG} 未指定目标物体！");
            enabled = false;
            return;
        }

        // 确保保存目录存在
        EnsureDirectoryExists();

        UpdateStatusText("recorder successful");

        Debug.Log($"{LOG_TAG} 初始化完成");
    }

    private void Update()
    {
        if (!IsRecording) return;

        // 计时
        _recordTimer += Time.deltaTime;
        _totalRecordTime += Time.deltaTime;

        // 达到录制间隔
        if (_recordTimer >= recordInterval)
        {
            _recordTimer = 0;
            RecordCurrentFrame();
        }

        // 检查时长限制
        if (maxRecordTime > 0 && _totalRecordTime >= maxRecordTime)
        {
            Debug.Log($"{LOG_TAG} 达到最大录制时长");
            StopRecording();
        }
    }

    /// <summary>
    /// 开始录制
    /// </summary>
    public void StartRecording()
    {
        if (IsRecording)
        {
            Debug.LogWarning($"{LOG_TAG} 已在录制中");
            return;
        }

        if (!_jointExtractor.IsDataValid())
        {
            UpdateStatusText("hand data is not valid!!!");
            Debug.LogError($"{LOG_TAG} 手部数据无效");
            return;
        }

        // 初始化录制状态
        IsRecording = true;
        _recordTimer = 0;
        _totalRecordTime = 0;
        _frameCount = 0;
        _recordFrames.Clear();

        UpdateStatusText("recording...");
        Debug.Log($"{LOG_TAG} 开始录制: {recordName}");
    }

    /// <summary>
    /// 停止录制并保存数据
    /// </summary>
    public void StopRecording()
    {
        if (!IsRecording) return;

        IsRecording = false;

        if (_recordFrames.Count > 0)
        {
            SaveRecordedData();
        }

        UpdateStatusText($"录制完成，共{_frameCount}帧");
        Debug.Log($"{LOG_TAG} 录制停止，总帧数: {_frameCount}");
    }

    /// <summary>
    /// 记录当前帧的相对位姿
    /// </summary>
    private void RecordCurrentFrame()
    {
        if (!_jointExtractor.IsDataValid())
        {
            Debug.LogWarning($"{LOG_TAG} 跳过无效帧");
            return;
        }

        // 获取手部根节点世界位姿
        //Pose handRootWorldPose = handVisual.Root.GetPose();
        Pose handRootWorldPose = _jointExtractor.followHandVisual != null
                ? _jointExtractor.followHandVisual.Root.GetPose()
                : Pose.identity;

        // 计算手部相对于物体的相对位姿（在物体局部坐标系中）
        Pose handRelativeToObject = CalculateRelativePose(
            targetObject.GetPose(),  // 物体世界位姿（基准）
            handRootWorldPose        // 手部世界位姿（目标）
        );

        // 获取所有关节的世界位姿
        Pose[] jointWorldPoses = _jointExtractor.GetAllJointPoses();
        if (jointWorldPoses == null) return;

        // 计算所有关节相对于物体的相对位姿
        List<Pose> jointsRelativeToObject = new List<Pose>();
        foreach (var jointWorldPose in jointWorldPoses)
        {
            jointsRelativeToObject.Add(CalculateRelativePose(
                targetObject.GetPose(),
                jointWorldPose
            ));
        }

        // 创建帧数据
        RelativeHandFrame frame = new RelativeHandFrame
        {
            timestamp = _totalRecordTime,
            handRelativeToObject = handRelativeToObject,
            jointsRelativeToObject = jointsRelativeToObject
        };

        _recordFrames.Add(frame);
        _frameCount++;
    }

    /// <summary>
    /// 计算目标相对于基准的相对位姿
    /// </summary>
    /// <param name="basePose">基准物体的世界位姿</param>
    /// <param name="targetPose">目标物体的世界位姿</param>
    /// <returns>目标在基准局部坐标系中的位姿</returns>
    private Pose CalculateRelativePose(Pose basePose, Pose targetPose)
    {
        // 计算相对位置：目标位置相对于基准的位置（在基准局部坐标系中）
        Vector3 relativePosition = Quaternion.Inverse(basePose.rotation) *
                                  (targetPose.position - basePose.position);

        // 计算相对旋转：目标旋转相对于基准的旋转
        Quaternion relativeRotation = Quaternion.Inverse(basePose.rotation) * targetPose.rotation;

        return new Pose(relativePosition, relativeRotation);
    }

    /// <summary>
    /// 保存录制的汇总信息到CSV
    /// </summary>
    private void SaveSummaryToCsv(string baseFileName, string time)
    {
        try
        {
            string csvPath = Path.Combine(Application.persistentDataPath, saveFolder, $"{baseFileName}_Summary_{time}.csv");

            // 构建CSV内容（汇总信息）
            List<string> csvLines = new List<string>();
            // 表头
            csvLines.Add("录制名称,目标物体名称,录制时间,总时长(秒),总帧数,采样间隔(秒),物体缩放X,物体缩放Y,物体缩放Z");
            // 数据行
            csvLines.Add($"{recordName}," +
                        $"{targetObject.name}," +
                        $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}," +
                        $"{_totalRecordTime:F2}," +
                        $"{_frameCount}," +
                        $"{recordInterval:F2}," +
                        $"{targetObject.lossyScale.x:F2}," +
                        $"{targetObject.lossyScale.y:F2}," +
                        $"{targetObject.lossyScale.z:F2}");

            // 写入文件
            File.WriteAllLines(csvPath, csvLines);
            Debug.Log($"{LOG_TAG} 汇总CSV保存成功: {csvPath}");
        }
        catch (Exception e)
        {
            Debug.LogError($"{LOG_TAG} 汇总CSV保存失败: {e.Message}");
        }
    }

    /// <summary>
    /// 保存录制的数据
    /// </summary>
    private void SaveRecordedData()
    {
        try
        {
            string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string fileName = $"{recordName}_{timestamp}.json";
            string fullPath = Path.Combine(Application.persistentDataPath, saveFolder, fileName);

            // 转换为可序列化格式
            List<SerializableRelativeFrame> serializableFrames = new List<SerializableRelativeFrame>();
            foreach (var frame in _recordFrames)
            {
                serializableFrames.Add(new SerializableRelativeFrame(frame));
            }

            // 创建数据集合
            RelativeFrameCollection collection = new RelativeFrameCollection
            {
                frames = serializableFrames,
                objectName = targetObject.name,
                recordTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                frameCount = _recordFrames.Count,
                totalDuration = _totalRecordTime,
                // 新增：保存目标物体的缩放（录制时的当前缩放）
                scaleX = targetObject.lossyScale.x,
                scaleY = targetObject.lossyScale.y,
                scaleZ = targetObject.lossyScale.z
            };

            // 序列化并保存
            string jsonData = JsonUtility.ToJson(collection, true);
            File.WriteAllText(fullPath, jsonData);

            SaveSummaryToCsv(recordName, timestamp);

            Debug.Log($"{LOG_TAG} 数据保存成功: {fullPath}");
        }
        catch (Exception e)
        {
            Debug.LogError($"{LOG_TAG} 保存失败: {e.Message}");
        }
    }

    /// <summary>
    /// 确保保存目录存在
    /// </summary>
    private void EnsureDirectoryExists()
    {
        string path = Path.Combine(Application.persistentDataPath, saveFolder);
        if (!Directory.Exists(path))
        {
            Directory.CreateDirectory(path);
            Debug.Log($"{LOG_TAG} 创建保存目录: {path}");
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
    #endregion

    #region 数据结构
    /// <summary>
    /// 相对位姿帧数据（内存中）
    /// </summary>
    private struct RelativeHandFrame
    {
        public float timestamp;
        public Pose handRelativeToObject; // 手部相对于物体的位姿
        public List<Pose> jointsRelativeToObject; // 关节相对于物体的位姿
    }

    /// <summary>
    /// 可序列化的数据集合
    /// </summary>
    [Serializable]
    private class RelativeFrameCollection
    {
        public List<SerializableRelativeFrame> frames;
        public string objectName;
        public string recordTime;
        public int frameCount;
        public float totalDuration;
        public float scaleX, scaleY, scaleZ; // 物体缩放
    }

    /// <summary>
    /// 可序列化的帧数据
    /// </summary>
    [Serializable]
    private class SerializableRelativeFrame
    {
        public float timestamp;
        public SerializablePose handRelativeToObject;
        public List<SerializablePose> jointsRelativeToObject;

        public SerializableRelativeFrame(RelativeHandFrame frame)
        {
            timestamp = frame.timestamp;
            handRelativeToObject = new SerializablePose(frame.handRelativeToObject);

            jointsRelativeToObject = new List<SerializablePose>();
            foreach (var jointPose in frame.jointsRelativeToObject)
            {
                jointsRelativeToObject.Add(new SerializablePose(jointPose));
            }
        }
    }

    /// <summary>
    /// 可序列化的位姿结构
    /// </summary>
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

        /// <summary>
        /// 转换回Unity的Pose结构
        /// </summary>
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
