using Oculus.Interaction;
using Oculus.Interaction.Input;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// 26关节提取器：提供26个关节位姿数据，支持外部访问
/// </summary>
public class OVRHand26JointsExtractor : MonoBehaviour
{
    // 关节总数常量
    public const int TOTAL_JOINTS = 26;

    [Header("数据源配置")]
    public FromOVRHandDataSource handDataSourceEx;
    public Handedness targetHandedness = Handedness.Right;

    [Header("HandVisual跟随配置")]
    [Tooltip("需要跟随的手部可视化组件")]
    public HandVisual followHandVisual;
    [Tooltip("相对于跟踪手部的位置偏移")]
    public Vector3 positionOffset = new Vector3(0.1f, 0, 0); // 默认向右偏移10厘米
    [Tooltip("相对于跟踪手部的旋转偏移")]
    public Vector3 rotationOffset = Vector3.zero;
    [Tooltip("跟随平滑度（0-1，值越小越平滑）")]
    [Range(0.1f, 1f)] public float followSmoothing = 0.5f;
    [Tooltip("骨骼同步是否忽略位置偏移（仅同步姿态）")]
    public bool ignoreOffsetForBones = false;

    [Header("调试配置")]
    public bool logJointPose = false;
    public bool drawJointGizmos = true;
    public float gizmoSize = 0.012f;
    public Color jointColor = new(0.2f, 0.8f, 1f);
    public Color boneLineColor = new(0.8f, 0.8f, 0.8f, 0.6f);

    // 关节名称定义
    private readonly string[] _jointNames = new string[]
    {
        "手腕", "拇指掌骨", "拇指近节", "拇指远节", "拇指指尖",
        "食指掌骨", "食指近节", "食指中节", "食指远节", "食指指尖",
        "中指掌骨", "中指近节", "中指中节", "中指远节", "中指尖",
        "无名指掌骨", "无名指近节", "无名指中节", "无名指远节", "无名指尖",
        "小指掌骨", "小指近节", "小指中节", "小指远节", "小指尖", "手掌"
    };

    // 骨骼连接规则（用于Gizmo绘制）
    private readonly int[][] _boneConnections = new int[][]
    {
        new[]{0,1}, new[]{1,2}, new[]{2,3}, new[]{3,4}, // 拇指
        new[]{0,5}, new[]{5,6}, new[]{6,7}, new[]{7,8}, new[]{8,9}, // 食指
        new[]{0,10}, new[]{10,11}, new[]{11,12}, new[]{12,13}, new[]{13,14}, // 中指
        new[]{0,15}, new[]{15,16}, new[]{16,17}, new[]{17,18}, new[]{18,19}, // 无名指
        new[]{0,20}, new[]{20,21}, new[]{21,22}, new[]{22,23}, new[]{23,24}, // 小指
        new[]{0,25} // 手腕→手掌
    };

    // 核心数据存储
    private Pose[] _latestWorldJoints;
    private bool _isDataValid;
    private Pose _targetFollowRootPose; // 跟随目标的位姿
    private Pose[] _targetFollowJoints; // 跟随目标关节位姿

    // 单例实例（方便外部访问）
    public static OVRHand26JointsExtractor Instance { get; private set; }


    #region 生命周期
    void Awake()
    {
        // 单例初始化
        if (Instance == null)
        {
            Instance = this;

            Debug.LogWarning($"手部数据{targetHandedness}");
        }
        //else
        //{
        //    Debug.LogWarning("存在多个关节提取器实例，保留第一个");
        //    Destroy(gameObject);
        //    return;
        //}

        _latestWorldJoints = new Pose[TOTAL_JOINTS];
        _targetFollowJoints = new Pose[TOTAL_JOINTS];
        _targetFollowRootPose = Pose.identity;
    }

    void Start()
    {
        // 自动查找数据源
        if (handDataSourceEx == null)
        {
            Debug.Log($"[Hand26Poses] 自动查找数据源");
            handDataSourceEx = FindDataSourceExByHandedness();
        }

        // 检查依赖
        if (!CheckDependencies())
        {
            enabled = false;
            return;
        }

        // 初始化跟随目标
        if (followHandVisual != null && followHandVisual.Root != null)
        {
            _targetFollowRootPose = followHandVisual.Root.GetPose();
        }

        Debug.Log($"[Hand26Poses] 初始化完成 | 跟踪{targetHandedness}手");
    }

    void Update()
    {
        UpdateJointsFromDataSource();
        UpdateFollowHandVisual();
    }
    #endregion


