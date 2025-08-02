using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.GlobalIllumination;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.Universal.Internal;

namespace MPipe
{
    [AddComponentMenu("PRT/PRTManger")]
    [RequireComponent(typeof(PRTData))]
    [RequireComponent(typeof(Volume))]
    public class PRTManger : MonoBehaviour
    {

        public Light MainLight;
        public Mesh SceneMesh;
        public bool Showlightprobe=true;
        public bool SH = true; //prt是否生效
        public bool SampleByHL2 = false;//是否采用HL2采样
        public Shader Brdf_Shader; 
        public Shader SegmentShader;
        public PRTRenderType RenderType;
        public Material PRTScene_Material;

        private bool _hasSetup = false;
        private RenderTexture _brdfLUT;
        private Material _brdfMaterial;
        private Volume _volume;


        private RenderTexture _shadowMap;
        private PRTShadowData _shadowData;

        private bool _isPRTMangerinit = false;

        private LineRenderer _lines; 
        void OnEnable()
        {
            //AssetDatabase.CreateAsset(Instantiate(LightmapSettings.lightProbes), "Assets/lightProbe.asset");
            _volume = GetComponent<Volume>(); 

            _brdfMaterial = new Material(Brdf_Shader);
            _brdfLUT = new RenderTexture(512, 512,0, RenderTextureFormat.ARGBHalf);
            
            _shadowData = new PRTShadowData();
            _hasSetup = false;


           // _lines = GameObject.Find("line").GetComponent<LineRenderer>();
            //_lines.SetPositions(LightProbe.Get_dirs0().ToArray());



            PRTPass.ExecuteAction += RenderScene;
            MainLightShadowCasterPass.AfterRenderShadowmap += ReadShadowmap;


            _isPRTMangerinit = true;
        }

        private void OnDisable()
        {
            Destroy(_brdfMaterial);
            Destroy(_brdfLUT);


            PRTPass.ExecuteAction -= RenderScene;
            MainLightShadowCasterPass.AfterRenderShadowmap -= ReadShadowmap;
            _hasSetup = false;
            _shadowData.Dispose();
            _isPRTMangerinit = false;
        }

        void RenderScene(ScriptableRenderContext context, Camera cam)
        {
            if (!ChekInitStatus() || cam != Camera.main) return;
            if (!_hasSetup)
            {
                _volume.Bake(cam);

                Graphics.Blit(null, _brdfLUT, _brdfMaterial);
                _hasSetup = true;
            }
            _volume.ShowLightprobe(Showlightprobe);

            Render(context);




        }

        void ReadShadowmap(RenderTexture shadowmap,Matrix4x4[] shadowMatrices, Vector4[] SplitSpheres, Vector2Int shadowSize)
        {
            
            if (!ChekInitStatus()) return;
            _shadowMap = shadowmap;
            shadowMatrices.CopyTo(_shadowData.shadowMatrices, 0);
            _shadowData.shadowSize = shadowSize;
            SplitSpheres.CopyTo(_shadowData.shadowSplitSpheres, 0);
        }

        void Render(ScriptableRenderContext context)
        {
            if (_shadowMap == null) return;
            _volume.Relight(MainLight,_shadowMap, _shadowData);
            _volume.Project_sh();


            switch (RenderType)
            {
                case PRTRenderType.Scene:
                    RenderSceneWithSH(context);
                    break;
                case PRTRenderType.SurfelPoint:
                    _volume.ShowSurfelPoint();
                    break;
            }
           
           
        }


        void RenderSceneWithSH(ScriptableRenderContext context)
        {
            bool softShadows = MainLight.shadows == LightShadows.Soft;
            float softShadowsProp = softShadows ? 1.0f : 0.0f;
            Vector4 shadowParams = new Vector4(MainLight.shadowStrength, softShadowsProp, 0.0f, 0.0f);
            Vector4 lightDir = -MainLight.transform.localToWorldMatrix.GetColumn(2);
            float intensity = MainLight.intensity;
            Vector3 color = new Vector3(MainLight.color.r, MainLight.color.g, MainLight.color.b);


            CommandBuffer cmd = CommandBufferPool.Get("SceneSH");
            cmd.EnableShaderKeyword("_PRT");
            cmd.SetGlobalVector("sky_direction", lightDir);
            cmd.SetGlobalVector("sky_color", color);
            cmd.SetGlobalFloat("sky_intensity", intensity);
            cmd.SetGlobalFloat("sh", SH ? 1 : 0);
            if (SampleByHL2)
            {
                cmd.EnableShaderKeyword("_HL2");
            }
            else
            {
                cmd.EnableShaderKeyword("_SH");
            }
           
            _volume.SetSceneParams(cmd);

            context.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);

