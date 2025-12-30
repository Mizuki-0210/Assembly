using Oculus.Interaction;
using Oculus.Interaction.Input;
using UnityEngine;
using System.Collections.Generic;
using TMPro;
using Debug = UnityEngine.Debug;
/// <summary>
/// 动态手势交互系统
/// 功能：支持对指定物体进行移动、旋转和缩放操作
/// - 单手捏合：移动并跟随手部旋转
/// - 双手捏合：缩放物体
/// </summary>
public class DynamicGestureScaler : MonoBehaviour
{
    [Header("可操作物体设置")]
    [Tooltip("仅允许操作此列表中的物体")]
    public List<Transform> interactableObjects = new List<Transform>();

    [Header("交互配置")]
    [Tooltip("检测捏合手势的阈值（越小越敏感）")]
    [Range(0.01f, 0.1f)] public float pinchThreshold = 0.03f;
    [Tooltip("物体选择距离阈值（米）")]
    [Range(0.05f, 0.3f)] public float objectSelectDistance = 0.15f;
    [Tooltip("缩放灵敏度")]
    [Range(0.5f, 3f)] public float scaleSensitivity = 1.5f;
    [Tooltip("移动灵敏度")]
    [Range(0.5f, 2f)] public float moveSensitivity = 1f;
    [Tooltip("旋转灵敏度")]
    [Range(0.5f, 2f)] public float rotationSensitivity = 1f;
    [Tooltip("最小缩放比例")]
    [Range(0.1f, 1f)] public float minScale = 0.3f;
    [Tooltip("最大缩放比例")]
    [Range(1f, 10f)] public float maxScale = 5f;

    [Header("手部配置")]
    [Tooltip("左手数据源")]
    public OVRHand26JointsExtractor leftHand;
    [Tooltip("右手数据源")]
    public OVRHand26JointsExtractor rightHand;
    [Tooltip("用于交互的关节（默认食指指尖）")]
    public int interactionJointIndex = 9;

    [Header("反馈设置")]
    [Tooltip("操作反馈UI")]
    public TextMeshProUGUI feedbackText;
    [Tooltip("选中物体高亮颜色")]
    public Color highlightColor = new Color(0.2f, 0.8f, 1f, 0.5f);
    [Tooltip("振动反馈强度")]
    [Range(0, 1)] public float hapticStrength = 0.3f;

    // 状态管理
    private enum InteractionState
    {
        Idle,           // 空闲
        Detecting,      // 检测手势
        Manipulating,   // 移动+旋转
        Scaling         // 缩放中
    }

    private InteractionState _currentState = InteractionState.Idle;

    // 数据缓存
    private Transform _currentTarget;       // 当前选中的目标
    private float _initialPinchDistance;    // 初始捏合距离
    private Vector3 _initialWorldScale;     // 初始世界缩放
    private Vector3 _initialObjectPosition; // 初始物体位置
    private Quaternion _initialObjectRotation; // 初始物体旋转
    private Pose _initialHandPose;          // 初始手部姿态
    private Quaternion _initialHandRotation; // 初始手部旋转
    private float _gestureStableTimer;      // 手势稳定计时器
    private Vector3 _initialHandUp;         // 初始手部上方向
    private Vector3 _initialHandForward;    // 初始手部前方向
    private Dictionary<Transform, Material> _materialCache = new Dictionary<Transform, Material>();

    // 常量定义
    private const float GESTURE_STABLE_TIME = 0.2f;

    // 1. 新增必要变量（在类的私有变量区域）
    private Vector3 _grabOffset; // 捏合点到物体中心点的偏移（世界空间）
    private Vector3 _initialPinchWorldPos; // 初始捏合点的世界位置


