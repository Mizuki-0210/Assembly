using System;
using System.Collections.Generic;
using System.IO;
using Oculus.Interaction;
using TMPro;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Application = UnityEngine.Application;
using Text = UnityEngine.UI.Text;

public class StepPlayer : MonoBehaviour
{
    [Header("回放目标")]
    public List<Transform> targetObjects = new List<Transform>();
    public bool useRelativePose = true;

    // 新增箭头列表
    public List<Transform> arrows = new List<Transform>();

    // 新增箭头相关状态管理
    private List<bool> _originalArrowVisibility;
    private HashSet<int> _visibleArrowIndices = new HashSet<int>();
    private Dictionary<int, float> _arrowFadeTimers = new Dictionary<int, float>();

    [Header("手部可视化")]
    public HandVisual leftHandVisual;
    public HandVisual rightHandVisual;

    [Header("文件配置")]
    public string dataPath = "StepRecords";
    public string targetFileName;

    [Header("回放控制")]
    [Range(0.1f, 3f)] public float playSpeed = 1f;
    public bool loopStep = false;
    public GestureObjectManipulator gestureObjectManipulator;
    public PlaybackMode playbackMode = PlaybackMode.Both;

    [Header("物体显示设置")]
    [Tooltip("初始时是否只显示主物体")]
    public bool showOnlyMainObjectInitially = true;
    [Tooltip("步骤完成后是否保持物体可见")]
    public bool keepObjectsVisibleAfterStep = true;
    [Tooltip("物体显示时的淡入效果时间")]
    public float fadeInTime = 0.5f;

    [Header("UI状态")]
    public Text statusText;
    public Text stepInfoText;

    [Header("箭头控制")]
    public ArrowAxisMovement arrowMovement;
    public ArrowRotation arrowRotation;

    [Header("按钮控制")]
    public List<Transform> buttons = new List<Transform>();
    public TMP_Text[] texts;

    // 回放状态
    public enum PlayState { Idle, Playing, Paused }
    public PlayState CurrentState { get; private set; } = PlayState.Idle;

    // 回放数据
    private StepCollection _loadedCollection;
    private int _currentStepIndex = -1;
    private StepData _currentStep;
    private List<RecordFrame> _currentFrames = new List<RecordFrame>();
    private int _currentFrameIndex = 0;
    private float _frameTimer = 0;

    // 物体可见性管理
    private List<bool> _originalObjectVisibility; // 存储初始可见性状态
    private HashSet<int> _visibleObjectIndices = new HashSet<int>(); // 当前可见的物体索引
    private Dictionary<int, float> _objectFadeTimers = new Dictionary<int, float>(); // 物体淡入计时器

    // 原始状态备份
    private bool _originalLeftHandVisibility;
    private bool _originalRightHandVisibility;

    private const string LOG_TAG = "[StepPlayer]";

    private HashSet<int>  ints = new HashSet<int>();


    private void Awake()
    {
        // 初始化物体可见性跟踪数据结构
        _originalObjectVisibility = new List<bool>();
        int i = 0;
        foreach (var obj in targetObjects)
        {
            if (obj != null)
            {
                // 记录初始可见性状态
                Renderer renderer = GetRenderer(obj);
                _originalObjectVisibility.Add(renderer != null ? renderer.enabled : true);

                // 初始化淡入计时器
                _objectFadeTimers[i++] = 0;
            }
            else
            {
                _originalObjectVisibility.Add(false);
            }
        }
        ints.Add(0);

        // 新增：初始化箭头可见性管理
        _originalArrowVisibility = new List<bool>();
        i = 0;
        foreach (var arrow in arrows)
        {
            if (arrow != null)
            {
                Renderer renderer = GetRenderer(arrow);
                _originalArrowVisibility.Add(renderer != null ? renderer.enabled : true);
                _arrowFadeTimers[i++] = 0;
            }
            else
            {
                _originalArrowVisibility.Add(false);
            }
        }

        foreach(var button in buttons)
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

        foreach(var text in texts)
        {
            if (text != null)
            {
                text.gameObject.SetActive(false);
            }
        }
    }