    #region 数据更新
    private void UpdateJointsFromDataSource()
    {
        if (handDataSourceEx == null || !handDataSourceEx.IsDataValid())
        {
            _isDataValid = false;
            return;
        }

        HandDataAsset handData = handDataSourceEx.GetRealTimeHandData();
        if (handData == null)
        {
            _isDataValid = false;
            return;
        }

        // 直接访问关节数组
        ReadOnlyHandJointPoses localJoints = new ReadOnlyHandJointPoses(handData.JointPoses);
        Pose handRootWorldPose = handData.Root;

        // 保存目标跟随位姿（用于驱动HandVisual）
        _targetFollowRootPose = handRootWorldPose;

        //_targetFollowRootPose = CalculateFollowTargetPose(handRootWorldPose);

        // 计算跟随手的关节目标位姿（带偏移）
        CalculateFollowJointsPoses(localJoints, handRootWorldPose);
        //_targetFollowJoints = _latestWorldJoints; // 直接使用原始关节数据

        // 转换为世界坐标
        for (int i = 0; i < TOTAL_JOINTS; i++)
        {
            Vector3 localPos = localJoints[i].position;
            Quaternion localRot = localJoints[i].rotation;

            Vector3 worldPos = handRootWorldPose.position + handRootWorldPose.rotation * localPos;
            Quaternion worldRot = handRootWorldPose.rotation * localRot;

            _latestWorldJoints[i] = new Pose(worldPos, worldRot);
        }

        _isDataValid = true;

        // 定期日志
        if (logJointPose && Time.frameCount % 60 == 0)
        {
            PrintJointLog(handData);
        }
    }
    #endregion

    #region HandVisual跟随逻辑
    /// <summary>
    /// 计算跟随目标的位姿（原始手部位姿 + 偏移）
    /// </summary>
    private Pose CalculateFollowTargetPose(Pose originalRootPose)
    {
        // 计算偏移后的位置（在原始手部坐标系中应用位置偏移）
        Vector3 offsetPosition = originalRootPose.position +
                               originalRootPose.rotation * positionOffset;

        // 计算偏移后的旋转（原始旋转 + 偏移旋转）
        Quaternion offsetRotation = originalRootPose.rotation *
                                  Quaternion.Euler(rotationOffset);

        return new Pose(offsetPosition, offsetRotation);
    }

    /// <summary>
    /// 计算跟随手所有关节的目标位姿
    /// </summary>
    private void CalculateFollowJointsPoses(ReadOnlyHandJointPoses originalLocalJoints, Pose originalRootPose)
    {
        // 计算原始手到跟随手的变换矩阵（用于关节偏移）
        Matrix4x4 originalToFollow = Matrix4x4.TRS(
            _targetFollowRootPose.position - originalRootPose.position,
            _targetFollowRootPose.rotation * Quaternion.Inverse(originalRootPose.rotation),
            Vector3.one
        );

        for (int i = 0; i < TOTAL_JOINTS; i++)
        {
            // 原始关节的世界位姿
            Vector3 originalWorldPos = originalRootPose.position +
                                      originalRootPose.rotation * originalLocalJoints[i].position;
            Quaternion originalWorldRot = originalRootPose.rotation * originalLocalJoints[i].rotation;

            // 计算跟随关节的位姿
            if (ignoreOffsetForBones)
            {
                // 仅同步姿态，不应用位置偏移（关节位置与原始手重合）
                _targetFollowJoints[i] = new Pose(originalWorldPos, originalWorldRot);
            }
            else
            {
                // 关节位置和旋转都跟随偏移后的根节点
                Vector3 followWorldPos = originalToFollow.MultiplyPoint3x4(originalWorldPos);
                Quaternion followWorldRot = _targetFollowRootPose.rotation *
                                          Quaternion.Inverse(originalRootPose.rotation) *
                                          originalWorldRot;
                _targetFollowJoints[i] = new Pose(followWorldPos, followWorldRot);
            }
        }
    }

