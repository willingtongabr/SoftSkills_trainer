using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Melhorias visuais da sala de entrevista (usa só assets que já estão no projeto).
// Menu: Tools > Melhorar Sala            (pode rodar mais de uma vez)
//       Tools > Restaurar paredes originais
public static class MelhorarSala
{
    private const string CaminhoMaterialParede = "Assets/Materials/Parede_Escritorio.mat";
    private const string NomePlasterOriginal = "Generic_Plaster";
    private const string ChaveBackup = "MelhorarSala_PlasterGuid";

    private static readonly List<string> relatorio = new List<string>();

    [MenuItem("Tools/Melhorar Sala")]
    public static void Aplicar()
    {
        relatorio.Clear();
        var cena = EditorSceneManager.GetActiveScene();
        var ambiente = GameObject.Find("Ambiente");
        if (ambiente == null) { EditorUtility.DisplayDialog("Melhorar Sala", "Objeto 'Ambiente' não encontrado na cena.", "OK"); return; }

        TrocarParedes(ambiente);
        AjustarPosProcessamento();
        var novos = new List<GameObject>();
        AdicionarCafeAgua(ambiente, novos);
        AdicionarPlaca(ambiente, novos);

        foreach (var go in novos) MarcarEstatico(go);

        // Remove componentes "Missing Script" (sobras do HDRP removido)
        int faltando = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            faltando += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
        if (faltando > 0) relatorio.Add($"Removidos {faltando} componente(s) com script faltando (sobras do HDRP) — eram os avisos amarelos do Console.");

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();

        bool assar = EditorUtility.DisplayDialog("Melhorar Sala",
            "Pronto!\n\n- " + string.Join("\n- ", relatorio) +
            "\n\nRecalcular a iluminação agora (Generate Lighting)? Leva alguns minutos e deixa a cor nova das paredes e os objetos novos com a luz certa.",
            "Recalcular agora", "Depois");
        if (assar) RecalcularIluminacao();
    }

    // ------------------------------------------------------------ Iluminação
    // Resolução menor (melhor para celular) e mais amostras (menos ruído/manchas nas paredes).
    [MenuItem("Tools/Recalcular iluminação (qualidade)")]
    public static void RecalcularIluminacao()
    {
        var ls = Lightmapping.lightingSettings;
        if (ls == null) { EditorUtility.DisplayDialog("Iluminação", "A cena não tem Lighting Settings.", "OK"); return; }
        Undo.RecordObject(ls, "Ajustar iluminação");
        ls.lightmapResolution = 30f;
        ls.lightmapMaxSize = 1024;
        ls.lightmapPadding = 4;
        ls.directSampleCount = 64;
        ls.indirectSampleCount = 1024;
        ls.environmentSampleCount = 512;
        ls.maxBounces = 2;
        ls.filteringMode = LightingSettings.FilterMode.Advanced;
        ls.denoiserTypeDirect = LightingSettings.DenoiserType.OpenImage;
        ls.denoiserTypeIndirect = LightingSettings.DenoiserType.OpenImage;
        ls.denoiserTypeAO = LightingSettings.DenoiserType.OpenImage;
        ls.filterTypeDirect = LightingSettings.FilterType.Gaussian;
        ls.filterTypeIndirect = LightingSettings.FilterType.Gaussian;
        ls.filterTypeAO = LightingSettings.FilterType.Gaussian;
        ls.filteringGaussianRadiusDirect = 1f;
        ls.filteringGaussianRadiusIndirect = 3f;
        ls.filteringGaussianRadiusAO = 2f;
        EditorUtility.SetDirty(ls);
        AssetDatabase.SaveAssets();
        Lightmapping.BakeAsync();
        Debug.Log("[Melhorar Sala] Iluminação sendo recalculada (barra de progresso no canto inferior direito).");
    }

    // ------------------------------------------------------------ Otimização (triângulos)
    // Objetos pesados do pacote nappin que aparecem pouco na visão do candidato.
    // São DESATIVADOS (não apagados): "Restaurar objetos otimizados" traz de volta.
    private static readonly string[] Pesados =
    {
        "Ambiente/(Prb)PlantBox",          // 49 mil triângulos cada (jardineiras sob a janela)
        "Ambiente/(Prb)PlantBox (1)",
        "Ambiente/(Prb)PlantBox (2)",
        "Ambiente/(Prb)Plant2/plant2",     // 37 mil (planta em cima da estante)
        "Ambiente/(Prb)Plant2/plant2 (2)", // 37 mil (atrás do candidato, não aparece)
        "Ambiente/(Prb)BookPile7",         // 92 mil
        "Ambiente/(Prb)BookPile3",         // 44 mil
        "Ambiente/(Prb)PenHolder",         // 25 mil (uma caneta tem 12 mil!)
        "Ambiente/(Prb)DeskPlant",         // 18 mil
    };