    private void Update()
    {
        if (CurrentState != PlayState.Playing || _currentFrames.Count == 0 || _currentStep == null)
            return;

        // 更新物体淡入效果
        UpdateObjectFades();

        _frameTimer += Time.deltaTime * playSpeed;
        if (_frameTimer >= _currentStep.frameInterval)
        {
            _frameTimer -= _currentStep.frameInterval;
            PlayNextFrame();
        }
    }

    private void UpdateStepInfo()
    {
        if (stepInfoText != null && _loadedCollection != null && _currentStep != null)
        {
            stepInfoText.text = $"步骤 {_currentStep.stepIndex}/{_loadedCollection.totalSteps}: {_currentStep.stepName}";
        }
    }

    // 新增：获取最新时间戳的文件并加载
    public bool LoadLatestStepCollection()
    {
        try
        {
            // 获取存储目录的完整路径
            string directoryPath = Path.Combine(Application.persistentDataPath, dataPath);

            // 检查目录是否存在
            if (!Directory.Exists(directoryPath))
            {
                UpdateStatus("数据目录不存在");
                Debug.LogError($"{LOG_TAG} 数据目录不存在: {directoryPath}");
                return false;
            }

            // 获取目录下所有.json文件
            string[] jsonFiles = Directory.GetFiles(directoryPath, "*.json");
            if (jsonFiles.Length == 0)
            {
                UpdateStatus("没有找到任何步骤集文件");
                Debug.LogError($"{LOG_TAG} 没有找到任何.json文件 in {directoryPath}");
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
                UpdateStatus("无法确定最新文件");
                return false;
            }

            // 从最新文件加载数据
            string fileName = Path.GetFileNameWithoutExtension(latestFile);
            UpdateStatus($"正在加载最新文件: {fileName} ({latestWriteTime:yyyy-MM-dd HH:mm:ss})");

            string jsonData = File.ReadAllText(latestFile);
            _loadedCollection = JsonUtility.FromJson<StepCollection>(jsonData);

            if (_loadedCollection == null || _loadedCollection.totalSteps == 0)
            {
                UpdateStatus("最新步骤集为空");
                Debug.LogError($"{LOG_TAG} 最新步骤集数据为空: {latestFile}");
                return false;
            }

            // 验证物体匹配性
            if (!ValidateObjectMatching(_loadedCollection.steps[0].objectNames, _loadedCollection.steps[0].arrowNames))
            {
                UpdateStatus("物体列表不匹配");
                return false;
            }

            // 初始化状态
            _currentStepIndex = -1;
            _currentFrames.Clear();
            _currentFrameIndex = 0;
            _visibleObjectIndices.Clear();
            ApplyInitialObjectVisibility();

            UpdateStatus($"加载成功: {fileName} (最新修改于 {latestWriteTime:yyyy-MM-dd HH:mm:ss}) | 共{_loadedCollection.totalSteps}步)");
            Debug.Log($"{LOG_TAG} 最新步骤集加载成功 | 文件: {latestFile} | 修改时间: {latestWriteTime}");
            return true;
        }
        catch (Exception e)
        {
            UpdateStatus($"加载最新文件失败: {e.Message}");
            Debug.LogError($"{LOG_TAG} 加载最新文件异常: {e.Message}");
            return false;
        }
    }

    public bool LoadStepCollection(string fileName)
    {
        try
        {
            string fullPath = Path.Combine(Application.persistentDataPath, dataPath, $"{fileName}.json");
            if (!File.Exists(fullPath))
            {
                UpdateStatus($"文件不存在: {fileName}");
                Debug.LogError($"{LOG_TAG} 数据文件不存在: {fullPath}");
                return false;
            }

            string jsonData = File.ReadAllText(fullPath);
            Debug.Log($"{LOG_TAG} 读取数据1");
            _loadedCollection = JsonUtility.FromJson<StepCollection>(jsonData);
            Debug.Log($"{LOG_TAG} 读取数据2");
            if (_loadedCollection == null || _loadedCollection.totalSteps == 0)
            {
                UpdateStatus("步骤集为空");
                Debug.LogError($"{LOG_TAG} 步骤集数据为空");
                return false;
            }
            Debug.Log($"{LOG_TAG} 读取数据3");

            // 验证物体匹配性
            if (!ValidateObjectMatching(_loadedCollection.steps[0].objectNames, _loadedCollection.steps[0].arrowNames))
            {
                UpdateStatus("物体列表不匹配");
                return false;
            }
            Debug.Log($"{LOG_TAG} 读取数据4");

            _currentStepIndex = -1;
            _currentFrames.Clear();
            _currentFrameIndex = 0;
            _visibleObjectIndices.Clear();

            // 应用初始可见性设置
            ApplyInitialObjectVisibility();
            Debug.Log($"{LOG_TAG} 读取数据5");

            UpdateStatus($"加载成功: {fileName} (共{_loadedCollection.totalSteps}步)");
            Debug.Log($"{LOG_TAG} 步骤集加载成功 | 总步骤数: {_loadedCollection.totalSteps}");
            return true;
        }
        catch (Exception e)
        {
            UpdateStatus($"加载失败: {e.Message}");
            Debug.LogError($"{LOG_TAG} 加载异常: {e.Message}");
            return false;
        }
    }

