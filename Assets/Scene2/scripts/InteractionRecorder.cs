using System;
using System.Collections.Generic;
using System.IO;
using Oculus.Interaction;
using TMPro;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Application = UnityEngine.Application;
using Text = UnityEngine.UI.Text;

public class StepRecorder : MonoBehaviour
{
    [Header("录制目标")]
    public List<Transform> targetObjects = new List<Transform>();

    public List<Transform> arrows = new List<Transform>();
    public bool useRelativePose = true;


    [Header("手部配置")]
    public OVRHand26JointsExtractor leftHandExtractor;
    public OVRHand26JointsExtractor rightHandExtractor;

    [Header("录制参数")]
    public string collectionName = "NewProcedure";
    public float frameInterval = 0.05f;
    public string saveFolder = "StepRecords";

    [Header("UI状态")]
    public Text statusText;

    [Header("测试播放")]
    public StepDataTestPlayer stepDataTestPlayer;

    [Header("按钮控制")]
    public List<Transform> buttons = new List<Transform>();
    public TMP_Text[] texts;

    // 录制状态
    private bool _isRecordingStep = false;
    private StepCollection _currentCollection;
    private StepData _currentStep;
    private float _stepRecordTimer;
    private float _frameTimer;
    private float _totalTime;
    private bool _isStarted = false;

    private const string LOG_TAG = "[StepRecorder]";

    public bool IsRecording => _isRecordingStep;
    public int CurrentStepIndex => _currentCollection?.totalSteps ?? 0;

    private void Awake()
    {
        // 初始化新的步骤集
        InitNewCollection();

        foreach (var button in buttons)
        {
            var render = GetRenderer(button);
            if (render != null)
            {
                render.enabled = false;
            }

            foreach (Transform child in button)
            {
                Renderer childRenderer = child.GetComponent<Renderer>();
                if (childRenderer != null)
                {
                    childRenderer.enabled = false;
                }
            }

        }
        foreach (var text in texts)
        {
            if (text != null)
            {
                text.gameObject.SetActive(false);
            }
        }
    }

    public void InitNewCollection(string name = "")
    {
        if (!string.IsNullOrEmpty(name))
            collectionName = name;

        _currentCollection = new StepCollection
        {
            collectionName = collectionName,
            createTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            totalSteps = 0
        };

        //UpdateStatus($"已初始化步骤集: {collectionName}");
    }



    public void StartStepRecording(int objIndex, string stepName = "")
    {
        if (_isRecordingStep)
        {
            UpdateStatus("已在录制步骤中");
            return;
        }

        // 验证主物体存在
        if (useRelativePose && (targetObjects == null || targetObjects.Count == 0 || targetObjects[0] == null))
        {
            //UpdateStatus("主物体不存在（需设置targetObjects[0]）");
            Debug.LogError($"{LOG_TAG} 主物体不存在，无法开始录制");
            return;
        }

        if (_currentCollection == null)
            InitNewCollection();

        if (!_isStarted)
        {
            _isStarted = true;
            _totalTime = 0;
        }

        foreach (var button in buttons)
        {
            var render = GetRenderer(button);
            if (render != null)
            {
                render.enabled = false;
            }

            foreach (Transform child in button)
            {
                Renderer childRenderer = child.GetComponent<Renderer>();
                if (childRenderer != null)
                {
                    childRenderer.enabled = false;
                }
            }

        }
        foreach (var text in texts)
        {
            if (text != null)
            {
                text.gameObject.SetActive(false);
            }
        }

        // 创建新步骤
        _currentStep = new StepData
        {
            stepIndex = _currentCollection.totalSteps + 1,
            stepName = string.IsNullOrEmpty(stepName) ? $"步骤{_currentCollection.totalSteps + 1}" : stepName,
            objIndex = objIndex,
            objectNames = GetObjectNames(),
            hasLeftHand = leftHandExtractor != null,
            hasRightHand = rightHandExtractor != null,
            mainObjectName = useRelativePose ? targetObjects[0].name : "",
            frameInterval = frameInterval,
            // 新增：记录箭头名称
            arrowNames = GetArrowNames(),
            finalArrowPoses = new List<SerializableTransform>(), // 初始化为空列表
            arrowIndices = new List<int>(),
        };

        _isRecordingStep = true;
        _stepRecordTimer = 0;
        _frameTimer = 0;

        UpdateStatus($"正在录制: {_currentStep.stepName} (步骤{_currentStep.stepIndex})");
        Debug.Log($"{LOG_TAG} 开始录制步骤 {_currentStep.stepIndex} | 帧率: {1 / frameInterval:F1}fps");
    }