    [MenuItem("Tools/Otimizar Sala (triângulos)")]
    public static void Otimizar() => DefinirPesados(false);

    [MenuItem("Tools/Restaurar objetos otimizados")]
    public static void RestaurarOtimizados() => DefinirPesados(true);

    private static void DefinirPesados(bool ativo)
    {
        long tris = 0; int n = 0;
        foreach (var caminho in Pesados)
        {
            var t = BuscarCaminho(caminho);
            if (t == null) continue;
            if (!ativo) tris += ContarTriangulos(t.gameObject);
            Undo.RecordObject(t.gameObject, "Otimizar Sala");
            t.gameObject.SetActive(ativo);
            if (ativo) tris += ContarTriangulos(t.gameObject);
            n++;
        }
        var cena = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        bool assar = EditorUtility.DisplayDialog("Otimizar Sala",
            (ativo ? $"{n} objetos reativados (+{tris:N0} triângulos)." : $"{n} objetos desativados (−{tris:N0} triângulos).") +
            "\n\nRecalcular a iluminação agora? (remove as sombras pré-calculadas dos objetos que saíram)", "Recalcular agora", "Depois");
        if (assar) RecalcularIluminacao();
    }

    private static Transform BuscarCaminho(string caminho)
    {
        var partes = caminho.Split('/');
        var raiz = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(t => t.parent == null && t.name == partes[0]);
        if (raiz == null) return null;
        Transform atual = raiz;
        for (int i = 1; i < partes.Length && atual != null; i++) atual = atual.Find(partes[i]);
        return atual;
    }