    private void ApplyInitialObjectVisibility()
    {
        if (!showOnlyMainObjectInitially) return;

        // 初始只显示主物体（第一个物体）
        for (int i = 0; i < targetObjects.Count; i++)
        {
            bool shouldShow = i == 0; // 只显示主物体
            SetObjectVisibility(i, shouldShow, true);

            if (shouldShow)
            {
                _visibleObjectIndices.Add(i);
            }
        }

    }

    private bool ValidateObjectMatching(List<string> recordedNames, List<string> recordedArrowNames)
    {

        Debug.Log($"{LOG_TAG} 验证物体匹配  recordedNames.count : {recordedNames.Count} targetObjects.count : {targetObjects.Count}");

        if (recordedNames.Count != targetObjects.Count)
            return false;

        for (int i = 0; i < recordedNames.Count; i++)
        {
            if (targetObjects[i] == null || targetObjects[i].name != recordedNames[i])
                return false;
        }
        
        Debug.Log($"{LOG_TAG} 验证箭头匹配  arrowNames.count : {recordedArrowNames.Count} arrows.Count : {arrows.Count}");
        // 新增：验证箭头匹配
        if (recordedArrowNames.Count != arrows.Count)
            return false;

        for (int i = 0; i < recordedArrowNames.Count; i++)
        {
            if (arrows[i] == null || arrows[i].name != recordedArrowNames[i])
                return false;
        }
        return true;
    }

    public void PlayFirstStep()
    {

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

        if (_loadedCollection == null || _loadedCollection.totalSteps == 0)
        {
            if (!string.IsNullOrEmpty(targetFileName))
            {
                if (!LoadLatestStepCollection())
                {
                    return;
                }
            }
            else
            {
                UpdateStatus("未加载步骤集");
                return;
            }
        }

        
        _currentStepIndex = 0;
        LoadCurrentStep();
        StartPlayback();
    }

    public void PlayNextStep()
    {
        if (_loadedCollection == null || _loadedCollection.totalSteps == 0)
        {
            if (!string.IsNullOrEmpty(targetFileName))
            {
                if (!LoadLatestStepCollection())
                {
                    return;
                }
            }
            else
            {
                UpdateStatus("未加载步骤集");
                return;
            }
        }

        if (_currentStepIndex + 1 >= _loadedCollection.totalSteps)
        {
            UpdateStatus("已到达最后一步");
            return;
        }


        _currentStepIndex++;
        LoadCurrentStep();
        StartPlayback();
    }

    public void PlayPreviousStep()
    {
        if (_loadedCollection == null || _loadedCollection.totalSteps == 0)
        {
            UpdateStatus("未加载步骤集");
            return;
        }

        if (_currentStepIndex <= 0)
        {
            UpdateStatus("已到达第一步");
            return;
        }
        

        _currentStepIndex--;
        LoadCurrentStep();
        StartPlayback();
    }

    public void PlayCurrentStep()
    {
        if (_currentStep == null)
        {
            UpdateStatus("无当前步骤");
            return;
        }

        LoadCurrentStep();

        StartPlayback();
    }

