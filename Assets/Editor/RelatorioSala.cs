using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Gera um relatório em texto da sala (Ambiente): posições, o que está no campo de visão,
// materiais, luzes e pós-processamento. Arquivo: <projeto>/RelatorioSala.txt
public static class RelatorioSala
{
    [MenuItem("Tools/Gerar relatório da sala")]
    public static void Gerar()
    {
        var sb = new StringBuilder();
        var cam = Camera.main;
        Plane[] frustum = null;
        if (cam != null)
        {
            sb.AppendLine($"CAMERA pos={V(cam.transform.position)} fwd={V(cam.transform.forward)} fov={cam.fieldOfView} near={cam.nearClipPlane}");
            var t = cam.transform.parent;
            if (t != null) sb.AppendLine($"  pai={t.name} pos={V(t.position)} rot={V(t.eulerAngles)}");
            frustum = GeometryUtility.CalculateFrustumPlanes(cam);
        }

        sb.AppendLine($"\nRENDER ambient={RenderSettings.ambientMode} sky={RenderSettings.ambientSkyColor} int={RenderSettings.ambientIntensity} skybox={(RenderSettings.skybox ? RenderSettings.skybox.name : "null")} fog={RenderSettings.fog}");
        sb.AppendLine($"LIGHTMAPS={LightmapSettings.lightmaps.Length}");

        sb.AppendLine("\nLUZES");
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            sb.AppendLine($"  {Caminho(l.transform)} tipo={l.type} modo={l.lightmapBakeType} int={l.intensity} cor={l.color} range={l.range} sombras={l.shadows} ativo={l.isActiveAndEnabled} pos={V(l.transform.position)}");

        sb.AppendLine("\nVOLUMES");
        foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            sb.AppendLine($"  {Caminho(v.transform)} global={v.isGlobal} ativo={v.isActiveAndEnabled} perfil={(v.sharedProfile ? v.sharedProfile.name : "null")}");
            if (v.sharedProfile != null)
                foreach (var c in v.sharedProfile.components)
                    sb.AppendLine($"     - {c.GetType().Name} active={c.active}");
        }

        sb.AppendLine("\nOBJETOS (renderers ativos fora do Canvas)");
        var mats = new System.Collections.Generic.Dictionary<Material, int>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (r.GetComponentInParent<Canvas>() != null) continue;
            var b = r.bounds;
            bool visivel = frustum != null && GeometryUtility.TestPlanesAABB(frustum, b);
            float dist = cam != null ? Vector3.Distance(cam.transform.position, b.ClosestPoint(cam.transform.position)) : -1;
            string ms = string.Join(",", r.sharedMaterials.Where(m => m != null).Select(m => m.name));
            foreach (var m in r.sharedMaterials) if (m != null) mats[m] = mats.TryGetValue(m, out int n) ? n + 1 : 1;
            sb.AppendLine($"  {(visivel ? "[VE]" : "    ")} {Caminho(r.transform)} centro={V(b.center)} tam={V(b.size)} dist={dist:F2} mats={ms}");
        }

        sb.AppendLine("\nTRIANGULOS POR OBJETO (top 30, cena inteira, renderers ativos)");
        var lista = new System.Collections.Generic.List<(string nome, long tris, long verts)>();
        long totalTris = 0, totalVerts = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            Mesh m = null;
            if (r is SkinnedMeshRenderer smr) m = smr.sharedMesh;
            else { var mf = r.GetComponent<MeshFilter>(); if (mf != null) m = mf.sharedMesh; }
            if (m == null) continue;
            long t = 0; for (int i = 0; i < m.subMeshCount; i++) t += (long)m.GetIndexCount(i) / 3;
            lista.Add((Caminho(r.transform) + (r is SkinnedMeshRenderer ? " [skinned]" : ""), t, m.vertexCount));
            totalTris += t; totalVerts += m.vertexCount;
        }
        sb.AppendLine($"  TOTAL: {totalTris} triângulos, {totalVerts} vértices, {lista.Count} malhas");
        var grupos = lista.GroupBy(x => x.nome.Split('/').Length > 1 ? string.Join("/", x.nome.Split('/').Take(2)) : x.nome)
                          .Select(g => (g.Key, g.Sum(x => x.tris))).OrderByDescending(g => g.Item2).Take(30);
        foreach (var g in grupos) sb.AppendLine($"  {g.Item2,8}  {g.Key}");
        sb.AppendLine("\n  Maiores malhas individuais:");
        foreach (var x in lista.OrderByDescending(x => x.tris).Take(15)) sb.AppendLine($"  {x.tris,8}  {x.nome}");

        sb.AppendLine("\nMATERIAIS");
        foreach (var kv in mats.OrderByDescending(k => k.Value))
        {
            var m = kv.Key;
            string tex = m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") ? m.GetTexture("_BaseMap").name : (m.mainTexture ? m.mainTexture.name : "-");
            Vector2 tiling = m.HasProperty("_BaseMap") ? m.GetTextureScale("_BaseMap") : m.mainTextureScale;
            Color cor = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : (m.HasProperty("_Color") ? m.color : Color.white);
            sb.AppendLine($"  {m.name} usos={kv.Value} shader={m.shader.name} tex={tex} tiling={tiling} cor={cor} path={AssetDatabase.GetAssetPath(m)}");
        }

        string arq = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "RelatorioSala.txt");
        File.WriteAllText(arq, sb.ToString());
        Debug.Log("Relatório salvo em " + arq);
        EditorUtility.DisplayDialog("Relatório da sala", "Relatório salvo em:\n" + arq, "OK");
    }

    private static string V(Vector3 v) => $"({v.x:F2},{v.y:F2},{v.z:F2})";
    private static string Caminho(Transform t) => t.parent == null ? t.name : Caminho(t.parent) + "/" + t.name;
}