    public void TestStepRecording()
    {
        if (stepDataTestPlayer != null && _currentStep != null)
        {
            //stepDataTestPlayer.PlayStepData(_currentStep);
            stepDataTestPlayer.testStepData = _currentStep; // 传递当前步骤数据
            stepDataTestPlayer.targetObjects = targetObjects; // 传递目标物体列表
            stepDataTestPlayer.arrows = arrows; // 传递箭头列表
            Debug.Log($"{LOG_TAG} 测试播放步骤 {_currentStep.stepIndex} | 帧数: {_currentStep.frames.Count}");
            stepDataTestPlayer.Play();

        }
        else
        {
            Debug.LogWarning($"{LOG_TAG} 无法测试播放，缺少StepDataTestPlayer或当前步骤数据");
        }
    }

    public void DiscardCurrentStep()
    {
        if (_isRecordingStep || _currentStep == null) return;
        _isRecordingStep = false;
        _currentCollection.steps.Remove(_currentStep);
        _currentCollection.totalSteps--;
        _currentStep = null;
        UpdateStatus($"已丢弃当前步骤: {_currentStep.stepName}");
        Debug.Log($"{LOG_TAG} 丢弃步骤 {_currentStep.stepIndex} | 帧数: {_currentStep.frames.Count}");
        //_currentStep = null;
    }

    public void StopStepRecording(List<int> arrowIndexs)
    {
        if (!_isRecordingStep || _currentStep == null) return;

        _isRecordingStep = false;
        _currentStep.recordDuration = _stepRecordTimer;
        _currentStep.arrowIndices.Clear();
        _currentStep.arrowIndices = new List<int>(arrowIndexs);
        Debug.Log($"{LOG_TAG} arrowIndices: {string.Join(",", arrowIndexs)}");
        // 新增：记录步骤结束时的箭头信息
        RecordFinalArrowPoses();
        _currentCollection.steps.Add(_currentStep);
        _currentCollection.totalSteps++;

        UpdateStatus($"完成录制: {_currentStep.stepName} ({_currentStep.frames.Count}帧) arrowIndices: {string.Join(",", arrowIndexs)}");
        Debug.Log($"{LOG_TAG} 完成步骤 {_currentStep.stepIndex} | 帧数: {_currentStep.frames.Count} | 时长: {_currentStep.recordDuration:F2}秒");

        foreach (var button in buttons)
        {
            var render = GetRenderer(button);
            if (render != null)
            {
                render.enabled = true;
            }

            foreach (Transform child in button)
            {
                Renderer childRenderer = child.GetComponent<Renderer>();
                if (childRenderer != null)
                {
                    childRenderer.enabled = true;
                }
            }

        }
        foreach (var text in texts)
        {
            if (text != null)
            {
                text.gameObject.SetActive(true);
            }
        }
    }

    // 新增：记录结束时的箭头位姿
    private void RecordFinalArrowPoses()
    {

        // 记录箭头位姿（相对主物体或世界坐标）
        _currentStep.finalArrowPoses.Clear();
        if (useRelativePose && targetObjects.Count > 0 && targetObjects[0] != null)
        {
            Pose mainObjectPose = new Pose(targetObjects[0].position, targetObjects[0].rotation);
            foreach (var arrow in arrows)
            {
                if (arrow != null)
                {
                    // 计算相对主物体的位置和旋转（复用现有CalculateRelative方法，已包含旋转）
                    var relativePose = SerializableTransform.CalculateRelative(mainObjectPose, arrow);
                    _currentStep.finalArrowPoses.Add(relativePose);
                }
                else
                {
                    _currentStep.finalArrowPoses.Add(null);
                }
            }
        }
        else
        {
            foreach (var arrow in arrows)
            {
                if (arrow != null)
                {
                    // 记录世界坐标位姿
                    _currentStep.finalArrowPoses.Add(new SerializableTransform(arrow));
                }
                else
                {
                    _currentStep.finalArrowPoses.Add(null);
                }
            }
        }
    }

