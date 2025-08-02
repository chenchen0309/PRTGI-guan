using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MPipe
{
    public struct Volume_weight
    {
        public Vector4[] weight0123;
        public Vector4[] weight4567;
    };
    [ExecuteInEditMode]
    public class LightProbe : MonoBehaviour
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

            public Point(Vector3 p, Vector3 n, Vector3 a)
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



        static  string LogTag = "LightProbe:";

        public GameObject Probe;
        public Material ProbeMaterial;
        public bool isAutoCreateProbe;
        public bool isOpenDebugWindow;
        public float Probe_space = 4.0f;
        private float _volumeSpace = 0.25f;
        public const int Cubemap_res = 64;

        private bool _isInit = false;

        private List<GameObject> _sceneObjs;
        public List<GameObject> probeObjs;
        public List<Vector3> probePositions;


        //GBuffer CubeMap
        private RenderTexture[] _gBuffer_pos;
        private RenderTexture[] _gBuffer_norm;
        private RenderTexture[] _gBuffer_albedo;
        private RenderTexture[] _gBuffer_ID;
        private RenderTexture _depthTexture;
        private GameObject _preDebugProbe;



        //bake
        private uint _num_primitive = 0;
        private Dictionary<Cluster_ID, uint> _surfel_ID;

        public void OnEnable()
        {
           // probePositions = new List<Vector3>();
            //probeObjs = new List<GameObject>();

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

            isAutoCreateProbe = false;
            isOpenDebugWindow = false;
            _sceneObjs = new List<GameObject>();
        }

        public void OnDisable()
        {
            _sceneObjs.Clear();
            //DeleteProbeTotally();
        }
        private void Update()
        {
            if (Application.isPlaying) return;


#if UNITY_EDITOR
            if (!_bakingProbe)
            {
                GameObject[] objs = Selection.gameObjects;
                if (objs.Length != 1) return;
                if (objs[0].layer != LayerMask.NameToLayer("PRTProbe")) return;
                if (_preDebugProbe != objs[0])
                {
                    Debug.Log("render DebugProbe" + objs[0].transform.position);
                    CommandBuffer cmd = CommandBufferPool.Get(string.Format("DebugProbe"));
                    Capture_GBuffer(cmd, objs[0].transform.position);
                    Graphics.ExecuteCommandBuffer(cmd);
                    CommandBufferPool.Release(cmd);
                    _preDebugProbe = objs[0];
                }
            }
#endif
        }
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
                    for (int k = 0; k < o.transform.childCount; k++)
                    {

                        if (o.transform.GetChild(k).transform.gameObject.activeInHierarchy && o.transform.GetChild(k).GetComponent<MeshRenderer>())
                        {
                            var mesh = o.transform.GetChild(k).GetComponent<MeshRenderer>();

                            cmd.DrawRenderer(mesh, mesh.sharedMaterial, 0, 5);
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


        public void Dispose()
        {
            
            //DeleteProbeTotally();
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

            //foreach(var v in probeObjs)
            //{
            //    DestroyImmediate(v);
            //}
            //probeObjs.Clear();
            probePositions.Clear();

            _sceneObjs.Clear();
          
        }


        //public void CreateProbeAutomatically0()
        //{
        //    if (Probe == null) return;

        //    Vector3Int scene_size = new Vector3Int(12, 12, 12);
        //    Vector3Int probe_res = new Vector3Int(Mathf.CeilToInt(2.0f * scene_size.x / Probe_space),
        //        Mathf.CeilToInt(2.0f * scene_size.y / Probe_space),
        //        Mathf.CeilToInt(2.0f * scene_size.z / Probe_space));

        //    Vector3 ds = new Vector3(2.0f / probe_res.x * scene_size.x, 2.0f / probe_res.y * scene_size.y, 2.0f / probe_res.z * scene_size.z);

        //    GameObject lightProbeGroup = GameObject.Find("LightProbeGroup");
        //    for (int z_i = 0; z_i < probe_res.z; z_i++)
        //        for (int y_i = 0; y_i < probe_res.y; y_i++)
        //            for (int x_i = 0; x_i < probe_res.x; x_i++)
        //            {
        //                Vector3 pos = -scene_size + new Vector3(ds.x * (x_i + 0.5f), ds.y * (y_i + 0.5f), ds.z * (z_i + 0.5f));
        //                probePositions.Add(pos);
        //                var instance = Instantiate(Probe.GetComponentInChildren<Transform>().gameObject);
        //                instance.transform.parent = lightProbeGroup.transform;
        //                instance.transform.position = pos;
        //                instance.layer = LayerMask.NameToLayer("PRTProbe");
        //                instance.transform.GetChild(0).GetComponent<MeshRenderer>().material = ProbeMaterial;
        //                for (int k = 0; k < instance.transform.childCount; k++)
        //                {
        //                    instance.transform.GetChild(k).gameObject.layer = LayerMask.NameToLayer("PRTProbe");
        //                }

        //                probeObjs.Add(instance);
        //            }

        //    Debug.Log(LogTag+"probe count:" + probeObjs.Count);

        //}
        //public void CreateProbeAutomatically()
        //{
        //    if (Probe == null) return;

        //    //Vector3 ds = new Vector3(2.0f / _probe_res.x * _scene_size.x, 2.0f / _probe_res.y * _scene_size.y, 2.0f / _probe_res.z * _scene_size.z);
        //    //int index = 0;
        //    Vector3 sectorPos = new Vector3(0, -5 + 0.2f, 0);
        //    Vector3Int scene_size = new Vector3Int(64, 20, 64);


        //    probePositions = new List<Vector3>();
        //    probeObjs = new List<GameObject>();
        //    GameObject lightProbeGroup = GameObject.Find("LightProbeGroup");



        //    for (int i = 0; i < _sceneObjs.Count; i++)
        //    {
        //        GameObject obj = _sceneObjs[i];

        //        Bounds b = obj.GetComponent<Collider>().bounds;
        //        //Debug.Log(obj.name + "    min:" + b.min);
        //        //Debug.Log(obj.name + "    max:" + b.max);

        //        //左
        //        Vector3 first = new Vector3(b.min.x - 0.8f, sectorPos.y, b.min.z);
        //        int count_z = Mathf.CeilToInt((b.max.z - first.z) / Probe_space);
        //        int count_y = Mathf.CeilToInt((b.max.y - first.y) / Probe_space);

        //        for (int probe_y = 0; probe_y < count_y; probe_y++)
        //            for (int probe_z = 0; probe_z < count_z; probe_z++)
        //            {
        //                Vector3 pos = first + new Vector3(0, Probe_space * (probe_y + 0.2f), Probe_space * (probe_z + 0.2f));
        //                if (IsProbeInBounds(pos)) continue;

        //                probePositions.Add(pos);
        //                var instance = Instantiate(Probe.GetComponentInChildren<Transform>().gameObject);
        //                instance.transform.parent = lightProbeGroup.transform;
        //                instance.transform.position = pos;
        //                instance.layer = LayerMask.NameToLayer("PRTProbe");
        //                //instance.transform.GetChild(0).GetComponent<MeshRenderer>().material = Probematerial;
        //                for (int k = 0; k < instance.transform.childCount; k++)
        //                {
        //                    instance.transform.GetChild(k).gameObject.layer = LayerMask.NameToLayer("PRTProbe");
        //                }

        //                probeObjs.Add(instance);
        //            }

        //        //下
        //        first = new Vector3(b.min.x, sectorPos.y, b.min.z - 0.8f);
        //        int count_x = Mathf.CeilToInt((b.max.x - first.x) / Probe_space);
        //        count_y = Mathf.CeilToInt((b.max.y - first.y) / Probe_space);

        //        for (int probe_y = 0; probe_y < count_y; probe_y++)
        //            for (int probe_x = 0; probe_x < count_x; probe_x++)
        //            {
        //                Vector3 pos = first + new Vector3(Probe_space * (probe_x + 0.2f), Probe_space * (probe_y + 0.2f), 0.0f);
        //                if (IsProbeInBounds(pos)) continue;

        //                probePositions.Add(pos);
        //                var instance = Instantiate(Probe.GetComponentInChildren<Transform>().gameObject);
        //                instance.transform.parent = lightProbeGroup.transform;
        //                instance.transform.position = pos;
        //                instance.layer = LayerMask.NameToLayer("PRTProbe");
        //                //instance.transform.GetChild(0).GetComponent<MeshRenderer>().material = Probematerial;
        //                for (int k = 0; k < instance.transform.childCount; k++)
        //                {
        //                    instance.transform.GetChild(k).gameObject.layer = LayerMask.NameToLayer("PRTProbe");
        //                }

        //                probeObjs.Add(instance);
        //            }


        //        //上
        //        first = new Vector3(b.min.x, sectorPos.y, b.max.z + 0.8f);
        //        count_x = Mathf.CeilToInt((b.max.x - first.x) / Probe_space);
        //        count_y = Mathf.CeilToInt((b.max.y - first.y) / Probe_space);

        //        for (int probe_y = 0; probe_y < count_y; probe_y++)
        //            for (int probe_x = 0; probe_x < count_x; probe_x++)
        //            {
        //                Vector3 pos = first + new Vector3(Probe_space * (probe_x + 0.2f), Probe_space * (probe_y + 0.2f), 0.0f);
        //                if (IsProbeInBounds(pos)) continue;

        //                probePositions.Add(pos);
        //                var instance = Instantiate(Probe.GetComponentInChildren<Transform>().gameObject);
        //                instance.transform.parent = lightProbeGroup.transform;
        //                instance.transform.position = pos;
        //                instance.layer = LayerMask.NameToLayer("PRTProbe");
        //                //instance.transform.GetChild(0).GetComponent<MeshRenderer>().material = Probematerial;
        //                for (int k = 0; k < instance.transform.childCount; k++)
        //                {
        //                    instance.transform.GetChild(k).gameObject.layer = LayerMask.NameToLayer("PRTProbe");
        //                }

        //                probeObjs.Add(instance);
        //            }



        //        //右
        //        first = new Vector3(b.max.x + 0.8f, sectorPos.y, b.min.z);
        //        count_z = Mathf.CeilToInt((b.max.z - first.z) / Probe_space);
        //        count_y = Mathf.CeilToInt((b.max.y - first.y) / Probe_space);

        //        for (int probe_y = 0; probe_y < count_y; probe_y++)
        //            for (int probe_z = 0; probe_z < count_z; probe_z++)
        //            {
        //                Vector3 pos = first + new Vector3(0, Probe_space * (probe_y + 0.2f), Probe_space * (probe_z + 0.2f));
        //                if (IsProbeInBounds(pos)) continue;

        //                probePositions.Add(pos);
        //                var instance = Instantiate(Probe.GetComponentInChildren<Transform>().gameObject);
        //                instance.transform.parent = lightProbeGroup.transform;
        //                instance.transform.position = pos;
        //                instance.layer = LayerMask.NameToLayer("PRTProbe");
        //                //instance.transform.GetChild(0).GetComponent<MeshRenderer>().material = Probematerial;
        //                for (int k = 0; k < instance.transform.childCount; k++)
        //                {
        //                    instance.transform.GetChild(k).gameObject.layer = LayerMask.NameToLayer("PRTProbe");
        //                }

        //                probeObjs.Add(instance);
        //            }
        //    }

        //    Debug.Log("probe count:" + probeObjs.Count);

        //}
        //public void DeleteProbeTotally()
        //{

        //    foreach (var v in probeObjs)
        //    {
        //        DestroyImmediate(v);
        //    }
        //    probeObjs.Clear();
        //    probePositions.Clear();
        //}


        bool IsProbeInBounds(Vector3 pos)
        {
            for (int i = 0; i < _sceneObjs.Count; i++)
            {
                Bounds b = _sceneObjs[i].GetComponent<Collider>().bounds;
                if (b.Contains(pos))
                {
                    return true;
                }
            }
            return false;
        }

        public static List<Vector3> Get_dirs(int samples = 100)
        {
            List<Vector3> dirs = new List<Vector3>();
            float pi = Mathf.PI;

            float gold = 3.0f - Mathf.Sqrt(5.0f);

            for (int i = 0; i < samples; i++)
            {

                float z = 1.0f - ((float)(i) / (float)(samples - 1)) * 2.0f;
                float theta = pi * (float)i * gold;
                float x = Mathf.Cos(theta) * Mathf.Sqrt(1.0f - z * z);
                float y = Mathf.Sin(theta) * Mathf.Sqrt(1.0f - z * z);

                dirs.Add(new Vector3(x, y, z));
            }
            return dirs;
        }

        public static List<Vector3> Get_dirs0(int samples = 100)
        {
            List<Vector3> dirs = new List<Vector3>();
            float pi = Mathf.PI;

            float gold = 3.0f - Mathf.Sqrt(5.0f);

            for (int i = 0; i < samples; i++)
            {

                float z = 1.0f - ((float)(i) / (float)(samples - 1)) * 2.0f;
                float theta = pi * (float)i * gold;
                float x = Mathf.Cos(theta) * Mathf.Sqrt(1.0f - z * z);
                float y = Mathf.Sin(theta) * Mathf.Sqrt(1.0f - z * z);

                dirs.Add(new Vector3(x, y, z) * 5.0f);
            }
            return dirs;
        }
        public static Volume_weight Calculate_weight(Vector3Int probe_res, Vector3Int volume_res, Vector3 scene_size)
        {

            //RTScene rtscene=new RTScene(mesh);

            List<int> z_index = new List<int>();
            for (int z_i = 0; z_i < volume_res.z; z_i++)
                z_index.Add(z_i);

            Func<int, int, int, int> volume_index = (x_i, y_i, z_i) =>
            {
                if (x_i < 0 || y_i < 0 || z_i < 0 ||
                    x_i >= volume_res.x || y_i >= volume_res.y || z_i >= volume_res.z)
                    return volume_res.x * volume_res.y * volume_res.z;
                return (z_i * volume_res.y + y_i) * volume_res.x + x_i;

            };

            Func<Vector3Int, Vector3> cal_probe_pos = (probe_ID) =>
            {
                Vector3 probe_ds = new Vector3(2.0f / probe_res.x * scene_size.x, 2.0f / probe_res.y * scene_size.y, 2.0f / probe_res.z * scene_size.z);
                Vector3 pos = -scene_size + new Vector3((0.5f + probe_ID.x) * probe_ds.x, (0.5f + probe_ID.y) * probe_ds.y, (0.5f + probe_ID.z) * probe_ds.z);
                return pos;
            };
            Func<Vector3Int, Vector3> cal_volume_pos = (volume_ID) =>
            {
                Vector3 volume_ds = new Vector3(2.0f / volume_res.x * scene_size.x, 2.0f / volume_res.y * scene_size.y, 2.0f / volume_res.z * scene_size.z);
                Vector3 pos = -scene_size + new Vector3((0.5f + volume_ID.x) * volume_ds.x, (0.5f + volume_ID.y) * volume_ds.y, (0.5f + volume_ID.z) * volume_ds.z); ;
                return pos;
            };

            List<Vector3> out_dirs = Get_dirs();
            // auto try_move_outside = [&](glm::vec3 pos){
            // 	glm::vec3 volume_ds = 2.f / glm::vec3(volume_res) * scene_size;
            // 	float max_move_dist = 1.7 * std::max({volume_ds.x, volume_ds.y, volume_ds.z});
            // 	float min_dist = max_move_dist;
            // 	glm::vec3 new_pos = pos;
            // 	for (auto& dir : out_dirs){
            // 		Ray ray(pos, dir, 0, min_dist);
            // 		if (ray.first_hit(rtscene)){
            // 			if (glm::dot(dir, ray.hit_normal()) > 0.1 && // inside
            // 				ray.rayhit.ray.tfar < min_dist)
            // 			{
            // 				min_dist = ray.rayhit.ray.tfar;
            // 				new_pos = pos + (min_dist + 0.01f) * dir;
            // 			}
            // 		}
            // 	}
            // 	return new_pos;
            // };

            float[] volume_inside_score = new float[volume_res.x * volume_res.y * volume_res.z];
            int offset = 0;
            foreach (int z_i in z_index)
            {
                for (int y_i = 0; y_i < volume_res.y; y_i++)
                    for (int x_i = 0; x_i < volume_res.x; x_i++)
                    {
                        int index = volume_index(x_i, y_i, z_i);
                        Vector3 pos = cal_volume_pos(new Vector3Int(x_i, y_i, z_i));
                        int hit_count = 0;
                        volume_inside_score[index] = 0;
                        foreach (var dir in out_dirs)
                        {
                            RaycastHit hit;
                            Ray ray = new Ray(pos, dir);
                            //int lay = LayerMask.NameToLayer("Default");
                            if (Physics.Raycast(ray, out hit, 12, 1))
                            {
                                hit_count++;
                                if (Vector3.Dot(dir, hit.normal) > 0.01)
                                {
                                    volume_inside_score[index]++;
                                }

                            }

                        }
                        volume_inside_score[index] /= hit_count;
                        offset++;
                    }
            }
            //volume_inside_score[offset] = 999; //the last one for out of index volume;

            Func<Vector3, Vector3Int, int> cal_visible = (volume_pos, probe_ID) =>
            {
                bool check =
                    probe_ID.x >= -1 || probe_ID.y >= -1 || probe_ID.z >= -1 ||
                    probe_ID.x <= probe_res.x || probe_ID.y <= probe_res.y || probe_ID.z <= probe_res.z;
                if (!check)
                {
                    Debug.LogError("check Function(cal_visible)  error....");
                    return 0;
                }

                if (probe_ID.x < 0 || probe_ID.y < 0 || probe_ID.z < 0 ||
                    probe_ID.x >= probe_res.x || probe_ID.y >= probe_res.y || probe_ID.z >= probe_res.z)
                    return 0;
                Vector3 probe_pos = cal_probe_pos(probe_ID);
                Ray ray = new Ray(volume_pos, probe_pos - volume_pos);
                if (Physics.Raycast(ray, 2))
                {
                    return 0;
                }

                return 1;
            };

            Volume_weight result = new Volume_weight();
            result.weight0123 = new Vector4[volume_res.x * volume_res.y * volume_res.z];
            result.weight4567 = new Vector4[volume_res.x * volume_res.y * volume_res.z];

            foreach (int z_i in z_index)
            {
                for (int y_i = 0; y_i < volume_res.y; y_i++)
                    for (int x_i = 0; x_i < volume_res.x; x_i++)
                    {
                        int index = volume_index(x_i, y_i, z_i);
                        Vector3 text_coord = new Vector3((x_i + 0.5f) / volume_res.x, (y_i + 0.5f) / volume_res.y, (z_i + 0.5f) / volume_res.z);
                        //[0.5/volume_res, 1-0.5/volume_res]
                        text_coord = new Vector3(text_coord.x * probe_res.x - 0.5f, text_coord.y * probe_res.y - 0.5f, text_coord.z * probe_res.z - 0.5f); //[-0.5, probe_res-0.5]

                        Vector3Int anchor = new Vector3Int(Mathf.FloorToInt(text_coord.x), Mathf.FloorToInt(text_coord.y), Mathf.FloorToInt(text_coord.z));
                        Vector3Int[] probe_ID = new Vector3Int[8];
                        probe_ID[0] = anchor + new Vector3Int(0, 0, 1);
                        probe_ID[1] = anchor + new Vector3Int(1, 0, 1);
                        probe_ID[2] = anchor + new Vector3Int(1, 0, 0);
                        probe_ID[3] = anchor + new Vector3Int(0, 0, 0);
                        probe_ID[4] = anchor + new Vector3Int(0, 1, 0);
                        probe_ID[5] = anchor + new Vector3Int(0, 1, 1);
                        probe_ID[6] = anchor + new Vector3Int(1, 1, 1);
                        probe_ID[7] = anchor + new Vector3Int(1, 1, 0);

                        Vector3 fract = cal_volume_pos(new Vector3Int(x_i, y_i, z_i)) - cal_probe_pos(anchor);
                        fract.x = fract.x * probe_res.x / (2.0f * scene_size.x);
                        fract.y = fract.y * probe_res.y / (2.0f * scene_size.y);
                        fract.z = fract.z * probe_res.z / (2.0f * scene_size.z);


                        bool check = (fract.x >= 0 && fract.y >= 0 && fract.z >= 0 && fract.x <= 1 && fract.y <= 1 && fract.z <= 1);
                        if (!check)
                        {
                            Debug.LogError("check fract error....");
                            return result;
                        }
                        float[] weights = new float[8]{
                    (1 - fract.x) * (1 - fract.y) * (fract.z),
                    (fract.x) * (1 - fract.y) * (fract.z),
                    (fract.x) * (1 - fract.y) * (1 - fract.z),
                    (1 - fract.x) * (1 - fract.y) * (1 - fract.z),
                    (1 - fract.x) * (fract.y) * (1 - fract.z),
                    (1 - fract.x) * (fract.y) * (fract.z),
                    (fract.x) * (fract.y) * (fract.z),
                    (fract.x) * (fract.y) * (1 - fract.z)
                    };
                        float sum = 0;
                        foreach (var w in weights)
                        {
                            sum += w;
                        }
                        if (Mathf.Abs(sum - 1) > 0.001)
                        {
                            Debug.LogError("check sum error....");
                        }


                        //try move to outside before calculate visibility
                        Vector3 volume_pos = cal_volume_pos(new Vector3Int(x_i, y_i, z_i));
                        if (volume_inside_score[index] > 0.2)
                        {
                            float min_score = volume_inside_score[index];
                            for (int nx = -1; nx <= 1; nx++)
                                for (int ny = -1; ny <= 1; ny++)
                                    for (int nz = -1; nz <= 1; nz++)
                                    {
                                        float neigbor_score = volume_inside_score[volume_index(x_i + nx, y_i + ny, z_i + nz)];
                                        if (neigbor_score < min_score)
                                        {
                                            volume_pos = cal_volume_pos(new Vector3Int(x_i + nx, y_i + ny, z_i + nz));
                                            min_score = neigbor_score;
                                        }
                                    }
                        }

                        float[] visibility = new float[8];
                        float valid = 0;
                        for (int i = 0; i < 8; i++)
                        {
                            visibility[i] = cal_visible(volume_pos, probe_ID[i]);
                            valid += visibility[i];
                        }

                        if (valid > 0)
                        {
                            for (int i = 0; i < 8; i++)
                            {
                                weights[i] *= visibility[i];
                            }
                            sum = 0;
                            foreach (var w in weights)
                            {
                                sum += w;
                            }

                            for (int i = 0; i < 8; i++)
                            {
                                weights[i] /= sum;
                            }
                        }
                        else
                        {
                            float min = float.MaxValue;
                            foreach (var w in weights)
                            {
                                if (w < min)
                                {
                                    min = w;
                                }

                            }

                            float tmp = min;
                            for (int i = 0; i < 8; i++)
                            {
                                weights[i] *= 0;
                            }
                            //hack, keep the smallest weight
                            // *min = tmp;
                        }

                        result.weight0123[index] = new Vector4(weights[0], weights[1], weights[2], weights[3]);
                        result.weight4567[index] = new Vector4(weights[4], weights[5], weights[6], weights[7]);
                    }
            }

            return result;
        }

        public RenderTexture[] DebugTexture(int type)
        {
            if (type == 0)
                return _gBuffer_pos;
            if (type == 1)
                return _gBuffer_norm;
            if (type == 2)
                return _gBuffer_albedo;
            return null;
        }




       
        bool _bakingProbe = false;
        public void BakeProbe(float volumeSpace)
        {
            if (_bakingProbe) return;
            _bakingProbe = true;
            _volumeSpace = volumeSpace;
            if (_surfel_ID == null)
            {
                _surfel_ID = new Dictionary<Cluster_ID, uint>();
            }
            else
            {
                _surfel_ID.Clear();
            }
#if UNITY_EDITOR
            EditorCoroutine.Start(Bake());
#endif
        }
#if UNITY_EDITOR
        private IEnumerator Bake()
        {
            List<Vector3>  probePositions = new List<Vector3>();
            LightProbeGroup unityGroup = GameObject.Find("Light Probe Group").GetComponent<LightProbeGroup>();
            Vector3[] tempPositions = unityGroup.probePositions;
            Vector3 minPositin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 maxPositin = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            for (int i = 0; i < tempPositions.Length; i++)
            {
                maxPositin.x = tempPositions[i].x > maxPositin.x ? tempPositions[i].x : maxPositin.x;
                maxPositin.y = tempPositions[i].y > maxPositin.y ? tempPositions[i].y : maxPositin.y;
                maxPositin.z = tempPositions[i].z > maxPositin.z ? tempPositions[i].z : maxPositin.z;

                minPositin.x = tempPositions[i].x < minPositin.x ? tempPositions[i].x : minPositin.x;
                minPositin.y = tempPositions[i].y < minPositin.y ? tempPositions[i].y : minPositin.y;
                minPositin.z = tempPositions[i].z < minPositin.z ? tempPositions[i].z : minPositin.z;
                probePositions.Add(tempPositions[i]);

            }
            Vector3 scene_position = minPositin;
            Vector3 scene_size = (maxPositin - minPositin);


            //_probe_res = new Vector3Int(Mathf.CeilToInt((_scene_size.x+1) / Probe_space),
            //   Mathf.CeilToInt((_scene_size.y +1)/ Probe_space),
            //   Mathf.CeilToInt((_scene_size.z+1) / Probe_space));
            Vector3Int volume_res = new Vector3Int(Mathf.CeilToInt(scene_size.x / _volumeSpace),
               Mathf.CeilToInt(scene_size.y / _volumeSpace),
               Mathf.CeilToInt(scene_size.z / _volumeSpace));





            List<SH9> precomputed_transfer = new List<SH9>();
            List<uint> precomputed_ID = new List<uint>();

            //Dictionary<Cluster_ID, uint> surfel_ID = new Dictionary<Cluster_ID, uint>(); //serialized ID
            Dictionary<uint, List<Point>> surfel_cluster = new Dictionary<uint, List<Point>>();

            List<Vector2Int> range = new List<Vector2Int>();
            _num_primitive = 0;


            //int num_probe = Mathf.CeilToInt(_probe_res.x * _probe_res.y * _probe_res.z);
            int num_probe = probePositions.Count;
            Debug.Log("bake probe......num:" + num_probe);
            for (int i = 0; i < num_probe; i++)
            {
                UnityEditor.EditorUtility.DisplayProgressBar(num_probe+"个Probe烘焙中......当前："+ (i + 1), "", (float)(i+1) / (num_probe));
                yield return null;
                var probe_pos = probePositions[i];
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
                            surfel_cluster[ID].Add(new Point(pos_cpu[tex], normal_cpu[tex], new Vector3(c.r / 255.0f, c.g / 255.0f, c.b / 255.0f)));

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
                    //Debug.Log("weightSum:" + weightSum);
                    float normWeight = 4.0f * 3.1415926f / weightSum;

                    int start = precomputed_transfer.Count;
                    foreach (var tw in transfer_weight)
                    {
                        precomputed_ID.Add(tw.Key);
                        SH9 tempSH = tw.Value;
                        tempSH.Multiply(normWeight * surfel_cluster[tw.Key].Count);
                        precomputed_transfer.Add(tempSH);
                    }
                    int end = precomputed_transfer.Count;
                    range.Add(new Vector2Int(start, end));
                    transfer_weight.Clear();
                }
            }
            Debug.Log("precomputed_transfer:" + precomputed_transfer.Count);

            yield return null;
            WriteToTransfer(precomputed_transfer, precomputed_ID);
            yield return null;
            WriteToProbeRange(range);
            yield return null;
            WriteToPrimitive(surfel_cluster);
            ////_transfer_buffer.SetData(precomputed_transfer.ToArray());
            //// _ID_buffer.SetData(precomputed_ID.ToArray());

           
            yield return null;
            VolumeWeights(scene_position, volume_res, tempPositions);

            UnityEditor.EditorUtility.ClearProgressBar();
            _bakingProbe  = false;
        }

        private void WriteToTransfer(List<SH9> precomputed_transfer,List<uint> precomputed_ID)
        {
           
            var outfile = Path.Combine(Application.dataPath, "Resources", "data/transfer.txt");
            if (System.IO.File.Exists(outfile))
            {
                Debug.Log("删除transfer.txt");
                System.IO.File.Delete(outfile);
            }
            Debug.Log("写入transfer, count:" + precomputed_transfer.Count);
            TextWriter writer = new StreamWriter(outfile, false);
            int i = 0;
            foreach (var trans in precomputed_transfer)
            {
                writer.WriteLine(string.Format("{0} {1} {2} {3} {4} {5} {6} {7} {8} {9}", trans.data_0, trans.data_1, trans.data_2, trans.data_3, trans.data_4, trans.data_5, trans.data_6, trans.data_7, trans.data_8,
                    precomputed_ID[i++]));
            }
            writer.Close();
        }

        private void WriteToProbeRange(List<Vector2Int> range)
        {
            
            var outfile = Path.Combine(Application.dataPath, "Resources", "data/range.txt");
            if (System.IO.File.Exists(outfile))
            {
                Debug.Log("删除range.txt");
                System.IO.File.Delete(outfile);
            }
            Debug.Log("写入range, count:" + range.Count);
            TextWriter writer = new StreamWriter(outfile, false);
            int i = 0;
            foreach (var r in range)
            {
                writer.WriteLine(string.Format("{0} {1}", r.x, r.y));
            }
            writer.Close();
        }

        private void WriteToPrimitive(Dictionary<uint, List<Point>> surfel_cluster)
        {
            var outfile = Path.Combine(Application.dataPath, "Resources", "data/primitive.txt");
            if (System.IO.File.Exists(outfile))
            {
                Debug.Log("删除primitive.txt");
                System.IO.File.Delete(outfile);
            }
            Debug.Log("写入primitive:" + _num_primitive);
            TextWriter writer = new StreamWriter(outfile, false);

           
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
             
            }
            writer.Close();
        }

        private void VolumeWeights(Vector3 scene_position,Vector3Int volume_res,Vector3[] probePositions)
        {
            int[] outIndices;
            Vector3[] outPositions;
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
                Vector3 pos = scene_position + new Vector3((0.5f + volume_ID.x) * volume_ds.x, (0.5f + volume_ID.y) * volume_ds.y, (0.5f + volume_ID.z) * volume_ds.z); ;
                return pos;
            };


            Func<Vector3, Vector3, float, float> hit_scene = (P, A, d) =>
            {
                Vector3 dir = A - P;
                dir.Normalize();
                if (Physics.Raycast(P, dir, (A - P).magnitude, 1))
                {
                    return Mathf.Clamp(4.0f - (A - P).magnitude, 2.0f, 4.0f);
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
                                result.weight0123[volumeIndex] = new Vector4(t.indices[0], t.indices[1], t.indices[2], t.indices[3]);
                                result.weight4567[volumeIndex] = new Vector4(p.x, p.y, p.z, w);

                                Vector3 A = probePositions[t.indices[0]];
                                Vector3 B = probePositions[t.indices[1]];
                                Vector3 C = probePositions[t.indices[2]];
                                Vector3 D = probePositions[t.indices[3]];


                                result.weight4567[volumeIndex].x = Mathf.Pow(result.weight4567[volumeIndex].x, hit_scene(P, A, p.x));
                                result.weight4567[volumeIndex].y = Mathf.Pow(result.weight4567[volumeIndex].y, hit_scene(P, B, p.y));
                                result.weight4567[volumeIndex].z = Mathf.Pow(result.weight4567[volumeIndex].z, hit_scene(P, C, p.z));
                                result.weight4567[volumeIndex].w = Mathf.Pow(result.weight4567[volumeIndex].w, hit_scene(P, D, w));

                                break;
                            }
                        }
                    }


            WriteToVolumeWeights(result);
            result.weight0123 = null;
            result.weight4567 = null;

        }


        private void WriteToVolumeWeights(Volume_weight result)
        {
            var outfile = Path.Combine(Application.dataPath, "Resources", "data/weight.txt");
            if (System.IO.File.Exists(outfile))
            {
                Debug.Log("删除weight.txt");
                System.IO.File.Delete(outfile);
            }
            Debug.Log("写入VolumeWeights, count:" + result.weight0123.Length);
            TextWriter writer = new StreamWriter(outfile, false);

            int count = result.weight0123.Length;
            for(int i = 0; i < count; i++)
            {
                var w0123 = result.weight0123[i];
                var w4567 = result.weight4567[i];
                writer.WriteLine(string.Format("{0} {1} {2} {3} {4} {5} {6} {7}", w0123.x, w0123.y, w0123.z, w0123.w,
                    w4567.x, w4567.y, w4567.z, w4567.w));
            }
            writer.Close();
        }
#endif
    }

}
