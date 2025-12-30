using Oculus.Interaction.Input;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static System.Net.Mime.MediaTypeNames;
using Debug = UnityEngine.Debug;
using Text = UnityEngine.UI.Text;

public class GestureObjectManipulator : MonoBehaviour
{
    // UI状态文本
    [Header("状态显示")]
    public Text statusText;
    public Text leftHandStatusText;
    public Text rightHandStatusText;
    //public Text interactionStatusText;

    // 可交互物体设置
    [Header("可交互物体")]
    public List<Transform> interactableObjects = new List<Transform>();
    [Tooltip("所有组合的列表")]
    public List<CombinedGroup> allGroups = new List<CombinedGroup>();

    private List<CombinedGroup> _lastGroups = new List<CombinedGroup>();

    // 交互配置
    [Header("交互参数")]
    [Range(0.01f, 0.1f)] public float pinchThreshold = 0.03f;
    [Range(0.05f, 0.3f)] public float selectDistance = 0.15f;
    [Range(0.01f, 0.1f)] public float overlapExpand = 0.02f;
    [Range(0.01f, 0.2f)] public float combinationThreshold = 0.05f;
    public int interactionJointIndex = 9; // 捏合关节索引（通常是食指指尖）

    // 手部引用
    [Header("手部设置")]
    public OVRHand26JointsExtractor leftHand;
    public OVRHand26JointsExtractor rightHand;

    [Header("摆放设置")]
    public TransformArranger transformArranger;

    [Header("录制播放设置")]
    // 在Inspector中拖放StepRecorder组件
    public StepRecorder stepRecorder;
    public StepPlayer stepPlayer;

    private HashSet<int> selectedGroups = new HashSet<int>();

    private List<int> arrowIndexs = new List<int>();


    // 内部状态
    private HandState _leftHandState = new HandState();
    private HandState _rightHandState = new HandState();
    private const float GESTURE_STABLE_TIME = 0.2f;

    private HashSet<int> selectedObjs = new HashSet<int>();

    private HashSet<int> lastSelectedObjs = new HashSet<int>();

    private Dictionary<Transform, Pose> originalObjectPoses = new Dictionary<Transform, Pose>();

    private bool canRecord = false;

    private bool isPlaying = false;

    private bool isRecording = false;

    [Header("箭头控制")]
    public ArrowAxisMovement arrowMovement;

    private Pose _lastHandPoseLeft;
    private Pose _lastHandPoseRight;
    private Pose _lastHandPoseLeftW;
    private Pose _lastHandPoseRightW;

    public void StartRecording()
    {
        if (canRecord)
        {
            Debug.LogWarning("当前已处于录制状态，无法重复开始录制");
            return;
        }

        if (stepRecorder != null && !stepRecorder.IsRecording)
        {
            _lastGroups.Clear();
            foreach (var group in allGroups)
            {
                _lastGroups.Add(group.DeepCopy()); // 使用深拷贝
            }

            lastSelectedObjs.Clear();
            foreach (var index in selectedObjs)
            {
                lastSelectedObjs.Add(index);
            }

            //Debug.Log($"[statu]上次录制前状态，当前组合: {string.Join(",", allGroups)}");
            Debug.Log($"[statu]上次录制前状态 组内元素数量：{_lastGroups[0].members.Count()} {allGroups[0].members.Count()}");
            PrintAllGroups();
            BackupOriginalStates();
            arrowIndexs.Add(0);
            statusText.text = "开始录制，请安装零件";
            canRecord = true;
        }
        else
        {
            Debug.LogWarning("无法开始录制：StepRecorder未设置或已在录制中");
        }
    }

    // 停止录制（可绑定到UI按钮）
    public void StopRecording()
    {
        if (stepRecorder != null && stepRecorder.IsRecording)
        {
            SetSelectableObjectsVisibility(true);
            MergeSelectedGroups();
            //selectedObjs.Clear();
            isRecording = false;
            stepRecorder.StopStepRecording(arrowIndexs);
            arrowIndexs.Clear();
        }

    }

