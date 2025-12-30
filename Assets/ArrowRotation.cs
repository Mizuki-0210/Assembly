using UnityEngine;

public class ArrowRotation : MonoBehaviour
{
    [Header("旋转参数")]
    [Tooltip("旋转速度（度/秒）")]
    public float rotationSpeed = 60f;

    [Header("旋转轴设置")]
    [Tooltip("选择旋转轴")]
    public RotationAxis rotationAxis = RotationAxis.YAxis;

    [Tooltip("是否使用本地坐标系（否则使用世界坐标系）")]
    public bool useLocalSpace = true;

    public bool _isRotating = false;

    // 旋转轴的枚举
    public enum RotationAxis
    {
        XAxis,  // 绕X轴旋转（俯仰）
        YAxis,  // 绕Y轴旋转（偏航）
        ZAxis   // 绕Z轴旋转（翻滚）
    }

    // 旋转轴向量
    private Vector3 _rotationAxisVector;

    private void Start()
    {
        // 初始化旋转轴
        UpdateRotationAxis();
    }

    private void Update()
    {
        if (!_isRotating) return;
        // 计算每帧旋转角度
        float angle = rotationSpeed * Time.deltaTime;

        // 绕指定轴旋转
        if (useLocalSpace)
        {
            // 本地坐标系旋转
            transform.Rotate(_rotationAxisVector, -angle, Space.Self);
        }
        else
        {
            // 世界坐标系旋转
            transform.Rotate(_rotationAxisVector, -angle, Space.World);
        }
    }

    // 更新旋转轴向量
    private void UpdateRotationAxis()
    {
        switch (rotationAxis)
        {
            case RotationAxis.XAxis:
                _rotationAxisVector = Vector3.right;
                break;
            case RotationAxis.YAxis:
                _rotationAxisVector = Vector3.up;
                break;
            case RotationAxis.ZAxis:
                _rotationAxisVector = Vector3.forward;
                break;
        }
    }

    // 当在Inspector中修改参数时更新旋转轴
    private void OnValidate()
    {
        UpdateRotationAxis();
    }
}
