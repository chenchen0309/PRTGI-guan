using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MPipe
{
    using vec3 = Vector3;
    class SHFunction
    {
        // d directX coord
        public static float SH00(vec3 d)
        {
            return 0.282095f;
        }

        public static float SH1n1(vec3 d)
        {
            return -0.488603f * d.y;
        }

        public static float SH10(vec3 d)
        {
            return 0.488603f * d.z;
        }

        public static float SH1p1(vec3 d)
        {
            return -0.488603f * d.x;
        }

        public static float SH2n2(vec3 d)
        {
            return 1.092548f * d.x * d.y;
        }

        public static float SH2n1(vec3 d)
        {
            return -1.092548f * d.y * d.z;
        }

        public static float SH20(vec3 d)
        {
            //return 0.315392f * (-d.x * d.x - d.y * d.y + 2.0f * d.z * d.z);
            return 0.315392f * (3.0f * d.z * d.z - 1.0f);
        }

        public static float SH2p1(vec3 d)
        {
            return -1.092548f * d.x * d.z;
        }

        public static float SH2p2(vec3 d)
        {
            return 0.546274f * (d.x * d.x - d.y * d.y);
        }

    }

    struct SH9
    {
        public float data_0;
        public float data_1;
        public float data_2;
        public float data_3;
        public float data_4;
        public float data_5;
        public float data_6;
        public float data_7;
        public float data_8;

        //public SH9()
        //{
        //    data[0] = 0;
        //    data[1] = 0;
        //    data[2] = 0;
        //    data[3] = 0;
        //    data[4] = 0;
        //    data[5] = 0;
        //    data[6] = 0;
        //    data[7] = 0;
        //    data[8] = 0;
        //}
        public SH9(Vector3 d)
        { //directX coord
            data_0 = SHFunction.SH00(d);
            data_1 = SHFunction.SH1n1(d);
            data_2 = SHFunction.SH10(d);
            data_3 = SHFunction.SH1p1(d);
            data_4 = SHFunction.SH2n2(d);
            data_5 = SHFunction.SH2n1(d);
            data_6 = SHFunction.SH20(d);
            data_7 = SHFunction.SH2p1(d);
            data_8 = SHFunction.SH2p2(d);
        }
        public void Add(SH9 other)
        {

            data_0 += other.data_0;
            data_1 += other.data_1;
            data_2 += other.data_2;
            data_3 += other.data_3;
            data_4 += other.data_4;
            data_5 += other.data_5;
            data_6 += other.data_6;
            data_7 += other.data_7;
            data_8 += other.data_8;

        }
        public void Multiply(float m)
        {
            data_0 = m * data_0;
            data_1 = m * data_1;
            data_2 = m * data_2;
            data_3 = m * data_3;
            data_4 = m * data_4;
            data_5 = m * data_5;
            data_6 = m * data_6;
            data_7 = m * data_7;
            data_8 = m * data_8;

        }

    };


    public class PRTShadowData
    {
        public Matrix4x4[] shadowMatrices;
        public Vector2Int shadowSize;
        public Vector4[] shadowSplitSpheres;

        public PRTShadowData(bool init = true)
        {
            shadowMatrices = new Matrix4x4[5];
            shadowSize = Vector2Int.zero;
            shadowSplitSpheres = new Vector4[4];
        }
        public void Dispose()
        {
            shadowMatrices = null;
            shadowSplitSpheres = null;
        }
    }


    public enum PRTRenderType
    {
        Scene,
        SurfelPoint
    }

}