    private static long ContarTriangulos(GameObject go)
    {
        long t = 0;
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null) for (int i = 0; i < mf.sharedMesh.subMeshCount; i++) t += (long)mf.sharedMesh.GetIndexCount(i) / 3;
        return t;
    }

    // ------------------------------------------------------------ Paredes
    private static void TrocarParedes(GameObject ambiente)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMaterialParede);
        if (mat == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            mat = new Material(shader) { name = "Parede_Escritorio" };
            mat.SetColor("_BaseColor", new Color(0.95f, 0.93f, 0.89f)); // off-white quente
            mat.SetFloat("_Smoothness", 0.12f);
            mat.SetFloat("_Metallic", 0f);
            AssetDatabase.CreateAsset(mat, CaminhoMaterialParede);
        }
        mat.SetColor("_BaseColor", new Color(0.95f, 0.93f, 0.89f));
        EditorUtility.SetDirty(mat);

        int trocas = 0;
        foreach (var r in ambiente.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            bool mudou = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null && mats[i].name == NomePlasterOriginal)
                {
                    EditorPrefs.SetString(ChaveBackup, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(mats[i])));
                    mats[i] = mat; mudou = true; trocas++;
                }
            }
            if (mudou) { Undo.RecordObject(r, "Trocar parede"); r.sharedMaterials = mats; EditorUtility.SetDirty(r); }
        }
        relatorio.Add(trocas > 0 ? $"Paredes: textura ondulada trocada por pintura lisa off-white ({trocas} faces)." : "Paredes: já estavam com a pintura nova.");
    }

    [MenuItem("Tools/Restaurar paredes originais")]
    public static void RestaurarParedes()
    {
        var guid = EditorPrefs.GetString(ChaveBackup, "");
        var original = string.IsNullOrEmpty(guid) ? null : AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
        if (original == null)
        {
            var g = AssetDatabase.FindAssets("Generic_Plaster t:Material").FirstOrDefault();
            if (g != null) original = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
        }
        var nova = AssetDatabase.LoadAssetAtPath<Material>(CaminhoMaterialParede);
        if (original == null || nova == null) { EditorUtility.DisplayDialog("Restaurar", "Nada para restaurar.", "OK"); return; }

        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var mats = r.sharedMaterials; bool mudou = false;
            for (int i = 0; i < mats.Length; i++) if (mats[i] == nova) { mats[i] = original; mudou = true; }
            if (mudou) { r.sharedMaterials = mats; EditorUtility.SetDirty(r); }
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("Restaurar", "Paredes voltaram ao material original.", "OK");
    }

    // ------------------------------------------------------------ Pós-processamento
    private static void AjustarPosProcessamento()
    {
        int desligados = 0;
        foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (v.sharedProfile == null) continue;
            foreach (var c in v.sharedProfile.components)
            {
                string n = c.GetType().Name;
                if ((n == "Bloom" || n == "Vignette" || n == "MotionBlur" || n == "ChromaticAberration" || n == "DepthOfField" || n == "FilmGrain") && c.active)
                {
                    c.active = false; desligados++;
                }
            }
            EditorUtility.SetDirty(v.sharedProfile);
        }
        relatorio.Add(desligados > 0 ? $"Pós-processamento: {desligados} efeito(s) pesado(s) desligado(s) (Bloom/Vignette), mantido o Tonemapping." : "Pós-processamento: já estava leve.");
    }

    // ------------------------------------------------------------ Café e água
    private static void AdicionarCafeAgua(GameObject ambiente, List<GameObject> novos)
    {
        // Mesa de reunião: tampo em ~0,95 m. NPC do lado x≈-1,6; candidato do lado x≈-0,6.
        var cafeteira = Instanciar("(Prb)CoffePot", "Sala_Cafeteira", ambiente.transform, new Vector3(-1.50f, 0.95f, 1.00f), 0f);
        if (cafeteira != null) cafeteira.transform.localScale = Vector3.one * 0.6f;
        var caneca = Instanciar("(Prb)Mug", "Sala_CanecaCandidato", ambiente.transform, new Vector3(-1.42f, 0.95f, 0.30f), 30f);
        var bebedouro = Instanciar("(Prb)WaterDispenser", "Sala_Bebedouro", ambiente.transform, new Vector3(-2.85f, 0f, -1.95f), -90f);
        foreach (var g in new[] { cafeteira, caneca, bebedouro }) if (g != null) novos.Add(g);
        relatorio.Add($"Café e água: cafeteira e caneca na mesa do entrevistador{(bebedouro != null ? ", bebedouro no canto perto da janela" : "")} (combina com a pergunta 'água ou café').");
    }

    private static GameObject Instanciar(string prefabNome, string nomeNaCena, Transform pai, Vector3 posMundo, float rotY)
    {
        var existente = pai.Find(nomeNaCena);
        if (existente != null) Object.DestroyImmediate(existente.gameObject);

        string curto = prefabNome.Replace("(Prb)", "");
        string guid = AssetDatabase.FindAssets(curto + " t:Prefab", new[] { "Assets/nappin" })
            .FirstOrDefault(g => AssetDatabase.GUIDToAssetPath(g).EndsWith("/" + prefabNome + ".prefab"));
        if (guid == null) { relatorio.Add("AVISO: prefab não encontrado: " + prefabNome); return null; }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pai);
        go.name = nomeNaCena;
        go.transform.position = posMundo;
        go.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
        Undo.RegisterCreatedObjectUndo(go, "Melhorar Sala");
        return go;
    }

    // ------------------------------------------------------------ Placa da empresa
    private static void AdicionarPlaca(GameObject ambiente, List<GameObject> novos)
    {
        const string nome = "Sala_PlacaEmpresa";
        var existente = ambiente.transform.Find(nome);
        if (existente != null) Object.DestroyImmediate(existente.gameObject);

        // Parede da janela (atrás do entrevistador), face interna em x≈-3,10. Acima da janela.
        var raiz = new GameObject(nome);
        raiz.transform.SetParent(ambiente.transform, false);
        raiz.transform.position = new Vector3(-3.08f, 2.42f, 0.02f);
        raiz.transform.rotation = Quaternion.Euler(0f, -90f, 0f); // frente voltada para o candidato (+x)

        var fundo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        fundo.name = "Fundo";
        Object.DestroyImmediate(fundo.GetComponent<Collider>()); // não atrapalha o raio do olhar
        fundo.transform.SetParent(raiz.transform, false);
        fundo.transform.localPosition = new Vector3(0f, 0f, 0.012f);
        fundo.transform.localScale = new Vector3(1.50f, 0.36f, 0.02f);
        var matFundo = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Placa_Fundo.mat");
        if (matFundo == null)
        {
            matFundo = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            matFundo.SetColor("_BaseColor", new Color(0.10f, 0.16f, 0.27f));
            matFundo.SetFloat("_Smoothness", 0.35f);
            AssetDatabase.CreateAsset(matFundo, "Assets/Materials/Placa_Fundo.mat");
        }
        fundo.GetComponent<Renderer>().sharedMaterial = matFundo;

        var texto = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshPro));
        texto.transform.SetParent(raiz.transform, false);
        texto.transform.localPosition = new Vector3(0f, 0f, -0.002f);
        var rt = (RectTransform)texto.transform;
        rt.sizeDelta = new Vector2(1.40f, 0.32f);
        var tmp = texto.GetComponent<TextMeshPro>();
        tmp.text = "<b>TALENTO</b> CORP\n<size=45%>RECURSOS HUMANOS</size>";
        tmp.fontSize = 1.6f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.95f, 0.95f, 0.92f);
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.characterSpacing = 6f;

        Undo.RegisterCreatedObjectUndo(raiz, "Melhorar Sala");
        novos.Add(fundo);
        relatorio.Add("Placa de empresa fictícia 'TALENTO CORP – Recursos Humanos' acima da janela.");
    }

    private static void MarcarEstatico(GameObject go)
    {
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
    }
}