    private void Update()
    {
        // 检查手部数据有效性
        if (!IsHandDataValid())
        {
            ResetState();
            return;
        }

        // 获取双手捏合状态
        bool leftPinched = IsFingerPinched(leftHand);
        bool rightPinched = IsFingerPinched(rightHand);

        // 状态机处理
        switch (_currentState)
        {
            case InteractionState.Idle:
                // 检测手势类型
                if (leftPinched && rightPinched)
                {
                    _currentState = InteractionState.Detecting;
                    _gestureStableTimer = 0;
                    UpdateFeedback("check scale gesture...");
                }
                else if (leftPinched || rightPinched)
                {
                    _currentState = InteractionState.Detecting;
                    _gestureStableTimer = 0;
                    UpdateFeedback("check move gesture...");
                }
                break;

            case InteractionState.Detecting:
                _gestureStableTimer += Time.deltaTime;
                bool stillLeftPinched = IsFingerPinched(leftHand);
                bool stillRightPinched = IsFingerPinched(rightHand);

                // 手势稳定后判断类型
                if (_gestureStableTimer >= GESTURE_STABLE_TIME)
                {
                    // 只查找可操作列表中的物体
                    Transform newTarget = FindInteractableTargetObject();
                    if (newTarget != null)
                    {
                        SelectTarget(newTarget);
                        TriggerHapticFeedback();

                        // 双手捏合进入缩放模式
                        if (stillLeftPinched && stillRightPinched)
                        {
                            _currentState = InteractionState.Scaling;
                            _initialPinchDistance = GetHandDistance();
                            _initialWorldScale = newTarget.lossyScale;
                            UpdateFeedback($"scale: {_currentTarget.name}");
                        }
                        // 单手捏合进入移动+旋转模式
                        else if (stillLeftPinched || stillRightPinched)
                        {
                            _currentState = InteractionState.Manipulating;
                            OVRHand26JointsExtractor activeHand = stillLeftPinched ? leftHand : rightHand;

                            // 关键修改：获取手腕关节的初始姿态（通常关节索引0是手腕）
                            int wristJointIndex = 0; // 手腕关节索引，根据设备可能需要调整
                            activeHand.GetJointPose(wristJointIndex, out Pose initialWristPose);
                            activeHand.GetJointPose(interactionJointIndex, out _initialHandPose);

                            // 记录手腕初始旋转而非手部控制器旋转
                            _initialHandRotation = initialWristPose.rotation;

                            // 记录物体初始状态
                            _initialObjectPosition = newTarget.position;
                            _initialObjectRotation = newTarget.rotation;

                            UpdateFeedback($"move: {_currentTarget.name}");
                        }
                    }
                    else
                    {
                        _currentState = InteractionState.Idle;
                        UpdateFeedback("no object");
                    }
                }
                // 手势未保持稳定则重置
                else if (!stillLeftPinched && !stillRightPinched)
                {
                    _currentState = InteractionState.Idle;
                    UpdateFeedback("gesture end");
                }
                break;

            case InteractionState.Manipulating:
                // 检查是否仍保持单手捏合
                bool isLeftPinched = IsFingerPinched(leftHand);
                bool isRightPinched = IsFingerPinched(rightHand);

                if (isLeftPinched || isRightPinched)
                {
                    OVRHand26JointsExtractor activeHand = isLeftPinched ? leftHand : rightHand;
                    activeHand.GetJointPose(interactionJointIndex, out Pose currentHandPose);

                    // 关键修改：获取当前手腕关节旋转
                    int wristJointIndex = 0; // 与上面保持一致
                    activeHand.GetJointPose(wristJointIndex, out Pose currentWristPose);

                    // 计算位置偏移
                    //Vector3 handPositionDelta = currentHandPose.position - _initialHandPose.position;
                    //Vector3 newPosition = _initialObjectPosition + handPositionDelta * moveSensitivity;

                    // 计算手部位置变化
                    Vector3 handDelta = currentHandPose.position - _initialHandPose.position;
                    Vector3 targetPos = _initialObjectPosition + handDelta * moveSensitivity;

                    // 核心修正：计算旋转偏移
                    Quaternion rotationDelta = currentWristPose.rotation * Quaternion.Inverse(_initialHandRotation);

                    // 关键步骤：
                    // a. 计算物体旋转后的新中心位置（以捏合点为支点）
                    Vector3 rotatedGrabOffset = rotationDelta * _grabOffset;
                    Vector3 newObjectCenter = currentHandPose.position - rotatedGrabOffset;

                    // b. 应用旋转和位置
                    _currentTarget.rotation = rotationDelta * _initialObjectRotation;
                    _currentTarget.position = Vector3.Lerp(
                        _currentTarget.position,
                        newObjectCenter,
                        Time.deltaTime * 30f // 平滑过渡
                    );


                    //// 旋转计算：基于手腕旋转变化
                    //// 1. 计算手腕从初始到当前的旋转变化
                    //Quaternion rotationDelta = currentWristPose.rotation * Quaternion.Inverse(_initialHandRotation);

                    //// 2. 应用旋转变化到物体
                    //Quaternion targetRotation = rotationDelta * _initialObjectRotation;

                    //// 3. 应用旋转和位置
                    //_currentTarget.rotation = targetRotation;

                    //// 应用位置
                    //_currentTarget.position = newPosition;

                    UpdateFeedback($"moving: {_currentTarget.name}");
                }
                else
                {
                    FinalizeInteraction();
                    UpdateFeedback("move end");
                }
                break;

            case InteractionState.Scaling:
                // 检查是否仍保持双手捏合
                if (IsFingerPinched(leftHand) && IsFingerPinched(rightHand))
                {
                    // 计算缩放比例并应用
                    float currentDistance = GetHandDistance();
                    float scaleRatio = (currentDistance / _initialPinchDistance) * scaleSensitivity;

                    scaleRatio = Mathf.Clamp(scaleRatio, minScale, maxScale);

                    Vector3 newWorldScale = _initialWorldScale * scaleRatio;
                    //newWorldScale.x = Mathf.Clamp(newWorldScale.x, minScale, maxScale);
                    //newWorldScale.y = Mathf.Clamp(newWorldScale.y, minScale, maxScale);
                    //newWorldScale.z = Mathf.Clamp(newWorldScale.z, minScale, maxScale);

                    ApplyWorldScale(_currentTarget, newWorldScale);
                    UpdateFeedback($"scaling: {_currentTarget.name} ({newWorldScale.x:F2}x)  initDis: {_initialWorldScale} currentDis: {currentDistance} ratio: {scaleRatio}");
                }
                else
                {
                    FinalizeInteraction();
                    UpdateFeedback("scale end");
                }
                break;
        }
    }

