using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MPipe
{
#if UNITY_EDITOR
    public class DebugWindow : EditorWindow
    {

        private class TetrahedraData{

            public Vector3 A;
            public Vector3 B;
            public Vector3 C;
            public Vector3 D;

            public Matrix4x4 m;

            public bool isValid = false;

        }
        private static class Styles
        {
            public static readonly GUIContent bakeProbe = EditorGUIUtility.TrTextContent("烘焙Probe，时间较长");
            public static readonly GUIContent selectedProbePosition = EditorGUIUtility.TrTextContent("当前选择的Probe坐标", "The local position of this probe relative to the parent group.");
            public static readonly GUIContent addProbe = EditorGUIUtility.TrTextContent("增加Probe");
            public static readonly GUIContent deleteProbe = EditorGUIUtility.TrTextContent("删除Probe");
            public static readonly GUIContent copytoUnityGroup = EditorGUIUtility.TrTextContent("复制到Unity自带组件");
            public static readonly GUIContent probeCount = EditorGUIUtility.TrTextContent("Probe数量");
            public static readonly GUIContent unityGroup = EditorGUIUtility.TrTextContent("Unity Group组件");
            public static readonly GUIContent showProbe = EditorGUIUtility.TrTextContent("是否显示Probe");
            public static readonly GUIContent showCubeMap = EditorGUIUtility.TrTextContent("是否显示当前probe对应的cubeMap");
           
            public static readonly GUIContent editModeButton;

        }


        enum ProbeTextureType
        {
            Position,
            Normal,
            Albedo
        }
        static int ProbeEditHash = "ProbeEditHash".GetHashCode();

        public static DebugWindow debugWin { get; set; }

        private ProbeTextureType _probeTextureType;
           
        private Vector2 _scrollPos = Vector2.zero;
        public LightProbe table { private get; set; }
        private ProbeObject _probeAsset;
        private GameObject _probePrefab;
        private Material _probeMaterial;
        private int _probeSpace=4;
        private float _volumeSpace = 0.25f;
        private bool _isAutocreate = false;
       
        private GameObject _preSelObj;
        private Vector3 _selectedProbePosition;

        private bool _isShowProbe = false;
        private bool _isShowDebugTexture = false;
        private int _probeCount = 0;

        LightProbeGroup unityProbeGroup;

        public static void ShowWin()
        {
            if (debugWin == null)
            {
                debugWin = (DebugWindow)EditorWindow.GetWindow(typeof(DebugWindow), false, "DebugWindow", true);//创建窗口
                
            }
            //debugWin.Init();
            debugWin.Show();//展示
            Vector3 pos = Vector3.zero;

        }

        public static void CloseWin()
        {
            debugWin.hideFlags = HideFlags.DontSaveInEditor;
            if (debugWin == null) return;
            debugWin.Close();         
        }


        public void Init()
        {
            _probeAsset = Resources.Load<ProbeObject>("ProbeAsset");
            _probePrefab = _probeAsset.ProbePrefab;
            _probeMaterial=_probeAsset.ProbeMaterial;
            _probeSpace =  _probeAsset.ProbeSpace;
            _isAutocreate =  _probeAsset.IsAutocreate;

          
        }


        public void SaveAsset()
        {
            //_probeAsset.ProbePrefab= _probePrefab;
            //_probeAsset.ProbeMaterial= _probeMaterial;
            //_probeAsset.ProbeSpace= _probeSpace;
            //_probeAsset.IsAutocreate= _isAutocreate;
           
        }


        private void OnInspectorUpdate()
        {
            Teststh();


            Repaint();
            if (table == null)
            {
                table = GameObject.Find("PRT").GetComponent<LightProbe>();
            }
            if (_probePrefab == null)
            {
                _probePrefab =(GameObject)Resources.Load("data/probe");     
                _probeMaterial = Resources.Load<Material>("Materials/CastLight");
                unityProbeGroup = GameObject.FindObjectOfType<LightProbeGroup>();
            }
            
        }

        



        private void OnGUI()
        {
            GameObject[] sel0bjs = Selection.gameObjects;
            if (sel0bjs.Length == 1&& sel0bjs[0].layer == LayerMask.NameToLayer("PRTProbe")){
                if (sel0bjs[0].GetComponent<MeshRenderer>())
                {
                    _selectedProbePosition = sel0bjs[0].transform.position;
                }
               
            }
          
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);
            EditorGUILayout.BeginVertical();


            _probePrefab = (GameObject)EditorGUILayout.ObjectField("Probe模型", _probePrefab, typeof(GameObject), false);
            _probeMaterial = (Material)EditorGUILayout.ObjectField("Probe材质", _probeMaterial, typeof(Material), false);
            _probeSpace = EditorGUILayout.IntField("Probe间距", _probeSpace);
            _volumeSpace = EditorGUILayout.FloatField("Volume间距", _volumeSpace);

            //EditorGUI.BeginChangeCheck();
            string buttonCreate = _isAutocreate ? "删除全部" : "自动添加";
            if (GUILayout.Button(buttonCreate))
            {
                if (!_isAutocreate)
                {
                    CreateProbeAutomatically();
                }
                else
                {
                    DeleteProbeTotally();
                }

                _isAutocreate ^= true;
            }

            _selectedProbePosition=EditorGUILayout.Vector3Field(Styles.selectedProbePosition, _selectedProbePosition);
            if (GUILayout.Button(Styles.addProbe))
            {
                GameObject lightProbeGroup = GameObject.Find("LightProbeGroup");

                GameObject[] selObjs = Selection.gameObjects;

                foreach(var o in sel0bjs) {
                    if (o.gameObject.layer != LayerMask.NameToLayer("PRTProbe")) continue;
                    Vector3 pos = o.transform.position;
                    var instance = Instantiate(_probePrefab.GetComponentInChildren<Transform>().gameObject);
                    instance.transform.parent = lightProbeGroup.transform;
                    instance.transform.position = pos;
                    instance.layer = LayerMask.NameToLayer("PRTProbe");
                    instance.transform.GetChild(0).GetComponent<MeshRenderer>().material = _probeMaterial;
                    for (int k = 0; k < instance.transform.childCount; k++)
                    {
                        instance.transform.GetChild(k).gameObject.layer = LayerMask.NameToLayer("PRTProbe");
                    }
                }
            }


            if (GUILayout.Button(Styles.deleteProbe))
            {
                GameObject[] objs= Selection.gameObjects;
                foreach(var o in objs)
                {
                    if(o.layer==LayerMask.NameToLayer("PRTProbe")
                        && o.GetComponent<MeshRenderer>())
                    {
                       Object.DestroyImmediate(o.transform.parent.gameObject);
                    }
                }

            }

            {
                GameObject lightProbeGroup = GameObject.Find("LightProbeGroup");
                _probeCount = lightProbeGroup.transform.childCount;
                EditorGUILayout.LabelField(Styles.probeCount.text+string.Format(":{0}", _probeCount));
            }
           


            unityProbeGroup = (LightProbeGroup)EditorGUILayout.ObjectField(
            Styles.unityGroup,     // string
            unityProbeGroup,       // Object
            typeof(LightProbeGroup),     // Type
            true);

            if (GUILayout.Button(Styles.copytoUnityGroup))
            {

                GameObject lightProbeGroup = GameObject.Find("LightProbeGroup");
                List<Vector3> probePostions = new List<Vector3>();
                for (int i = 0; i < lightProbeGroup.transform.childCount; i++)
                {
                    probePostions.Add(lightProbeGroup.transform.GetChild(i).GetChild(0).position);
                }
                Vector3[] positions = new Vector3[probePostions.Count];
                for(int i = 0; i < probePostions.Count; i++)
                {
                    positions[i] = probePostions[i];
                }
                unityProbeGroup.probePositions = positions;
            }

            if (GUILayout.Button(Styles.bakeProbe))
            {
                if (table)
                {
                    Debug.Log("BakeProbe");
                    table.BakeProbe(_volumeSpace);
                }
            }

            _isShowProbe= EditorGUILayout.Toggle(Styles.showProbe, _isShowProbe);
            if (_isShowProbe)
            {
                GameObject lightProbeGroup = GameObject.Find("LightProbeGroup");
                for (int i = 0; i < lightProbeGroup.transform.childCount; i++)
                {
                    lightProbeGroup.transform.GetChild(i).gameObject.SetActive(true);
                }
            }
            else
            {
                GameObject lightProbeGroup = GameObject.Find("LightProbeGroup");
                for (int i = 0; i < lightProbeGroup.transform.childCount; i++)
                {
                    lightProbeGroup.transform.GetChild(i).gameObject.SetActive(false);
                }
            }

            _isShowDebugTexture = EditorGUILayout.Toggle(Styles.showCubeMap,_isShowDebugTexture);
            if (_isShowDebugTexture)
            {
                _probeTextureType = (ProbeTextureType)EditorGUILayout.EnumPopup(_probeTextureType);
                DrawCubeMap(_probeTextureType);
            }
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndScrollView();
 
        }

        private void DrawCubeMap(ProbeTextureType type)
        {
            if (table == null) return;

            string[] names = new string[] { "前", "后","上", "下", "左", "右" };
            for (int i = 0; i < 6; i++)
            {
                GUILayout.Space(10);
                DrawTexture(table.DebugTexture((int)type)[i], names[i]);
            }
        }
        void DrawTexture(Texture texture, string label = null)
        {
            if (texture == null)
                return;

            EditorGUILayout.Space();
            if (!string.IsNullOrEmpty(label))
            {
                EditorGUILayout.LabelField(label);
                EditorGUILayout.LabelField(string.Format("    Size: {0} X {1}", texture.width, texture.height));
            }
            else
            {
                EditorGUILayout.LabelField(string.Format("Size: {0} X {1}", texture.width, texture.height));
            }

            EditorGUI.DrawPreviewTexture(GUILayoutUtility.GetAspectRect((float)texture.width / texture.height), texture);
        }



        public void CreateProbeAutomatically()
        {
            if (_probePrefab == null) return;

            Vector3Int scene_size = new Vector3Int(32, 32, 32);
            Vector3Int probe_res = new Vector3Int(Mathf.CeilToInt(2.0f * scene_size.x /_probeSpace),
                Mathf.CeilToInt(2.0f * scene_size.y / _probeSpace),
                Mathf.CeilToInt(2.0f * scene_size.z / _probeSpace));

            Vector3 ds = new Vector3(2.0f / probe_res.x * scene_size.x, 2.0f / probe_res.y * scene_size.y, 2.0f / probe_res.z * scene_size.z);

            GameObject lightProbeGroup = GameObject.Find("LightProbeGroup");
            for (int z_i = 0; z_i < probe_res.z; z_i++)
                for (int y_i = 0; y_i < probe_res.y; y_i++)
                    for (int x_i = 0; x_i < probe_res.x; x_i++)
                    {
                        Vector3 pos = -scene_size + new Vector3(ds.x * (x_i + 0.5f), ds.y * (y_i + 0.5f), ds.z * (z_i + 0.5f));
                       
                        var instance = Instantiate(_probePrefab.GetComponentInChildren<Transform>().gameObject);
                        instance.transform.parent = lightProbeGroup.transform;
                        instance.transform.position = pos;
                        instance.layer = LayerMask.NameToLayer("PRTProbe");
                        instance.transform.GetChild(0).GetComponent<MeshRenderer>().material = _probeMaterial;
                        for (int k = 0; k < instance.transform.childCount; k++)
                        {
                            instance.transform.GetChild(k).gameObject.layer = LayerMask.NameToLayer("PRTProbe");
                        }

                        
                    }

            

        }
        public void DeleteProbeTotally()
        {
            GameObject lightProbeGroup = GameObject.Find("LightProbeGroup");
            List<GameObject> probeObjs = new List<GameObject>();
            for (int i = 0; i < lightProbeGroup.transform.childCount; i++)
            {
                probeObjs.Add(lightProbeGroup.transform.GetChild(i).gameObject);
            }
            foreach (var v in probeObjs)
            {
                DestroyImmediate(v);
            }
            probeObjs.Clear();
           
        }


        private void Teststh()
        {
            int id = 4645;
            Vector4 r0 = new Vector4(7118997,86128,-2005704353,0);
            if (r0.x == -1) return;

            Vector4 r1 = new Vector4((uint)(r0.y) >> 23, (uint)r0.x >> 9, (uint)r0.y >> 19, (uint)r0.y >> 21);
            r0.w = r1.y;
            Vector4 r2 = Vector4.zero;//(r0.x的低9位,r0.x的次低9位)
            r2.x = (int)(r0.x) & 0x1FF;
            r2.y = (int)(r0.w) & 0x1FF;
            r2.z = r2.x * 4;
            r2.w = r2.y * 4;


            //r0.y(9位,2位,2位)
            Vector4 r3;
            r3.x = (int)r1.z & 3;
            r3.y = (int)r1.w & 3;


            Vector4 r4=new Vector4((uint)r0.y >> 25, (uint)r0.y >> 27, (uint)r0.y >> 29, (uint)r0.z >> 8);//y的最高9位分为 3,2,2,2
            r1.y = r4.x;          r1.z = r4.y;         r1.w = r4.z;
            r1.x = (int)r1.x & 3;
            r1.y = (int)r1.y & 3;
            r1.z = (int)r1.z & 3;
            r1.w = (int)r1.w & 3;
            r4.z = r0.z;

            //(z的低8位,次低8位)
            r3.z = (int)r4.z & 255;
            r3.w = (int)r4.w & 255;
            
            r4.z = r3.z * 158.65532f;
            r4.w = r3.w * 158.65532f;



            //z拆成8,8,8,8
            //x拆成 6,8,9,9
            Vector4 r5 = new Vector4((uint)r0.x >> 18, (uint)r0.z >> 16, (uint)r0.z >> 24);
            r5.x = (int)r5.x&255;
            r5.y = (int)r5.y & 255;
            r5.z = (int)r5.z & 255;

            r0.z = r5.x / 255.0f;
            r5.x = r5.y * 2.0f / 255.0f - 1.0f;
            r5.z = r5.z * 2.0f / 255.0f - 1.0f;

            r0.w = r5.x*r5.x+r5.z*r5.z;
            r0.w = Mathf.Max(0f, 1.0f - r0.w);
            r5.y = Mathf.Sqrt(r0.w);

            r0.w = 4 << (int)r3.x;
            r3.z = r2.z;
            r3.w = r2.w;

            r2.x = r2.x * 4 + r0.w;
            r2.y = r2.y * 4 + r0.w;

            Vector4 r6 = Vector4.zero;
            r6.x = r2.x;
            r6.z = r2.y;

            r1.x = (r1.x== 3?1:0);
            r1.y = (r1.y == 3 ? 1 : 0);
            r1.z = (r1.z == 3 ? 1 : 0);
            r1.w = (r1.w == 3 ? 1 : 0);

            r1.x = (int)r1.y | (int)r1.x;
            r1.y = (int)r1.w | (int)r1.z;

            r1.z = (int)r2.z & -8;
            r1.w = (int)r2.w & -8;

            r4.x = r1.x == 1 ? r1.z : r3.z;
            r4.y = r1.y == 1 ? r1.w : r3.w;

            r1.x = 1.0f;r1.z = 1.0f;
            r1.y = 1.0f / 255f;

            Vector4 r7 = Vector4.zero;
            r7.x=r4.x*r1.z + 0.0f;
            r7.y = r4.z * r1.y + 0.0f;
            r7.z = r4.y * r1.z + 0.0f;

            r6.y = r4.w;
            r1.x = r6.x * r1.x + 0f;
            r1.y = r6.y * r1.y + 0f;
            r1.z = r6.z * r1.z + 0f;

            float[] cb12 = new float [4]{0f,1.70486f,0.00001f,-0.17649f };
            r4.x = cb12[0] * r1.y;
            r4.y = cb12[1] * r1.y;
            r4.z = cb12[2] * r1.y;
            r4.w = cb12[3] * r1.y;



        }
    }
#endif
}
