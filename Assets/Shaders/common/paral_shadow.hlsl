
TEXTURE2D_SHADOW(_ShadowmapTexture);
SAMPLER_CMP(sampler_ShadowmapTexture);
float4x4 _ShadowMatrixs[5];
float4      _ShadowSplitSpheres0;
float4      _ShadowSplitSpheres1;
float4      _ShadowSplitSpheres2;
float4      _ShadowSplitSpheres3;
float4      _ShadowSplitSphereRadii;
half4       _ShadowOffset0;
half4       _ShadowOffset1;
half4       _ShadowOffset2;
half4       _ShadowOffset3;
half4       _ShadowParams;  // (x: shadowStrength, y: 1.0 if soft shadows, 0.0 otherwise)
float4      _ShadowmapSize; // (xy: 1/width and 1/height, zw: width and height)


half ComputeCascadeIndex_(float3 positionWS)
{
	float3 fromCenter0 = positionWS - _ShadowSplitSpheres0.xyz;
	float3 fromCenter1 = positionWS - _ShadowSplitSpheres1.xyz;
	float3 fromCenter2 = positionWS - _ShadowSplitSpheres2.xyz;
	float3 fromCenter3 = positionWS - _ShadowSplitSpheres3.xyz;
	float4 distances2 = float4(dot(fromCenter0, fromCenter0), dot(fromCenter1, fromCenter1), dot(fromCenter2, fromCenter2), dot(fromCenter3, fromCenter3));

	half4 weights = half4(distances2 < _ShadowSplitSphereRadii);
	weights.yzw = saturate(weights.yzw - weights.xyz);

	return 4 - dot(weights, half4(4, 3, 2, 1));
}

float ShadowCalculate(float3 position) {
	half cascadeIndex = ComputeCascadeIndex_(position);
	float4 shadowPos = mul(_ShadowMatrixs[cascadeIndex], float4(position, 1.0));
	float shadow= SAMPLE_TEXTURE2D_SHADOW(_ShadowmapTexture, sampler_ShadowmapTexture, shadowPos.xyz);
	return shadow;
}


//uniform sampler2D shadowMap;
Texture2D<float> shadowMap;
SamplerState sampler_shadowMap;
float ShadowCalculation(float4 fragPosLightSpace,  float3 lightDir,  float3 normal)
{
    // perform perspective divide
    float3 projCoords = fragPosLightSpace.xyz / fragPosLightSpace.w;
    // transform to [0,1] range
    projCoords = projCoords * 0.5 + 0.5;
	projCoords.x = projCoords.x*0.5;
    // get closest depth value from light's perspective (using [0,1] range fragPosLight as coords)
    float closestDepth = shadowMap.SampleLevel(sampler_shadowMap,projCoords.xy,0).r;
    // get depth of current fragment from light's perspective
    float currentDepth = projCoords.z;
    // calculate bias (based on depth map resolution and slope)
    float bias = 0.1*max(0.05 * (1.0 - dot(normal, lightDir)), 0.005);
    // check whether current frag pos is in shadow
    float shadow = currentDepth - bias > closestDepth  ? 1.0 : 0.0;
    // PCF
    // float shadow = 0.0;
    // vec2 texelSize = 1.0 / textureSize(shadowMap, 0);
    // for(int x = -1; x <= 1; ++x)
    // {
    //     for(int y = -1; y <= 1; ++y)
    //     {
    //         float pcfDepth = texture(shadowMap, projCoords.xy + vec2(x, y) * texelSize).r; 
    //         shadow += currentDepth - bias > pcfDepth  ? 1.0 : 0.0;        
    //     }    
    // }
    // shadow /= 9.0;
    
    // keep the shadow at 0.0 when outside the far_plane region of the light's frustum.
    if(projCoords.z > 1.0)
        shadow = 0.0;
        
    return shadow;
}