    /// <summary>
    /// 更新跟随的HandVisual位置和旋转
    /// </summary>
    private void UpdateFollowHandVisual()
    {
        if (followHandVisual == null || followHandVisual.Root == null ||
            followHandVisual.Joints.Count == 0 || !_isDataValid)
            return;

        // 1. 更新根节点
        Transform followRoot = followHandVisual.Root;
        followRoot.position = Vector3.Lerp(
            followRoot.position,
            _targetFollowRootPose.position,
            Time.deltaTime * 10f * followSmoothing
        );
        followRoot.rotation = Quaternion.Lerp(
            followRoot.rotation,
            _targetFollowRootPose.rotation,
            Time.deltaTime * 10f * followSmoothing
        );

        // 2. 更新所有关节（骨骼）
        for (int i = 0; i < Mathf.Min(TOTAL_JOINTS, followHandVisual.Joints.Count); i++)
        {
            Transform joint = followHandVisual.Joints[i];
            if (joint == null) continue;

            // 平滑更新关节位姿
            joint.position = Vector3.Lerp(
                joint.position,
                _targetFollowJoints[i].position,
                Time.deltaTime * 10f * followSmoothing
            );
            joint.rotation = Quaternion.Lerp(
                joint.rotation,
                _targetFollowJoints[i].rotation,
                Time.deltaTime * 10f * followSmoothing
            );
        }
    }
    #endregion

    #region 外部访问接口
    /// <summary>
    /// 检查数据是否有效
    /// </summary>
    public bool IsDataValid() => _isDataValid;

    /// <summary>
    /// 获取所有26个关节的世界位姿（返回拷贝，避免外部修改内部数据）
    /// </summary>
    public Pose[] GetAllJointPoses()
    {
        if (!_isDataValid) return null;

        Pose[] result = new Pose[TOTAL_JOINTS];
        System.Array.Copy(_latestWorldJoints, result, TOTAL_JOINTS);
        return result;
    }

    /// <summary>
    /// 获取单个关节的世界位姿
    /// </summary>
    /// <param name="jointIndex">关节索引（0-25）</param>
    /// <param name="pose">输出位姿</param>
    /// <returns>是否成功获取</returns>
    public bool GetJointPose(int jointIndex, out Pose pose)
    {
        pose = Pose.identity;

        if (jointIndex < 0 || jointIndex >= TOTAL_JOINTS)
        {
            Debug.LogError($"无效关节索引: {jointIndex}（范围0-25）");
            return false;
        }

        if (!_isDataValid) return false;

        pose = _latestWorldJoints[jointIndex];
        return true;
    }

    /// <summary>
    /// 获取关节名称
    /// </summary>
    public string GetJointName(int jointIndex)
    {
        return (jointIndex >= 0 && jointIndex < _jointNames.Length) ? _jointNames[jointIndex] : null;
    }

    /// <summary>
    /// 获取当前跟踪的手型
    /// </summary>
    public Handedness GetTrackedHand() => targetHandedness;
    #endregion


    #region 辅助方法
    private FromOVRHandDataSource FindDataSourceExByHandedness()
    {
        FromOVRHandDataSource[] sources = FindObjectsOfType<FromOVRHandDataSource>();
        if (sources.Length == 0)
        {
            Debug.LogError("未找到FromOVRHandDataSource组件");
            return null;
        }

        foreach (var source in sources)
        {
            if (source.GetHandedness() == targetHandedness)
            {
                return source;
            }
        }

        Debug.LogWarning($"未找到{targetHandedness}手数据源，使用第一个可用数据源");
        return sources[0];
    }

    private bool CheckDependencies()
    {
        if (handDataSourceEx == null)
        {
            Debug.LogError("未设置数据源");
            return false;
        }

        // 修正手型设置
        Handedness actualHandedness = handDataSourceEx.GetHandedness();
        if (actualHandedness != targetHandedness)
        {
            Debug.LogWarning($"手型不匹配，自动修正为{actualHandedness}");
            //targetHandedness = actualHandedness;
        }

        if (handDataSourceEx.GetComponent<OVRHand>() == null)
        {
            Debug.LogError("数据源物体上未找到OVRHand组件");
            return false;
        }

        return true;
    }

    private void PrintJointLog(HandDataAsset handData)
    {
        string handStr = targetHandedness == Handedness.Left ? "左手" : "右手";
        Debug.Log($"[Recorder]=== {handStr}关节数据（置信度：{handData.IsHighConfidence}）===");

        for (int i = 0; i < TOTAL_JOINTS; i++)
        {
            Pose pose = _latestWorldJoints[i];
            if (pose.position.sqrMagnitude < 0.0001f) continue;

            Debug.Log($"[Recorder][{i:D2}] {_jointNames[i]} | " +
                      $"位置：({pose.position.x:F3}, {pose.position.y:F3}, {pose.position.z:F3})");
        }
    }
    #endregion


    #region 适配类
    public readonly struct ReadOnlyHandJointPoses
    {
        private readonly Pose[] _joints;

        public ReadOnlyHandJointPoses(Pose[] joints) => _joints = joints;

        public Pose this[int index] => _joints[index];
    }
    #endregion
}