    public void PausePlayback()
    {
        if (CurrentState == PlayState.Playing)
        {
            CurrentState = PlayState.Paused;
            UpdateStatus($"已暂停: {_currentStep.stepName}");
            Debug.Log($"{LOG_TAG} 步骤 {_currentStep.stepIndex} 已暂停");
        }
    }

    public void StopPlayback()
    {
        if (CurrentState == PlayState.Idle)
            return;

        RestoreOriginalHandStates();
        RestoreOriginalObjectVisibility(); // 恢复物体原始可见性
        CurrentState = PlayState.Idle;
        _currentFrameIndex = 0;
        _frameTimer = 0;
        UpdateStatus("已停止");
        Debug.Log($"{LOG_TAG} 回放已停止");
    }

    private void LoadCurrentStep()
    {
        if (_currentStepIndex < 0 || _currentStepIndex >= _loadedCollection.steps.Count)
            return;

        Debug.Log($"{LOG_TAG} 加载步骤 {_currentStepIndex}");

        if (playbackMode != PlaybackMode.ObjectsOnly)
        {
            // 启用手部可见性
            SetHandVisibility(true);
        }


        _currentStep = _loadedCollection.steps[_currentStepIndex];
        _currentFrames = _currentStep.frames;
        _currentFrameIndex = 0;
        _frameTimer = 0;


        

        // 显示当前步骤涉及的物体
        ShowStepObjects(true);
        ShowStepArrows();

        UpdateStepInfo();

        ApplyFinalArrowPoses(_currentStep);

        UpdateStatus($"已加载步骤 {_currentStep.stepIndex}: {_currentStep.stepName}");
    }

    private void ShowStepArrows()
    {
        if (_currentStep == null || _currentStep.frames.Count == 0)
            return;
        // 获取当前步骤涉及的所有箭头索引
        List<int> stepArrowIndices = _currentStep.arrowIndices;
        // 如果不保持之前步骤的箭头可见，则先隐藏所有箭头
        for (int i= 0; i < arrows.Count; i++)
        {
            SetArrowVisibility(i, false);
        }

        Debug.Log($"{LOG_TAG} arrowIndices设置为可见： {string.Join(",", stepArrowIndices)}");
        // 显示当前步骤的箭头
        foreach (int index in stepArrowIndices)
        {
            if (index == 0) continue; 
            SetArrowVisibility(index - 1, true);
        }
    }

    // 新增：应用步骤结束时的箭头位姿
    private void ApplyFinalArrowPoses(StepData stepData)
    {
        if (useRelativePose && targetObjects.Count > 0 && targetObjects[0] != null)
        {
            Pose mainObjectPose = new Pose(targetObjects[0].position, targetObjects[0].rotation);
            for (int i = 0; i < Mathf.Min(stepData.finalArrowPoses.Count, arrows.Count); i++)
            {
                var arrow = arrows[i];
                var poseData = stepData.finalArrowPoses[i];
                if (arrow != null && poseData != null)
                {
                    if (arrow.name == "arrow")
                        arrowMovement.ChangePosition(poseData.ApplyRelativeToTransform(arrow, mainObjectPose));
                    else
                        poseData.ApplyRelativeToTransform(arrow, mainObjectPose);


                }
            }
        }
        else
        {
            for (int i = 0; i < Mathf.Min(stepData.finalArrowPoses.Count, arrows.Count); i++)
            {
                var arrow = arrows[i];
                var poseData = stepData.finalArrowPoses[i];
                if (arrow != null && poseData != null)
                {
                    poseData.ApplyToTransform(arrow);
                }
            }
        }
    }

    private void ShowStepObjects(bool vis)
    {
        if (_currentStep == null || _currentStep.frames.Count == 0)
            return;

        // 获取当前步骤涉及的所有物体索引
        HashSet<int> stepObjectIndices = GetStepObjectIndices();

        // 如果不保持之前步骤的物体可见，则先隐藏所有非主物体
        for (int i = 1; i < targetObjects.Count; i++)
        {
            
            SetObjectVisibility(i, false);

        }

        SetObjectVisibility(0, true);

        // 显示当前步骤的物体
        foreach (int index in stepObjectIndices)
        {
            Debug.Log($"{LOG_TAG} 显示步骤物体索引: {index}");

            if (index == 0) continue; // 主物体始终显示

            SetObjectVisibility(index, vis);
        }

    }

   
    private HashSet<int> GetStepObjectIndices()
    {

        HashSet<int> indices = new HashSet<int>();

        if (playbackMode != PlaybackMode.HandsOnly)
        {
            // 始终包含主物体
            indices.Add(0);

            for(int i = 0; i <= _currentStepIndex; i++)
            {
                indices.Add(_loadedCollection.steps[i].objIndex);
            }

            Debug.Log($"{LOG_TAG} 当前步骤 {_currentStepIndex} 涉及物体索引:");
        
            foreach(int i in indices)
            {
                Debug.Log($"{LOG_TAG} 步骤物体索引: {i}");
            }
        }

        return indices;

    }

