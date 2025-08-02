Shader "PRT/prt_Lit"
{
	Properties
	{
		// Specular vs Metallic workflow
		[HideInInspector] _WorkflowMode("WorkflowMode", Float) = 1.0

		[MainTexture] _BaseMap("Albedo", 2D) = "white" {}
		[MainColor] _BaseColor("Color", Color) = (1,1,1,1)

		_Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.5

		_Smoothness("Smoothness", Range(0.0, 1.0)) = 0.5
		_GlossMapScale("Smoothness Scale", Range(0.0, 1.0)) = 1.0
		_SmoothnessTextureChannel("Smoothness texture channel", Float) = 0

		_Metallic("Metallic", Range(0.0, 1.0)) = 0.0
		_MetallicGlossMap("Metallic", 2D) = "white" {}

		_SpecColor("Specular", Color) = (0.2, 0.2, 0.2)
		_SpecGlossMap("Specular", 2D) = "white" {}

		[ToggleOff] _SpecularHighlights("Specular Highlights", Float) = 1.0
		[ToggleOff] _EnvironmentReflections("Environment Reflections", Float) = 1.0

		_BumpScale("Scale", Float) = 1.0
		_BumpMap("Normal Map", 2D) = "bump" {}

		_OcclusionStrength("Strength", Range(0.0, 1.0)) = 1.0
		_OcclusionMap("Occlusion", 2D) = "white" {}

		_EmissionColor("Color", Color) = (0,0,0)
		_EmissionMap("Emission", 2D) = "white" {}

		// Blending state
		[HideInInspector] _Surface("__surface", Float) = 0.0
		[HideInInspector] _Blend("__blend", Float) = 0.0
		[HideInInspector] _AlphaClip("__clip", Float) = 0.0
		[HideInInspector] _SrcBlend("__src", Float) = 1.0
		[HideInInspector] _DstBlend("__dst", Float) = 0.0
		[HideInInspector] _ZWrite("__zw", Float) = 1.0
		[HideInInspector] _Cull("__cull", Float) = 2.0

		_ReceiveShadows("Receive Shadows", Float) = 1.0
			// Editmode props
			[HideInInspector] _QueueOffset("Queue offset", Float) = 0.0

			// ObsoleteProperties
			[HideInInspector] _MainTex("BaseMap", 2D) = "white" {}
			[HideInInspector] _Color("Base Color", Color) = (1, 1, 1, 1)
			[HideInInspector] _GlossMapScale("Smoothness", Float) = 0.0
			[HideInInspector] _Glossiness("Smoothness", Float) = 0.0
			[HideInInspector] _GlossyReflections("EnvironmentReflections", Float) = 0.0
	}

	SubShader
	{
		// Universal Pipeline tag is required. If Universal render pipeline is not set in the graphics settings
		// this Subshader will fail. One can add a subshader below or fallback to Standard built-in to make this
		// material work with both Universal Render Pipeline and Builtin Unity Pipeline
		Tags{"RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True"}
		LOD 300

		// ------------------------------------------------------------------
		//  Forward pass. Shades all light in a single pass. GI + emission + Fog
	//	Pass
	//	{
	//	// Lightmode matches the ShaderPassName set in UniversalRenderPipeline.cs. SRPDefaultUnlit and passes with
	//	// no LightMode tag are also rendered by Universal Render Pipeline
	//	Name "ForwardLit"
	//	Tags{"LightMode" = "UniversalForward"}

	//	Blend[_SrcBlend][_DstBlend]
	//	ZWrite[_ZWrite]
	//	Cull[_Cull]

	//	HLSLPROGRAM
	//	// Required to compile gles 2.0 with standard SRP library
	//	// All shaders must be compiled with HLSLcc and currently only gles is not using HLSLcc by default
	//	#pragma prefer_hlslcc gles
	//	#pragma exclude_renderers d3d11_9x
	//	#pragma target 2.0

	//	// -------------------------------------
	//	// Material Keywords
	//	#pragma shader_feature _NORMALMAP
	//	#pragma shader_feature _ALPHATEST_ON
	//	#pragma shader_feature _ALPHAPREMULTIPLY_ON
	//	#pragma shader_feature _EMISSION
	//	#pragma shader_feature _METALLICSPECGLOSSMAP
	//	#pragma shader_feature _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
	//	#pragma shader_feature _OCCLUSIONMAP

	//	#pragma shader_feature _SPECULARHIGHLIGHTS_OFF
	//	#pragma shader_feature _ENVIRONMENTREFLECTIONS_OFF
	//	#pragma shader_feature _SPECULAR_SETUP
	//	#pragma shader_feature _RECEIVE_SHADOWS_OFF

	//	// -------------------------------------
	//	// Universal Pipeline keywords
	//	#pragma multi_compile _ _MAIN_LIGHT_SHADOWS
	//	#pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
	//	#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
	//	#pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
	//	#pragma multi_compile _ _SHADOWS_SOFT
	//	#pragma multi_compile _ _MIXED_LIGHTING_SUBTRACTIVE

	//	// -------------------------------------
	//	// Unity defined keywords
	//	#pragma multi_compile _ DIRLIGHTMAP_COMBINED
	//	#pragma multi_compile _ LIGHTMAP_ON
	//	#pragma multi_compile_fog

	//	//--------------------------------------
	//	// GPU Instancing
	//	#pragma multi_compile_instancing

	//	#pragma vertex LitPassVertex
	//	#pragma fragment LitPassFragment

	//	#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
	//	#include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
	//	
	//	ENDHLSL
	//}
		Pass
		{

			Tags{"LightMode" = "UniversalForward"}

			ZWrite On
			ZTest LEqual
			Cull Back
			HLSLPROGRAM
			#pragma target 3.0


			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
			#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
			#pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
			#pragma multi_compile _ _SHADOWS_SOFT
			#pragma multi_compile _ _MIXED_LIGHTING_SUBTRACTIVE
			#pragma multi_compile _ _PRT
		    #pragma multi_compile _ _SH _HL2
			#pragma vertex Vert
			#pragma fragment Fragment

			#pragma multi_compile_instancing

            #define THIRD_BAND

			#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
			#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/EntityLighting.hlsl"
			#include "colored_wall.hlsl"
			#include "common/paral_shadow.hlsl"
			#include "common/light.hlsl"
			struct Attributes {
				float4 positionOS   : POSITION;
				float3 normalOS     : NORMAL;
				float4 tangentOS    : TANGENT;
				float2 texcoord     : TEXCOORD0;
				float2 lightmapUV   : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings
			{
				float2 uv                       : TEXCOORD0;
				DECLARE_LIGHTMAP_OR_SH(lightmapUV, vertexSH, 1);


				float3 positionWS               : TEXCOORD2;


				float3 normalWS                 : TEXCOORD3;
#ifdef _NORMALMAP
				float4 tangentWS                : TEXCOORD4;    // xyz: tangent, w: sign
#endif
				float3 viewDirWS                : TEXCOORD5;

				half4 fogFactorAndVertexLight   : TEXCOORD6; // x: fogFactor, yzw: vertex light

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
				float4 shadowCoord              : TEXCOORD7;
#endif

				float4 positionCS               : SV_POSITION;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};


			float3 light_intensity;
			float3 light_position;
			float3 light_direction;
			float  light_cutOff;

			float3 ambient_intensity;
			float3 ambient_position;

			float sky_intensity;
			float3 sky_direction;
			float3 sky_color;

			bool sh;
			float sh_shift;

            

			Varyings Vert(Attributes input)
			{
				Varyings output = (Varyings)0;

				UNITY_SETUP_INSTANCE_ID(input);
				UNITY_TRANSFER_INSTANCE_ID(input, output);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

				VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);

				// normalWS and tangentWS already normalize.
				// this is required to avoid skewing the direction during interpolation
				// also required for per-vertex lighting and SH evaluation
				VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);
				float3 viewDirWS = GetCameraPositionWS() - vertexInput.positionWS;
				half3 vertexLight = VertexLighting(vertexInput.positionWS, normalInput.normalWS);
				half fogFactor = ComputeFogFactor(vertexInput.positionCS.z);

				output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);

				// already normalized from normal transform to WS.
				output.normalWS = normalInput.normalWS;
				output.viewDirWS = viewDirWS;
#ifdef _NORMALMAP
				real sign = input.tangentOS.w * GetOddNegativeScale();
				output.tangentWS = half4(normalInput.tangentWS.xyz, sign);
#endif

				OUTPUT_LIGHTMAP_UV(input.lightmapUV, unity_LightmapST, output.lightmapUV);
				OUTPUT_SH(output.normalWS.xyz, output.vertexSH);

				output.fogFactorAndVertexLight = half4(fogFactor, vertexLight);
				output.positionWS = vertexInput.positionWS;


#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
				output.shadowCoord = GetShadowCoord(vertexInput);
#endif

				output.positionCS = vertexInput.positionCS;

				return output;
			}

			sampler3D SH_volume0;//Ar
			sampler3D SH_volume1; //Ag
			sampler3D SH_volume2; //Ab
			sampler3D SH_volume3; //Br
			sampler3D SH_volume4; //Bg
			sampler3D SH_volume5; //Bb
			sampler3D SH_volume6; //C 

			float3 scene_position;
			float3 scene_size;

			float min3(float3 v) {
				return min(min(v.x, v.y), v.z);
			}

			float3 SH(float4 N, float3 Pos)
			{
				

				float3 SHCoord = (Pos - (scene_position)) / scene_size; //[0, 1]

				 float4 Ar = tex3D(SH_volume0,SHCoord);
				 float4 Ag = tex3D(SH_volume1, SHCoord);
				 float4 Ab = tex3D(SH_volume2, SHCoord);

				float3 res = SHEvalLinearL0L1(N, Ar, Ag, Ab);
                #ifdef THIRD_BAND
				 float4 Br = tex3D(SH_volume3, SHCoord);
				 float4 Bg = tex3D(SH_volume4, SHCoord);
				 float4 Bb = tex3D(SH_volume5, SHCoord);
				 float4 C = tex3D(SH_volume6, SHCoord);
				 res += SHEvalLinearL2(N, Br, Bg, Bb, C);
                #endif

				 return res;
			 }


			float3 AmbientLight(float4 N, float3 Pos) {
				float3 nSquared = N.xyz * N.xyz;
				int3 isNegative = (N.xyz < 0.0);
				float3 color = nSquared.x*SH(float4(isNegative.x,0,0,1.0), Pos)
					+ nSquared.y*SH(float4(0, isNegative.y,0, 1.0), Pos )
					+ nSquared.z*SH(float4(0, 0, isNegative.z, 1.0), Pos);
				return color;

			}


			void InitializeInputData(Varyings input, half3 normalTS, out InputData inputData)
			{
				inputData = (InputData)0;

#if defined(REQUIRES_WORLD_SPACE_POS_INTERPOLATOR)
				inputData.positionWS = input.positionWS;
#endif

				half3 viewDirWS = SafeNormalize(input.viewDirWS);
#ifdef _NORMALMAP
				float sgn = input.tangentWS.w;      // should be either +1 or -1
				float3 bitangent = sgn * cross(input.normalWS.xyz, input.tangentWS.xyz);
				inputData.normalWS = TransformTangentToWorld(normalTS, half3x3(input.tangentWS.xyz, bitangent.xyz, input.normalWS.xyz));
#else
				inputData.normalWS = input.normalWS;
#endif

				inputData.normalWS = NormalizeNormalPerPixel(inputData.normalWS);
				inputData.viewDirectionWS = viewDirWS;

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
				inputData.shadowCoord = input.shadowCoord;
#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
				inputData.shadowCoord = TransformWorldToShadowCoord(inputData.positionWS);
#else
				inputData.shadowCoord = float4(0, 0, 0, 0);
#endif

				inputData.fogCoord = input.fogFactorAndVertexLight.x;
				inputData.vertexLighting = input.fogFactorAndVertexLight.yzw;
				inputData.bakedGI = SAMPLE_GI(input.lightmapUV, input.vertexSH, inputData.normalWS);
			}


			void InitializeStandardLitSurfaceData0(float2 uv, out SurfaceData outSurfaceData)
			{
				half4 BaseColor = half4(0.5, 0.5, 0.5, 1.0);
				half4 albedoAlpha = SampleAlbedoAlpha(uv, TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap));
				outSurfaceData.alpha = Alpha(albedoAlpha.a, BaseColor, _Cutoff);

				half4 specGloss = SampleMetallicSpecGloss(uv, albedoAlpha.a);
				outSurfaceData.albedo = albedoAlpha.rgb * BaseColor.rgb;

#if _SPECULAR_SETUP
				outSurfaceData.metallic = 1.0h;
				outSurfaceData.specular = specGloss.rgb;
#else
				outSurfaceData.metallic = specGloss.r;
				outSurfaceData.specular = half3(0.0h, 0.0h, 0.0h);
#endif

				outSurfaceData.smoothness = specGloss.a;
				outSurfaceData.normalTS = SampleNormal(uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale);
				outSurfaceData.occlusion = SampleOcclusion(uv);
				outSurfaceData.emission = SampleEmission(uv, _EmissionColor.rgb, TEXTURE2D_ARGS(_EmissionMap, sampler_EmissionMap));
			}


			 half4 Fragment(Varyings input) :SV_Target
			 {
				 UNITY_SETUP_INSTANCE_ID(input);
				 UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

				 CastLight light;
				 PointLight ambient;
				 ParalLight sky;
				 light.intensity = light_intensity;
				 light.position = light_position;
				 light.direction = light_direction;
				 light.cutOff = light_cutOff;

				 ambient.intensity = ambient_intensity;
				 ambient.position = ambient_position;
				 sky.intensity = sky_intensity;
				 sky.direction = sky_direction;
				 sky.color = sky_color;
				 float3 rad = float3(0, 0, 0);
				 float3 N = normalize(input.normalWS);
				 float3 tpWS = input.positionWS;
				 float4 shadowPos = TransformWorldToShadowCoord(input.positionWS);
				 float shadow = MainLightRealtimeShadow(shadowPos);
				
				 rad += (shadow) * Eval_ParalLight(sky, N);
				 if (sh) {
#if defined(_HL2)
					 rad += AmbientLight(float4(N, 1), tpWS + sh_shift * N) / PI;
#else
					 rad += SH(float4(N, 1), tpWS + sh_shift * N) / PI;
#endif
				 }
				 SurfaceData surfaceData;
				 InitializeStandardLitSurfaceData0(input.uv, surfaceData);	
#if defined(_PRT)
				 float3 color = surfaceData.albedo*rad;
#else
				 float3 color = surfaceData.albedo*(shadow+0.1);
#endif
				 
				
				 //color = color / (color + float3(1.0,1.0,1.0));
				 //color = pow(color, float3(0.454545, 0.454545, 0.454545));
				 return half4(color, 1.0);

			 }

			 ENDHLSL
		 }

		Pass
		{
			Name "ShadowCaster"
			Tags{"LightMode" = "ShadowCaster"}

			ZWrite On
			ZTest LEqual
			ColorMask 0
			Cull[_Cull]

			HLSLPROGRAM
			// Required to compile gles 2.0 with standard srp library
			#pragma prefer_hlslcc gles
			#pragma exclude_renderers d3d11_9x
			#pragma target 2.0

			// -------------------------------------
			// Material Keywords
			#pragma shader_feature _ALPHATEST_ON

			//--------------------------------------
			// GPU Instancing
			#pragma multi_compile_instancing
			#pragma shader_feature _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A

			#pragma vertex ShadowPassVertex
			#pragma fragment ShadowPassFragment

			#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
			ENDHLSL
		}

		Pass
		{
			Name "DepthOnly"
			Tags{"LightMode" = "DepthOnly"}

			ZWrite On
			ColorMask 0
			Cull[_Cull]

			HLSLPROGRAM
			// Required to compile gles 2.0 with standard srp library
			#pragma prefer_hlslcc gles
			#pragma exclude_renderers d3d11_9x
			#pragma target 2.0

			#pragma vertex DepthOnlyVertex
			#pragma fragment DepthOnlyFragment

			// -------------------------------------
			// Material Keywords
			#pragma shader_feature _ALPHATEST_ON
			#pragma shader_feature _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A

			//--------------------------------------
			// GPU Instancing
			#pragma multi_compile_instancing

			#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
			ENDHLSL
		}

		// This pass it not used during regular rendering, only for lightmap baking.
		Pass
		{
			Name "Meta"
			Tags{"LightMode" = "Meta"}

			Cull Off

			HLSLPROGRAM
		// Required to compile gles 2.0 with standard srp library
		#pragma prefer_hlslcc gles
		#pragma exclude_renderers d3d11_9x

		#pragma vertex UniversalVertexMeta
		#pragma fragment UniversalFragmentMeta

		#pragma shader_feature _SPECULAR_SETUP
		#pragma shader_feature _EMISSION
		#pragma shader_feature _METALLICSPECGLOSSMAP
		#pragma shader_feature _ALPHATEST_ON
		#pragma shader_feature _ _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A

		#pragma shader_feature _SPECGLOSSMAP

		#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
		#include "Packages/com.unity.render-pipelines.universal/Shaders/LitMetaPass.hlsl"

		ENDHLSL
	}
		Pass
		{
			Name "Universal2D"
			Tags{ "LightMode" = "Universal2D" }

			Blend[_SrcBlend][_DstBlend]
			ZWrite[_ZWrite]
			Cull[_Cull]

			HLSLPROGRAM
			// Required to compile gles 2.0 with standard srp library
			#pragma prefer_hlslcc gles
			#pragma exclude_renderers d3d11_9x

			#pragma vertex vert
			#pragma fragment frag
			#pragma shader_feature _ALPHATEST_ON
			#pragma shader_feature _ALPHAPREMULTIPLY_ON

			#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/Universal2D.hlsl"
			ENDHLSL
		}

		Pass
		{
			Name "GBuffer"
			ZWrite On
			ZTest LEqual
			Tags { "LightMode" = "UniversalForward" }

			HLSLPROGRAM
			#pragma target 3.0
			#pragma vertex Vert
			#pragma fragment Fragment
			#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"



			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float4 tangentOS    : TANGENT;
				float2 texcoord     : TEXCOORD0;

			};

			struct Varyings
			{
				float4 ClipPos : SV_POSITION;
				float2 uv                      : TEXCOORD0;
				float3 PositionWS              : TEXCOORD1;
				float3 NormalWS                : TEXCOORD2;
				float4 FragPosLightSpace                : TEXCOORD3;
			};


			//float4x4 model;
			float4x4 pv;

			float4x4 lightSpaceMatrix;


			Varyings Vert(Attributes input)
			{
				Varyings o = (Varyings)0;


				VertexPositionInputs Attributes = GetVertexPositionInputs(input.positionOS.xyz);
				VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS);

				o.PositionWS = Attributes.positionWS;
				o.NormalWS = normalInput.normalWS;
				o.FragPosLightSpace = mul(Attributes.positionWS,lightSpaceMatrix);
				o.uv = input.texcoord;
				o.ClipPos = Attributes.positionCS;
				return o;
			}

			void Fragment(Varyings input,uint primitiveID:SV_PrimitiveID,
				out float3 outPosition : SV_Target0,
				out float3 outNormal : SV_Target1,
				out half3 outColor : SV_Target2,
				out float  outPrimitiveID : SV_Target3
			)
			{
				outPosition = input.PositionWS;
				outNormal = input.NormalWS;
				SurfaceData surfaceData;
				InitializeStandardLitSurfaceData(input.uv, surfaceData);
				outColor = surfaceData.albedo;
				outPrimitiveID = primitiveID;

			}

				ENDHLSL
			}
		}
	FallBack "Hidden/Universal Render Pipeline/FallbackError"
	CustomEditor "UnityEditor.Rendering.Universal.ShaderGUI.LitShader"
}
