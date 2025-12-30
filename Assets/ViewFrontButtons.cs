using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;


/// <summary>
/// 独立的OVR UI元素管理系统
/// 无需挂载到相机对象，通过引用场景中已有的OVRCameraRig工作
/// </summary>
public class OVRUIElementsManager : MonoBehaviour
{
    [Header("OVR相机引用")]
    [Tooltip("场景中已存在的OVRCameraRig")]
    public OVRCameraRig ovrCameraRig;  // 只需在Inspector中拖入场景中的OVRCameraRig

    [Header("按钮设置")]
    public Transform button1;
    public Transform button2;
    public Transform button3;

    [Header("提示文本框设置")]
    public Transform hintTextBox;
    [Range(0.1f, 0.5f)] public float textVerticalOffsetRatio = 0.2f;

    [Header("按钮位置配置")]
    [Range(0.1f, 3f)] public float buttonDistanceFromCamera = 1.5f;
    [Range(0.1f, 1f)] public float buttonHorizontalSpacing = 0.5f;
    [Range(-0.5f, 0.5f)] public float buttonVerticalOffset = 0f;

    [Header("UI行为配置")]
    [Range(10f, 60f)] public float updateRate = 30f;
    [Range(0f, 0.9f)] public float positionSmoothing = 0.5f;
    [Range(0f, 0.9f)] public float rotationSmoothing = 0.5f;

    [Header("调试设置")]
    public bool showDebugInfo = false;

    private Camera _centerEyeCamera;  // 中心眼相机
    private float _updateInterval;
    private float _lastUpdateTime;

    // 目标位置和旋转
    private Vector3 _targetButton1Pos, _targetButton2Pos, _targetButton3Pos, _targetTextBoxPos;
    private Quaternion _targetButton1Rot, _targetButton2Rot, _targetButton3Rot, _targetTextBoxRot;

    private void Start()
    {
        // 验证OVRCameraRig引用
        if (ovrCameraRig == null)
        {
            // 尝试自动查找场景中的OVRCameraRig
            ovrCameraRig = FindObjectOfType<OVRCameraRig>();
            if (ovrCameraRig == null)
            {
                Debug.LogError("未找到OVRCameraRig，请在Inspector中指定场景中的OVRCameraRig！");
                enabled = false;
                return;
            }
        }

        // 获取中心眼相机
        _centerEyeCamera = FindCenterEyeCamera();
        if (_centerEyeCamera == null)
        {
            Debug.LogError("无法找到中心眼相机！");
            enabled = false;
            return;
        }

        _updateInterval = 1f / updateRate;
        CalculateTargetPositions();
        ApplyImmediatePosition();
    }

    // 查找中心眼相机（兼容不同OVR SDK版本）
    private Camera FindCenterEyeCamera()
    {
        // 尝试通过属性获取（新版本）
        System.Reflection.PropertyInfo centerEyeProp = ovrCameraRig.GetType().GetProperty("centerEyeCamera");
        if (centerEyeProp != null)
        {
            Camera cam = centerEyeProp.GetValue(ovrCameraRig) as Camera;
            if (cam != null) return cam;
        }

        // 尝试通过子对象路径查找（旧版本）
        Transform centerEyeAnchor = ovrCameraRig.transform.Find("TrackingSpace/CenterEyeAnchor");
        if (centerEyeAnchor != null)
        {
            // 检查是否已有相机组件
            Camera existingCam = centerEyeAnchor.GetComponent<Camera>();
            if (existingCam != null) return existingCam;

            // 如果没有则添加一个基础相机
            Camera newCam = centerEyeAnchor.gameObject.AddComponent<Camera>();
            newCam.fieldOfView = 80f;  // 设置合理的默认FOV
            return newCam;
        }

        // 最后尝试使用主相机作为备选
        if (Camera.main != null)
        {
            Debug.LogWarning("使用主相机作为备选，可能不是理想的VR视角");
            return Camera.main;
        }

        return null;
    }

    private void LateUpdate()
    {
        if (Time.time - _lastUpdateTime >= _updateInterval)
        {
            CalculateTargetPositions();
            _lastUpdateTime = Time.time;
        }

        UpdateUIPositionsSmoothly();
    }