    private void StartPlayback()
    {
        if (_currentFrames.Count == 0)
        {
            UpdateStatus("步骤无数据");
            return;
        }

        SaveOriginalHandStates();
        CurrentState = PlayState.Playing;
        _frameTimer = 0;
        UpdateStatus($"播放中: {_currentStep.stepName}");
        Debug.Log($"{LOG_TAG} 开始播放步骤 {_currentStep.stepIndex}");
    }

    private void PlayNextFrame()
    {
        if (_currentFrameIndex >= _currentFrames.Count)
        {
            if (loopStep)
            {
                // 循环当前步骤
                _currentFrameIndex = 0;
            }
            else
            {
                // 步骤播放完成
                CurrentState = PlayState.Idle;
                UpdateStatus($"步骤完成: {_currentStep.stepName}");
                SetHandVisibility(false);

                // 如果不是最后一步，自动播放下一步
                if (_currentStepIndex + 1 < _loadedCollection.totalSteps)
                {
                    // 可以添加延迟自动播放下一步
                    // Invoke(nameof(PlayNextStep), 1f);
                }
                return;
            }
        }

        var currentFrame = _currentFrames[_currentFrameIndex];
        ApplyFrameData(currentFrame);
        _currentFrameIndex++;




        if (arrowMovement != null && !arrowMovement._isMoving)
        {
            arrowMovement._isMoving = true;
        }

        if (arrowRotation != null && !arrowRotation._isRotating)
        {
            arrowRotation._isRotating = true;
        }
    }

    private void ApplyFrameData(RecordFrame frame)
    {
        // 应用物体位姿
        if (playbackMode != PlaybackMode.HandsOnly)
        {
            ApplyObjectPoses(frame);

        }

        // 应用手部位姿
        if (playbackMode != PlaybackMode.ObjectsOnly)
        {
            ApplyHandPoses(frame);
        }

    }

    private void ApplyObjectPoses(RecordFrame frame)
    {
        if (useRelativePose && targetObjects.Count > 0 && targetObjects[0] != null)
        {
            Pose mainObjectPose = new Pose(targetObjects[0].position, targetObjects[0].rotation);

            for (int i = 0; i < Mathf.Min(frame.relativeObjectPoses.Count, targetObjects.Count - 1); i++)
            {
                var target = targetObjects[i + 1];
                if (target != null)
                {
                    frame.relativeObjectPoses[i].ApplyRelativeToTransform(target, mainObjectPose);
                }
            }
        }
        else
        {
            for (int i = 0; i < Mathf.Min(frame.relativeObjectPoses.Count, targetObjects.Count); i++)
            {
                var target = targetObjects[i];
                if (target != null)
                {
                    frame.relativeObjectPoses[i].ApplyToTransform(target);
                }
            }
        }
    }

    private void ApplyHandPoses(RecordFrame frame)
    {
        Pose mainObjectPose = useRelativePose && targetObjects.Count > 0 && targetObjects[0] != null
            ? new Pose(targetObjects[0].position, targetObjects[0].rotation)
            : Pose.identity;

        if (leftHandVisual != null && frame.leftHandValid)
        {
            ApplyHandPose(leftHandVisual, frame.leftHandRelativeJoints, mainObjectPose);
        }

        if (rightHandVisual != null && frame.rightHandValid)
        {
            ApplyHandPose(rightHandVisual, frame.rightHandRelativeJoints, mainObjectPose);
        }
    }

