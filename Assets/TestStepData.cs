using Oculus.Interaction;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.UI;
using static System.Net.Mime.MediaTypeNames;
using Debug = UnityEngine.Debug;
using Text = UnityEngine.UI.Text;

// 测试用步骤数据播放脚本
public class StepDataTestPlayer : MonoBehaviour
{
    [Header("测试配置")]
    [Tooltip("用于测试的步骤数据（可在Inspector手动赋值）")]
    public StepData testStepData;

    [Header("目标物体")]
    public List<Transform> targetObjects;
    public List<Transform> arrows;

    [Header("可视化组件")]
    public HandVisual leftHandVisual;
    public HandVisual rightHandVisual;
    public ArrowAxisMovement arrowMovement;
    public ArrowRotation arrowRotation;

    [Header("UI控制")]
    public Button playButton;
    public Button pauseButton;
    public Button stopButton;
    public Button loadTestDataButton;
    public Text statusText;
    public Slider speedSlider;

    [Header("播放设置")]
    [Range(0.5f, 2f)] public float playSpeed = 1f;
    public bool loopPlayback = false;
    public bool useRelativePose = true;

    // 播放状态
    private enum PlayState { Idle, Playing, Paused }
    private PlayState currentState = PlayState.Idle;

    // 播放数据
    private StepData currentStepData;
    private List<RecordFrame> currentFrames = new List<RecordFrame>();
    private int currentFrameIndex = 0;
    private float frameTimer = 0;

    // 原始状态备份
    private Dictionary<Transform, Pose> originalObjectPoses = new Dictionary<Transform, Pose>();
    private Dictionary<Transform, Pose> originalArrowPoses = new Dictionary<Transform, Pose>();
    private bool originalLeftHandVisible;
    private bool originalRightHandVisible;

    private void Awake()
    {
        // 注册按钮事件
        playButton?.onClick.AddListener(Play);
        pauseButton?.onClick.AddListener(Pause);
        stopButton?.onClick.AddListener(Stop);
        loadTestDataButton?.onClick.AddListener(LoadTestData);

        // 速度控制
        if (speedSlider != null)
        {
            speedSlider.value = playSpeed;
            speedSlider.onValueChanged.AddListener(val => playSpeed = val);
        }


    }

    private void Update()
    {
        if (currentState != PlayState.Playing || currentFrames.Count == 0)
            return;

        // 帧计时
        frameTimer += Time.deltaTime * playSpeed;
        if (frameTimer >= currentStepData.frameInterval)
        {
            frameTimer -= currentStepData.frameInterval;
            PlayNextFrame();
        }
    }

    /// <summary>
    /// 加载测试数据
    /// </summary>
    public void LoadTestData()
    {
        if (testStepData == null)
        {
            UpdateStatus("错误：测试数据为空");
            return;
        }

        // 验证数据有效性
        if (!ValidateStepData(testStepData))
        {
            UpdateStatus("错误：数据验证失败");
            return;
        }

        // 恢复初始状态
        //RestoreOriginalStates();

        // 加载数据
        currentStepData = testStepData;
        currentFrames = new List<RecordFrame>(testStepData.frames);
        currentFrameIndex = 0;
        frameTimer = 0;

        // 应用初始箭头姿态
        ApplyFinalArrowPoses();

        // 显示相关物体和箭头
        ShowStepObjects();
        ShowStepArrows();

        UpdateStatus($"已加载测试数据：{testStepData.stepName}（{currentFrames.Count}帧）");
    }

    /// <summary>
    /// 开始播放
    /// </summary>
    public void Play()
    {
        //if (currentStepData == null || currentFrames.Count == 0)
        //{
        //    UpdateStatus("请先加载有效的测试数据");
        //    LoadTestData();
        //    //return;
        //}
        BackupOriginalStates();
        
        LoadTestData();
        // 备份初始状态
        

        currentState = PlayState.Playing;
        UpdateStatus($"正在播放：{currentStepData.stepName}");
        SetHandVisibility(true);
    }

    /// <summary>
    /// 暂停播放
    /// </summary>
    public void Pause()
    {
        if (currentState == PlayState.Playing)
        {
            currentState = PlayState.Paused;
            UpdateStatus("已暂停");
        }
    }

