Shader "PRT/gbuffer"
{
	Properties
	{
		_MainTex("Texture", 2D) = "white" {}
	}
		SubShader
	{
		Tags { "RenderType" = "Opaque" }
		LOD 100
		ZWrite On
		ZTest LEqual

		Pass
		{

			Tags { "LightMode" = "UniversalForward" }

			HLSLPROGRAM
			#pragma target 3.0
			#pragma vertex Vert
			#pragma fragment Fragment

		    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		    #include "colored_wall.hlsl"
			TEXTURE2D(_LastTexture);       SAMPLER(sampler_LastTexture);

	struct Attributes {
		float4 vertex : POSITION;
		float3 normal : NORMAL;
		
	};

	struct Varyings
	{
		float4 ClipPos : SV_POSITION;
		float3 PosWS              : TEXCOORD0;
		float3 NormalWS                : TEXCOORD1;
		float4 FragPosLightSpace                : TEXCOORD2;
	};


	//float4x4 model;
	float4x4 pv;
	
	float4x4 lightSpaceMatrix;


	Varyings Vert(Attributes v)
	{
		Varyings o = (Varyings)0;


		VertexPositionInputs Attributes = GetVertexPositionInputs(v.vertex);
		VertexNormalInputs normalInput =GetVertexNormalInputs(v.normal);

		o.PosWS = Attributes.positionWS;
		o.NormalWS = normalInput.normalWS;
		o.FragPosLightSpace = mul(Attributes.positionWS,lightSpaceMatrix);
		//o.ClipPos= mul(pv,float4(v.vertex.xyz,1.0));
		o.ClipPos = Attributes.positionCS;
		return o;
	}

	void Fragment(Varyings v,uint primitiveID:SV_PrimitiveID,
	   out float3 outPosition: SV_Target0,
	   out float3 outNormal : SV_Target1,
	   out half3 outColor : SV_Target2,
	   out float  outPrimitiveID : SV_Target3
	)
	{
		outPosition = v.PosWS;
		outNormal = v.NormalWS;
		outColor = get_albedo(v.PosWS);
		outPrimitiveID = primitiveID;
		
	}

			ENDHLSL
		}
	}
}
