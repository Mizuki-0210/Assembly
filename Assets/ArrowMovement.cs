using UnityEngine;

public class ArrowAxisMovement : MonoBehaviour
{
    [Header("运动参数")]
    [Tooltip("往复运动的距离")]
    public float moveDistance = 1.0f;

    [Tooltip("运动速度（周期长度，单位：秒）")]
    public float moveSpeed = 2.0f;

    [Header("运动方向设置")]
    [Tooltip("选择基于箭头自身的运动方向")]
    public LocalDirection movementDirection = LocalDirection.Forward; // 默认为自身前方

    public bool _isMoving = false;
    private bool isFirst = true;

    // 运动方向枚举（基于箭头自身坐标系）
    public enum LocalDirection
    {
        Forward,  // 沿自身前方（Z轴）
        Right,    // 沿自身右方（X轴）
        Up        // 沿自身上方（Y轴）
    }

    // 初始位置（运动基准点）
    private Vector3 _originalPosition;
    // 基于自身坐标系的运动方向向量
    private Vector3 _localMoveDirection;

    private void Update()
    {
        if (!_isMoving) return;

        if (isFirst)
        {
            // 记录初始位置（运动的基准点）
            _originalPosition = transform.position;
            // 初始化基于自身的运动方向
            UpdateLocalMovementDirection();
            isFirst = false;
        }

        // 实时更新运动方向（确保跟随箭头旋转而变化）
        UpdateLocalMovementDirection();

        // 计算往复运动的偏移量（正弦函数实现平滑效果）
        float offset = Mathf.Sin(Time.time * (2 * Mathf.PI / moveSpeed)) * (moveDistance / 2);

        // 计算新位置：初始基准点 + 自身方向 * 偏移量
        Vector3 newPosition = _originalPosition + _localMoveDirection * offset;

        // 应用新位置
        transform.position = newPosition;
    }

    // 更新基于自身坐标系的运动方向
    private void UpdateLocalMovementDirection()
    {
        switch (movementDirection)
        {
            case LocalDirection.Forward:
                _localMoveDirection = transform.forward; // 自身前方（Z轴）
                break;
            case LocalDirection.Right:
                _localMoveDirection = transform.right;   // 自身右方（X轴）
                break;
            case LocalDirection.Up:
                _localMoveDirection = transform.up;      // 自身上方（Y轴）
                break;
        }
    }

    // 当在Inspector中修改参数时更新方向
    private void OnValidate()
    {
        UpdateLocalMovementDirection();
    }

    private void Start()
    {
        // 初始化位置和方向
        _originalPosition = transform.position;
        //UpdateLocalMovementDirection();
    }

    // 外部设置位置的方法（保留）
    public void ChangePosition(Vector3 pos)
    {
        //transform.position = pos;
        // 重置初始位置，使运动基准点更新为新位置
        this._originalPosition = pos;
    }

    public Vector3 GetOriginPos()
    {
        return this._originalPosition;
    }
}