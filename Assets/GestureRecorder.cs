//using Oculus.Interaction.Input;
//using System;
//using System.Collections.Generic;
//using System.Diagnostics;
//using UnityEngine;
//using static System.Net.Mime.MediaTypeNames;

//public class HandPoseExtractor : MonoBehaviour
//{
//    [Header("Data Source Reference")]
//    [SerializeField]
//    private FromOVRHandDataSource _handDataSource;

//    [Header("Output Settings")]
//    public bool outputToConsole = false;
//    public float outputFrequency = 10f; // 每秒输出次数

//    private float nextOutputTime;

//    void Start()
//    {
//        // 如果没有手动分配，尝试自动查找数据源
//        if (_handDataSource == null)
//            _handDataSource = GetComponent<FromOVRHandDataSource>();

//        if (_handDataSource == null)
//        {
//            Debug.LogError("找不到FromOVRHandDataSource组件!");
//            enabled = false;
//            return;
//        }
//    }

//    void Update()
//    {
//        // 控制输出频率
//        if (outputToConsole && Time.time >= nextOutputTime)
//        {
//            OutputJointPoses();
//            nextOutputTime = Time.time + (1f / outputFrequency);
//        }
//    }

//    // 输出所有关节位姿到控制台
//    private void OutputJointPoses()
//    {
//        if (!_handDataSource.IsDataValid)
//        {
//            Debug.Log("手部数据无效");
//            return;
//        }

//        var poses = GetAllJointPoses();
//        string output = $"手部骨骼数据 (时间: {Time.time:F2}s):\n";

//        foreach (var kvp in poses)
//        {
//            output += $"{kvp.Key}: 位置={kvp.Value.position}, 旋转={kvp.Value.rotation.eulerAngles}\n";
//        }

//        Debug.Log(output);
//    }

//    // 获取所有关节的世界位姿
//    public Dictionary<int, Pose> GetAllJointPoses()
//    {
//        Dictionary<int, Pose> poses = new Dictionary<int, Pose>();

//        if (_handDataSource == null || !_handDataSource.IsDataValid) return poses;

//        // 获取手部数据资产
//        var handData = _handDataSource.GetData();

//        // 获取根关节的世界位姿
//        Pose rootPose = handData.Root;

//        // 遍历所有关节
//        for (int i = 0; i < handData.JointPoses.Length; i++)
//        {
//            // 计算关节的世界位姿
//            Pose worldPose = TransformJointToWorld(handData.JointPoses[i], rootPose);
//            poses[i] = worldPose;
//        }

//        return poses;
//    }

//    // 将关节本地位姿转换为世界位姿
//    private Pose TransformJointToWorld(Pose localPose, Pose rootPose)
//    {
//        // 应用根关节的变换
//        Vector3 worldPosition = rootPose.position + rootPose.rotation * localPose.position;
//        Quaternion worldRotation = rootPose.rotation * localPose.rotation;

//        return new Pose(worldPosition, worldRotation);
//    }

//    // 获取特定关节的世界位姿
//    public bool TryGetJointPose(int jointIndex, out Pose pose)
//    {
//        pose = Pose.identity;

//        if (_handDataSource == null || !_handDataSource.IsDataValid) return false;

//        var handData = _handDataSource.GetData();

//        if (jointIndex < 0 || jointIndex >= handData.JointPoses.Length) return false;

//        // 获取根关节的世界位姿
//        Pose rootPose = handData.Root;

//        // 计算关节的世界位姿
//        pose = TransformJointToWorld(handData.JointPoses[jointIndex], rootPose);
//        return true;
//    }

//    // 获取手部根关节的世界位姿
//    public Pose GetRootPose()
//    {
//        if (_handDataSource == null || !_handDataSource.IsDataValid) return Pose.identity;

//        return _handDataSource.GetData().Root;
//    }

//    // 获取手部指针位姿
//    public Pose GetPointerPose()
//    {
//        if (_handDataSource == null || !_handDataSource.IsDataValid) return Pose.identity;

//        return _handDataSource.GetData().PointerPose;
//    }

//    // 获取手部缩放
//    public float GetHandScale()
//    {
//        if (_handDataSource == null || !_handDataSource.IsDataValid) return 1f;

//        return _handDataSource.GetData().HandScale;
//    }

