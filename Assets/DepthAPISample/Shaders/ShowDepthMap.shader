Shader "Unlit/ShowDepthMap"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 100

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "UnityCG.cginc"
            
            Texture2DArray_half _PreprocessedEnvironmentDepthTexture;
            SamplerState sampler_PreprocessedEnvironmentDepthTexture;
            Texture2DArray_half _EnvironmentDepthTexture;
            SamplerState sampler_EnvironmentDepthTexture;

            // 视场角缩放参数（控制裁剪范围）
            float _FOVScaleX;
            float _FOVScaleY;

            struct Attribures
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Interpolators
            {
                float2 uv : TEXCOORD0;                
                float4 vertex : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;            

            Interpolators vert (Attribures v)
            {
                Interpolators o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Interpolators, o);
                
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);                
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); 
                return o;
            }
            
            fixed4 frag (Interpolators i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                // 1. 计算裁剪后的UV：将深度图的中心区域映射到Quad（去除边缘多余部分）
                // 原理：UV从[0,1]范围缩放至[ (1-FOVScale)/2, 1-(1-FOVScale)/2 ]，保留中心区域
                float2 clippedUV = 0.5 + (i.uv - 0.5) * float2(_FOVScaleX, _FOVScaleY);
                // 2. 超出裁剪范围的像素设为透明（可选，用于标记裁剪区域）
                if (clippedUV.x < 0 || clippedUV.x > 1 || clippedUV.y < 0 || clippedUV.y > 1)
                {
                    return fixed4(0, 0, 0, 0); // 裁剪区域透明
                }
                // 3. 用裁剪后的UV采样深度图
                float3 uv = float3(clippedUV, 0); // 0=左眼，1=右眼
                fixed4 col = _PreprocessedEnvironmentDepthTexture.Sample(sampler_PreprocessedEnvironmentDepthTexture, uv);
                // 若使用原始深度图：
                // fixed4 col = _EnvironmentDepthTexture.Sample(sampler_EnvironmentDepthTexture, uv);

                col.a = 1;
                return col;
                // float3 uv = float3(i.uv, 0);//just show one texture so we don't get eye strain
                // fixed4 col = _PreprocessedEnvironmentDepthTexture.Sample(sampler_PreprocessedEnvironmentDepthTexture, uv);
                // //Uncomment the line below and comment the line above to change between the preprocessed depth texture and the raw depth texture
                // //fixed4 col = _EnvironmentDepthTexture.Sample(sampler_EnvironmentDepthTexture, uv);
                // col.a = 1;
                // return col;
            }
            ENDCG
        }
    }
}