            //GameObject[] Scenes = GameObject.FindGameObjectsWithTag("Scene");
            //foreach (var o in Scenes)
            //{
            //    for (int k = 0; k < o.transform.childCount; k++)
            //    {

            //        if (o.transform.GetChild(k).GetComponent<MeshRenderer>())
            //        {
            //            var mesh = o.transform.GetChild(k).GetComponent<MeshRenderer>();
            //            Material material = mesh.material;
            //            //material.SetTexture("_ShadowmapTexture", _shadowMap);
            //            //material.SetMatrixArray("_ShadowMatrixs", _shadowData.shadowMatrices);
            //            material.EnableKeyword("_PRT");
            //            material.SetVector("sky_direction", lightDir);
            //            material.SetVector("sky_color", color);
            //            material.SetFloat("sky_intensity", intensity);
            //            material.SetFloat("sh", SH ? 1 : 0);



            //            float invShadowAtlasWidth = 1.0f / _shadowData.shadowSize.x;
            //            float invShadowAtlasHeight = 1.0f / _shadowData.shadowSize.y;
            //            float invHalfShadowAtlasWidth = 0.5f * invShadowAtlasWidth;
            //            float invHalfShadowAtlasHeight = 0.5f * invShadowAtlasHeight;

            //            //material.SetVector("_ShadowSplitSpheres0", _shadowData.shadowSplitSpheres[0]);
            //            //material.SetVector("_ShadowSplitSpheres1", _shadowData.shadowSplitSpheres[1]);
            //            //material.SetVector("_ShadowSplitSpheres2", _shadowData.shadowSplitSpheres[2]);
            //            //material.SetVector("_ShadowSplitSpheres3", _shadowData.shadowSplitSpheres[3]);
            //            //material.SetVector("_ShadowSplitSphereRadii", new Vector4(
            //            //        _shadowData.shadowSplitSpheres[0].w * _shadowData.shadowSplitSpheres[0].w,
            //            //        _shadowData.shadowSplitSpheres[1].w * _shadowData.shadowSplitSpheres[1].w,
            //            //        _shadowData.shadowSplitSpheres[2].w * _shadowData.shadowSplitSpheres[2].w,
            //            //        _shadowData.shadowSplitSpheres[3].w * _shadowData.shadowSplitSpheres[3].w));

            //            //material.SetVector("_ShadowParams", shadowParams);
            //            //material.SetVector("_ShadowmapSize", new Vector4(invShadowAtlasWidth, invShadowAtlasHeight, _shadowData.shadowSize.x, _shadowData.shadowSize.y));
            //            //material.SetVector("_ShadowOffset0", new Vector4(-invHalfShadowAtlasWidth, -invHalfShadowAtlasHeight, 0.0f, 0.0f));
            //            //material.SetVector("_ShadowOffset1", new Vector4(invHalfShadowAtlasWidth, -invHalfShadowAtlasHeight, 0.0f, 0.0f));
            //            //material.SetVector("_ShadowOffset2", new Vector4(-invHalfShadowAtlasWidth, invHalfShadowAtlasHeight, 0.0f, 0.0f));
            //            //material.SetVector("_ShadowOffset3", new Vector4(invHalfShadowAtlasWidth, invHalfShadowAtlasHeight, 0.0f, 0.0f));

            //            _volume.SetMaterialParams(material);
            //        }
            //    }
            //}


            //GameObject probeGroup = GameObject.Find("LightProbeGroup");
            //for (int k = 0; k < probeGroup.transform.childCount; k++)
            //{
            //    GameObject o = probeGroup.transform.GetChild(k).gameObject;
            //    if (o.transform.GetChild(0).GetComponent<MeshRenderer>())
            //    {
            //        var mesh = o.transform.GetChild(0).GetComponent<MeshRenderer>();
            //        _volume.SetMaterialParams(mesh.material);
            //    }
            //}

        }




        bool ChekInitStatus()
        {
            return _isPRTMangerinit && _volume._isInit;
        }

    }
}