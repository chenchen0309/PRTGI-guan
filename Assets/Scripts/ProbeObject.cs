using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace MPipe
{
    [CreateAssetMenu(fileName = "ProbeAsset", menuName = "ProbeObject")]
    public class ProbeObject : ScriptableObject
    {
        public GameObject ProbePrefab;
        public Material ProbeMaterial;
        public int ProbeSpace = 3;
        public bool IsAutocreate = false;

        //[SerializeField]
       // public List<Vector3> ProbePositions;
       // public List<GameObject> Probes;
    }
}
