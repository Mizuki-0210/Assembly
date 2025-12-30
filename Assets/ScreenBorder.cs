using System.Diagnostics;
using UnityEngine;
using UnityEngine.UI;
using static System.Net.Mime.MediaTypeNames;
using Debug = UnityEngine.Debug;
using Image = UnityEngine.UI.Image;

[RequireComponent(typeof(RectTransform))]
public class OVRFrontBorder : MonoBehaviour
{
    [Tooltip("边框颜色")]
    public Color borderColor = Color.red;

    [Tooltip("边框宽度（像素）")]
    public float borderThickness = 10f;

    [Tooltip("边框大小（宽高）")]
    public Vector2 borderSize = new Vector2(500f, 300f);

    [Tooltip("距离相机的距离（米）")]
    public float distanceFromCamera = 2f;

    [Tooltip("OVR相机组件")]
    public OVRCameraRig ovrCameraRig;

    private RectTransform rectTransform;
    private Image image;
    private Canvas canvas;
    private Transform centerEyeAnchor;
    private Texture2D borderTexture;

    void Start()
    {
        rectTransform = GetComponent<RectTransform>();
        image = GetComponent<Image>();

        if (image == null)
        {
            image = gameObject.AddComponent<Image>();
        }

        // 配置边框纹理（中间透明，只有边框）
        CreateBorderTexture();

        // 设置Canvas
        SetupWorldSpaceCanvas();

        // 初始化OVR相机
        SetupOVRCamera();

        // 调试信息
        if (centerEyeAnchor == null)
        {
            Debug.LogError("未找到OVRCameraRig的centerEyeAnchor，请检查设置！");
        }
        else
        {
            Debug.Log("边框初始化完成，位置：" + transform.position);
        }
    }

    // 创建中间透明、四周有边框的纹理
    void CreateBorderTexture()
    {
        // 确保边框宽度合理
        int thickness = Mathf.Max(1, Mathf.RoundToInt(borderThickness));
        int width = Mathf.Max(thickness * 2, Mathf.RoundToInt(borderSize.x));
        int height = Mathf.Max(thickness * 2, Mathf.RoundToInt(borderSize.y));

        // 创建纹理
        borderTexture = new Texture2D(width, height, TextureFormat.ARGB32, false);
        borderTexture.filterMode = FilterMode.Bilinear;

        // 填充纹理：中间透明，边缘绘制边框
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                // 检查是否在边框范围内
                bool isBorder = x < thickness || x >= width - thickness ||
                               y < thickness || y >= height - thickness;

                // 设置像素颜色：边框使用指定颜色，中间透明
                borderTexture.SetPixel(x, y, isBorder ? borderColor : new Color(0, 0, 0, 0));
            }
        }

        // 应用像素更改
        borderTexture.Apply();

        // 创建精灵并应用到Image
        Rect rect = new Rect(0, 0, width, height);
        Vector2 pivot = new Vector2(0.5f, 0.5f);
        Sprite sprite = Sprite.Create(borderTexture, rect, pivot);
        image.sprite = sprite;
        image.type = Image.Type.Simple;
        image.preserveAspect = false;
    }

    void SetupWorldSpaceCanvas()
    {
        // 获取或创建Canvas
        canvas = GetComponentInParent<Canvas>();

        if (canvas == null)
        {
            GameObject canvasObj = new GameObject("OVRBorderCanvas");
            canvas = canvasObj.AddComponent<Canvas>();
            transform.SetParent(canvasObj.transform, false);
        }

        // 关键设置
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 1000; // 确保在其他物体前面

        // 添加CanvasScaler
        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler == null)
        {
            scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        }
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        // 添加GraphicRaycaster
        if (canvas.GetComponent<GraphicRaycaster>() == null)
        {
            canvas.gameObject.AddComponent<GraphicRaycaster>();
        }

        // 设置边框尺寸和位置
        rectTransform.sizeDelta = borderSize;
        rectTransform.pivot = new Vector2(0.5f, 0.5f);
        rectTransform.localScale = Vector3.one * 0.001f;
    }

    void SetupOVRCamera()
    {
        // 查找OVRCameraRig
        if (ovrCameraRig == null)
        {
            ovrCameraRig = FindObjectOfType<OVRCameraRig>();
        }

        if (ovrCameraRig != null)
        {
            centerEyeAnchor = ovrCameraRig.centerEyeAnchor;
        }
        else
        {
            Debug.LogError("未找到OVRCameraRig组件！请确保场景中存在OVRCameraRig");
        }
    }

    void LateUpdate()
    {
        if (centerEyeAnchor != null)
        {
            // 保持在相机前方
            transform.position = centerEyeAnchor.position +
                               centerEyeAnchor.forward * distanceFromCamera;

            // 面向相机
            transform.rotation = Quaternion.LookRotation(transform.position - centerEyeAnchor.position);
        }
    }

    void OnDrawGizmos()
    {
        if (centerEyeAnchor != null)
        {
            Gizmos.color = Color.yellow;
            Vector3 borderPosition = centerEyeAnchor.position + centerEyeAnchor.forward * distanceFromCamera;
            Gizmos.DrawWireSphere(borderPosition, 0.1f);
        }
    }

    // 清理纹理资源
    void OnDestroy()
    {
        if (borderTexture != null)
        {
            Destroy(borderTexture);
        }
    }
}