    private void CalculateTargetPositions()
    {
        if (_centerEyeCamera == null) return;

        // 计算基准位置
        Vector3 basePosition = _centerEyeCamera.transform.position +
                              _centerEyeCamera.transform.forward * buttonDistanceFromCamera +
                              _centerEyeCamera.transform.up * buttonVerticalOffset;

        // 计算按钮位置
        _targetButton1Pos = basePosition - _centerEyeCamera.transform.right * buttonHorizontalSpacing;
        _targetButton2Pos = basePosition;
        _targetButton3Pos = basePosition + _centerEyeCamera.transform.right * buttonHorizontalSpacing;

        // 计算按钮面向用户的旋转
        Quaternion faceUserRotation = Quaternion.LookRotation(
            basePosition - _centerEyeCamera.transform.position,
            _centerEyeCamera.transform.up
        );

        _targetButton1Rot = _targetButton2Rot = _targetButton3Rot = faceUserRotation;

        // 计算文本框位置
        if (hintTextBox != null)
        {
            Vector2 screenCenter = new Vector2(
                _centerEyeCamera.pixelWidth / 2f,
                _centerEyeCamera.pixelHeight / 2f
            );

            Vector3 screenPosition = new Vector3(
                screenCenter.x,
                screenCenter.y * (1f - textVerticalOffsetRatio * 2f),  // 中间偏下
                buttonDistanceFromCamera * 0.9f  // 比按钮稍近
            );

            _targetTextBoxPos = _centerEyeCamera.ScreenToWorldPoint(screenPosition);
            _targetTextBoxRot = Quaternion.LookRotation(
                _targetTextBoxPos - _centerEyeCamera.transform.position,
                _centerEyeCamera.transform.up
            );
        }

        if (showDebugInfo)
        {
            Debug.Log($"UI位置更新 - 基准点: {basePosition}");
        }
    }

    private void UpdateUIPositionsSmoothly()
    {
        // 更新按钮位置和旋转
        if (button1 != null)
        {
            button1.position = Vector3.Lerp(button1.position, _targetButton1Pos, 1f - positionSmoothing);
            button1.rotation = Quaternion.Lerp(button1.rotation, _targetButton1Rot, 1f - rotationSmoothing);
        }

        if (button2 != null)
        {
            button2.position = Vector3.Lerp(button2.position, _targetButton2Pos, 1f - positionSmoothing);
            button2.rotation = Quaternion.Lerp(button2.rotation, _targetButton2Rot, 1f - rotationSmoothing);
        }

        if (button3 != null)
        {
            button3.position = Vector3.Lerp(button3.position, _targetButton3Pos, 1f - positionSmoothing);
            button3.rotation = Quaternion.Lerp(button3.rotation, _targetButton3Rot, 1f - rotationSmoothing);
        }

        // 更新文本框
        if (hintTextBox != null)
        {
            hintTextBox.position = Vector3.Lerp(hintTextBox.position, _targetTextBoxPos, 1f - positionSmoothing);
            hintTextBox.rotation = Quaternion.Lerp(hintTextBox.rotation, _targetTextBoxRot, 1f - rotationSmoothing);
        }
    }

    private void ApplyImmediatePosition()
    {
        if (button1 != null) { button1.position = _targetButton1Pos; button1.rotation = _targetButton1Rot; }
        if (button2 != null) { button2.position = _targetButton2Pos; button2.rotation = _targetButton2Rot; }
        if (button3 != null) { button3.position = _targetButton3Pos; button3.rotation = _targetButton3Rot; }
        if (hintTextBox != null) { hintTextBox.position = _targetTextBoxPos; hintTextBox.rotation = _targetTextBoxRot; }
    }

    /// <summary>
    /// 手动强制更新所有UI位置
    /// </summary>
    public void ForceUpdateUI()
    {
        CalculateTargetPositions();
        ApplyImmediatePosition();
    }

    /// <summary>
    /// 设置提示文本内容
    /// </summary>
    public void SetHintText(string text)
    {
        if (hintTextBox != null)
        {
            UnityEngine.UI.Text textComponent = hintTextBox.GetComponent<UnityEngine.UI.Text>();
            if (textComponent != null)
                textComponent.text = text;
        }
    }

    private void OnDrawGizmos()
    {
        if (_centerEyeCamera != null && showDebugInfo)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(_targetButton1Pos, 0.05f);
            Gizmos.DrawWireSphere(_targetButton2Pos, 0.05f);
            Gizmos.DrawWireSphere(_targetButton3Pos, 0.05f);

            if (hintTextBox != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(_targetTextBoxPos, 0.05f);
            }
        }
    }
}