    private void ApplyHandPose(HandVisual handVisual, List<SerializablePose> relativeJoints, Pose mainObjectPose)
    {
        handVisual.ForceOffVisibility = false;

        if (handVisual.Root != null && relativeJoints.Count > 0)
        {
            Pose rootPose = useRelativePose
                ? relativeJoints[0].ToWorldPose(mainObjectPose)
                : relativeJoints[0].ToPose();

            handVisual.Root.SetPositionAndRotation(rootPose.position, rootPose.rotation);
        }

        for (int i = 0; i < Mathf.Min(relativeJoints.Count, handVisual.Joints.Count); i++)
        {
            var joint = handVisual.Joints[i];
            if (joint != null)
            {
                Pose jointPose = useRelativePose
                    ? relativeJoints[i].ToWorldPose(mainObjectPose)
                    : relativeJoints[i].ToPose();

                joint.SetPositionAndRotation(jointPose.position, jointPose.rotation);
            }
        }
    }

    // 更新物体淡入效果
    private void UpdateObjectFades()
    {
        foreach (var index in new List<int>(_objectFadeTimers.Keys))
        {
            if (_objectFadeTimers[index] > 0 && index < targetObjects.Count)
            {
                _objectFadeTimers[index] -= Time.deltaTime * playSpeed;
                float alpha = 1 - (_objectFadeTimers[index] / fadeInTime);

                SetObjectAlpha(index, alpha);

                if (_objectFadeTimers[index] <= 0)
                {
                    _objectFadeTimers[index] = 0;
                    SetObjectAlpha(index, 1); // 确保完全不透明
                }
            }
        }
    }

    private void SetArrowVisibility(int index, bool visible, bool immediate = false)
    {
        if (index < 0 || index >= arrows.Count) return;

        var arrow = arrows[index];
        if (arrow == null) return;

        Renderer renderer = GetRenderer(arrow);
        if (renderer != null)
        {
            renderer.enabled = visible;

            Debug.Log($"{LOG_TAG} 物体 '{arrow.name}' 可见性设置为 {visible}");

        }

        // 处理子物体
        foreach (Transform child in arrow)
        {
            Renderer childRenderer = child.GetComponent<Renderer>();
            if (childRenderer != null)
            {
                childRenderer.enabled = visible;

                
            }
        }
    }

    // 设置物体可见性
    private void SetObjectVisibility(int index, bool visible, bool immediate = false)
    {
        if (index < 0 || index >= targetObjects.Count) return;

        var obj = targetObjects[index];
        if (obj == null) return;

        Renderer renderer = GetRenderer(obj);
        if (renderer != null)
        {
            renderer.enabled = visible;

            Debug.Log($"{LOG_TAG} 物体 '{obj.name}' 可见性设置为 {visible}");

            // 如果是立即显示且有淡入效果，重置透明度
            if (visible && immediate && fadeInTime > 0)
            {
                SetObjectAlpha(index, 1);
            }
        }

        // 处理子物体
        foreach (Transform child in obj)
        {
            Renderer childRenderer = child.GetComponent<Renderer>();
            if (childRenderer != null)
            {
                childRenderer.enabled = visible;

                if (visible && immediate && fadeInTime > 0)
                {
                    SetObjectAlpha(index, 1, child);
                }
            }
        }
    }