    // 打印allGroups列表的方法
    public void PrintAllGroups()
    {
        if (allGroups == null || allGroups.Count == 0)
        {
            Debug.Log("allGroups 为空或未初始化");
            return;
        }

        Debug.Log($"=== 开始打印 allGroups (共 {allGroups.Count} 个元素) ===");

        for (int i = 0; i < allGroups.Count; i++)
        {
            CombinedGroup group = allGroups[i];
            if (group == null)
            {
                Debug.Log($"索引 {i}: 元素为 null");
                continue;
            }

            // 根据CombinedGroup的实际属性调整输出内容
            // 假设CombinedGroup有name、id、items等属性
            Debug.Log($"索引 {i}:");
            Debug.Log($"  包含元素数量: {group.members?.Count ?? 0}");

            // 如果需要打印嵌套列表，可以继续遍历
            if (group.members != null)
            {
                for (int j = 0; j < group.members.Count; j++)
                {
                    Debug.Log($"    子元素 {j}: {group.members[j].name}");
                }
            }
        }

        Debug.Log("=== 结束打印 allGroups ===");
    }

    public void DiscardRecording()
    {
        if (stepRecorder != null)
        {
            allGroups.Clear();
            foreach (var group in _lastGroups)
            {
                allGroups.Add(group.DeepCopy()); // 再次深拷贝，避免后续修改影响 _lastGroups
            }

            selectedObjs.Clear();
            foreach (var index in lastSelectedObjs)
            {
                selectedObjs.Add(index);
            }

            //allGroups = new List<CombinedGroup>(_lastGroups);
            Debug.Log($"[statu]恢复到上次录制前状态 组内元素数量：{_lastGroups[0].members.Count()} {allGroups[0].members.Count()}");
            PrintAllGroups();
            statusText.text = "已取消当前录制，恢复到上次录制前状态";
            RestoreOriginalStates();
            stepRecorder.DiscardCurrentStep();
            SetSelectableObjectsVisibility(true);
            isRecording = false;
            arrowIndexs.Clear();
        }
    }

    // 保存步骤集
    public void SaveRecording()
    {
        if (stepRecorder != null)
        {
            stepRecorder.SaveCollection();
        }
    }

    public void StartPlay(string recordFileName)
    {
        allGroups.Clear();
        isPlaying = true;
        CombinedGroup newGroup = new CombinedGroup();
        
        newGroup.members.AddRange(interactableObjects);

        Debug.Log($"播放录制，物体总数: {interactableObjects.Count}");
        newGroup.rootObject = interactableObjects[0];
        allGroups.Add(newGroup);
        if (stepPlayer != null)
        {
            stepPlayer.PlayFirstStep();
            Debug.Log("开始播放录制");
        }
    }


    private void Start()
    {
        // 初始化组合列表
        allGroups.Clear();

        selectedObjs.Add(0);

        if (transformArranger != null && interactableObjects.Count > 0)
        {
            transformArranger.ArrangeTransformsInView(interactableObjects);
        }
    }

    public void MergeSelectedGroups()
    {

        Debug.Log($"准备合并选中的组合: {string.Join(", ", selectedGroups)}");

        if (selectedGroups.Count < 2) return; // 至少需要两个组合才能合并
        List<int> groupsToMerge = new List<int>(selectedGroups);
        CombinedGroup baseGroup = allGroups[groupsToMerge[0]];
        for (int i = 1; i < groupsToMerge.Count; i++)
        {
            int groupIndex = groupsToMerge[i];
            CombinedGroup groupB = allGroups[groupIndex];

            //// 检查两个组合是否有物体相交
            if (AreGroupsIntersecting(baseGroup, groupB))
            {
                // 合并两个组合
                MergeGroups(baseGroup, groupB);

                Debug.Log($"已合并组合 #{groupsToMerge[0]} 和 #{groupIndex}，新组合包含 {baseGroup.members.Count} 个物体");
            }
        }
        // 清空选择集合
        selectedGroups.Clear();
        Debug.Log($"已合并选中的组合，当前组合总数: {allGroups.Count}");
    }   


