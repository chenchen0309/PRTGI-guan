using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[ExecuteInEditMode]
public class Test : MonoBehaviour
{
    Vector3 prePosition;
    void Start()
    {
        //AssetDatabase.CreateAsset(Instantiate(LightmapSettings.lightProbes), "Assets/lightProbe.asset");
    }

    void Update()
    {

        Vector3[] dirs = new Vector3[]
        {
            new Vector3(1,0,0),
            new Vector3(-1,0,0),
            new Vector3(0,1,0),
            new Vector3(0,-1,0),
            new Vector3(0,0,1),
            new Vector3(0,0,-1),
        };
        int hit_count = 0;
        int inside_count = 0;
        foreach (var dir in dirs)
        {
            RaycastHit hit;
            Ray ray = new Ray(transform.position, dir);
            int lay = LayerMask.NameToLayer("Default");
            if (Physics.Raycast(ray, out hit, 12,0))
            {
                hit_count++;
                if (Vector3.Dot(dir, hit.normal) > 0.01)
                {
                    inside_count++;
                }

            }

        }

        Debug.Log("Test:"+hit_count+"   ;   "+inside_count);


    }
}
