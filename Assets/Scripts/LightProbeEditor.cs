using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;
using UnityEngine;
using System.Linq;
using Object = UnityEngine.Object;
using UnityEditor;

namespace MPipe
{
#if UNITY_EDITOR
    [CustomEditor(typeof(LightProbe))]
    public class LightProbeInspector : Editor
    {
        private static class Styles
        {
            public static readonly GUIContent showWireframe = EditorGUIUtility.TrTextContent("Show Wireframe", "Show the tetrahedron wireframe visualizing the blending between probes.");
            public static readonly GUIContent selectedProbePosition = EditorGUIUtility.TrTextContent("Selected Probe Position", "The local position of this probe relative to the parent group.");
            public static readonly GUIContent addProbe = EditorGUIUtility.TrTextContent("Add Probe");
            public static readonly GUIContent deleteSelected = EditorGUIUtility.TrTextContent("Delete Selected");
            public static readonly GUIContent selectAll = EditorGUIUtility.TrTextContent("Select All");
            public static readonly GUIContent duplicateSelected = EditorGUIUtility.TrTextContent("Duplicate Selected");
            public static readonly GUIContent performDeringing = EditorGUIUtility.TrTextContent("Remove Ringing", "When enabled, removes visible overshooting often observed as ringing on objects affected by intense lighting at the expense of reduced contrast.");
            public static readonly GUIContent editModeButton;

            static Styles()
            {
                editModeButton = EditorGUIUtility.IconContent("EditCollider");
            }
        }
       
        RaycastHit hit;
        public LightProbe script;


        private bool m_EditingProbes;
        private List<GameObject> probeObjs=new List<GameObject>();

        private void OnEnable()
        {
            script = (LightProbe)target;

        }

        private void OnDisable()
        {
           
        }
        
        private void OnDestroy()
        {
           // SceneView.duringSceneGui -= OnSceneGUICallback;
            
        }


        #region Inspector
        public override void OnInspectorGUI()
        {
            
            EditorGUILayout.BeginVertical();

            script.Probe=(GameObject)EditorGUILayout.ObjectField("Probe模型",script.Probe, typeof(GameObject), false);
            script.ProbeMaterial = (Material)EditorGUILayout.ObjectField("Probe材质", script.ProbeMaterial, typeof(Material), false);
            script.Probe_space=EditorGUILayout.FloatField("Probe间距", script.Probe_space);
            string buttonCreate = (probeObjs.Count!=0) ? "删除全部": "自动添加";
            if (GUILayout.Button(buttonCreate)){
                if (!script.isAutoCreateProbe)
                {
                    CreateProbeAutomatically();
                }
                else
                {
                    DeleteProbeTotally();
                }
               
                script.isAutoCreateProbe ^= true;
            }


            
            string buttonDebugWin = DebugWindow.debugWin ? "关闭编辑窗口" : "打开编辑窗口";
            if (GUILayout.Button(buttonDebugWin))
            {
                if (DebugWindow.debugWin==null)
                {
                    DebugWindow.ShowWin();
                    DebugWindow.debugWin.table = script;
                  
                }
                else
                {
                    DebugWindow.CloseWin();
                }

                script.isOpenDebugWindow ^= true;
            }

            EditorGUILayout.EndVertical(); 
        }
        #endregion






        public void CreateProbeAutomatically()
        {
            if (script.Probe == null) return;

            Vector3Int scene_size = new Vector3Int(12, 12, 12);
            Vector3Int probe_res = new Vector3Int(Mathf.CeilToInt(2.0f * scene_size.x / script.Probe_space),
                Mathf.CeilToInt(2.0f * scene_size.y / script.Probe_space),
                Mathf.CeilToInt(2.0f * scene_size.z / script.Probe_space));

            Vector3 ds = new Vector3(2.0f / probe_res.x * scene_size.x, 2.0f / probe_res.y * scene_size.y, 2.0f / probe_res.z * scene_size.z);

            GameObject lightProbeGroup = GameObject.Find("LightProbeGroup");
            for (int z_i = 0; z_i < probe_res.z; z_i++)
                for (int y_i = 0; y_i < probe_res.y; y_i++)
                    for (int x_i = 0; x_i < probe_res.x; x_i++)
                    {
                        Vector3 pos = -scene_size + new Vector3(ds.x * (x_i + 0.5f), ds.y * (y_i + 0.5f), ds.z * (z_i + 0.5f));
                        //probePositions.Add(pos);
                        var instance = Instantiate(script.Probe.GetComponentInChildren<Transform>().gameObject);
                        instance.transform.parent = lightProbeGroup.transform;
                        instance.transform.position = pos;
                        instance.layer = LayerMask.NameToLayer("PRTProbe");
                        instance.transform.GetChild(0).GetComponent<MeshRenderer>().material = script.ProbeMaterial;
                        for (int k = 0; k < instance.transform.childCount; k++)
                        {
                            instance.transform.GetChild(k).gameObject.layer = LayerMask.NameToLayer("PRTProbe");
                        }

                        probeObjs.Add(instance);
                    }

            Debug.Log("probe count:" + probeObjs.Count);

        }
        public void DeleteProbeTotally()
        {

            foreach (var v in probeObjs)
            {
                DestroyImmediate(v);
            }
            probeObjs.Clear();
        }

















