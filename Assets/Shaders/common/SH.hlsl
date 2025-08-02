#define THIRD_BAND
Texture3D<float4> SH_volume0; //Ar
Texture3D<float4> SH_volume1; //Ag
Texture3D<float4> SH_volume2; //Ab
Texture3D<float4> SH_volume3; //Br
Texture3D<float4> SH_volume4; //Bg
Texture3D<float4> SH_volume5; //Bb
Texture3D<float4> SH_volume6; //C 


float3 scene_size;
float3 scene_position;
float min3(float3 v) {
  return min (min (v.x, v.y), v.z);
}


float3 SH__Irad0(float4 N, float3 Pos)
{
	N = N.zxyw; // openGL to directX

	float3 coord = (Pos - scene_position) / (scene_size); //[0, 1]
	int3 SHCoord = int3(floor(coord*float3(scene_size.x/0.25, scene_size.y / 0.25, scene_size.z / 0.25)));



	const float4 Ar = SH_volume0[SHCoord];
	const float4 Ag = SH_volume1[SHCoord];
	const float4 Ab = SH_volume2[SHCoord];
	float3 x = float3(dot(Ar, N), dot(Ag, N), dot(Ab, N));
	#ifdef THIRD_BAND
	const float4 Br = SH_volume3[SHCoord];
	const float4 Bg = SH_volume4[SHCoord];
	const float4 Bb = SH_volume5[SHCoord];
	const float3 C = SH_volume6[SHCoord].rgb;

	const float4 BN = N.xxyz * N.yzzz;
	x+= float3(dot(Br, BN), dot(Bg, BN), dot(Bb, BN));
	x+= C * (N.x*N.x - N.y*N.y);
    #endif
	// return max(x+0.001*y+0.001*z, float3(0,0,0));
	//return max(x+y+z, float3(0,0,0));
	// const vec3 rad = x+y+z;
	// if (min3(rad)>0) return rad;
	// return vec3(1,0,0);
	return x ;
}



float3 SH_Irad(float4 N, float3 Pos) 
{
    N = N.zxyw; // openGL to directX
    
    float3 coord = (Pos - (-1.0*scene_size)) / (2.0*scene_size); //[0, 1]
	int3 SHCoord = int3(floor(coord*96.0));



    const float4 Ar = SH_volume0[SHCoord];
    const float4 Ag = SH_volume1[SHCoord];
    const float4 Ab = SH_volume2[SHCoord];
    const float4 Br = SH_volume3[SHCoord];
    const float4 Bg = SH_volume4[SHCoord];
	const float4 Bb = SH_volume5[SHCoord];
    const float3 C  = SH_volume6[SHCoord].rgb;

    const float3 x = float3(dot(Ar, N), dot(Ag, N), dot(Ab, N));
    const float4 BN = N.xxyz * N.yzzz;
    const float3 y = float3(dot(Br, BN), dot(Bg, BN), dot(Bb, BN));
    const float3 z = C * (N.x*N.x - N.y*N.y);
    // return max(x+0.001*y+0.001*z, float3(0,0,0));
    //return max(x+y+z, float3(0,0,0));
    // const vec3 rad = x+y+z;
    // if (min3(rad)>0) return rad;
    // return vec3(1,0,0);
	return x + y + z;
}