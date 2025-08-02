struct CastLight {
    float3 intensity;
    float3 position;  
    float3 direction;
    float cutOff;
};

struct PointLight {
    float3 intensity;
    float3 position;  
};

struct ParalLight {
	float3 color;
    float intensity; 
    float3 direction;
};

float3 Eval_CastLight(const CastLight light, const float3 Pos, const float3 N){
    // check if lighting is inside the spotlight cone
    float3 lightDir = normalize(light.position - Pos);
    float theta = dot(lightDir, normalize(-light.direction)); 
    if(theta > light.cutOff)
    {
        float incoming_cos = max(dot(lightDir, N),0);
        float dist = length(light.position - Pos);
        float softedge = (theta-light.cutOff)/(1-light.cutOff);
        float3 radiance = softedge * light.intensity * incoming_cos / (dist*dist);
        return radiance;
    }
    return float3(0,0,0);
}

float3 Eval_PointLight(const PointLight light, const float3 Pos, const float3 N){
    if (dot(light.intensity, light.intensity) != 0){
        float incoming_cos = max(dot(normalize(light.position - Pos), N),0);
        float dist = length(light.position - Pos);
        float3 radiance = light.intensity * incoming_cos / (dist*dist);
        return radiance;
    }
    return float3(0,0,0);
}

float3 Eval_ParalLight(const ParalLight light, const float3 N){
	
    float NdotL = saturate(dot(light.direction, N));
    return light.color*light.intensity * NdotL;
}