        private Ray GUIPointToWorldRayPrecise(Vector2 guiPoint, float startZ = float.NegativeInfinity)
        {
            Camera camera = Camera.current;
            if (!camera)
            {
                Debug.LogError("Unable to convert GUI point to world ray if a camera has not been set up!");
                return new Ray(Vector3.zero, Vector3.forward);
            }

            if (float.IsNegativeInfinity(startZ))
            {
                startZ = camera.nearClipPlane;
            }

            Vector2 screenPixelPos = HandleUtility.GUIPointToScreenPixelCoordinate(guiPoint);
            Rect viewport = camera.pixelRect;

            Matrix4x4 camToWorld = camera.cameraToWorldMatrix;
            Matrix4x4 camToClip = camera.projectionMatrix;
            Matrix4x4 clipToCam = camToClip.inverse;

            // calculate ray origin and direction in world space
            Vector3 rayOriginWorldSpace;
            Vector3 rayDirectionWorldSpace;

            // first construct an arbitrary point that is on the ray through this screen pixel (remap screen pixel point to clip space [-1, 1])
            Vector3 rayPointClipSpace = new Vector3(
                (screenPixelPos.x - viewport.x) * 2.0f / viewport.width - 1.0f,
                (screenPixelPos.y - viewport.y) * 2.0f / viewport.height - 1.0f,
                0.95f
            );

            // and convert that point to camera space
            Vector3 rayPointCameraSpace = clipToCam.MultiplyPoint(rayPointClipSpace);

            if (camera.orthographic)
            {
                // ray direction is always 'camera forward' in orthographic mode
                Vector3 rayDirectionCameraSpace = new Vector3(0.0f, 0.0f, -1.0f);
                rayDirectionWorldSpace = camToWorld.MultiplyVector(rayDirectionCameraSpace);
                rayDirectionWorldSpace.Normalize();

                // in camera space, the ray origin has the same XY coordinates as ANY point on the ray
                // so we just need to override the Z coordinate to startZ to get the correct starting point
                // (assuming camToWorld is a pure rotation/offset, with no scale)
                Vector3 rayOriginCameraSpace = rayPointCameraSpace;
                rayOriginCameraSpace.z = startZ;

                // move it to world space
                rayOriginWorldSpace = camToWorld.MultiplyPoint(rayOriginCameraSpace);
            }
            else
            {
                // in projective mode, the ray passes through the origin in camera space
                // so the ray direction is just (ray point - origin) == (ray point)
                Vector3 rayDirectionCameraSpace = rayPointCameraSpace;
                rayDirectionCameraSpace.Normalize();

                rayDirectionWorldSpace = camToWorld.MultiplyVector(rayDirectionCameraSpace);

                // calculate the correct startZ offset from the camera by moving a distance along the ray direction
                // this assumes camToWorld is a pure rotation/offset, with no scale, so we can use rayDirection.z to calculate how far we need to move
                Vector3 cameraPositionWorldSpace = camToWorld.MultiplyPoint(Vector3.zero);
                Vector3 originOffsetWorldSpace = rayDirectionWorldSpace * Mathf.Abs(startZ / rayDirectionCameraSpace.z);
                rayOriginWorldSpace = cameraPositionWorldSpace + originOffsetWorldSpace;
            }

            return new Ray(rayOriginWorldSpace, rayDirectionWorldSpace);
        }
        private bool RaycastProbes(out GameObject hitObj, out Vector3 dir, out RaycastHit raycastHit)
        {

            dir = Vector3.one;
            raycastHit = new RaycastHit();
            hitObj = null;
            if (script == null) return false;
            Ray mouseRay = GUIPointToWorldRayPrecise(Event.current.mousePosition);
            dir = mouseRay.direction;
            float minDist = float.MaxValue;
         
            RaycastHit hit;
            if (Physics.Raycast(mouseRay, out hit, Mathf.Infinity, LayerMask.NameToLayer("PRTProbe")))
            {
                if (hit.distance < minDist)
                {
                    raycastHit = hit;
                    Debug.Log(hit.collider.gameObject.transform.position);
                    return true;

                }
            }

            return false;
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
    }
#endif

}