    /// <summary>
    /// 导出所有步骤的时间信息到单个CSV文件
    /// </summary>
    private void ExportStepTimesToCSV()
    {
        if (_currentCollection == null || _currentCollection.steps.Count == 0)
        {
            Debug.LogWarning($"{LOG_TAG} 没有步骤数据可导出为CSV");
            return;
        }

        try
        {
            // 构建CSV文件路径（与步骤集JSON同目录）
            string folderPath = Path.Combine(Application.persistentDataPath, saveFolder);
            if (!Directory.Exists(folderPath))
            {
                Directory.CreateDirectory(folderPath);
            }

            // 生成CSV文件名（与步骤集名称关联，带时间戳）
            string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string csvFileName = $"{_currentCollection.collectionName}_StepTimes_{timestamp}.csv";
            string csvFullPath = Path.Combine(folderPath, csvFileName);

            // 构建CSV内容
            List<string> csvLines = new List<string>();
            // 表头：步骤集信息 + 步骤详情
            csvLines.Add("步骤集名称,创建时间,总时长(秒),总步骤数");
            csvLines.Add($"{_currentCollection.collectionName},{_currentCollection.createTime},{_currentCollection.totalDuration:F2},{_currentCollection.totalSteps}");
            csvLines.Add(""); // 空行分隔

            // 步骤详情表头
            csvLines.Add("步骤索引,步骤名称,步骤时长(秒),开始时间(秒),结束时间(秒)");

            // 计算每个步骤的开始/结束时间（基于累计时长）
            float cumulativeTime = 0;
            foreach (var step in _currentCollection.steps)
            {
                float startTime = cumulativeTime;
                float endTime = cumulativeTime + step.recordDuration;
                cumulativeTime = endTime;

                // 步骤数据行（格式：索引,名称,时长,开始时间,结束时间）
                csvLines.Add($"{step.stepIndex},{step.stepName},{step.recordDuration:F2},{startTime:F2},{endTime:F2}");
            }

            // 写入CSV文件
            File.WriteAllLines(csvFullPath, csvLines);

            Debug.Log($"{LOG_TAG} 步骤时间CSV导出成功: {csvFullPath}");
            UpdateStatus($"CSV导出成功: {csvFileName}");
        }
        catch (Exception e)
        {
            Debug.LogError($"{LOG_TAG} CSV导出失败: {e.Message}");
        }
    }

    public void SaveCollection()
    {
        if (_currentCollection == null || _currentCollection.totalSteps == 0)
        {
            UpdateStatus("无步骤数据可保存");
            return;
        }

        try
        {
            string folderPath = Path.Combine(Application.persistentDataPath, saveFolder);
            if (!Directory.Exists(folderPath))
                Directory.CreateDirectory(folderPath);

            string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string fileName = $"{_currentCollection.collectionName}_{timestamp}.json";
            string fullPath = Path.Combine(folderPath, fileName);

            _currentCollection.totalDuration = _totalTime;
            _totalTime = 0;

            string jsonData = JsonUtility.ToJson(_currentCollection, true);

            Debug.Log($"{LOG_TAG} 保存信息arrowIndices： {string.Join(",", _currentCollection.steps[0].arrowIndices)}");
            File.WriteAllText(fullPath, jsonData);

            // 导出CSV时间文件
            ExportStepTimesToCSV();

            UpdateStatus($"步骤集保存成功: {fileName}");
            Debug.Log($"{LOG_TAG} 步骤集保存至: {fullPath}");

            foreach (var button in buttons)
            {
                var render = GetRenderer(button);
                if (render != null)
                {
                    render.enabled = false;
                }

                foreach (Transform child in button)
                {
                    Renderer childRenderer = child.GetComponent<Renderer>();
                    if (childRenderer != null)


                    {
                        childRenderer.enabled = false;
                    }
                }

            }
            foreach (var text in texts)
            {
                if (text != null)
                {
                    text.gameObject.SetActive(false);
                }
            }
        }
        catch (Exception e)
        {
            UpdateStatus($"保存失败: {e.Message}");
            Debug.LogError($"{LOG_TAG} 保存异常: {e.Message}");
        }
    }

