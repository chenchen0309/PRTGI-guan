using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MPipe
{
    public class Volume : MonoBehaviour
    {
        private class TetrahedraData
        {
            public int[] indices;
            public Vector3 A;
            public Vector3 B;
            public Vector3 C;
            public Vector3 D;

            public Matrix4x4 m;

            public bool isValid = false;

            public TetrahedraData()
            {
                indices = new int[4];
            }

        }


        enum Dir
        {
            POSITIVE_X,
            NEGATIVE_X,
            POSITIVE_Y,
            NEGATIVE_Y,
            POSITIVE_Z,
            NEGATIVE_Z
        };
        struct Point
        {
            public Vector3 pos;
            public Vector3 norm;
            public Vector3 albedo;

            public Point(Vector3 p, Vector3 n,Vector3 a)
            {
                pos = p;
                norm = n;
                albedo = a;
            }
        };
        struct Cluster_ID
        {
            public int x;
            public int y;
            public int z;
            public int dir;//上下左右前后6个面
            public Cluster_ID(int o1, int o2, int o3, int d)
            {
                x = o1;
                y = o2;
                z = o3;
                dir = d;
            }
        }

        struct Transfer
        {
            public SH9 sh;
            public float x;
            public float y;
            public float z;
        }


        public Shader GBuffer_Shader;
        public ComputeShader Relight_Shader;
        public ComputeShader ProjectSH_Shader;
        public ComputeShader Transfer2volume_Shader;
        [Tooltip("lightProbe")]
        public GameObject Probe;
        public Material Probematerial;
        public float Volume_space = 0.25f;
        public float Probe_space = 4.0f;


        //scene data
        private Vector3 _scene_position;
        private Vector3 _scene_size;
       // private Vector3Int _probe_res;
        private Vector3Int _volume_res;
        private const int Cubemap_res = 64;

        //relight data
        private int _relightKernel;
        private int _projectSHKernel;
        private int _transfer2volumeKernel;
        public float SH_Shift = 0;
        public bool Multi_bounce = true;
        public float Atten = 1;
        public float CastLight_intensity = 100;
        public float CastLight_cut_off = 0.9f;
        public Vector3 CastLight_position = new Vector3(4, 0, 0);


        private const int Num_Sh_Tex = 7;
        private static string[] _sh_tex_name = new string[Num_Sh_Tex]{
        "SH_Ar",
        "SH_Ag",
        "SH_Ab",
        "SH_Br",
        "SH_Bg",
        "SH_Bb",
        "SH_C"
        };
        //private RenderTexture[] _sh_tex;
        private ComputeBuffer[] _sh_buffer;
        private RenderTexture[] _volume_tex;

        private ComputeBuffer _primitive_buffer;
        private ComputeBuffer _rad_buffer;
        private ComputeBuffer _transfer_buffer;
        private ComputeBuffer _ID_buffer;

        //bake data
        private Texture3D _volume_weight0123;
        private Texture3D _volume_weight4567;

        private RenderTexture[] _gBuffer_pos;
        private RenderTexture[] _gBuffer_norm;
        private RenderTexture[] _gBuffer_albedo;
        private RenderTexture[] _gBuffer_ID;
        private RenderTexture _depthTexture;


        private ComputeBuffer _probeRangeBuffer;
        //private Texture3D _probe_range;

        private Material _gbuffer_Material;
        private List<Vector3> _probePositions;
        //private GameObject[] _lightProbes;
        private bool _curProbes_status=true;

        private Dictionary<Cluster_ID, uint> _surfel_ID; //serialized ID
        //Dictionary<uint, Point> _surfel_cluster = new Dictionary<uint, Point>();
        private uint _num_primitive = 0;
        

        private PRTData _SceneData;
        public bool _isInit;

        //test ,delete if pack
        private RenderTexture _surfelPointRT;
        private RenderTexture _surfelPointInitRT;

        void OnEnable()
        {
            //probe ,scene
            _SceneData = GetComponent<PRTData>();
            _probePositions = new List<Vector3>();
            LightProbeGroup unityGroup=GameObject.Find("Light Probe Group").GetComponent<LightProbeGroup>();
            Vector3 []tempPositions= unityGroup.probePositions;
            Vector3 minPositin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 maxPositin = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            for (int i = 0; i < tempPositions.Length; i++)
            {
                maxPositin.x = tempPositions[i].x > maxPositin.x?tempPositions[i].x: maxPositin.x;
                maxPositin.y = tempPositions[i].y > maxPositin.y ? tempPositions[i].y : maxPositin.y;
                maxPositin.z = tempPositions[i].z > maxPositin.z ? tempPositions[i].z : maxPositin.z;

                minPositin.x= tempPositions[i].x < minPositin.x ? tempPositions[i].x : minPositin.x;
                minPositin.y = tempPositions[i].y < minPositin.y ? tempPositions[i].y : minPositin.y;
                minPositin.z = tempPositions[i].z < minPositin.z ? tempPositions[i].z : minPositin.z;
                _probePositions.Add(tempPositions[i]);

            }
            _scene_position = minPositin;
            _scene_size = (maxPositin - minPositin);


            //_probe_res = new Vector3Int(Mathf.CeilToInt((_scene_size.x+1) / Probe_space),
            //   Mathf.CeilToInt((_scene_size.y +1)/ Probe_space),
            //   Mathf.CeilToInt((_scene_size.z+1) / Probe_space));
            _volume_res = new Vector3Int(Mathf.CeilToInt( _scene_size.x / Volume_space),
               Mathf.CeilToInt(_scene_size.y / Volume_space),
               Mathf.CeilToInt( _scene_size.z / Volume_space));





            //_scene_size = _SceneData.Scene_size;
            //_volume_res = new Vector3Int(Mathf.CeilToInt(2.0f * _scene_size.x / Volume_space),
            //   Mathf.CeilToInt(2.0f * _scene_size.y / Volume_space),
            //   Mathf.CeilToInt(2.0f * _scene_size.z / Volume_space));
            //_probe_res = new Vector3Int(Mathf.CeilToInt(2.0f * _scene_size.x / Probe_space),
            //   Mathf.CeilToInt(2.0f * _scene_size.y / Probe_space),
            //   Mathf.CeilToInt(2.0f * _scene_size.z / Probe_space));

            // Vector3 ds = new Vector3(2.0f / _probe_res.x * _scene_size.x, 2.0f / _probe_res.y * _scene_size.y, 2.0f / _probe_res.z * _scene_size.z);
            // int index = 0;
            //_probePositions = new List<Vector3>();
            //_lightProbes = new GameObject[_probe_res.x * _probe_res.y * _probe_res.z];
            //GameObject lightProbeGroup = GameObject.Find("LightProbeGroup");
            //for (int z_i = 0; z_i < _probe_res.z; z_i++)
            //    for (int y_i = 0; y_i < _probe_res.y; y_i++)
            //        for (int x_i = 0; x_i < _probe_res.x; x_i++)
            //        {
            //            Vector3 pos = -_scene_size + new Vector3(ds.x * (x_i + 0.5f), ds.y * (y_i + 0.5f), ds.z * (z_i + 0.5f));
            //            _probePositions.Add(pos);
            //            var instance = Instantiate(Probe.GetComponentInChildren<Transform>().gameObject);
            //            instance.transform.parent = lightProbeGroup.transform;
            //            instance.transform.position = pos;
            //            instance.layer = LayerMask.NameToLayer("PRTProbe");
            //            instance.transform.GetChild(0).GetComponent<MeshRenderer>().material = Probematerial;
            //            for (int k=0;k< instance.transform.childCount;k++)
            //            {
            //                instance.transform.GetChild(k).gameObject.layer = LayerMask.NameToLayer("PRTProbe");
            //            }

            //             _lightProbes[index++] = instance;
            //        }

            //Debug.Log("_lightProbes:" + _lightProbes.Length);

            //bake

            _gbuffer_Material = new Material(GBuffer_Shader);
            _volume_weight0123 = new Texture3D(_volume_res.x, _volume_res.y, _volume_res.z, TextureFormat.RGBAHalf, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point,
                name = "_volume_weight0123"
            };
            _volume_weight4567 = new Texture3D(_volume_res.x, _volume_res.y, _volume_res.z, TextureFormat.RGBAHalf, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "_volume_weight4567"
            };


            _probeRangeBuffer = new ComputeBuffer(1000, sizeof(int) * 2)
            {
                name = "_probe_range"
            };
            //_primitive_tex = new Texture2D(Cubemap_res * 2, Cubemap_res * 2, TextureFormat.RGBAFloat, false);
            //_probe_range = new Texture3D(_probe_res.x, _probe_res.y, _probe_res.z, TextureFormat.RGFloat, false)
            //{
            //    name = "_probe_range"
            //};

            _gBuffer_pos = new RenderTexture[6];
            _gBuffer_norm = new RenderTexture[6];
            _gBuffer_albedo = new RenderTexture[6];
            _gBuffer_ID = new RenderTexture[6];
            for (int i = 0; i < 6; i++)
            {
                _gBuffer_pos[i] = new RenderTexture(Cubemap_res, Cubemap_res, 0, RenderTextureFormat.ARGBFloat)
                {
                    enableRandomWrite = true
                };
                _gBuffer_norm[i] = new RenderTexture(Cubemap_res, Cubemap_res, 0, RenderTextureFormat.ARGBFloat)
                {
                    enableRandomWrite = true
                };
                _gBuffer_albedo[i] = new RenderTexture(Cubemap_res, Cubemap_res, 0, RenderTextureFormat.ARGB32)
                {
                    enableRandomWrite = true
                };

                _gBuffer_ID[i] = new RenderTexture(Cubemap_res, Cubemap_res, 0, RenderTextureFormat.RFloat)
                {
                    enableRandomWrite = true
                };
            }
            _depthTexture = new RenderTexture(Cubemap_res, Cubemap_res, 16, RenderTextureFormat.R16);
            
            _primitive_buffer = new ComputeBuffer(20000, sizeof(float) * 9)
            {
                name = "_primitive_buffer"
            };
            _rad_buffer = new ComputeBuffer(20000, sizeof(float) * 4)
            {
                name = "_rad_buffer"
            };
            float[] datas = new float[20000 * 4];
            _rad_buffer.SetData(datas);
            _surfel_ID = new Dictionary<Cluster_ID, uint>();
            //relight

            _relightKernel = Relight_Shader.FindKernel("Relight");
            _projectSHKernel = ProjectSH_Shader.FindKernel("ProjectSH");
            _transfer_buffer = new ComputeBuffer(300000, sizeof(float) * 12)
            {
                name = "_transfer_buffer"
            };
            _ID_buffer = new ComputeBuffer(300000, sizeof(uint))
            {
                name = "_ID_buffer"
            };

            // _sh_tex = new RenderTexture[Num_Sh_Tex];
            _sh_buffer = new ComputeBuffer[Num_Sh_Tex];
            _volume_tex = new RenderTexture[Num_Sh_Tex];
            RenderTextureDescriptor volumeDesc = new RenderTextureDescriptor
            {
                autoGenerateMips = false,
                bindMS = false,
                colorFormat = RenderTextureFormat.ARGBHalf,
                depthBufferBits = 0,
                dimension = TextureDimension.Tex3D,
                enableRandomWrite = true,
                memoryless = RenderTextureMemoryless.None,
                msaaSamples = 1,
                shadowSamplingMode = ShadowSamplingMode.None,
                useMipMap = false,
                vrUsage = VRTextureUsage.None,
                width = _volume_res.x,
                height = _volume_res.y,
                volumeDepth = _volume_res.z

            };
            for (int i = 0; i < Num_Sh_Tex; i++)
            {
                //_sh_tex[i] = new RenderTexture(volumeDesc)
                //{
                //    width = _probe_res.x,
                //    height = _probe_res.y,
                //    volumeDepth = _probe_res.z,
                //    filterMode = FilterMode.Bilinear,
                //    wrapMode = TextureWrapMode.Clamp,
                //    name = _sh_tex_name[i]
                //};
                //_sh_tex[i].Create();
                //_sh_tex[i].DiscardContents();

                _sh_buffer[i] = new ComputeBuffer(1000, sizeof(float) * 4) {
                    name= "_sh_buffer"
                };



                _volume_tex[i] = new RenderTexture(volumeDesc)
                {
                    width = _volume_res.x,
                    height = _volume_res.y,
                    volumeDepth = _volume_res.z,
                    filterMode = FilterMode.Trilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    name = string.Format("SH_volume{0}", i)
                };
                _volume_tex[i].Create();
                _volume_tex[i].DiscardContents();
            }


            _isInit = true;
           
        }
        void OnDisable()
        {
            _isInit = false;
            for (int i = 0; i < Num_Sh_Tex; i++)
            {
               // Destroy(_sh_tex[i]);
                Destroy(_volume_tex[i]);
            }
           // _sh_tex = null;
            _volume_tex = null;

            _primitive_buffer.Release();
            _rad_buffer.Release();
            _transfer_buffer.Release();
            _ID_buffer.Release();

            //bake data
             Destroy(_volume_weight0123);
             Destroy(_volume_weight4567);
           

            for (int i = 0; i < 6; i++)
            {
                Destroy(_gBuffer_pos[i]);
                Destroy(_gBuffer_norm[i]);
                Destroy(_gBuffer_albedo[i]);
                Destroy(_gBuffer_ID[i]);
            }
            _gBuffer_pos = null;
            _gBuffer_norm = null;
            _gBuffer_albedo = null;
            _gBuffer_ID = null;


            Destroy(_depthTexture);
            //Destroy(_probe_range);
            _probeRangeBuffer.Release();

            Destroy(_gbuffer_Material);
        
            _surfel_ID.Clear();
            _surfel_ID = null;

        }

        public void Bake(Camera cam)
        {
             //PreCompute(cam);
             //VolumeWeights();


            ReadBakeData(); 

        }
       
        //light
        public void Relight(Light light, RenderTexture shadowmap, PRTShadowData shadowData)
        {

            bool softShadows = light.shadows == LightShadows.Soft;
            float softShadowsProp = softShadows ? 1.0f : 0.0f;
            Vector4 shadowParams = new Vector4(light.shadowStrength, softShadowsProp, 0.0f, 0.0f);
            Vector4 lightDir = -light.transform.localToWorldMatrix.GetColumn(2);
            float intensity = light.intensity;
            Vector3 color = new Vector3(light.color.r, light.color.g, light.color.b);



            //int num_probe = _probe_res.x * _probe_res.y * _probe_res.z;

            Relight_Shader.SetVector("light_intensity", new Vector3(1, 1, 1) * CastLight_intensity);
            Relight_Shader.SetVector("light_position", CastLight_position);
            Relight_Shader.SetVector("light_direction", new Vector3(1, 0, 0));
            Relight_Shader.SetFloat("light_cutOff", CastLight_cut_off);
            Relight_Shader.SetVector("ambient_position", new Vector3(0, 0, 0));
            Relight_Shader.SetVector("ambient_intensity", 0.0f * Vector3.one);
            Relight_Shader.SetBool("multi_bounce", Multi_bounce);
            Relight_Shader.SetFloat("atten", Atten);
            Relight_Shader.SetVector("sky_color", color);
            Relight_Shader.SetFloat("sky_intensity", intensity);
            Relight_Shader.SetVector("sky_direction", lightDir);


            //shadow
            Relight_Shader.SetTexture(_relightKernel, "_MainLightShadowmapTexture", shadowmap);
            Relight_Shader.SetMatrixArray("_MainLightWorldToShadow", shadowData.shadowMatrices);
            Relight_Shader.SetVector("_CascadeShadowSplitSpheres0", shadowData.shadowSplitSpheres[0]);
            Relight_Shader.SetVector("_CascadeShadowSplitSpheres1", shadowData.shadowSplitSpheres[1]);
            Relight_Shader.SetVector("_CascadeShadowSplitSpheres2", shadowData.shadowSplitSpheres[2]);
            Relight_Shader.SetVector("_CascadeShadowSplitSpheres3", shadowData.shadowSplitSpheres[3]);
            Relight_Shader.SetVector("_CascadeShadowSplitSphereRadii", new Vector4(
                    shadowData.shadowSplitSpheres[0].w * shadowData.shadowSplitSpheres[0].w,
                    shadowData.shadowSplitSpheres[1].w * shadowData.shadowSplitSpheres[1].w,
                    shadowData.shadowSplitSpheres[2].w * shadowData.shadowSplitSpheres[2].w,
                    shadowData.shadowSplitSpheres[3].w * shadowData.shadowSplitSpheres[3].w));

            float invShadowAtlasWidth = 1.0f / shadowData.shadowSize.x;
            float invShadowAtlasHeight = 1.0f / shadowData.shadowSize.y;
            float invHalfShadowAtlasWidth = 0.5f * invShadowAtlasWidth;
            float invHalfShadowAtlasHeight = 0.5f * invShadowAtlasHeight;

           // Relight_Shader.SetVector("_MainLightShadowParams", shadowParams);
            Relight_Shader.SetVector("_MainLightShadowmapSize", new Vector4(invShadowAtlasWidth, invShadowAtlasHeight, shadowData.shadowSize.x, shadowData.shadowSize.y));
           // Relight_Shader.SetVector("_MainLightShadowOffset0", new Vector4(-invHalfShadowAtlasWidth, -invHalfShadowAtlasHeight, 0.0f, 0.0f));
            //Relight_Shader.SetVector("_MainLightShadowOffset1", new Vector4(invHalfShadowAtlasWidth, -invHalfShadowAtlasHeight, 0.0f, 0.0f));
            //Relight_Shader.SetVector("_MainLightShadowOffset2", new Vector4(-invHalfShadowAtlasWidth, invHalfShadowAtlasHeight, 0.0f, 0.0f));
            //Relight_Shader.SetVector("_MainLightShadowOffset3", new Vector4(invHalfShadowAtlasWidth, invHalfShadowAtlasHeight, 0.0f, 0.0f));


            Relight_Shader.SetVector("scene_size", _scene_size);
            Relight_Shader.SetVector("scene_position", _scene_position);
            for (int i = 0; i < Num_Sh_Tex; i++)
            {
                Relight_Shader.SetTexture(_relightKernel, "SH_volume" + i, _volume_tex[i]);
            }

            Relight_Shader.SetFloat("sh_shift", SH_Shift);
            Relight_Shader.SetBuffer(_relightKernel, "radiance", _rad_buffer);
            Relight_Shader.SetBuffer(_relightKernel, "primitive_vert", _primitive_buffer);
            Relight_Shader.SetInt("num_primitive", (int)_num_primitive);
            // relight_shader.uniform("seed_u", random());
            // relight_shader.uniform("seed_v", random());


            Camera cam = Camera.main;
            Matrix4x4 pv = cam.projectionMatrix * cam.worldToCameraMatrix;

            if (_surfelPointRT == null) { 
                RenderTextureDescriptor desc = new RenderTextureDescriptor()
                {
                    width = 1280,
                    height = 720,
                    colorFormat = RenderTextureFormat.ARGB32,
                    enableRandomWrite = true,
                    autoGenerateMips = false,
                    depthBufferBits = 0,
                    dimension = TextureDimension.Tex2D,
                    volumeDepth = 1,
                    msaaSamples = 1,
                };
                _surfelPointRT = new RenderTexture(desc);
                _surfelPointInitRT = new RenderTexture(desc);
            }
            Graphics.Blit(_surfelPointInitRT, _surfelPointRT);
            Relight_Shader.SetTexture(_relightKernel, "screenTexture", _surfelPointRT);
            Relight_Shader.SetVector("screenSize", new Vector4(_surfelPointRT.width, _surfelPointRT.height, 0.0f, 0.0f));
            Relight_Shader.SetMatrix("screenPV", pv);
            Relight_Shader.Dispatch(_relightKernel, ((int)_num_primitive + 127) / 128, 1, 1);



        }

        public void Project_sh()
        {
            int num_probe = _probePositions.Count;

            for (int i = 0; i < Num_Sh_Tex; i++)
            {
                //ProjectSH_Shader.SetTexture(_projectSHKernel, _sh_tex_name[i], _sh_tex[i]);
                ProjectSH_Shader.SetBuffer(_projectSHKernel, _sh_tex_name[i], _sh_buffer[i]);
            }

            int group =Mathf.CeilToInt(Mathf.Pow(num_probe, 0.3333f));
            
            ProjectSH_Shader.SetInt("num_probe", num_probe);
            ProjectSH_Shader.SetInt("num_group", group);
            ProjectSH_Shader.SetBuffer(_projectSHKernel, "radiance", _rad_buffer);
            ProjectSH_Shader.SetBuffer(_projectSHKernel, "transfer", _transfer_buffer);
            //ProjectSH_Shader.SetTexture(_projectSHKernel, "probe_range", _probe_range);
            ProjectSH_Shader.SetBuffer(_projectSHKernel, "probe_range_buffer", _probeRangeBuffer);
            ProjectSH_Shader.SetBuffer(_projectSHKernel, "range_ID", _ID_buffer);
            //ProjectSH_Shader.Dispatch(_projectSHKernel, _probe_res.x, _probe_res.y, _probe_res.z);
            ProjectSH_Shader.Dispatch(_projectSHKernel, group, group, group);

            //transfer2volume

            for (int i = 0; i < Num_Sh_Tex; i++)
            {
                Transfer2volume_Shader.SetTexture(_transfer2volumeKernel, string.Format("SH_volume{0}", i), _volume_tex[i]);

            }
            for (int i = 0; i < Num_Sh_Tex; i++)
            {
                //Transfer2volume_Shader.SetTexture(_transfer2volumeKernel, _sh_tex_name[i], _sh_tex[i]);
                Transfer2volume_Shader.SetBuffer(_transfer2volumeKernel, _sh_tex_name[i], _sh_buffer[i]);
            }
            Transfer2volume_Shader.SetTexture(_transfer2volumeKernel, "volume_weight0123", _volume_weight0123);
            Transfer2volume_Shader.SetTexture(_transfer2volumeKernel, "volume_weight4567", _volume_weight4567);

            Transfer2volume_Shader.SetInts("volume_res", new int[3] { _volume_res.x, _volume_res.y, _volume_res.z });
            //Transfer2volume_Shader.SetInts("probe_res", new int[3] { _probe_res.x, _probe_res.y, _probe_res.z });
            // transfer2volume_shader.uniform("scene_size", scene_size);
            Transfer2volume_Shader.Dispatch(_transfer2volumeKernel, (_volume_res.x + 7) / 8, (_volume_res.y + 7) / 8, (_volume_res.z + 7) / 8);


        }

        public void SetMaterialParams(Material material)
        {

            material.SetFloat("sh_shift", SH_Shift);
            material.SetVector("scene_position", _scene_position);
            material.SetVector("scene_size", _scene_size);
            for (int i = 0; i < Num_Sh_Tex; i++)
            {
                material.SetTexture(string.Format("SH_volume{0}", i), _volume_tex[i]);
            }
            material.SetVector("light_intensity", CastLight_intensity * new Vector3(1, 1, 1));
            material.SetVector("light_position", CastLight_position);
            material.SetVector("light_direction", new Vector3(1, 0, 0));
            material.SetFloat("light_cutOff", CastLight_cut_off);
            material.SetVector("ambient_position", new Vector3(0, 0, 0));
            material.SetVector("ambient_intensity", Vector3.zero);

 
        }

        public void SetSceneParams(CommandBuffer cmd)
        {
            cmd.SetGlobalFloat("sh_shift", SH_Shift);
            cmd.SetGlobalVector("scene_position", _scene_position);
            cmd.SetGlobalVector("scene_size", _scene_size);
            for (int i = 0; i < Num_Sh_Tex; i++)
            {
                cmd.SetGlobalTexture(string.Format("SH_volume{0}", i), _volume_tex[i]);
            }
            cmd.SetGlobalVector("light_intensity", CastLight_intensity * new Vector3(1, 1, 1));
            cmd.SetGlobalVector("light_position", CastLight_position);
            cmd.SetGlobalVector("light_direction", new Vector3(1, 0, 0));
            cmd.SetGlobalFloat("light_cutOff", CastLight_cut_off);
            cmd.SetGlobalVector("ambient_position", new Vector3(0, 0, 0));
            cmd.SetGlobalVector("ambient_intensity", Vector3.zero);
        }

        //bake
        void PreCompute(Camera cam)
        {
            List<Transfer> precomputed_transfer = new List<Transfer>();
            List<uint> precomputed_ID = new List<uint>();

            //Dictionary<Cluster_ID, uint> surfel_ID = new Dictionary<Cluster_ID, uint>(); //serialized ID
            Dictionary<uint, List<Point>> surfel_cluster = new Dictionary<uint, List<Point>>();

            List<Vector2Int> range = new List<Vector2Int>();
            _num_primitive = 0;


            //int num_probe = Mathf.CeilToInt(_probe_res.x * _probe_res.y * _probe_res.z);
            int num_probe = _probePositions.Count;
            Debug.Log("bake probe......num:"+ num_probe);
            for (int i = 0; i < num_probe; i++)
            {
                
                var probe_pos = _probePositions[i];
                //if (probe_pos.magnitude<3)
                {
                    CommandBuffer cmd = CommandBufferPool.Get(string.Format("PreCompute{0}", i));
                    Capture_GBuffer(cmd, probe_pos);
                    Graphics.ExecuteCommandBuffer(cmd);
                    CommandBufferPool.Release(cmd);
                    float weightSum = 0;
                    int weightCount = 0;
                    Dictionary<uint, SH9> transfer_weight = new Dictionary<uint, SH9>();
                    Texture2D tempPosTexture = new Texture2D(Cubemap_res, Cubemap_res, TextureFormat.RGBAFloat, false);
                    Texture2D tempNormalTexture = new Texture2D(Cubemap_res, Cubemap_res, TextureFormat.RGBAFloat, false);
                    Texture2D tempAlbedoTexture = new Texture2D(Cubemap_res, Cubemap_res, TextureFormat.RGBA32, false);
                    for (int face = 0; face < 6; face++)
                    {
                        var rt = RenderTexture.active;
                        RenderTexture.active = _gBuffer_pos[face];
                        tempPosTexture.ReadPixels(new Rect(0, 0, Cubemap_res, Cubemap_res), 0, 0);
                        var pos_cpu = tempPosTexture.GetRawTextureData<Vector4>();

                        RenderTexture.active = _gBuffer_norm[face];
                        tempNormalTexture.ReadPixels(new Rect(0, 0, Cubemap_res, Cubemap_res), 0, 0);
                        var normal_cpu = tempNormalTexture.GetRawTextureData<Vector4>();

                        RenderTexture.active = _gBuffer_albedo[face];
                        tempAlbedoTexture.ReadPixels(new Rect(0, 0, Cubemap_res, Cubemap_res), 0, 0);
                        var albedo_cpu = tempAlbedoTexture.GetRawTextureData<Color32>();

                        const float coordBias = -1.0f + 1.0f / Cubemap_res;
                        const float coordScale = 2.0f / Cubemap_res;
                        RenderTexture.active = rt;
                        for (int tex = 0; tex < pos_cpu.Length; tex++)
                        {
                            Vector3 normal = new Vector3(normal_cpu[tex].x, normal_cpu[tex].y, normal_cpu[tex].z);
                            if (normal.magnitude < 0.1) //非场景点排除
                                continue;
                            Vector3 tex_pos = new Vector3(pos_cpu[tex].x, pos_cpu[tex].y, pos_cpu[tex].z) - probe_pos;
                            if (Vector3.Dot(tex_pos, normal_cpu[tex]) > 0)
                                continue;

                            weightCount++;
                            //range[-1,1]
                            //float fy = (tex / Cubemap_res) * coordScale + coordBias;
                            //float fx = (tex % Cubemap_res) * coordScale + coordBias;
                            //float ftmp = 1.0f + fx * fx + fy * fy;
                            //float linearWeight = 4.0f / (Mathf.Sqrt(ftmp) * ftmp);
                            //Vector3 d = new Vector3(tex_pos.z, tex_pos.x, tex_pos.y); // to directX

                            //Vector3 cube_coord = tex_pos / Mathf.Max(Mathf.Max(Mathf.Abs(tex_pos.x), Mathf.Abs(tex_pos.y)), Mathf.Abs(tex_pos.z));
                            //float ftmp = Vector3.Dot(cube_coord, cube_coord);
                            //ftmp *= Mathf.Sqrt(ftmp);
                            //float linearWeight = 4.0f / Cubemap_res / Cubemap_res / ftmp;
                            //Vector3 d = new Vector3(cube_coord.z, cube_coord.x, cube_coord.y); // to directX


                            Vector3 cube_coord = tex_pos;
                            float ftmp = Vector3.Dot(cube_coord, cube_coord);
                            ftmp *= Mathf.Sqrt(ftmp);
                            float linearWeight = 4.0f / (1.0f + ftmp);
                            Vector3 d = new Vector3(cube_coord.z, cube_coord.x, cube_coord.y); // to directX

                            d = d.normalized;
                           
                            uint ID = Get_surfel_ID(pos_cpu[tex], normal_cpu[tex]);
                            if (!surfel_cluster.ContainsKey(ID))
                            {
                                List<Point> clusters = new List<Point>();
                                surfel_cluster[ID] = clusters;
                            }
                            Color32 c = albedo_cpu[tex];
                            surfel_cluster[ID].Add(new Point(pos_cpu[tex], normal_cpu[tex], new Vector3(c.r/255.0f, c.g / 255.0f, c.b / 255.0f)));

                            SH9 sh = new SH9(d);
                            sh.Multiply(linearWeight);
                            if (transfer_weight.ContainsKey(ID))
                            {
                                transfer_weight[ID].Add(sh);
                            }
                            else
                            {
                                transfer_weight[ID] = sh;
                            }
                            weightSum += linearWeight;

                        }
                    }
                    DestroyImmediate(tempPosTexture);
                    DestroyImmediate(tempNormalTexture);
                   // Debug.Log("weightSum:" + weightSum);
                    float normWeight = 4.0f * 3.1415926f / weightSum;

                    int start = precomputed_transfer.Count;
                    foreach (var tw in transfer_weight)
                    {
                        precomputed_ID.Add(tw.Key);
                        SH9 tempSH = tw.Value;
                        tempSH.Multiply(normWeight* surfel_cluster[tw.Key].Count);
                        Transfer transfer = new Transfer();
                        transfer.sh = tempSH;
                        transfer.x = 0;
                        transfer.y = 0;
                        transfer.z = 0;
                        precomputed_transfer.Add(transfer);
                    }
                    int end = precomputed_transfer.Count;
                    range.Add(new Vector2Int(start, end));
                    transfer_weight.Clear();
                }
            }
            Debug.Log("precomputed_transfer:" + precomputed_transfer.Count);

            _transfer_buffer.SetData(precomputed_transfer.ToArray());
            _ID_buffer.SetData(precomputed_ID.ToArray());

            //for (int z_i = 0; z_i < _probe_res.z; z_i++)
            //    for (int y_i = 0; y_i < _probe_res.y; y_i++)
            //        for (int x_i = 0; x_i < _probe_res.x; x_i++)
            //        {
            //            int id = z_i * _probe_res.y * _probe_res.x + y_i * _probe_res.x + x_i;
            //            Vector2Int index = range[id];
            //            // colos[id] = new Color32((byte)((index.x >>24) & 0xff), (byte)((index.x >> 16) & 0xff), (byte)((index.x >> 8) & 0xff), (byte)(index.x & 0xff));
            //            _probe_range.SetPixel(x_i, y_i, z_i, new Color(index.x, index.y, 0, 0));

            //        }
            //_probe_range.Apply();
            // average of cluster


            int[] probeRanges = new int[num_probe*2];
            for (int i = 0; i < num_probe; i++)
            {
                probeRanges[i * 2 + 0] = range[i].x;
                probeRanges[i * 2 + 1] = range[i].y;
            }
             _probeRangeBuffer.SetData(probeRanges);

            Debug.Log("num_primitive:" + _num_primitive);
            var outfile = Path.Combine(Application.dataPath, "Resources", "data/sample.txt");
            if (System.IO.File.Exists(outfile))
            {
                Debug.Log("删除sample.txt");
                System.IO.File.Delete(outfile);
            }
            TextWriter writer = new StreamWriter(outfile, false);

            Vector3[] primitive_data = new Vector3[3 * _num_primitive];
            foreach (var sc in surfel_cluster)
            {
                Vector3 aver_pos = Vector3.zero;
                Vector3 aver_norm = Vector3.zero;
                Vector3 aver_albedo = Vector3.zero;
                foreach (var v in sc.Value)
                {
                    aver_pos += v.pos;
                    aver_norm += v.norm;
                    aver_albedo += v.albedo;
                }
                aver_pos = 1.0f / sc.Value.Count * aver_pos;
                aver_norm = (1.0f / sc.Value.Count * aver_norm);
                aver_norm.Normalize();
                aver_albedo = (1.0f / sc.Value.Count * aver_albedo);
                writer.WriteLine(string.Format("{0} {1} {2} {3} {4} {5} {6} {7} {8}", aver_pos.x, aver_pos.y, aver_pos.z, aver_norm.x, aver_norm.y, aver_norm.z, aver_albedo.x, aver_albedo.y, aver_albedo.z));
                primitive_data[3 * sc.Key + 0] = aver_pos;
                primitive_data[3 * sc.Key + 1] = aver_norm;
                primitive_data[3 * sc.Key + 2] = aver_albedo;
            }
            writer.Close();


            _primitive_buffer.SetData(primitive_data);


        }
        //void Visibility()
        //{
        //    Debug.Log("compute visibility.......");
        //    var weight = LightProbe.Calculate_weight(_probe_res, _volume_res, _scene_size);
        //    for (int z_i = 0; z_i < _volume_res.z; z_i++)
        //        for (int y_i = 0; y_i < _volume_res.y; y_i++)
        //            for (int x_i = 0; x_i < _volume_res.x; x_i++)
        //            {
        //                int id = z_i * _volume_res.y * _volume_res.x + y_i * _volume_res.x + x_i;
        //                _volume_weight0123.SetPixel(x_i, y_i, z_i, new Color(weight.weight0123[id].x, weight.weight0123[id].y, weight.weight0123[id].z, weight.weight0123[id].w));
        //                _volume_weight4567.SetPixel(x_i, y_i, z_i, new Color(weight.weight4567[id].x, weight.weight4567[id].y, weight.weight4567[id].z, weight.weight4567[id].w));

        //            }

        //    _volume_weight0123.Apply();
        //    _volume_weight4567.Apply();
        //}
#if UNITY_EDITOR
        void VolumeWeights()
        {
            int[] outIndices;
            Vector3[] outPositions;
            LightProbeGroup unityGroup = GameObject.Find("Light Probe Group").GetComponent<LightProbeGroup>();
            Vector3[] probePositions = unityGroup.probePositions;
            int num_probe = probePositions.Length;

            Lightmapping.Tetrahedralize(probePositions, out outIndices, out outPositions);

            int numberoftetrahedra = outIndices.Length / 4;

            List<TetrahedraData> tetrahedras = new List<TetrahedraData>(numberoftetrahedra);
            for (int i = 0; i < numberoftetrahedra; i++)
            {
                TetrahedraData tetrahedra = new TetrahedraData();




                Vector3 A = outPositions[outIndices[4 * i + 0]];
                Vector3 B = outPositions[outIndices[4 * i + 1]];
                Vector3 C = outPositions[outIndices[4 * i + 2]];
                Vector3 D = outPositions[outIndices[4 * i + 3]];

                Vector3 C0 = A - D;
                Vector3 C1 = B - D;
                Vector3 C2 = C - D;

                Matrix4x4 m = new Matrix4x4(C0, C1, C2, new Vector4(0, 0, 0, 1));

                C0.Normalize();
                C1.Normalize();
                C2.Normalize();

                float volume = Mathf.Abs(Vector3.Dot(Vector3.Cross(C0, C1), C2));
                tetrahedra.isValid = volume >= 0.01f;

                m = Matrix4x4.Inverse(m);

                tetrahedra.indices[0] = outIndices[4 * i + 0];
                tetrahedra.indices[1] = outIndices[4 * i + 1];
                tetrahedra.indices[2] = outIndices[4 * i + 2];
                tetrahedra.indices[3] = outIndices[4 * i + 3];

                tetrahedra.A = A;
                tetrahedra.B = B;
                tetrahedra.C = C;
                tetrahedra.D = D;
                tetrahedra.m = m;

                tetrahedras.Add(tetrahedra);
            }


            //遍历volume

            Vector3Int volume_res = _volume_res;
            Func<int, int, int, int> volume_index = (x_i, y_i, z_i) =>
            {
                if (x_i < 0 || y_i < 0 || z_i < 0 ||
                    x_i >= volume_res.x || y_i >= volume_res.y || z_i >= volume_res.z)
                    return volume_res.x * volume_res.y * volume_res.z;
                return (z_i * volume_res.y + y_i) * volume_res.x + x_i;

            };

            Func<Vector3Int, Vector3> cal_volume_pos = (volume_ID) =>
            {
                Vector3 volume_ds = new Vector3(0.25f, 0.25f, 0.25f);
                Vector3 pos = _scene_position + new Vector3((0.5f + volume_ID.x) * volume_ds.x, (0.5f + volume_ID.y) * volume_ds.y, (0.5f + volume_ID.z) * volume_ds.z); ;
                return pos;
            };


            Func<Vector3, Vector3, float ,float> hit_scene = (P,A,d) =>
            {
                Vector3 dir = A - P;
                dir.Normalize();
                if(Physics.Raycast(P, dir, (A - P).magnitude,1))
                {
                    return Mathf.Clamp(4.0f-(A - P).magnitude,2.0f,4.0f);
                }
                else
                {
                    return 1;
                }
            };


            Volume_weight result = new Volume_weight();
            result.weight0123 = new Vector4[volume_res.x * volume_res.y * volume_res.z];
            result.weight4567 = new Vector4[volume_res.x * volume_res.y * volume_res.z];

            for (int z_i = 0; z_i < volume_res.z; z_i++)
                for (int y_i = 0; y_i < volume_res.y; y_i++)
                for (int x_i = 0; x_i < volume_res.x; x_i++)
                {
                   Vector3Int volume_ID = new Vector3Int(x_i, y_i, z_i);
                   int volumeIndex = volume_index(x_i, y_i, z_i);
                   Vector3 P = cal_volume_pos(volume_ID);


                   
                   
                        foreach (var t in tetrahedras)
                        {
                            Vector3 p = t.m * (P - t.D);
                            float w = 1.0f - p.x - p.y - p.z;
                            if (p.x >= 0.0f && p.y >= 0.0f && p.z >= 0.0f && w >= 0.0f)
                            {
                                result.weight0123[volumeIndex] = new Vector4(t.indices[0], t.indices[1],t.indices[2],t.indices[3]);
                                result.weight4567[volumeIndex] = new Vector4(p.x,p.y,p.z,w);

                                Vector3 A = _probePositions[t.indices[0]];
                                Vector3 B = _probePositions[t.indices[1]];
                                Vector3 C = _probePositions[t.indices[2]];
                                Vector3 D = _probePositions[t.indices[3]];


                                result.weight4567[volumeIndex].x =Mathf.Pow(result.weight4567[volumeIndex].x, hit_scene(P, A,p.x));
                                result.weight4567[volumeIndex].y = Mathf.Pow(result.weight4567[volumeIndex].y, hit_scene(P, B, p.y));
                                result.weight4567[volumeIndex].z = Mathf.Pow(result.weight4567[volumeIndex].z, hit_scene(P, C, p.z));
                                result.weight4567[volumeIndex].w = Mathf.Pow(result.weight4567[volumeIndex].w, hit_scene(P, D, w));

                                break;
                            }
                        }
                }


            for (int z_i = 0; z_i < _volume_res.z; z_i++)
                for (int y_i = 0; y_i < _volume_res.y; y_i++)
                    for (int x_i = 0; x_i < _volume_res.x; x_i++)
                    {
                        int id = z_i * _volume_res.y * _volume_res.x + y_i * _volume_res.x + x_i;
                        _volume_weight0123.SetPixel(x_i, y_i, z_i, new Color(result.weight0123[id].x, result.weight0123[id].y, result.weight0123[id].z, result.weight0123[id].w));
                        _volume_weight4567.SetPixel(x_i, y_i, z_i, new Color(result.weight4567[id].x, result.weight4567[id].y, result.weight4567[id].z, result.weight4567[id].w));

                    }

            _volume_weight0123.Apply();
            _volume_weight4567.Apply();

        }
#endif

        void Capture_GBuffer(CommandBuffer cmd, Vector3 pos)
        {
            Camera cam = Camera.main;
            cam.transform.localPosition = pos;
            cam.transform.localRotation = Quaternion.Euler(0, 90, 0);
            Matrix4x4 perMat = Matrix4x4.Perspective(90.0f, 1.0f, 0.01f, 100.0f);

            for (int face = 0; face < 6; face++)
            {
                RenderTargetIdentifier[] gBuffers = new RenderTargetIdentifier[4];
                gBuffers[0] = _gBuffer_pos[face].colorBuffer;
                gBuffers[1] = _gBuffer_norm[face].colorBuffer;
                gBuffers[2] = _gBuffer_albedo[face].colorBuffer;
                gBuffers[3] = _gBuffer_ID[face].colorBuffer;


                cam.transform.localRotation = Quaternion.Euler(CameraRotation(face));

                cmd.SetRenderTarget(gBuffers, _depthTexture.depthBuffer);
                cmd.ClearRenderTarget(true, true, Color.black);
                cmd.SetViewport(new Rect(0, 0, Cubemap_res, Cubemap_res));
                cmd.SetViewProjectionMatrices(cam.worldToCameraMatrix, perMat);

                GameObject[] Scenes = GameObject.FindGameObjectsWithTag("Scene");
                foreach (var o in Scenes)
                {
                    for (int k = 0; k < o.transform.childCount; k++) {
                      
                            if (o.transform.GetChild(k).transform.gameObject.activeInHierarchy&&o.transform.GetChild(k).GetComponent<MeshRenderer>())
                            {
                                var mesh = o.transform.GetChild(k).GetComponent<MeshRenderer>();
                                
                                cmd.DrawRenderer(mesh, mesh.material,0,5);
                            }
                    }
                }

            }
        }
        uint Get_surfel_ID(Vector3 pos, Vector3 norm)
        {
            int direction = 0;
            if (Mathf.Abs(norm.x) > Mathf.Abs(norm.y) && Mathf.Abs(norm.x) > Mathf.Abs(norm.z))
            {
                direction = norm.x > 0 ? (int)Dir.POSITIVE_X : (int)Dir.NEGATIVE_X;
            }
            if (Mathf.Abs(norm.y) > Mathf.Abs(norm.x) && Mathf.Abs(norm.y) > Mathf.Abs(norm.z))
            {
                direction = norm.y > 0 ? (int)Dir.POSITIVE_Y : (int)Dir.NEGATIVE_Y;
            }
            if (Mathf.Abs(norm.z) > Mathf.Abs(norm.x) && Mathf.Abs(norm.z) > Mathf.Abs(norm.y))
            {
                direction = norm.z > 0 ? (int)Dir.POSITIVE_Z : (int)Dir.NEGATIVE_Z;
            }
            pos.x = Mathf.Floor(pos.x);
            pos.y = Mathf.Floor(pos.y);
            pos.z = Mathf.Floor(pos.z);


            Cluster_ID cluster_ID = new Cluster_ID((int)(pos.x), (int)(pos.y), (int)(pos.z), direction);
            if (!_surfel_ID.ContainsKey(cluster_ID))
            {
                _surfel_ID[cluster_ID] = _num_primitive++;
            }
            return _surfel_ID[cluster_ID];
        }
        static Vector3[] rotations = new Vector3[6]
       {
         new Vector3(0.0f,  90.0f,  0.0f),
         new Vector3(0.0f,  -90.0f,  0.0f),
         new Vector3(-90.0f,  0.0f,  0.0f),
         new Vector3(90.0f, 0.0f,  0.0f),
         new Vector3(0.0f,  0.0f,  0.0f),
         new Vector3(0.0f,  180.0f, 0.0f),
         };
        Vector3 CameraRotation(int face)
        {
            return rotations[face];
        }



        //control or tool
        public void ShowSurfelPoint()
        {
            RenderTexture.active = _surfelPointRT;
           
        }
        public void ShowLightprobe(bool status)
        {
            //if (status==_curProbes_status|| _lightProbeManger.probeObjs == null|| _lightProbeManger.probeObjs.Count == 0) return;
            //foreach(var p in _lightProbeManger.probeObjs)
            //{
            //    p.SetActive(status);
            //}
            //_curProbes_status = status;
        }





        private void ReadBakeData()
        {

            List<Transfer> precomputed_transfer = new List<Transfer>();
            List<uint> precomputed_ID = new List<uint>();
            ReadFromTransfer(precomputed_transfer, precomputed_ID);
            Debug.Log(precomputed_ID.Count);
            _transfer_buffer.SetData(precomputed_transfer.ToArray());
            _ID_buffer.SetData(precomputed_ID.ToArray());


            List<Vector2Int> probeRanges = new List<Vector2Int>();
            ReadFromProbeRange(probeRanges);
            Debug.Log(probeRanges.Count);
            _probeRangeBuffer.SetData(probeRanges);

            List<Vector3> primitive_data = new List<Vector3>();
            ReadFromPrimitive(primitive_data);
            Debug.Log(primitive_data.Count);
            _num_primitive = (uint)primitive_data.Count;
            _primitive_buffer.SetData(primitive_data);


            Volume_weight result = new Volume_weight();
            result.weight0123 = new Vector4[_volume_res.x * _volume_res.y * _volume_res.z];
            result.weight4567 = new Vector4[_volume_res.x * _volume_res.y * _volume_res.z];
            ReadFromWeights(result);
            for (int z_i = 0; z_i < _volume_res.z; z_i++)
                for (int y_i = 0; y_i < _volume_res.y; y_i++)
                    for (int x_i = 0; x_i < _volume_res.x; x_i++)
                    {
                        int id = z_i * _volume_res.y * _volume_res.x + y_i * _volume_res.x + x_i;
                        _volume_weight0123.SetPixel(x_i, y_i, z_i, new Color(result.weight0123[id].x, result.weight0123[id].y, result.weight0123[id].z, result.weight0123[id].w));
                        _volume_weight4567.SetPixel(x_i, y_i, z_i, new Color(result.weight4567[id].x, result.weight4567[id].y, result.weight4567[id].z, result.weight4567[id].w));

                    }

            _volume_weight0123.Apply();
            _volume_weight4567.Apply();

        }

        private void ReadFromTransfer(List<Transfer> precomputed_transfer, List<uint> precomputed_ID)
        {
            Debug.Log("读入transfer........");
            var file = Path.Combine(Application.dataPath, "Resources", "data/transfer.txt");
            if (!System.IO.File.Exists(file))
            {
                Debug.LogError("transfer.txt不存在");
                return;
            }
            StreamReader reader = new StreamReader(file);
            while (reader.Peek() != -1)
            {
                string str = reader.ReadLine();
                var strs=str.Split(' ');
                if (strs.Length != 10) return;
                Transfer transfer = new Transfer();
                SH9 s = new SH9();
                float.TryParse(strs[0], out s.data_0);
                float.TryParse(strs[1], out s.data_1);
                float.TryParse(strs[2], out s.data_2);
                float.TryParse(strs[3], out s.data_3);
                float.TryParse(strs[4], out s.data_4);
                float.TryParse(strs[5], out s.data_5);
                float.TryParse(strs[6], out s.data_6);
                float.TryParse(strs[7], out s.data_7);
                float.TryParse(strs[8], out s.data_8);

                transfer.sh = s;
                transfer.x = 0;
                transfer.y = 0;
                transfer.z = 0;
                uint v;
                uint.TryParse(strs[9], out v);
                precomputed_transfer.Add(transfer);
                precomputed_ID.Add(v);

            }

            reader.Close();
        }

        private void ReadFromProbeRange(List<Vector2Int> range)
        {
            Debug.Log("读入range........");
            var file = Path.Combine(Application.dataPath, "Resources", "data/range.txt");
            if (!System.IO.File.Exists(file))
            {
                Debug.LogError("range.txt不存在");
                return;
            }
            StreamReader reader = new StreamReader(file);
            while (reader.Peek() != -1)
            {
                string str = reader.ReadLine();
                var strs = str.Split(' ');
                if (strs.Length != 2) return;
                int start = 0;
                int end=0;
                int.TryParse(strs[0], out start);
                int.TryParse(strs[1], out end);
                range.Add(new Vector2Int(start, end));
            }

            reader.Close();
        }

        private void ReadFromPrimitive(List<Vector3> primitive_data)
        {
            Debug.Log("读入primitive........");
            var file = Path.Combine(Application.dataPath, "Resources", "data/primitive.txt");
            if (!System.IO.File.Exists(file))
            {
                Debug.LogError("primitive.txt不存在");
                return;
            }
            StreamReader reader = new StreamReader(file);
            while (reader.Peek() != -1)
            {
                string str = reader.ReadLine();
                var strs = str.Split(' ');
                if (strs.Length != 9) return;
                Vector3 pos=Vector3.zero;
                Vector3 normal = Vector3.zero;
                Vector3 albedo = Vector3.zero;
                float.TryParse(strs[0], out pos.x);
                float.TryParse(strs[1], out pos.y);
                float.TryParse(strs[2], out pos.z);

                float.TryParse(strs[3], out normal.x);
                float.TryParse(strs[4], out normal.y);
                float.TryParse(strs[5], out normal.z);

                float.TryParse(strs[6], out albedo.x);
                float.TryParse(strs[7], out albedo.y);
                float.TryParse(strs[8], out albedo.z);


                primitive_data.Add(pos);
                primitive_data.Add(normal);
                primitive_data.Add(albedo);
            }

            reader.Close();
        }

        private void ReadFromWeights(Volume_weight result)
        {
            Debug.Log("读入weight........");
            var file = Path.Combine(Application.dataPath, "Resources", "data/weight.txt");
            if (!System.IO.File.Exists(file))
            {
                Debug.LogError("weight.txt不存在");
                return;
            }
            StreamReader reader = new StreamReader(file);
            int i = 0;
            while (reader.Peek() != -1)
            {
                string str = reader.ReadLine();
                var strs = str.Split(' ');
                if (strs.Length != 8) return;
                
                Vector4 w0123 = Vector3.zero;
                Vector4 w4567 = Vector3.zero;
                float.TryParse(strs[0], out w0123.x);
                float.TryParse(strs[1], out w0123.y);
                float.TryParse(strs[2], out w0123.z);
                float.TryParse(strs[3], out w0123.w);

                float.TryParse(strs[4], out w4567.x);
                float.TryParse(strs[5], out w4567.y);
                float.TryParse(strs[6], out w4567.z);
                float.TryParse(strs[7], out w4567.w);

                result.weight0123[i] = w0123;
                result.weight4567[i++] = w4567;
            }

            reader.Close();
        }
    }
}
