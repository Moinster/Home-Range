using System.Linq;
using HomeRange.Course;
using UnityEditor;
using UnityEngine;

/// <summary>Counts the triangles of every tree, level by level, wood and leaves apart. From a command line: -executeMethod TreeReport.Run -out file.csv</summary>
public static class TreeReport
{
    public static void Run()
    {
        var args = System.Environment.GetCommandLineArgs(); int k = System.Array.IndexOf(args, "-out"); var l = new System.Collections.Generic.List<string> { "tree,level,switch,fade,triangles,wood,leaves,vertices,width,height,uv2" };
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Generated" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p))
        {
            var g = AssetDatabase.LoadAssetAtPath<GameObject>(guid).GetComponent<LODGroup>(); if (!g) continue; var lods = g.GetLODs();
            for (int i = 0; i < lods.Length; i++) foreach (var r in lods[i].renderers)
            {
                var m = r.GetComponent<MeshFilter>().sharedMesh; int wood = 0, leaf = 0; for (int s = 0; s < m.subMeshCount; s++) { int n = (int)m.GetIndexCount(s) / 3; if (r.sharedMaterials[s].shader.name == "HomeRange/Foliage") leaf += n; else wood += n; }
                l.Add($"{g.name},{i},{lods[i].screenRelativeTransitionHeight:0.000},{lods[i].fadeTransitionWidth:0.00},{wood + leaf},{wood},{leaf},{m.vertexCount},{Mathf.Max(m.bounds.size.x, m.bounds.size.z):0.00},{m.bounds.max.y:0.00},{m.uv2.Length > 0}");
            }
        }
        System.IO.File.WriteAllLines(args[k + 1], l); Debug.Log("[trees] " + (l.Count - 1) + " levels");
    }
}