    /// <summary>
    /// 检查手指是否处于捏合状态
    /// </summary>
    private bool IsFingerPinched(OVRHand26JointsExtractor hand)
    {
        if (hand.GetJointPose(4, out Pose thumbPose) && hand.GetJointPose(9, out Pose indexPose))
        {
            return Vector3.Distance(thumbPose.position, indexPose.position) < pinchThreshold;
        }
        return false;
    }

    /// <summary>
    /// 查找可操作列表中的物体
    /// </summary>
    private Transform FindInteractableTargetObject()
    {
        // 先检查可操作列表是否为空
        if (interactableObjects.Count == 0)
        {
            UpdateFeedback("可操作物体列表为空");
            return null;
        }

        Vector3 interactionPoint = GetInteractionPoint();

        float minDistance = float.MaxValue;
        Transform closestObject = null;

        // 只检查可操作列表中的物体
        foreach (var target in interactableObjects)
        {
            // 跳过已销毁或无效的物体
            if (target == null) continue;

            Collider collider = target.GetComponent<Collider>();
            // 确保物体有碰撞体
            if (collider == null) continue;

            // 忽略手部自身碰撞体
            if (collider.GetComponent<OVRHand>() != null)
                continue;

            // 计算距离
            float distance = Vector3.Distance(interactionPoint, collider.ClosestPoint(interactionPoint));
            if (distance < objectSelectDistance && distance < minDistance)
            {
                minDistance = distance;
                closestObject = target;
            }
        }

        return closestObject;
    }

    /// <summary>
    /// 获取交互点（双手取中点，单手取对应手的点）
    /// </summary>
    private Vector3 GetInteractionPoint()
    {
        bool leftPinched = IsFingerPinched(leftHand);
        bool rightPinched = IsFingerPinched(rightHand);

        leftHand.GetJointPose(interactionJointIndex, out Pose leftPose);
        rightHand.GetJointPose(interactionJointIndex, out Pose rightPose);

        if (leftPinched && rightPinched)
            return (leftPose.position + rightPose.position) / 2f;
        else if (leftPinched)
            return leftPose.position;
        else
            return rightPose.position;
    }

    /// <summary>
    /// 选择目标物体
    /// </summary>
    private void SelectTarget(Transform target)
    {
        if (_currentTarget != null)
            DeselectTarget();

        _currentTarget = target;
        CreateHighlightMaterial(target);

        // 新增：记录捏合点与物体中心的偏移
        Vector3 pinchWorldPos = GetInteractionPoint();
        _grabOffset = pinchWorldPos - target.position;
        _initialPinchWorldPos = pinchWorldPos;
    }

    /// <summary>
    /// 取消选择目标物体（只恢复材质）
    /// </summary>
    private void DeselectTarget()
    {
        if (_currentTarget == null) return;

        RestoreOriginalMaterial(_currentTarget);
        _materialCache.Remove(_currentTarget);
        _currentTarget = null;
    }

    /// <summary>
    /// 完成交互（结束操作）
    /// </summary>
    private void FinalizeInteraction()
    {
        DeselectTarget();
        _currentState = InteractionState.Idle;
    }

