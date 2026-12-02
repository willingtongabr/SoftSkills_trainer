using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using Unity.Profiling;
using UnityEngine;

// Mede o desempenho durante a simulação e salva um relatório por sessão.
// - FPS médio, mínimo (pior segundo) e "1% low"; tempo de quadro médio e pior.
// - Draw calls, batches, SetPass, triângulos e vértices (média e máximo).
//   Esses contadores de renderização só existem no Editor e em builds "Development Build".
// Arquivo: Application.persistentDataPath/desempenho_AAAAMMDD_HHMMSS.txt
//   No Android: Android/data/<pacote>/files/ (acessível pelo cabo USB).
public class MonitorDesempenho : MonoBehaviour
{
    [Tooltip("Mostra os números num texto pequeno abaixo da visão (deixe desligado com participantes)")]
    public bool mostrarNaTela = false;

    [Tooltip("Ignora os primeiros segundos (carregamento) nas estatísticas")]
    public float aquecimentoSegundos = 3f;

    private ProfilerRecorder drawCalls, batches, setPass, triangulos, vertices;
    private readonly List<float> temposQuadro = new List<float>(60 * 60 * 30);
    private float inicio, acumSegundo, piorFpsSegundo = float.MaxValue;
    private int quadrosSegundo;
    private double somaDraw, somaBatch, somaSetPass, somaTris, somaVerts;
    private long maxDraw, maxBatch, maxSetPass, maxTris, maxVerts;
    private int amostrasRender;
    private TextMeshPro textoTela;
    private string arquivo;
    private float proximoSalvamento;

    void OnEnable()
    {
        drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
        setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
        triangulos = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        vertices = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count");
    }

    void OnDisable()
    {
        Salvar();
        if (temposQuadro.Count > 0) Debug.Log("[MonitorDesempenho]\n" + Resumo() + "Arquivo: " + arquivo);
        drawCalls.Dispose(); batches.Dispose(); setPass.Dispose(); triangulos.Dispose(); vertices.Dispose();
    }

    void Start()
    {
        inicio = Time.realtimeSinceStartup;
        arquivo = Path.Combine(Application.persistentDataPath, $"desempenho_{System.DateTime.Now:yyyyMMdd_HHmmss}.txt");
        proximoSalvamento = Time.realtimeSinceStartup + 15f;
        if (mostrarNaTela) CriarTexto();
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (Time.realtimeSinceStartup - inicio < aquecimentoSegundos) return;

        temposQuadro.Add(dt);
        acumSegundo += dt; quadrosSegundo++;
        if (acumSegundo >= 1f)
        {
            float fps = quadrosSegundo / acumSegundo;
            if (fps < piorFpsSegundo) piorFpsSegundo = fps;
            acumSegundo = 0f; quadrosSegundo = 0;
        }

        if (drawCalls.Valid)
        {
            Somar(drawCalls, ref somaDraw, ref maxDraw);
            Somar(batches, ref somaBatch, ref maxBatch);
            Somar(setPass, ref somaSetPass, ref maxSetPass);
            Somar(triangulos, ref somaTris, ref maxTris);
            Somar(vertices, ref somaVerts, ref maxVerts);
            amostrasRender++;
        }

        if (textoTela != null && Time.frameCount % 15 == 0)
            textoTela.text = $"{1f / Mathf.Max(dt, 0.0001f):F0} FPS  |  DC {drawCalls.LastValue}  |  Tris {triangulos.LastValue / 1000f:F1}k";

        if (Time.realtimeSinceStartup >= proximoSalvamento)
        {
            Salvar();
            proximoSalvamento = Time.realtimeSinceStartup + 15f;
        }
    }

    void OnApplicationPause(bool pausado) { if (pausado) Salvar(); }

    private static void Somar(ProfilerRecorder r, ref double soma, ref long max)
    {
        if (!r.Valid) return;
        long v = r.LastValue;
        soma += v;
        if (v > max) max = v;
    }

    /// <summary>Texto com o resumo da sessão (também gravado no arquivo).</summary>
    public string Resumo()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Sessão: {System.DateTime.Now:dd/MM/yyyy HH:mm:ss}");
        sb.AppendLine($"Aparelho: {SystemInfo.deviceModel} | GPU: {SystemInfo.graphicsDeviceName} | API: {SystemInfo.graphicsDeviceType}");
        sb.AppendLine($"Resolução: {Screen.width}x{Screen.height} | Taxa da tela: {Screen.currentResolution.refreshRateRatio.value:F0} Hz | Limite de FPS: {(Application.targetFrameRate > 0 ? Application.targetFrameRate.ToString() : "padrão")}");
        int n = temposQuadro.Count;
        if (n == 0) { sb.AppendLine("Sem quadros medidos ainda."); return sb.ToString(); }

        double soma = 0; float pior = 0;
        foreach (var t in temposQuadro) { soma += t; if (t > pior) pior = t; }
        var ordenado = new List<float>(temposQuadro); ordenado.Sort();
        int idx1 = Mathf.Clamp(Mathf.CeilToInt(n * 0.99f) - 1, 0, n - 1);
        float p99 = ordenado[idx1];

        sb.AppendLine($"Duração medida: {soma:F1} s ({n} quadros)");
        sb.AppendLine($"FPS médio: {n / soma:F1}");
        sb.AppendLine($"FPS no pior segundo: {(piorFpsSegundo == float.MaxValue ? 0 : piorFpsSegundo):F1}");
        sb.AppendLine($"FPS 1% low: {1f / p99:F1}");
        sb.AppendLine($"Tempo de quadro médio: {soma / n * 1000:F2} ms | pior: {pior * 1000:F2} ms");
        if (amostrasRender > 0)
        {
            sb.AppendLine($"Draw calls: média {somaDraw / amostrasRender:F0} | máx {maxDraw}");
            sb.AppendLine($"Batches: média {somaBatch / amostrasRender:F0} | máx {maxBatch}");
            sb.AppendLine($"SetPass calls: média {somaSetPass / amostrasRender:F0} | máx {maxSetPass}");
            sb.AppendLine($"Triângulos: média {somaTris / amostrasRender:F0} | máx {maxTris}");
            sb.AppendLine($"Vértices: média {somaVerts / amostrasRender:F0} | máx {maxVerts}");
        }
        else
        {
            sb.AppendLine("Draw calls/triângulos: indisponíveis neste build (gere com 'Development Build' para medir).");
        }
        return sb.ToString();
    }

    private void Salvar()
    {
        if (string.IsNullOrEmpty(arquivo)) return;
        try { File.WriteAllText(arquivo, Resumo()); }
        catch (System.Exception e) { Debug.LogWarning("MonitorDesempenho: não consegui salvar. " + e.Message); }
    }

    private void CriarTexto()
    {
        var cam = Camera.main;
        if (cam == null) return;
        var go = new GameObject("TextoDesempenho");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, -0.16f, 0.6f);
        textoTela = go.AddComponent<TextMeshPro>();
        textoTela.fontSize = 0.25f;
        textoTela.alignment = TextAlignmentOptions.Center;
        textoTela.color = new Color(1f, 1f, 0.4f);
        textoTela.rectTransform.sizeDelta = new Vector2(0.6f, 0.06f);
    }
}
