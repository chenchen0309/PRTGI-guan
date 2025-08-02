Shader "PRT/CastLight"
{
	Properties
	{
		_MainTex("Texture", 2D) = "white" {}
	}
		SubShader
	{
		Tags{"RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True"}
		LOD 300
		
		ZWrite On
		ZTest LEqual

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

			#pragma vertex Vert
			#pragma fragment Fragment

		    #pragma multi_compile_instancing

			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
		    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/EntityLighting.hlsl"
		#include "colored_wall.hlsl"
        #include "common/paral_shadow.hlsl"
        #include "common/light.hlsl"
	struct Attributes {
		float4 positionOS : POSITION;
		float3 normalOS : NORMAL;
		UNITY_VERTEX_INPUT_INSTANCE_ID
	};
	struct Varyings
	{
		float4 positionCS : SV_POSITION;
		float3 positionWS : TEXCOORD0;
		float3 normalWS   : TEXCOORD1;
		float4 positionOS                : TEXCOORD2;
		float4 shadowCoord              : TEXCOORD3;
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
		Varyings o = (Varyings)0;
		UNITY_SETUP_INSTANCE_ID(input);
		UNITY_TRANSFER_INSTANCE_ID(input, output);
		UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

		VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS);
		VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS);

		o.positionWS = vertexInput.positionWS;
		o.normalWS = normalInput.normalWS;
		o.positionOS = input.positionOS;
		o.positionCS = vertexInput.positionCS;
		o.shadowCoord = GetShadowCoord(vertexInput);
		return o;
	}

	sampler3D SH_volume0;//Ar
	sampler3D SH_volume1; //Ag
	sampler3D SH_volume2; //Ab
	sampler3D SH_volume3; //Br
	sampler3D SH_volume4; //Bg
	sampler3D SH_volume5; //Bb
	sampler3D SH_volume6; //C 


	float3 scene_size;

	float min3(float3 v) {
		return min(min(v.x, v.y), v.z);
	}

	float3 SH(float4 N, float3 Pos)
	{
		//N = N.zxyw; // openGL to directX

		float3 SHCoord = (Pos - (-1.0*scene_size)) / (2.0*scene_size); //[0, 1]
	
		 float4 Ar = tex3D(SH_volume0,SHCoord);
		 float4 Ag = tex3D(SH_volume1, SHCoord);
		 float4 Ab = tex3D(SH_volume2, SHCoord);
		 float4 Br = tex3D(SH_volume3, SHCoord);
		 float4 Bg = tex3D(SH_volume4, SHCoord);
		 float4 Bb = tex3D(SH_volume5, SHCoord);
		 float4 C =  tex3D(SH_volume6, SHCoord);

		 float3 res = SHEvalLinearL0L1(N, Ar, Ag, Ab);

		// Quadratic polynomials
		res += SHEvalLinearL2(N, Br, Bg, Bb, C);

		return res;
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
		//shadow = shadow > 0.01 ? 1.0 : 0.0;
		//float shadow = ShadowCalculate(input.positionWS);
		rad += (shadow) * Eval_ParalLight(sky, N);
		//rad += Eval_CastLight(light, input.positionWS, N);
		//rad += Eval_PointLight(ambient, input.positionWS, N);
		//if (sh)
			rad += SH(float4(N, 1), tpWS + sh_shift * N) / PI;

		float3 albedo = get_albedo(input.positionOS);

		float3 color = rad;
		
		//// tonemap
		//color = color / (color + float3(1.0,1.0,1.0));
		//// gamma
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

}
}