    /// <summary>
    /// 停止播放
    /// </summary>
    public void Stop()
    {
        currentState = PlayState.Idle;
        currentFrameIndex = 0;
        frameTimer = 0;
        RestoreOriginalStates();
        UpdateStatus("已停止");
    }

    /// <summary>
    /// 播放下一帧
    /// </summary>
    private void PlayNextFrame()
    {
        if (currentFrameIndex >= currentFrames.Count)
        {
            if (loopPlayback)
            {
                currentFrameIndex = 0; // 循环播放
            }
            else
            {
                currentState = PlayState.Idle;
                UpdateStatus("播放完成");
                currentFrameIndex = 0;
                RestoreOriginalStates();
                SetHandVisibility(false);
                return;
            }
        }

        // 应用当前帧数据
        var frame = currentFrames[currentFrameIndex];
        ApplyFrameData(frame);
        currentFrameIndex++;
    }

    /// <summary>
    /// 应用帧数据
    /// </summary>
    private void ApplyFrameData(RecordFrame frame)
    {
        // 应用物体姿态
        ApplyObjectPoses(frame);

        // 应用手部位姿
        ApplyHandPoses(frame);
    }

    /// <summary>
    /// 应用物体姿态
    /// </summary>
    private void ApplyObjectPoses(RecordFrame frame)
    {
        if (useRelativePose && targetObjects.Count > 0 && targetObjects[0] != null)
        {
            // 相对主物体的姿态
            Pose mainPose = new Pose(targetObjects[0].position, targetObjects[0].rotation);

            for (int i = 0; i < Mathf.Min(frame.relativeObjectPoses.Count, targetObjects.Count - 1); i++)
            {
                var target = targetObjects[i + 1];
                if (target != null)
                {
                    frame.relativeObjectPoses[i].ApplyRelativeToTransform(target, mainPose);
                }
            }
        }
        else
        {
            // 绝对姿态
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

    /// <summary>
    /// 应用手部位姿
    /// </summary>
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

    /// <summary>
    /// 显示步骤相关物体
    /// </summary>
    private void ShowStepObjects()
    {
        if (currentStepData == null) return;

        // 先隐藏所有物体
        foreach (var obj in targetObjects)
        {
            if (obj != null)
            {
                SetRendererVisibility(obj, false);
            }
        }

        // 显示主物体
        if (targetObjects.Count > 0 && targetObjects[0] != null)
        {
            SetRendererVisibility(targetObjects[0], true);
        }

        // 显示当前步骤涉及的物体
        if (currentStepData.objIndex >= 0 && currentStepData.objIndex < targetObjects.Count)
        {
            var targetObj = targetObjects[currentStepData.objIndex];
            if (targetObj != null)
            {
                SetRendererVisibility(targetObj, true);
            }
        }
    }

    /// <summary>
    /// 显示步骤相关箭头
    /// </summary>
    private void ShowStepArrows()
    {
        if (currentStepData == null) return;

        // 先隐藏所有箭头
        foreach (var arrow in arrows)
        {
            if (arrow != null)
            {
                SetRendererVisibility(arrow, false);
            }
        }

        // 显示当前步骤涉及的箭头
        foreach (int index in currentStepData.arrowIndices)
        {
            if (index >= 0 && index < arrows.Count)
            {
                var arrow = arrows[index];
                if (arrow != null)
                {
                    SetRendererVisibility(arrow, true);
                }
            }
        }
    }

    /// <summary>
    /// 应用步骤结束时的箭头姿态
    /// </summary>
    private void ApplyFinalArrowPoses()
    {
        if (currentStepData == null) return;

        if (useRelativePose && targetObjects.Count > 0 && targetObjects[0] != null)
        {
            Pose mainPose = new Pose(targetObjects[0].position, targetObjects[0].rotation);

            for (int i = 0; i < Mathf.Min(currentStepData.finalArrowPoses.Count, arrows.Count); i++)
            {
                var arrow = arrows[i];
                var poseData = currentStepData.finalArrowPoses[i];

                if (arrow != null && poseData != null)
                {
                    if (arrow.name == "arrow" && arrowMovement != null)
                    {
                        arrowMovement.ChangePosition(poseData.ApplyRelativeToTransform(arrow, mainPose));
                    }
                    else
                    {
                        poseData.ApplyRelativeToTransform(arrow, mainPose);
                    }
                }
            }
        }
        else
        {
            for (int i = 0; i < Mathf.Min(currentStepData.finalArrowPoses.Count, arrows.Count); i++)
            {
                var arrow = arrows[i];
                var poseData = currentStepData.finalArrowPoses[i];

                if (arrow != null && poseData != null)
                {
                    poseData.ApplyToTransform(arrow);
                }
            }
        }
    }

    /// <summary>
    /// 验证步骤数据有效性
    /// </summary>
    private bool ValidateStepData(StepData data)
    {
        // 验证基础数据
        if (data.frames == null || data.frames.Count == 0)
        {
            Debug.LogError("步骤数据中没有帧信息");
            return false;
        }

        // 验证物体匹配
        if (data.objectNames.Count != targetObjects.Count)
        {
            Debug.LogError($"物体数量不匹配：数据({data.objectNames.Count}) vs 场景({targetObjects.Count})");
            return false;
        }

        // 验证箭头匹配
        if (data.arrowNames.Count != arrows.Count)
        {
            Debug.LogError($"箭头数量不匹配：数据({data.arrowNames.Count}) vs 场景({arrows.Count})");
            return false;
        }

        return true;
    }

    /// <summary>
    /// 备份原始状态
    /// </summary>
    private void BackupOriginalStates()
    {
        // 备份物体姿态
        originalObjectPoses.Clear();
        foreach (var obj in targetObjects)
        {
            if (obj != null)
            {
                originalObjectPoses[obj] = new Pose(obj.position, obj.rotation);
            }
        }

        // 备份箭头姿态
        originalArrowPoses.Clear();
        foreach (var arrow in arrows)
        {
            if (arrow != null)
            {
                originalArrowPoses[arrow] = new Pose(arrow.position, arrow.rotation);
            }
        }

        // 备份手部可见性
        if (leftHandVisual != null)
        {
            originalLeftHandVisible = !leftHandVisual.ForceOffVisibility;
        }
        if (rightHandVisual != null)
        {
            originalRightHandVisible = !rightHandVisual.ForceOffVisibility;
        }
    }

    /// <summary>
    /// 恢复原始状态
    /// </summary>
    private void RestoreOriginalStates()
    {
        // 恢复物体姿态
        foreach (var kvp in originalObjectPoses)
        {
            kvp.Key.SetPositionAndRotation(kvp.Value.position, kvp.Value.rotation);
            SetRendererVisibility(kvp.Key, true);
        }

        // 恢复箭头姿态
        foreach (var kvp in originalArrowPoses)
        {
            kvp.Key.SetPositionAndRotation(kvp.Value.position, kvp.Value.rotation);
            SetRendererVisibility(kvp.Key, true);
        }

        // 恢复手部状态
        SetHandVisibility(false);
        if (leftHandVisual != null)
        {
            leftHandVisual.ForceOffVisibility = !originalLeftHandVisible;
        }
        if (rightHandVisual != null)
        {
            rightHandVisual.ForceOffVisibility = !originalRightHandVisible;
        }
    }

    /// <summary>
    /// 设置渲染器可见性
    /// </summary>
    private void SetRendererVisibility(Transform target, bool visible)
    {
        var renderers = target.GetComponentsInChildren<Renderer>();
        foreach (var renderer in renderers)
        {
            renderer.enabled = visible;
        }
    }

    /// <summary>
    /// 设置手部可见性
    /// </summary>
    private void SetHandVisibility(bool visible)
    {
        if (leftHandVisual != null)
        {
            SetRendererVisibility(leftHandVisual, visible);
        }
        if (rightHandVisual != null)
        {
            SetRendererVisibility(rightHandVisual, visible);
        }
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

    /// <summary>
    /// 更新状态文本
    /// </summary>
    private void UpdateStatus(string text)
    {
        if (statusText != null)
        {
            statusText.text = text;
        }
        Debug.Log($"[TestPlayer] {text}");
    }

    // 编辑器测试按钮
    [ContextMenu("快速测试播放")]
    private void QuickTestPlay()
    {
        LoadTestData();
        Play();
    }
}