//    // 获取手部是否被追踪
//    public bool IsHandTracked()
//    {
//        if (_handDataSource == null) return false;

//        return _handDataSource.IsDataValid && _handDataSource.GetData().IsTracked;
//    }

//    // 获取手部是否连接
//    public bool IsHandConnected()
//    {
//        if (_handDataSource == null) return false;

//        return _handDataSource.IsDataValid && _handDataSource.GetData().IsConnected;
//    }

//    // 获取手部置信度
//    public bool IsHighConfidence()
//    {
//        if (_handDataSource == null) return false;

//        return _handDataSource.IsDataValid && _handDataSource.GetData().IsHighConfidence;
//    }

//    // 获取手指捏合状态
//    public bool GetFingerIsPinching(int fingerIndex)
//    {
//        if (_handDataSource == null || !_handDataSource.IsDataValid) return false;

//        var handData = _handDataSource.GetData();

//        if (fingerIndex < 0 || fingerIndex >= handData.IsFingerPinching.Length) return false;

//        return handData.IsFingerPinching[fingerIndex];
//    }

//    // 获取手指捏合强度
//    public float GetFingerPinchStrength(int fingerIndex)
//    {
//        if (_handDataSource == null || !_handDataSource.IsDataValid) return 0f;

//        var handData = _handDataSource.GetData();

//        if (fingerIndex < 0 || fingerIndex >= handData.FingerPinchStrength.Length) return 0f;

//        return handData.FingerPinchStrength[fingerIndex];
//    }

//    // 获取关节数量
//    public int GetJointCount()
//    {
//        if (_handDataSource == null || !_handDataSource.IsDataValid) return 0;

//        return _handDataSource.GetData().JointPoses.Length;
//    }

//    // 启用/禁用控制台输出
//    public void SetConsoleOutput(bool enabled)
//    {
//        outputToConsole = enabled;
//    }

//    // 设置输出频率
//    public void SetOutputFrequency(float frequency)
//    {
//        outputFrequency = Mathf.Clamp(frequency, 0.1f, 60f);
//    }

//    // 在编辑器中显示当前关节位姿（用于调试）
//    void OnDrawGizmosSelected()
//    {
//        if (!Application.isPlaying || _handDataSource == null || !_handDataSource.IsDataValid) return;

//        var poses = GetAllJointPoses();

//        foreach (var kvp in poses)
//        {
//            Pose pose = kvp.Value;

//            // 绘制关节位置
//            Gizmos.color = Color.yellow;
//            Gizmos.DrawSphere(pose.position, 0.005f);

//            // 绘制关节方向
//            Gizmos.color = Color.blue;
//            Gizmos.DrawRay(pose.position, pose.rotation * Vector3.forward * 0.02f);

//            // 绘制关节名称
//#if UNITY_EDITOR
//            UnityEditor.Handles.Label(pose.position, $"Joint {kvp.Key}");
//#endif
//        }

//        // 绘制指针位置
//        Pose pointerPose = GetPointerPose();
//        Gizmos.color = Color.red;
//        Gizmos.DrawSphere(pointerPose.position, 0.01f);
//        Gizmos.DrawRay(pointerPose.position, pointerPose.rotation * Vector3.forward * 0.05f);
//    }
//}

//// 手部关节ID枚举（与FromOVRHandDataSource中的关节索引对应）
//public enum HandJointId
//{
//    Invalid = -1,
//    Hand_WristRoot = 0,
//    Hand_ForearmStub = 1,
//    Hand_Thumb0 = 2,
//    Hand_Thumb1 = 3,
//    Hand_Thumb2 = 4,
//    Hand_Thumb3 = 5,
//    Hand_ThumbTip = 6,
//    Hand_Index1 = 7,
//    Hand_Index2 = 8,
//    Hand_Index3 = 9,
//    Hand_IndexTip = 10,
//    Hand_Middle1 = 11,
//    Hand_Middle2 = 12,
//    Hand_Middle3 = 13,
//    Hand_MiddleTip = 14,
//    Hand_Ring1 = 15,
//    Hand_Ring2 = 16,
//    Hand_Ring3 = 17,
//    Hand_RingTip = 18,
//    Hand_Pinky0 = 19,
//    Hand_Pinky1 = 20,
//    Hand_Pinky2 = 21,
//    Hand_Pinky3 = 22,
//    Hand_PinkyTip = 23
//}