    private void Update()
    {
        // 保存上一帧状态
        _leftHandState.previousState = _leftHandState.state;
        _rightHandState.previousState = _rightHandState.state;

        // 处理双手交互
        ProcessHandInteraction(leftHand, true);
        ProcessHandInteraction(rightHand, false);

        // 更新总体状态文本
        //UpdateInteractionStatusText();
    }

    private void ProcessHandInteraction(OVRHand26JointsExtractor hand, bool isLeft)
    {
        HandState handState = isLeft ? _leftHandState : _rightHandState;
        bool isPinched = IsFingerPinched(hand);
        string handName = isLeft ? "左手" : "右手";
        Text statusText = isLeft ? leftHandStatusText : rightHandStatusText;

        UpdateHandStatusText(statusText, handName, handState, isPinched);

        switch (handState.state)
        {
            case InteractionState.Idle:
                if (isPinched)
                {
                    Debug.Log($"{handName} 开始检测物体...");
                    handState.state = InteractionState.Detecting;
                    handState.gestureStableTimer = 0;
                }
                break;

            case InteractionState.Detecting:
                handState.gestureStableTimer += Time.deltaTime;
                Debug.Log($"{handName} 检测中，稳定时间: {handState.gestureStableTimer:F2}/{GESTURE_STABLE_TIME}");

                if (handState.gestureStableTimer >= GESTURE_STABLE_TIME)
                {
                    // 获取另一只手正在操作的物体/组合
                    int otherGroupIndex = isLeft ? _rightHandState.currentGroupIndex : _leftHandState.currentGroupIndex;
                    var t = FindInteractableTarget(hand, otherGroupIndex);
                    

                    Transform newTarget = t.target;

                    if (newTarget != null)
                    {
                        Debug.Log($"{handName} 选中物体: {newTarget.name}");
                        if (canRecord)
                        {
                            if (!selectedObjs.Contains(t.index))
                            {
                                statusText.text = $"已选择 {newTarget.name}，开始录制步骤";
                                stepRecorder.StartStepRecording(t.index, $"安装 {newTarget.name}");
                                selectedObjs.Add(t.index);
                                SetSelectableObjectsVisibility(false);
                                Debug.Log("开始录制新步骤");
                                canRecord = false;
                            } 
                            
                        }
                        statusText.text = $"已选择 {newTarget.name}";
                        Debug.Log($"物体名称: {newTarget.name}");
                        if (newTarget.name.Contains("Arrow") || newTarget.name.Contains("arrow"))
                        {
                            Debug.Log($"箭头索引: {t.index - 4}");
                            if (!arrowIndexs.Contains(t.index - 4))
                            {
                                arrowIndexs.Add(t.index - 4);
                           
                                Debug.Log($"记录箭头索引: {t.index - 4}");
                            }
                        }
                        SelectTarget(newTarget, hand, handState);
                        handState.state = InteractionState.Manipulating;
                    }
                    else
                    {
                        Debug.Log($"{handName} 未检测到可操作物体");
                        handState.state = InteractionState.Idle;
                    }
                }
                else if (!isPinched)
                {
                    Debug.Log($"{handName} 未捏合，取消检测");
                    handState.state = InteractionState.Idle;
                }
                break;

            case InteractionState.Manipulating:
                if (isPinched && handState.target != null)
                {
                    if (isPlaying)
                    {
                        //UpdateOffsetFromStepPlayer(handState, hand);
                    }
                    //InitializeHandState(handState.target, hand, handState, false);
                    UpdateObjectTransform(hand, handState);
                    string groupInfo = handState.currentGroupIndex != -1 ? $"组合 #{handState.currentGroupIndex}" : "单个物体";
                    Debug.Log($"{handName} 正在操作 {groupInfo}，包含 {handState.linkedObjects.Count} 个物体");
                }
                else
                {
                    Debug.Log($"{handName} 结束操作");

                    // 当任何一只手松开时，检查是否需要合并组合
                    CheckAndMergeGroups(isLeft);

                    DeselectTarget(handState);
                    handState.state = InteractionState.Idle;
                }
                break;
        }
    }