    // 设置物体透明度
    private void SetObjectAlpha(int index, float alpha, Transform specificTransform = null)
    {
        if (index < 0 || index >= targetObjects.Count) return;

        Transform target = specificTransform ?? targetObjects[index];
        if (target == null) return;

        Renderer renderer = target.GetComponent<Renderer>();
        if (renderer != null && renderer.material.HasProperty("_Alpha"))
        {
            Color color = renderer.material.color;
            color.a = alpha;
            renderer.material.color = color;
        }

        // 处理子物体
        if (specificTransform == null)
        {
            foreach (Transform child in target)
            {
                SetObjectAlpha(index, alpha, child);
            }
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

    // 恢复物体原始可见性
    private void RestoreOriginalObjectVisibility()
    {
        for (int i = 0; i < targetObjects.Count; i++)
        {
            if (i < _originalObjectVisibility.Count && targetObjects[i] != null)
            {
                SetObjectVisibility(i, _originalObjectVisibility[i], true);
                SetObjectAlpha(i, 1); // 确保完全不透明
            }
        }
        _visibleObjectIndices.Clear();

    }

    private void SaveOriginalHandStates()
    {
        if (leftHandVisual != null)
        {
            _originalLeftHandVisibility = !leftHandVisual.ForceOffVisibility;
            leftHandVisual.ForceOffVisibility = false;
        }
        if (rightHandVisual != null)
        {
            _originalRightHandVisibility = !rightHandVisual.ForceOffVisibility;
            rightHandVisual.ForceOffVisibility = false;
        }
    }

    private void RestoreOriginalHandStates()
    {
        if (leftHandVisual != null)
        {
            leftHandVisual.ForceOffVisibility = !_originalLeftHandVisibility;
        }
        if (rightHandVisual != null)
        {
            rightHandVisual.ForceOffVisibility = !_originalRightHandVisibility;
        }
    }

    private void UpdateStatus(string text)
    {
        if (statusText != null)
        {
            statusText.text = text;
        }
    }

    public void ChooseHandsAndObjects()
    {
        playbackMode = PlaybackMode.Both;
        // 同时显示手部和物体 - 启用手部可见性
        SetHandVisibility(true);
        ShowStepObjects(true);
        UpdateStatus("回放模式: 手部和物体");
    }

    public void ChooseOnlyHands()
    {
        playbackMode = PlaybackMode.HandsOnly;
        // 仅显示手部 - 启用手部可见性
        SetHandVisibility(true);
        ShowStepObjects(false);
        UpdateStatus("回放模式: 仅手部");
    }

    public void ChooseOnlyObjects()
    {
        playbackMode = PlaybackMode.ObjectsOnly;
        // 仅显示物体 - 禁用手部可见性
        SetHandVisibility(false);
        ShowStepObjects(true);
        UpdateStatus("回放模式: 仅物体");
    }

    /// <summary>
    /// 设置手部可视化组件的可见性
    /// </summary>
    /// <param name="visible">是否可见</param>
    private void SetHandVisibility(bool visible)
    {
        // 方法1: 控制渲染组件
        SetRendererVisibility(leftHandVisual, visible);
        SetRendererVisibility(rightHandVisual, visible);
    }

    /// <summary>
    /// 控制渲染组件的可见性
    /// </summary>
    private void SetRendererVisibility(HandVisual handVisual, bool visible)
    {
        if (handVisual == null) return;

        // 获取所有渲染组件
        Renderer[] renderers = handVisual.GetComponentsInChildren<Renderer>(true);
        foreach (var renderer in renderers)
        {
            renderer.enabled = visible;
        }
    }

    public StepData GetCurrentStepData()
    {
        return _currentStep;
    }

    // 上下文菜单
    [ContextMenu("播放第一步")]
    public void PlayFirstStepContext() => PlayFirstStep();

    [ContextMenu("播放下一步")]
    public void PlayNextStepContext() => PlayNextStep();

    [ContextMenu("播放上一步")]
    public void PlayPreviousStepContext() => PlayPreviousStep();

    [ContextMenu("播放/继续当前步骤")]
    public void PlayCurrentStepContext() => PlayCurrentStep();

    [ContextMenu("暂停播放")]
    public void PausePlaybackContext() => PausePlayback();

    [ContextMenu("停止播放")]
    public void StopPlaybackContext() => StopPlayback();

    [ContextMenu("列出所有步骤集文件")]
    public void ListStepFiles()
    {
        string folderPath = Path.Combine(Application.persistentDataPath, dataPath);
        if (!Directory.Exists(folderPath))
        {
            UpdateStatus("数据目录不存在");
            return;
        }

        string[] files = Directory.GetFiles(folderPath, "*.json");
        UpdateStatus($"找到 {files.Length} 个文件");
        Debug.Log($"{LOG_TAG} 找到 {files.Length} 个步骤集文件:");
        foreach (var file in files)
        {
            Debug.Log($" - {Path.GetFileNameWithoutExtension(file)}");
        }
    }
}

public enum PlaybackMode
{
    HandsOnly,   // 只回放手部
    ObjectsOnly, // 只回放物体
    Both         // 同时回放
}
