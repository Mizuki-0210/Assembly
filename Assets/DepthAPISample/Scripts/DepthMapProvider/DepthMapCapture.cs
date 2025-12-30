using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

public class DepthMapCapture : MonoBehaviour
{
    [Header("基础配置")]
    [Tooltip("挂载ShowDepthMap Shader的Quad（必须赋值）")]
    public GameObject depthQuad;
    [Tooltip("输出分辨率设置（支持任意正整数尺寸）")]
    public Vector2Int outputResolution = new(640, 480); // 默认值，可在Inspector修改

    [Header("可视化参数")]
    [Range(0, 1)] public float brightness = 0.3f;
    [Range(1, 10)] public float contrast = 4f;
    public bool usePseudoColor = true;

    [Header("Debug开关")]
    public bool showDebugLogs = true; // 是否显示Debug日志
    public bool drawCameraFrustum = true; // 是否在Scene视图绘制相机视野

    // 核心资源
    private Camera _captureCam;
    private RenderTexture _rt;
    private Texture2D _rawTex;
    private Texture2D _visualTex;
    private MeshRenderer _quadRenderer;
    private Material _quadMat;

    // 动态计算目标宽高比（基于outputResolution）
    private float _targetAspect => (float)outputResolution.x / outputResolution.y;
    // 标记各环节状态
    private bool _isInitSuccess = false;

    private bool isDepthReady;

    // 供发送器调用的深度图接口
    public byte[] GetDepthImageBytes()
    {
        if (!isDepthReady || _rawTex == null)
        {
            Debug.LogWarning("深度图未就绪");
            return null;
        }

        // 刷新深度图并编码为PNG
        CaptureDepth();
        return _rawTex.EncodeToPNG();
    }


    private void Awake()
    {
        LogDebug("=== 开始初始化深度捕获逻辑 ===");

        // 新增：校验分辨率有效性
        if (!IsResolutionValid())
        {
            _isInitSuccess = false;
            LogDebug("=== 初始化失败：分辨率设置无效 ===", true);
            return;
        }

        _isInitSuccess = InitAllResources();
        isDepthReady = _isInitSuccess;
        LogDebug($"=== 初始化完成，状态：{(_isInitSuccess ? "成功" : "失败")}，分辨率：{outputResolution.x}×{outputResolution.y} ===");
    }

    /// <summary>
    /// 校验分辨率是否有效（必须为正整数）
    /// </summary>
    private bool IsResolutionValid()
    {
        if (outputResolution.x <= 0 || outputResolution.y <= 0)
        {
            LogDebug($"【错误】分辨率设置无效：宽和高必须为正数，当前值：{outputResolution.x}×{outputResolution.y}", true);
            return false;
        }

        // 可选：检查是否为2的幂（部分设备优化）
        if (!IsPowerOfTwo(outputResolution.x) || !IsPowerOfTwo(outputResolution.y))
        {
            LogDebug($"【提示】分辨率{outputResolution.x}×{outputResolution.y}不是2的幂，部分设备可能影响性能", false);
        }

        return true;
    }

    /// <summary>
    /// 检查是否为2的幂（辅助方法）
    /// </summary>
    private bool IsPowerOfTwo(int value)
    {
        return value > 0 && (value & (value - 1)) == 0;
    }


    /// <summary>
    /// 初始化所有资源（Quad校验、相机配置、纹理创建）
    /// </summary>
    private bool InitAllResources()
    {
        // 1. 校验Quad及组件
        if (!CheckQuadValid()) return false;
        // 2. 配置捕获相机（适配当前分辨率）
        if (!InitCaptureCamera()) return false;
        // 3. 创建渲染纹理（匹配设置的分辨率）
        if (!InitRenderTextures()) return false;
        // 4. 调整Quad适配当前分辨率
        AdjustQuadToMatchResolution();
        return true;
    }


    /// <summary>
    /// 校验Quad是否有效（组件、材质、Shader）
    /// </summary>
    private bool CheckQuadValid()
    {
        // 校验Quad是否赋值
        if (depthQuad == null)
        {
            LogDebug("【错误】Quad未赋值！请在Inspector拖入目标Quad", true);
            return false;
        }

        // 校验Quad是否有MeshRenderer和Material
        _quadRenderer = depthQuad.GetComponent<MeshRenderer>();
        if (_quadRenderer == null)
        {
            _quadRenderer = depthQuad.AddComponent<MeshRenderer>();
            LogDebug("【警告】Quad缺少MeshRenderer，已自动添加", true);
        }

        _quadMat = _quadRenderer.material;
        if (_quadMat == null)
        {
            LogDebug("【错误】Quad未挂载Material！", true);
            return false;
        }

        // 校验Material的Shader是否为ShowDepthMap
        if (_quadMat.shader == null || _quadMat.shader.name != "Unlit/ShowDepthMap")
        {
            LogDebug($"【错误】Quad的Shader不是ShowDepthMap！当前Shader：{(_quadMat.shader ? _quadMat.shader.name : "Null")}", true);
            return false;
        }

        LogDebug("【成功】Quad校验通过，Shader：Unlit/ShowDepthMap");
        return true;
    }