    /// <summary>
    /// 创建高亮材质
    /// </summary>
    private void CreateHighlightMaterial(Transform target)
    {
        Renderer renderer = target.GetComponent<Renderer>();
        if (renderer == null) return;

        _materialCache[target] = renderer.material;

        Material highlightMat = new Material(Shader.Find("Standard"));
        highlightMat.color = highlightColor;
        highlightMat.SetFloat("_Mode", 3);
        highlightMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        highlightMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        highlightMat.SetInt("_ZWrite", 0);
        highlightMat.DisableKeyword("_ALPHATEST_ON");
        highlightMat.EnableKeyword("_ALPHABLEND_ON");
        highlightMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        highlightMat.renderQueue = 3000;

        renderer.material = highlightMat;
    }

    /// <summary>
    /// 恢复原始材质
    /// </summary>
    private void RestoreOriginalMaterial(Transform target)
    {
        Renderer renderer = target.GetComponent<Renderer>();
        if (renderer != null && _materialCache.TryGetValue(target, out Material originalMat))
        {
            renderer.material = originalMat;
        }
    }

    /// <summary>
    /// 获取双手之间的距离
    /// </summary>
    private float GetHandDistance()
    {
        leftHand.GetJointPose(interactionJointIndex, out Pose leftPose);
        rightHand.GetJointPose(interactionJointIndex, out Pose rightPose);
        return Vector3.Distance(leftPose.position, rightPose.position);
    }

    /// <summary>
    /// 应用世界缩放（处理父对象影响）
    /// </summary>
    private void ApplyWorldScale(Transform target, Vector3 desiredWorldScale)
    {
        if (target.parent == null)
        {
            target.localScale = desiredWorldScale;
        }
        else
        {
            Vector3 parentWorldScale = target.parent.lossyScale;
            target.localScale = new Vector3(
                desiredWorldScale.x / parentWorldScale.x,
                desiredWorldScale.y / parentWorldScale.y,
                desiredWorldScale.z / parentWorldScale.z
            );
        }
        target.hasChanged = true;
    }

    /// <summary>
    /// 检查手部数据是否有效
    /// </summary>
    private bool IsHandDataValid()
    {
        if (leftHand == null)
        {
            UpdateFeedback("Error: Left hand data source not assigned");
            return false;
        }

        if (rightHand == null)
        {
            UpdateFeedback("Error: Right hand data source not assigned");
            return false;
        }

        if (!leftHand.IsDataValid())
        {
            UpdateFeedback("Left hand data invalid - check tracking");
            return false;
        }

        if (!rightHand.IsDataValid())
        {
            UpdateFeedback("Right hand data invalid - check tracking");
            return false;
        }

        if (!leftHand.GetJointPose(interactionJointIndex, out _))
        {
            UpdateFeedback($"Left joint {interactionJointIndex} unavailable");
            return false;
        }

        if (!rightHand.GetJointPose(interactionJointIndex, out _))
        {
            UpdateFeedback($"Right joint {interactionJointIndex} unavailable");
            return false;
        }

        return true;
    }

    /// <summary>
    /// 触发触觉反馈
    /// </summary>
    private void TriggerHapticFeedback()
    {
        int sampleCount = 150;
        byte strength = (byte)(hapticStrength * 255);

        if (IsFingerPinched(leftHand) && OVRInput.IsControllerConnected(OVRInput.Controller.LTouch))
        {
            OVRHapticsClip leftClip = new OVRHapticsClip();
            for (int i = 0; i < sampleCount; i++)
                leftClip.WriteSample(strength);
            OVRHaptics.LeftChannel.Preempt(leftClip);
        }

        if (IsFingerPinched(rightHand) && OVRInput.IsControllerConnected(OVRInput.Controller.RTouch))
        {
            OVRHapticsClip rightClip = new OVRHapticsClip();
            for (int i = 0; i < sampleCount; i++)
                rightClip.WriteSample(strength);
            OVRHaptics.RightChannel.Preempt(rightClip);
        }
    }

    /// <summary>
    /// 更新反馈文本
    /// </summary>
    private void UpdateFeedback(string text)
    {
        if (feedbackText != null)
            feedbackText.text = text;
    }

    /// <summary>
    /// 重置所有状态
    /// </summary>
    private void ResetState()
    {
        if (_currentState == InteractionState.Manipulating || _currentState == InteractionState.Scaling)
            DeselectTarget();

        _currentState = InteractionState.Idle;
    }

    private void OnDestroy()
    {
        // 清理材质缓存
        foreach (var pair in _materialCache)
        {
            if (pair.Key != null && pair.Key.GetComponent<Renderer>() != null)
                pair.Key.GetComponent<Renderer>().material = pair.Value;
        }
    }

    [ContextMenu("清除材质缓存")]
    public void ClearMaterialCache()
    {
        _materialCache.Clear();
    }
}
