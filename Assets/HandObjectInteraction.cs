using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

[RequireComponent(typeof(Collider))]
public class AdvancedHandObjectInteraction : MonoBehaviour
{
    [Header("手部引用")]
    public Transform leftHand;          // 左手Transform
    public Transform rightHand;         // 右手Transform
    public Transform leftIndexTip;      // 左手食指指尖
    public Transform leftThumbTip;      // 左手拇指指尖
    public Transform rightIndexTip;     // 右手食指指尖
    public Transform rightThumbTip;     // 右手拇指指尖

    [Header("交互设置")]
    public float interactionDistance = 0.3f;  // 交互距离
    public float pinchThreshold = 0.05f;     // 捏合阈值（指尖距离）
    public float dragSensitivity = 1.0f;
    public float rotateSensitivity = 1.0f;
    public float scaleSensitivity = 0.01f;

    [Header("状态")]
    public bool isDragging = false;
    public bool isScaling = false;
    public bool isRotating = false;

    private Transform interactingHand;       // 当前交互的手
    private float initialHandDistance;       // 初始手间距
    private Vector3 initialScale;            // 初始缩放
    private Quaternion initialObjectRotation; // 初始物体旋转
    private Quaternion initialHandRotation;  // 初始手部旋转
    private Vector3 initialHandPosition;     // 初始手部位置
    private Vector3 objectOffset;            // 物体与手的偏移

    private Collider objectCollider;

    void Start()
    {
        objectCollider = GetComponent<Collider>();
        if (objectCollider == null)
        {
            Debug.LogWarning("添加碰撞体组件以启用交互功能");
            gameObject.AddComponent<SphereCollider>();
            objectCollider = GetComponent<Collider>();
        }
        objectCollider.enabled = true;
    }

    void Update()
    {
        CheckHandInteractions();

        // 处理拖动
        if (isDragging && interactingHand != null)
        {
            DragObject();
        }

        // 处理旋转
        if (isRotating && interactingHand != null)
        {
            RotateObject();
        }

        // 处理缩放
        if (isScaling)
        {
            ScaleObject();
        }
    }

    // 检查手部交互状态
    private void CheckHandInteractions()
    {
        bool leftHandNear = IsHandNearObject(leftHand);
        bool rightHandNear = IsHandNearObject(rightHand);
        bool leftPinching = IsPinching(leftIndexTip, leftThumbTip);
        bool rightPinching = IsPinching(rightIndexTip, rightThumbTip);

        // 双手捏合且靠近时进入缩放模式
        if (leftHandNear && rightHandNear && leftPinching && rightPinching)
        {
            if (!isScaling)
            {
                StartScaling();
            }
            isDragging = false;
            isRotating = false;
        }
        // 左手捏合且靠近时进入拖动和旋转模式
        else if (leftHandNear && leftPinching && !isScaling)
        {
            if (!isDragging && !isRotating)
            {
                StartDraggingAndRotating(leftHand);
            }
        }
        // 右手捏合且靠近时进入拖动和旋转模式
        else if (rightHandNear && rightPinching && !isScaling)
        {
            if (!isDragging && !isRotating)
            {
                StartDraggingAndRotating(rightHand);
            }
        }
        // 没有符合条件的交互时重置状态
        else
        {
            isDragging = false;
            isScaling = false;
            isRotating = false;
            interactingHand = null;
        }
    }

    // 检查手是否在物体附近
    private bool IsHandNearObject(Transform hand)
    {
        if (hand == null) return false;
        float distance = Vector3.Distance(hand.position, transform.position);
        return distance <= interactionDistance;
    }

    // 检查是否在捏合（食指和拇指靠近）
    private bool IsPinching(Transform indexTip, Transform thumbTip)
    {
        if (indexTip == null || thumbTip == null) return false;
        float distance = Vector3.Distance(indexTip.position, thumbTip.position);
        return distance <= pinchThreshold;
    }

    // 开始拖动和旋转
    private void StartDraggingAndRotating(Transform hand)
    {
        isDragging = true;
        isRotating = true;
        interactingHand = hand;

        // 记录初始状态用于计算相对运动
        initialHandRotation = hand.rotation;
        initialObjectRotation = transform.rotation;
        initialHandPosition = hand.position;

        // 计算物体与手的偏移，保持相对位置
        objectOffset = transform.position - hand.position;
    }

    // 拖动物体
    private void DragObject()
    {
        // 根据手的移动和初始偏移计算目标位置
        Vector3 targetPosition = interactingHand.position + objectOffset;

        // 平滑移动
        transform.position = Vector3.Lerp(transform.position, targetPosition,
                                         Time.deltaTime * dragSensitivity * 10);
    }

    // 旋转物体
    private void RotateObject()
    {
        // 计算手部旋转变化
        Quaternion handRotationDelta = interactingHand.rotation * Quaternion.Inverse(initialHandRotation);

        // 将手部旋转应用到物体
        transform.rotation = handRotationDelta * initialObjectRotation;
    }

    // 开始缩放
    private void StartScaling()
    {
        isScaling = true;
        // 记录初始状态
        initialHandDistance = Vector3.Distance(leftHand.position, rightHand.position);
        initialScale = transform.localScale;
    }

    // 缩放物体
    private void ScaleObject()
    {
        // 计算当前手间距
        float currentHandDistance = Vector3.Distance(leftHand.position, rightHand.position);
        // 计算缩放比例
        float scaleFactor = (currentHandDistance - initialHandDistance) * scaleSensitivity;
        // 应用缩放（确保不小于最小尺寸）
        Vector3 newScale = initialScale + new Vector3(scaleFactor, scaleFactor, scaleFactor);
        newScale = Vector3.Max(newScale, Vector3.one * 0.1f); // 最小缩放限制
        transform.localScale = newScale;
    }

    // 可视化交互范围和状态
    void OnDrawGizmosSelected()
    {
        // 绘制交互范围
        Gizmos.color = isDragging || isScaling || isRotating ? Color.green : Color.yellow;
        Gizmos.DrawWireSphere(transform.position, interactionDistance);

        // 绘制捏合阈值示意
        if (leftIndexTip != null && leftThumbTip != null)
        {
            Gizmos.color = IsPinching(leftIndexTip, leftThumbTip) ? Color.red : Color.blue;
            Gizmos.DrawLine(leftIndexTip.position, leftThumbTip.position);
        }

        if (rightIndexTip != null && rightThumbTip != null)
        {
            Gizmos.color = IsPinching(rightIndexTip, rightThumbTip) ? Color.red : Color.blue;
            Gizmos.DrawLine(rightIndexTip.position, rightThumbTip.position);
        }
    }
}