    private void Update()
    {
        if (!_isRecordingStep || _currentStep == null) return;

        _stepRecordTimer += Time.deltaTime;
        _frameTimer += Time.deltaTime;
        _totalTime += Time.deltaTime;

        if (_frameTimer >= frameInterval)
        {
            _frameTimer -= frameInterval;
            RecordStepFrame();
        }
    }

    private void RecordStepFrame()
    {
        var frame = new RecordFrame
        {
            timestamp = _stepRecordTimer
        };

        if (useRelativePose && targetObjects.Count > 0 && targetObjects[0] != null)
        {
            // 获取主物体位姿
            Pose mainObjectPose = new Pose(targetObjects[0].position, targetObjects[0].rotation);
            frame.mainObjectPose = new SerializableTransform(targetObjects[0]);

            // 记录其他物体相对位姿
            for (int i = 1; i < targetObjects.Count; i++)
            {
                if (targetObjects[i] != null)
                {
                    frame.relativeObjectPoses.Add(
                        SerializableTransform.CalculateRelative(mainObjectPose, targetObjects[i])
                    );
                }
            }

            // 记录左手关节
            if (leftHandExtractor != null && leftHandExtractor.IsDataValid())
            {
                Pose[] joints = leftHandExtractor.GetAllJointPoses();
                foreach (var joint in joints)
                {
                    frame.leftHandRelativeJoints.Add(
                        SerializablePose.CalculateRelative(mainObjectPose, joint)
                    );
                }
                frame.leftHandValid = true;
            }

            // 记录右手关节
            if (rightHandExtractor != null && rightHandExtractor.IsDataValid())
            {
                Pose[] joints = rightHandExtractor.GetAllJointPoses();
                foreach (var joint in joints)
                {
                    frame.rightHandRelativeJoints.Add(
                        SerializablePose.CalculateRelative(mainObjectPose, joint)
                    );
                }
                frame.rightHandValid = true;
            }
        }
        else
        {
            // 绝对位姿模式
            foreach (var obj in targetObjects)
            {
                if (obj != null)
                {
                    frame.relativeObjectPoses.Add(new SerializableTransform(obj));
                }
            }

           

            // 记录手部绝对位姿
            if (leftHandExtractor != null && leftHandExtractor.IsDataValid())
            {
                Pose[] joints = leftHandExtractor.GetAllJointPoses();
                foreach (var joint in joints)
                {
                    frame.leftHandRelativeJoints.Add(new SerializablePose(joint));
                }
                frame.leftHandValid = true;
            }

            if (rightHandExtractor != null && rightHandExtractor.IsDataValid())
            {
                Pose[] joints = rightHandExtractor.GetAllJointPoses();
                foreach (var joint in joints)
                {
                    frame.rightHandRelativeJoints.Add(new SerializablePose(joint));
                }
                frame.rightHandValid = true;
            }
        }

        _currentStep.frames.Add(frame);
    }

    // 新增：获取箭头名称列表
    private List<string> GetArrowNames()
    {
        List<string> names = new List<string>();
        foreach (var arrow in arrows)
        {
            names.Add(arrow != null ? arrow.name : "NullArrow");
        }
        return names;
    }

    private List<string> GetObjectNames()
    {
        List<string> names = new List<string>();
        foreach (var obj in targetObjects)
        {
            names.Add(obj != null ? obj.name : "NullObject");
        }
        return names;
    }

    private void UpdateStatus(string text)
    {
        if (statusText != null)
        {
            statusText.text = text;
        }
    }

    // 获取物体的渲染组件（包括子物体）
    private Renderer GetRenderer(Transform obj)
    {
        Renderer renderer = obj.GetComponent<Renderer>();
        if (renderer == null)
        {
            // 尝试获取子物体的渲染组件
            renderer = obj.GetComponentInChildren<Renderer>();
        }
        return renderer;
    }

    // 上下文菜单
    [ContextMenu("初始化新步骤集")]
    public void InitNewCollectionContext() => InitNewCollection();

    [ContextMenu("开始录制步骤")]
    //public void StartStepRecordingContext() => StartStepRecording();

    [ContextMenu("停止录制步骤")]
    //public void StopStepRecordingContext() => StopStepRecording();

    [ContextMenu("保存步骤集")]
    public void SaveCollectionContext() => SaveCollection();
}