    /// <summary>
    /// 初始化捕获相机（适配当前分辨率的宽高比）
    /// </summary>
    private bool InitCaptureCamera()
    {
        // 创建相机
        GameObject camObj = new GameObject("DepthCaptureCam");
        camObj.hideFlags = HideFlags.HideAndDontSave;
        _captureCam = camObj.AddComponent<Camera>();
        if (_captureCam == null)
        {
            LogDebug("【错误】创建捕获相机失败！", true);
            return false;
        }

        // 相机基础配置（正交投影，避免透视变形）
        _captureCam.enabled = false;
        _captureCam.clearFlags = CameraClearFlags.SolidColor;
        _captureCam.backgroundColor = Color.black;
        _captureCam.orthographic = true;
        _captureCam.nearClipPlane = 0.1f;
        _captureCam.farClipPlane = 10f;
        _captureCam.cullingMask = 1 << depthQuad.layer; // 只渲染Quad所在层
        _captureCam.targetTexture = null;
        _captureCam.aspect = _targetAspect; // 关键：设置相机宽高比匹配分辨率

        // 计算相机位置（在Quad正前方1米处，正对Quad中心）
        Vector3 quadForward = depthQuad.transform.forward;
        Vector3 camPos = depthQuad.transform.position - quadForward * 1f;
        _captureCam.transform.position = camPos;
        _captureCam.transform.LookAt(depthQuad.transform);

        LogDebug($"【成功】捕获相机初始化完成，位置：{camPos:F2}，朝向：{quadForward:F2}，宽高比：{_targetAspect:F2}");
        return true;
    }


