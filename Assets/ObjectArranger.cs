using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

public class TransformArranger : MonoBehaviour
{
    [Header("摆放设置")]
    [Tooltip("视野中心参考点，通常可以是主摄像机")]
    public Transform viewReference;
    [Tooltip("物体距离参考点的距离")]
    public float distanceFromReference = 5f;
    [Tooltip("横向摆放角度范围（度）")]
    public float horizontalAngleRange = 90f;
    [Tooltip("纵向偏移量，调整整体体上下位置")]
    public float verticalOffset = 0f;
    [Tooltip("是否启用自动排序（按距离摄像机远近）")]
    public bool autoSortByDistance = true;
    [Tooltip("是否让物体面向参考点")]
    public bool lookAtReference = true;


    /// <summary>
    /// 将Transform列表均匀摆放在视野中
    /// </summary>
    /// <param name="transforms">需要摆放的Transform列表</param>
    public void ArrangeTransformsInView(List<Transform> transforms)
    {
        // 验证输入
        if (transforms == null || transforms.Count == 0)
        {
            Debug.LogWarning("传入的Transform列表为空或null");
            return;
        }

        // 过滤无效的Transform
        List<Transform> validTransforms = new List<Transform>();
        foreach (var t in transforms)
        {
            if (t != null)
                validTransforms.Add(t);
        }

        if (validTransforms.Count == 0)
        {
            Debug.LogWarning("没有有效的Transform可进行摆放");
            return;
        }

        // 设置默认参考点
        if (viewReference == null)
        {
            viewReference = Camera.main?.transform;
            if (viewReference == null)
            {
                Debug.LogError("未设置参考点且找不到主摄像机，请指定viewReference");
                return;
            }
        }

        // 按距离排序（如果启用）
        if (autoSortByDistance)
        {
            validTransforms.Sort((a, b) =>
                Vector3.Distance(a.position, viewReference.position)
                .CompareTo(Vector3.Distance(b.position, viewReference.position)));
        }

        // 执行摆放
        CalculateAndSetPositions(validTransforms);
    }

    /// <summary>
    /// 计算并设置每个Transform的位置
    /// </summary>
    private void CalculateAndSetPositions(List<Transform> transforms)
    {
        int count = transforms.Count;

        // 计算角度间隔（当只有一个物体时居中放置）
        float angleStep = count <= 1 ? 0 : horizontalAngleRange / (count - 1);
        float startAngle = -horizontalAngleRange / 2f; // 起始角度（左到右）

        for (int i = 0; i < count; i++)
        {
            Transform t = transforms[i];
            float currentAngle = startAngle + (i * angleStep);

            // 计算基于参考点的方向
            Vector3 direction = Quaternion.Euler(0, currentAngle, 0) * viewReference.forward;
            direction = direction.normalized; // 确保方向向量长度为1

            // 计算最终位置
            Vector3 targetPosition = viewReference.position + direction * distanceFromReference;
            targetPosition.y += verticalOffset; // 应用纵向偏移

            // 设置位置
            t.position = targetPosition;

            // 设置朝向
            if (lookAtReference)
            {
                t.LookAt(new Vector3(viewReference.position.x, t.position.y, viewReference.position.z));
            }
        }

        Debug.Log($"已完成 {count} 个物体的均匀摆放");
    }

    // 绘制Gizmos辅助线，在编辑器中预览摆放范围
    private void OnDrawGizmosSelected()
    {
        if (viewReference == null) return;

        // 绘制参考点
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(viewReference.position, 0.2f);

        // 绘制摆放距离范围
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(viewReference.position, distanceFromReference);

        // 绘制视野角度范围
        float halfAngle = horizontalAngleRange / 2f;
        Vector3 leftBoundary = Quaternion.Euler(0, -halfAngle, 0) * viewReference.forward * distanceFromReference;
        Vector3 rightBoundary = Quaternion.Euler(0, halfAngle, 0) * viewReference.forward * distanceFromReference;

        Gizmos.color = Color.green;
        Gizmos.DrawLine(viewReference.position, viewReference.position + leftBoundary);
        Gizmos.DrawLine(viewReference.position, viewReference.position + rightBoundary);
        Gizmos.DrawLine(viewReference.position + leftBoundary, viewReference.position + rightBoundary);
    }
}