    private void SetSelectableObjectsVisibility(bool vis)
    {
        for (int i = 0; i < interactableObjects.Count; i++)
        { 
            var obj = interactableObjects[i];
            if (selectedObjs.Contains(i) || obj.name.Contains("arrow") || obj.name.Contains("Arrow"))
            {
                continue; // 已选中物体保持可见
            }
            
            SetObjectVisibility(i, vis);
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

    // 设置物体可见性
    private void SetObjectVisibility(int index, bool visible)
    {
        if (index < 0 || index >= interactableObjects.Count) return;

        var obj = interactableObjects[index];
        if (obj == null) return;

        Renderer renderer = GetRenderer(obj);
        if (renderer != null)
        {
            renderer.enabled = visible;

            Debug.Log($"物体 '{obj.name}' 可见性设置为 {visible}");

            
        }

        // 处理子物体
        foreach (Transform child in obj)
        {
            Renderer childRenderer = child.GetComponent<Renderer>();
            if (childRenderer != null)
            {
                childRenderer.enabled = visible;

            }
        }
    }

    private void UpdateOffsetFromStepPlayer(HandState handState, OVRHand26JointsExtractor hand)
    {
        if (stepPlayer == null || stepPlayer.GetCurrentStepData() == null) return;
        var step = stepPlayer.GetCurrentStepData();
        //handState.objectOffsets.Clear();
        Transform obj = interactableObjects[step.objIndex];
        hand.GetJointPose(interactionJointIndex, out Pose currentPose);
        handState.objectOffsets[obj] = obj.position - currentPose.position;
        Debug.Log($"更新物体 {obj.name} 的偏移");
        //foreach (var obj in handState.linkedObjects)
        //{
        //    handState.objectOffsets[obj] = obj.position - handState.initialHandPose.position;
        //}
    }

    // 检查并合并组合：当一只手松开且双手都在操作不同组合，且组合有交集时
    private void CheckAndMergeGroups(bool isReleasingHandLeft)
    {
        // 确保另一只手仍在操作
        HandState otherHand = isReleasingHandLeft ? _rightHandState : _leftHandState;
        HandState releasingHand = isReleasingHandLeft ? _leftHandState : _rightHandState;

        if (otherHand.state != InteractionState.Manipulating ||
            otherHand.currentGroupIndex == -1 ||
            releasingHand.currentGroupIndex == -1 ||
            otherHand.currentGroupIndex == releasingHand.currentGroupIndex)
        {
            return; // 不符合合并条件
        }

        // 获取两个组合
        CombinedGroup groupA = allGroups[otherHand.currentGroupIndex];
        CombinedGroup groupB = allGroups[releasingHand.currentGroupIndex];

        selectedGroups.Add(otherHand.currentGroupIndex);
        selectedGroups.Add(releasingHand.currentGroupIndex);

        //// 检查两个组合是否有物体相交
        //if (AreGroupsIntersecting(groupA, groupB))
        //{
        //    // 合并两个组合
        //    MergeGroups(groupA, groupB);

        //    // 更新另一只手的操作对象为新组合
        //    otherHand.currentGroupIndex = allGroups.IndexOf(groupA);
        //    SelectTarget(groupA.rootObject, isReleasingHandLeft ? rightHand : leftHand, otherHand);

        //    Debug.Log($"已合并组合 #{otherHand.currentGroupIndex} 和 #{releasingHand.currentGroupIndex}，新组合包含 {groupA.members.Count} 个物体");
        //}
    }

    // 检查两个组合是否有物体相交
    private bool AreGroupsIntersecting(CombinedGroup groupA, CombinedGroup groupB)
    {
        foreach (var objA in groupA.members)
        {
            foreach (var objB in groupB.members)
            {
                if (AreObjectsCloseOrOverlapping(objA, objB))
                {
                    return true; // 找到相交物体，返回true
                }
            }
        }
        return false; // 没有相交物体
    }

    // 合并两个组合
    private void MergeGroups(CombinedGroup targetGroup, CombinedGroup groupToMerge)
    {
        // 将待合并组合的所有物体添加到目标组合
        foreach (var obj in groupToMerge.members)
        {
            if (!targetGroup.members.Contains(obj) && !obj.name.Contains("arrow") && !obj.name.Contains("Arrow"))
            {
                targetGroup.members.Add(obj);
            }
        }

        // 从列表中移除被合并的组合
        allGroups.Remove(groupToMerge);
    }

    // 更新手部状态文本显示
    private void UpdateHandStatusText(Text statusText, string handName, HandState handState, bool isPinched)
    {
        if (statusText == null) return;

        string objectName = handState.target != null ? handState.target.name : "无";
        string groupInfo = handState.currentGroupIndex != -1 ? $" (组合 #{handState.currentGroupIndex})" : "";
        string stateText = "";

        switch (handState.state)
        {
            case InteractionState.Idle:
                stateText = "空闲";
                break;
            case InteractionState.Detecting:
                stateText = $"检测中 ({handState.gestureStableTimer:F2}s)";
                break;
            case InteractionState.Manipulating:
                stateText = $"操作中: {objectName}{groupInfo} (成员: {handState.linkedObjects.Count})";
                break;
        }

        statusText.text = $"{handName}: {stateText}\n捏合状态: {(isPinched ? "是" : "否")}";
    }

    // 更新总体交互状态文本
    //private void UpdateInteractionStatusText()
    //{
    //    if (interactionStatusText == null) return;

    //    string leftObj = _leftHandState.target != null ? _leftHandState.target.name : "无";
    //    string rightObj = _rightHandState.target != null ? _rightHandState.target.name : "无";
    //    string leftGroup = _leftHandState.currentGroupIndex != -1 ? $" (组合 #{_leftHandState.currentGroupIndex})" : "";
    //    string rightGroup = _rightHandState.currentGroupIndex != -1 ? $" (组合 #{_rightHandState.currentGroupIndex})" : "";

    //    interactionStatusText.text =
    //        $"总体状态\n" +
    //        $"左手操作: {leftObj}{leftGroup}\n" +
    //        $"右手操作: {rightObj}{rightGroup}\n" +
    //        $"组合总数: {allGroups.Count}\n" +
    //        $"可交互物体总数: {interactableObjects.Count}";
    //}

    private InteractableTargetInfo FindInteractableTarget(OVRHand26JointsExtractor hand, int excludeGroupIndex)
    {
        if (!hand.GetJointPose(interactionJointIndex, out Pose handPose))
        {
            Debug.LogWarning("无法获取手部关节姿态");
            return new InteractableTargetInfo();
        }

        float minDistance = float.MaxValue;
        Transform closestObject = null;
        int closestIndex = -1;

        for (int i = 0; i < interactableObjects.Count; i++)
        {
            var obj = interactableObjects[i];
            if (obj == null)
                continue;

            // 排除另一只手正在操作的组合中的物体
            if (excludeGroupIndex != -1 && IsObjectInGroup(obj, excludeGroupIndex))
                continue;

            Collider collider = obj.GetComponent<Collider>();
            if (collider == null)
            {
                Debug.LogWarning($"{obj.name} 没有碰撞体，无法交互");
                continue;
            }

            // 计算距离
            float distance = Vector3.Distance(handPose.position, collider.ClosestPoint(handPose.position));
            if (distance < selectDistance && distance < minDistance)
            {
                minDistance = distance;
                closestObject = obj;
                closestIndex = i; // 记录当前物体的索引
            }
        }

        return new InteractableTargetInfo(closestObject, closestIndex);
    }

    private void SelectTarget(Transform target, OVRHand26JointsExtractor hand, HandState handState)
    {
        handState.target = target;
        handState.linkedObjects.Clear();

        // 检查物体是否属于某个组合
        int groupIndex = FindObjectGroup(target);

        if (groupIndex != -1)
        {
            // 如果属于某个组合，选中整个组合
            handState.linkedObjects.AddRange(allGroups[groupIndex].members);
            handState.currentGroupIndex = groupIndex;
            Debug.Log($"选中组合 #{groupIndex}，包含 {handState.linkedObjects.Count} 个物体");
        }
        else
        {
            // 否则，创建新组合并添加这个物体
            CombinedGroup newGroup = new CombinedGroup();
            newGroup.members.Add(target);
            newGroup.rootObject = target;
            allGroups.Add(newGroup);

            handState.linkedObjects.Add(target);
            handState.currentGroupIndex = allGroups.IndexOf(newGroup);
            Debug.Log($"创建新组合 #{handState.currentGroupIndex}，包含 {target.name}");
        }

        // 初始化状态数据
        InitializeHandState(target, hand, handState, true);
    }

    private void InitializeHandState(Transform target, OVRHand26JointsExtractor hand, HandState handState, bool isFirst)
    {
        if (isFirst)
        {
            // 记录初始手部姿态（捏合点和手腕）
            hand.GetJointPose(interactionJointIndex, out handState.initialHandPose);
            hand.GetJointPose(0, out Pose wristPose);
            handState.initialHandRotation = wristPose.rotation;

            // 记录被捏物体初始状态
            handState.initialObjectPosition = target.position;
            handState.initialObjectRotation = target.rotation;
        }


        // 记录组合中各物体相对捏合点的初始偏移
        handState.objectOffsets.Clear();
        foreach (var obj in handState.linkedObjects)
        {
            if (obj.name == "arrow")
            {
                //Debug.Log($"初始化箭头 {obj.name} 位置 {obj.position} 和捏合点 {handState.initialHandPose.position}");
                handState.objectOffsets[obj] = arrowMovement.GetOriginPos() - handState.initialHandPose.position;
            }
            else
                handState.objectOffsets[obj] = obj.position - handState.initialHandPose.position;
            // 仅在第一次初始化时记录每个物体的初始旋转
            if (isFirst)
            {
                handState.objectInitialRotations[obj] = obj.rotation;
            }
        }

    }

   

    private void UpdateObjectTransform(OVRHand26JointsExtractor hand, HandState handState)
    {
        if (handState.target == null || handState.linkedObjects.Count == 0)
            return;

        // 获取当前手部姿态
        hand.GetJointPose(interactionJointIndex, out Pose currentHandPose);
        hand.GetJointPose(0, out Pose currentWristPose);

        // 计算旋转变化量
        Quaternion rotationDelta = currentWristPose.rotation *
                                 Quaternion.Inverse(handState.initialHandRotation);

        // 对组合中所有物体应用变换（围绕捏合点旋转）
        foreach (var obj in handState.linkedObjects)
        {
            // 绕捏合点旋转
            Vector3 rotatedOffset = rotationDelta * handState.objectOffsets[obj];
            // 应用平移
            obj.position = currentHandPose.position + rotatedOffset;
            Debug.Log($"更新物体 {obj.name} 位置到 {obj.position}");
            if (obj.name == "arrow")
            {
                Debug.Log($"更新箭头位置到 {obj.position}");
                arrowMovement.ChangePosition(obj.position);
            }
            // 应用旋转
            //obj.rotation = rotationDelta * handState.initialObjectRotation;
            //2.计算旋转（使用每个物体自己的初始旋转作为基准）
            if (handState.objectInitialRotations.TryGetValue(obj, out Quaternion initialRot))
            {
                // 每个物体都基于自身初始旋转计算新旋转
                obj.rotation = rotationDelta * initialRot;
            }
        }


    }

    // 检查两个物体是否足够近或重叠
    private bool AreObjectsCloseOrOverlapping(Transform a, Transform b)
    {
        Collider colliderA = a.GetComponent<Collider>();
        Collider colliderB = b.GetComponent<Collider>();

        if (colliderA == null || colliderB == null)
        {
            // 无碰撞体时使用距离判断
            return Vector3.Distance(a.position, b.position) < combinationThreshold;
        }

        // 检查边界是否相交
        if (colliderA.bounds.Intersects(colliderB.bounds))
        {
            // 检查实际碰撞
            return Physics.ComputePenetration(
                colliderA, a.position, a.rotation,
                colliderB, b.position, b.rotation,
                out _, out _);
        }

        // 检查是否足够接近
        float minDistance = colliderA.bounds.extents.magnitude + colliderB.bounds.extents.magnitude + combinationThreshold;
        return Vector3.Distance(colliderA.bounds.center, colliderB.bounds.center) < minDistance;
    }

    private void DeselectTarget(HandState handState)
    {
        handState.objectOffsets.Clear();
        handState.target = null;
        handState.currentGroupIndex = -1;
        //保留currentGroupIndex以便松开时检查合并
    }

    private bool IsFingerPinched(OVRHand26JointsExtractor hand)
    {
        if (hand.GetJointPose(4, out Pose thumbPose) && hand.GetJointPose(9, out Pose indexPose))
        {
            float distance = Vector3.Distance(thumbPose.position, indexPose.position);
            return distance < pinchThreshold;
        }
        return false;
    }

    // 查找物体所属的组合索引
    private int FindObjectGroup(Transform target)
    {
        for (int i = 0; i < allGroups.Count; i++)
        {
            if (allGroups[i].members.Contains(target))
            {
                return i;
            }
        }
        return -1;
    }

    // 检查物体是否属于指定组合
    private bool IsObjectInGroup(Transform target, int groupIndex)
    {
        if (groupIndex < 0 || groupIndex >= allGroups.Count)
            return false;

        return allGroups[groupIndex].members.Contains(target);
    }

    /// <summary>
    /// 备份原始状态
    /// </summary>
    private void BackupOriginalStates()
    {
        // 备份物体姿态
        originalObjectPoses.Clear();
        foreach (var obj in interactableObjects)
        {
            if (obj != null)
            {
                originalObjectPoses[obj] = new Pose(obj.position, obj.rotation);
            }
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
            //SetRendererVisibility(kvp.Key, true);
        }
    }

    // 交互状态枚举
    private enum InteractionState { Idle, Detecting, Manipulating }

    // 手部状态类
    private class HandState
    {
        public InteractionState state = InteractionState.Idle;
        public Transform target; // 被捏住的物体
        public List<Transform> linkedObjects = new List<Transform>(); // 组合中的所有物体
        public Pose initialHandPose; // 初始捏合点姿态（旋转中心）
        public Quaternion initialHandRotation; // 初始手腕旋转
        public Vector3 initialObjectPosition; // 被捏物体初始位置
        public Quaternion initialObjectRotation; // 被捏物体初始旋转
        public Dictionary<Transform, Vector3> objectOffsets = new Dictionary<Transform, Vector3>(); // 物体相对捏合点的偏移

        // 组合相关
        public int currentGroupIndex = -1; // 当前操作的组合索引，-1表示无

        // 其他属性
        public float gestureStableTimer;
        public InteractionState previousState = InteractionState.Idle;
        public Dictionary<Transform, Quaternion> objectInitialRotations = new Dictionary<Transform, Quaternion>(); // 每个物体的初始旋转

        // 新增：记录上一帧的手部姿态（用于计算实时增量）
        public Pose lastHandPose; // 上一帧捏合点姿态
        public Pose lastWristPose; // 上一帧手腕姿态
        public bool isFirstFrame = true; // 标记是否是操作的第一帧
        public Dictionary<Transform, Vector3> lastObjectPositions = new Dictionary<Transform, Vector3>(); // 新增：记录物体上一帧位置
        public float offsetUpdateThreshold = 0.01f; // 位置变化阈值（超过此值则更新偏移）
    }

    // 定义一个结构体用于同时返回物体和索引
    public struct InteractableTargetInfo
    {
        public Transform target;
        public int index;

        public InteractableTargetInfo(Transform target, int index)
        {
            this.target = target;
            this.index = index;
        }
    }
}

[System.Serializable]
public class CombinedGroup
{
    public Transform rootObject; // 组合根物体
    public List<Transform> members = new List<Transform>(); // 组合成员
    public HashSet<int> membersIndex = new HashSet<int>(); // 相关步骤索引

    // 深拷贝方法
    public CombinedGroup DeepCopy()
    {
        var copy = new CombinedGroup();
        copy.rootObject = this.rootObject; // Transform 是引用类型，无法深拷贝（也无需深拷贝，因为物体本身不变）
        copy.members = new List<Transform>(this.members); // 复制列表（元素是Transform引用，无需深拷贝）
        copy.membersIndex = new HashSet<int>(this.membersIndex); // 复制哈希集
        return copy;
    }
}
