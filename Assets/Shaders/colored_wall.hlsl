
//hack 
float3 get_albedo(float3 pos)
{
	float  albedos[3] = { 0.4,0.4,0.4 };
    if(pos.x < -5.9&&pos.x>-6.5){
		albedos[0] = 0.1;
		albedos[1] = 0.1;
		albedos[2] = 0.1;
		int id = (int(pos.y / 6 + 100) + int(pos.z / 6 + 100)) % 3;

		albedos[id] += 0.7;
    }
    return float3(albedos[0],albedos[1], albedos[2]);
}
