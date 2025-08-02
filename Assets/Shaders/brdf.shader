Shader "PRT/brdf"
{
	SubShader
	{
		Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline"}
		LOD 100

		Pass
		{
			Name "Blit"
			ZTest Always
			ZWrite Off
			Cull Off

			HLSLPROGRAM
		// Required to compile gles 2.0 with standard srp library
		#pragma prefer_hlslcc gles
		#pragma exclude_renderers d3d11_9x
		#pragma vertex Vertex
		#pragma fragment Fragment

		#pragma multi_compile _ _LINEAR_TO_SRGB_CONVERSION

		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		#ifdef _LINEAR_TO_SRGB_CONVERSION
		#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
		#endif

		struct Attributes
		{
			float4 positionOS   : POSITION;
			float2 uv           : TEXCOORD0;
			UNITY_VERTEX_INPUT_INSTANCE_ID
		};

		struct Varyings
		{
			half4 positionCS    : SV_POSITION;
			half2 uv            : TEXCOORD0;
			UNITY_VERTEX_OUTPUT_STEREO
		};

		TEXTURE2D(_BlitTex);
		SAMPLER(sampler_BlitTex);

		Varyings Vertex(Attributes input)
		{
			Varyings output;
			UNITY_SETUP_INSTANCE_ID(input);
			UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

			output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
			output.uv = UnityStereoTransformScreenSpaceTex(input.uv);
			return output;
		}


		//const float PI = 3.1415926;
		
		float RadicalInverse_VdC(uint bits)
		{
			bits = (bits << 16u) | (bits >> 16u);
			bits = ((bits & 0x55555555u) << 1u) | ((bits & 0xAAAAAAAAu) >> 1u);
			bits = ((bits & 0x33333333u) << 2u) | ((bits & 0xCCCCCCCCu) >> 2u);
			bits = ((bits & 0x0F0F0F0Fu) << 4u) | ((bits & 0xF0F0F0F0u) >> 4u);
			bits = ((bits & 0x00FF00FFu) << 8u) | ((bits & 0xFF00FF00u) >> 8u);
			return float(bits) * 2.3283064365386963e-10; // / 0x100000000
		}
		// ----------------------------------------------------------------------------
		float2 Hammersley(uint i, uint N)
		{
			return float2(float(i) / float(N), RadicalInverse_VdC(i));
		}
		// ----------------------------------------------------------------------------
		float3 ImportanceSampleGGX(float2 Xi, float3 N, float roughness)
		{
			float a = roughness * roughness;

			float phi = 2.0 * PI * Xi.x;
			float cosTheta = sqrt((1.0 - Xi.y) / (1.0 + (a*a - 1.0) * Xi.y));
			float sinTheta = sqrt(1.0 - cosTheta * cosTheta);

			// from spherical coordinates to cartesian coordinates - halfway vector
			float3 H;
			H.x = cos(phi) * sinTheta;
			H.y = sin(phi) * sinTheta;
			H.z = cosTheta;

			// from tangent-space H vector to world-space sample vector
			float3 up = abs(N.z) < 0.999 ? float3(0.0, 0.0, 1.0) : float3(1.0, 0.0, 0.0);
			float3 tangent = normalize(cross(up, N));
			float3 bitangent = cross(N, tangent);

			float3 sampleVec = tangent * H.x + bitangent * H.y + N * H.z;
			return normalize(sampleVec);
		}
		// ----------------------------------------------------------------------------
		float GeometrySchlickGGX(float NdotV, float roughness)
		{
			// note that we use a different k for IBL
			float a = roughness;
			float k = (a * a) / 2.0;

			float nom = NdotV;
			float denom = NdotV * (1.0 - k) + k;

			return nom / denom;
		}
		// ----------------------------------------------------------------------------
		float GeometrySmith(float3 N, float3 V, float3 L, float roughness)
		{
			float NdotV = max(dot(N, V), 0.0);
			float NdotL = max(dot(N, L), 0.0);
			float ggx2 = GeometrySchlickGGX(NdotV, roughness);
			float ggx1 = GeometrySchlickGGX(NdotL, roughness);

			return ggx1 * ggx2;
		}
		// ----------------------------------------------------------------------------
		float2 IntegrateBRDF(float NdotV, float roughness)
		{
			float3 V;
			V.x = sqrt(1.0 - NdotV * NdotV);
			V.y = 0.0;
			V.z = NdotV;

			float A = 0.0;
			float B = 0.0;

			float3 N = float3(0.0, 0.0, 1.0);

			const uint SAMPLE_COUNT = 1024u;
			for (uint i = 0u; i < SAMPLE_COUNT; ++i)
			{
				// generates a sample vector that's biased towards the
				// preferred alignment direction (importance sampling).
				float2 Xi = Hammersley(i, SAMPLE_COUNT);
				float3 H = ImportanceSampleGGX(Xi, N, roughness);
				float3 L = normalize(2.0 * dot(V, H) * H - V);

				float NdotL = max(L.z, 0.0);
				float NdotH = max(H.z, 0.0);
				float VdotH = max(dot(V, H), 0.0);

				if (NdotL > 0.0)
				{
					float G = GeometrySmith(N, V, L, roughness);
					float G_Vis = (G * VdotH) / (NdotH * NdotV);
					float Fc = pow(1.0 - VdotH, 5.0);

					A += (1.0 - Fc) * G_Vis;
					B += Fc * G_Vis;
				}
			}
			A /= float(SAMPLE_COUNT);
			B /= float(SAMPLE_COUNT);
			return float2(A, B);
		}
		



		float4 Fragment(Varyings input) : SV_Target
		{
			UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
		    float4 col;
			col.xy = IntegrateBRDF(input.uv.x, input.uv.y);
			return col;
		}
		ENDHLSL
	}
	}
}