    /// <summary>
    /// 初始化渲染纹理（匹配设置的分辨率）
    /// </summary>
    private bool InitRenderTextures()
    {
        // 创建RenderTexture（使用设置的分辨率）
        _rt = new RenderTexture(outputResolution.x, outputResolution.y, 0, RenderTextureFormat.ARGB32)
        {
            useMipMap = false,
            filterMode = FilterMode.Point, // 点采样：确保像素1:1匹配
            wrapMode = TextureWrapMode.Clamp, // 边缘夹紧：避免重复纹理导致黑边
            antiAliasing = 1, // 关闭抗锯齿：保证分辨率严格匹配
            enableRandomWrite = false
        };

        // 验证RenderTexture是否创建成功
        if (!_rt.IsCreated())
        {
            try
            {
                _rt.Create();
            }
            catch (System.Exception e)
            {
                LogDebug($"【错误】创建RenderTexture失败：{e.Message}，分辨率：{outputResolution.x}×{outputResolution.y}", true);
                return false;
            }
        }

        // 创建用于保存的Texture2D（与设置的分辨率一致）
        _rawTex = new Texture2D(outputResolution.x, outputResolution.y, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        _visualTex = new Texture2D(outputResolution.x, outputResolution.y, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        LogDebug($"【成功】渲染纹理初始化完成，分辨率：{outputResolution.x}×{outputResolution.y}");
        return true;
    }


    /// <summary>
    /// 调整Quad的缩放和纹理UV，确保适配当前分辨率（核心：无黑边）
    /// </summary>
    private void AdjustQuadToMatchResolution()
    {
        // 1. 调整Quad缩放：强制宽高比匹配当前分辨率
        Vector3 currentScale = depthQuad.transform.localScale;
        // 处理高度为0的特殊情况
        float targetHeight = currentScale.y <= 0 ? 1f : currentScale.y;
        float targetWidth = targetHeight * _targetAspect; // 宽 = 高 × 宽高比
        depthQuad.transform.localScale = new Vector3(targetWidth, targetHeight, 1f);
        LogDebug($"【信息】Quad缩放调整为宽高比{_targetAspect:F2}，当前缩放：{depthQuad.transform.localScale:F2}");

        // 2. 调整Quad的UV：确保纹理填满Quad（避免UV偏移导致黑边）
        MeshFilter quadMeshFilter = depthQuad.GetComponent<MeshFilter>();
        if (quadMeshFilter != null && quadMeshFilter.mesh != null)
        {
            // 重置UV为0-1（覆盖整个纹理，无偏移）
            Vector2[] uvs = new Vector2[4]
            {
                new Vector2(0, 0), // 左下
                new Vector2(1, 0), // 右下
                new Vector2(0, 1), // 左上
                new Vector2(1, 1)  // 右上
            };
            quadMeshFilter.mesh.uv = uvs;
            LogDebug("【信息】Quad UV已重置为0-1，确保纹理填满Quad");
        }

        // 3. 调整相机正交大小：确保视野刚好覆盖Quad（无黑边）
        float quadHeight = depthQuad.transform.localScale.y;
        _captureCam.orthographicSize = quadHeight / 2f; // 正交大小 = Quad高度的1/2
        LogDebug($"【信息】相机正交大小调整为：{_captureCam.orthographicSize:F2}（匹配Quad高度）");
    }


    /// <summary>
    /// 核心逻辑：捕获Quad数据→填充纹理→处理可视化
    /// </summary>
    private void CaptureDepth()
    {
        if (!_isInitSuccess)
        {
            LogDebug("【错误】资源未初始化成功，无法捕获！", true);
            return;
        }

        try
        {
            // 1. 渲染Quad到设置分辨率的RenderTexture
            _captureCam.targetTexture = _rt;
            _captureCam.Render(); // 执行渲染
            LogDebug($"【信息】Quad已渲染到RenderTexture（{outputResolution.x}×{outputResolution.y}）");

            // 2. 读取RenderTexture数据到RawTexture（验证是否有有效数据）
            RenderTexture.active = _rt;
            _rawTex.ReadPixels(new Rect(0, 0, outputResolution.x, outputResolution.y), 0, 0);
            _rawTex.Apply();
            RenderTexture.active = null;

            // 验证数据有效性（检查中心点和四角是否全黑）
            if (IsTextureAllBlack(_rawTex))
            {
                LogDebug("【警告】读取的RawTexture全黑！检查Quad是否正常显示深度图", true);
                return;
            }
            LogDebug($"【成功】读取RawTexture数据，中心点颜色：{_rawTex.GetPixel(outputResolution.x / 2, outputResolution.y / 2):F2}");

            // 3. 处理可视化纹理（适配当前分辨率，增强显示）
            ProcessVisualTexture();
        }
        catch (System.Exception e)
        {
            LogDebug($"【错误】捕获保存异常：{e.Message}\n{e.StackTrace}", true);
        }
    }


    /// <summary>
    /// 处理可视化纹理（亮度/对比度增强、伪彩色）
    /// </summary>
    private void ProcessVisualTexture()
    {
        Color[] rawPixels = _rawTex.GetPixels();
        Color[] visualPixels = new Color[rawPixels.Length];

        for (int i = 0; i < rawPixels.Length; i++)
        {
            // 提取深度值（默认R通道，根据Shader调整）
            float depth = rawPixels[i].r;
            // 增强对比度和亮度（确保在0-1范围，避免过暗）
            depth = Mathf.Clamp01(depth * contrast + brightness);

            // 伪彩色/灰度处理
            if (usePseudoColor)
            {
                // 近红→中绿→远蓝（清晰区分深度层次）
                visualPixels[i] = depth <= 0.5f
                    ? Color.Lerp(Color.red, Color.green, depth * 2f)
                    : Color.Lerp(Color.green, Color.blue, (depth - 0.5f) * 2f);
            }
            else
            {
                // 灰度增强（保留原始深度分布）
                visualPixels[i] = new Color(depth, depth, depth, 1f);
            }
        }

        // 应用处理后的像素到可视化纹理（匹配当前分辨率）
        _visualTex.SetPixels(visualPixels);
        _visualTex.Apply();
        LogDebug($"【成功】可视化纹理处理完成（{outputResolution.x}×{outputResolution.y}）");
    }


    /// <summary>
    /// 辅助方法：判断纹理是否全黑（验证数据是否有效）
    /// </summary>
    private bool IsTextureAllBlack(Texture2D tex)
    {
        // 采样5个关键位置：中心点+四角
        Vector2Int center = new(outputResolution.x / 2, outputResolution.y / 2);
        Vector2Int[] samplePoints = new Vector2Int[]
        {
            center,
            new(10, 10),          // 左上（偏移10像素避免边缘）
            new(outputResolution.x-10, 10), // 右上
            new(10, outputResolution.y-10), // 左下
            new(outputResolution.x-10, outputResolution.y-10) // 右下
        };

        // 若所有采样点都是黑色，判定为全黑
        foreach (var point in samplePoints)
        {
            Color c = tex.GetPixel(point.x, point.y);
            if (c.r > 0.01f || c.g > 0.01f || c.b > 0.01f)
            {
                return false; // 有非黑像素，数据有效
            }
        }
        return true;
    }


    /// <summary>
    /// 辅助方法：显示Debug日志（带开关控制）
    /// </summary>
    private void LogDebug(string msg, bool isError = false)
    {
        if (!showDebugLogs) return;
        if (isError)
            Debug.LogError($"[DepthCapture] {msg}");
        else
            Debug.Log($"[DepthCapture] {msg}");
    }


    private void Update()
    {
        LogDebug($"DepthMapCapture update - 当前分辨率：{outputResolution.x}×{outputResolution.y}");
    }


    private void OnDestroy()
    {
        // 安全释放资源（避免内存泄漏）
        if (_rt != null) Destroy(_rt);
        if (_rawTex != null) Destroy(_rawTex);
        if (_visualTex != null) Destroy(_visualTex);
        if (_captureCam != null && _captureCam.gameObject != null) Destroy(_captureCam.gameObject);
        LogDebug("【信息】所有资源已释放");
    }
}
