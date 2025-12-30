using Oculus.Interaction.Input;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Text = UnityEngine.UI.Text;

public class HandGestureDetector : MonoBehaviour
{
    [Header("配置")]
    [Tooltip("关节数据源")]
    public OVRHand26JointsExtractor jointExtractor;

    [Tooltip("检测的手型（需与数据源一致）")]
    public Handedness targetHandedness = Handedness.Right;

    [Tooltip("手势检测灵敏度（值越小越灵敏）")]
    [Range(0.1f, 0.5f)] public float detectionThreshold = 0.25f;

    [Header("调试")]
    public bool logDetectedGestures = true;
    public bool drawDebugLines = true;

    public Text gestureText; // 用于显示当前手势的UI文本

    // 手势事件
    public delegate void GestureDetected();
    public event GestureDetected OnFistDetected;          // 握拳
    public event GestureDetected OnOpenHandDetected;      // 张开手掌
    public event GestureDetected OnPinchDetected;         // 捏合
    public event GestureDetected OnThumbUpDetected;       // 竖大拇指
    public event GestureDetected OnPeaceSignDetected;     // 剪刀手
    public event GestureDetected OnOKDetected;            // OK手势

    // 手势状态
    public enum CurrentGesture { None, Fist, OpenHand, Pinch, ThumbUp, PeaceSign, OK }
    public CurrentGesture currentGesture { get; private set; } = CurrentGesture.None;

    // 关节索引常量（与OVRHand26JointsExtractor定义对应）
    private const int WRIST = 0;
    private const int THUMB_TIP = 4;
    private const int INDEX_TIP = 9;
    private const int MIDDLE_TIP = 14;
    private const int RING_TIP = 19;
    private const int PINKY_TIP = 24;
    private const int INDEX_BASE = 5;
    private const int INDEX_MIDDLE = 7; // 食指中节关节
    private const int THUMB_BASE = 1;
    private const int PALM = 25;

    // 手势检测状态
    private bool _isDetecting = false;
    private float _gestureCooldown = 0f;
    private float _cooldownDuration = 0.5f; // 防止短时间内重复检测

    void Start()
    {
        // 自动查找关节提取器
        if (jointExtractor == null)
        {
            jointExtractor = FindObjectOfType<OVRHand26JointsExtractor>();
        }

        if (jointExtractor != null && jointExtractor.GetTrackedHand() != targetHandedness)
        {
            Debug.LogWarning("手型不匹配，可能导致检测不准确");
        }
    }

    void Update()
    {
        if (jointExtractor == null || !jointExtractor.IsDataValid())
        {
            currentGesture = CurrentGesture.None;
            return;
        }

        // 冷却时间处理
        if (_gestureCooldown > 0)
        {
            _gestureCooldown -= Time.deltaTime;
            return;
        }

    }

    public void updateText(string str)
    {
        gestureText.text = str;
    }

}
