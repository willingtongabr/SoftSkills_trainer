using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Ferramentas de configuração do projeto (TCC - Entrevista VR).
// Menu: Tools > Configurar Entrevista VR   (pode rodar mais de uma vez sem problema)
//       Tools > Limpar arquivos não usados
public static class ConfigurarEntrevistaVR
{
    private const string CaminhoIdle = "Assets/Entrevistador/Sitting Idle.fbx";
    private const string CaminhoTalking = "Assets/Entrevistador/Sitting Talking (1).fbx";
    private const string CaminhoController = "Assets/Entrevistador/NPC_Animator.controller";

    private static readonly List<string> relatorio = new List<string>();

    [MenuItem("Tools/Configurar Entrevista VR")]
    public static void Configurar()
    {
        relatorio.Clear();

        ConfigurarAnimacoes();

        var cena = EditorSceneManager.GetActiveScene();
        if (!cena.IsValid() || !cena.path.EndsWith("SampleScene.unity"))
        {
            if (!EditorUtility.DisplayDialog("Configurar Entrevista VR",
                "A cena aberta não é a SampleScene. Abrir a SampleScene agora?", "Abrir", "Cancelar"))
                return;
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            cena = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        }

        var dialogue = Buscar<DialogueManager>();
        var score = Buscar<ScoreManager>();

        ConfigurarNPC(dialogue);
        ConfigurarCanvas(score);
        ConfigurarReticula(out Image anelProgresso);
        ConfigurarBotoes(dialogue, anelProgresso);
        ConfigurarTextos();
        CriarBotaoRecomecar(dialogue, score, anelProgresso);
        ConfigurarCardboard();

        if (dialogue != null && dialogue.arquivoJSON == null)
        {
            dialogue.arquivoJSON = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/perguntas.json");
            EditorUtility.SetDirty(dialogue);
            relatorio.Add("perguntas.json ligado ao DialogueManager.");
        }

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        AssetDatabase.SaveAssets();

        string texto = "Pronto! Cena salva.\n\n- " + string.Join("\n- ", relatorio);
        Debug.Log("[Configurar Entrevista VR]\n" + texto);
        EditorUtility.DisplayDialog("Configurar Entrevista VR", texto, "OK");
    }

    // ------------------------------------------------------------------ Animações
    private static void ConfigurarAnimacoes()
    {
        bool idleOk = ConfigurarClipe(CaminhoIdle);
        bool talkOk = ConfigurarClipe(CaminhoTalking);

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(CaminhoController);
        if (controller == null) { relatorio.Add("AVISO: NPC_Animator.controller não encontrado."); return; }

        // Liga o IK Pass na camada base (necessário para o NPC olhar para o candidato)
        var camadas = controller.layers;
        if (camadas.Length > 0 && !camadas[0].iKPass)
        {
            camadas[0].iKPass = true;
            controller.layers = camadas;
        }

        // Reatribui os clipes aos estados (estado padrão = Idle, o outro = Talking)
        var sm = controller.layers[0].stateMachine;
        AnimationClip idle = PrimeiroClipe(CaminhoIdle);
        AnimationClip talk = PrimeiroClipe(CaminhoTalking);
        foreach (var cs in sm.states)
        {
            var estado = cs.state;
            if (estado == sm.defaultState) { if (idle != null) estado.motion = idle; estado.name = "Idle"; }
            else { if (talk != null) estado.motion = talk; estado.name = "Talking"; }
            estado.writeDefaultValues = true;
        }
        EditorUtility.SetDirty(controller);
        relatorio.Add($"Animações: Humanoid + Loop ({(idleOk && talkOk ? "ok" : "verifique os FBX")}), estados Idle/Talking e IK Pass ligados.");
    }

    private static bool ConfigurarClipe(string caminho)
    {
        var importer = AssetImporter.GetAtPath(caminho) as ModelImporter;
        if (importer == null) { relatorio.Add("AVISO: não achei " + caminho); return false; }

        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;

        var clipes = importer.clipAnimations;
        if (clipes == null || clipes.Length == 0) clipes = importer.defaultClipAnimations;
        foreach (var c in clipes)
        {
            c.loopTime = true;
            c.loopPose = true;
            c.lockRootRotation = true;      // não gira o corpo
            c.lockRootHeightY = true;       // não sobe/desce da cadeira
            c.lockRootPositionXZ = true;    // não desliza
            c.keepOriginalOrientation = true;
            c.keepOriginalPositionY = true;
            c.keepOriginalPositionXZ = true;
        }
        importer.clipAnimations = clipes;
        importer.SaveAndReimport();
        return true;
    }

    private static AnimationClip PrimeiroClipe(string caminho)
    {
        return AssetDatabase.LoadAllAssetsAtPath(caminho)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
    }

    // ------------------------------------------------------------------ NPC
    private static void ConfigurarNPC(DialogueManager dialogue)
    {
        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CaminhoController);
        Animator animator = Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(a => a.runtimeAnimatorController == controller);

        if (animator == null) { relatorio.Add("AVISO: não achei o Animator do NPC (NPC_Animator)."); return; }

        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var voz = ObterOuAdicionar<NPCVoiceController>(animator.gameObject);
        voz.npcAnimator = animator;
        voz.parametroFala = "isTalking";
        voz.audioSource = animator.GetComponent<AudioSource>();
        if (voz.audioSource != null) voz.audioSource.playOnAwake = false;
        EditorUtility.SetDirty(voz);

        var olhar = ObterOuAdicionar<NPCHeadLookAt>(animator.gameObject);
        if (Camera.main != null) olhar.vrCamera = Camera.main.transform;
        EditorUtility.SetDirty(olhar);

        if (dialogue != null) { dialogue.npcVoice = voz; EditorUtility.SetDirty(dialogue); }

        string humano = animator.avatar != null && animator.avatar.isHuman ? "avatar Humanoid ok" : "ATENÇÃO: avatar não é Humanoid";
        relatorio.Add($"NPC '{animator.name}': voz (TTS) e olhar ligados, DialogueManager conectado ({humano}).");
    }

    // ------------------------------------------------------------------ Canvas
    // Painel entre o candidato e o NPC, abaixo do rosto dele, levemente inclinado para cima.
    public static readonly Vector3 PosicaoCanvas = new Vector3(-0.25f, 1.15f, -0.1f);
    public static readonly Vector3 RotacaoCanvas = new Vector3(30f, -90f, 0f);
    public const float EscalaCanvas = 0.00058f;
    // Candidato sentado atrás da borda da mesa (borda em x≈0,14), olhos a ~1,35 m.
    public static readonly Vector3 PosicaoCandidato = new Vector3(0.30f, 1.35f, -0.10f);
    private static readonly Color CorFundo = new Color(0.07f, 0.09f, 0.13f, 0.88f);

    private static void ConfigurarCanvas(ScoreManager score)
    {
        var spawn = GameObject.Find("PontoDeSpawnCamara");
        if (spawn != null) { spawn.transform.position = PosicaoCandidato; EditorUtility.SetDirty(spawn.transform); }

        // Monitor de desempenho (FPS, draw calls, triângulos) — um por cena
        if (Object.FindFirstObjectByType<MonitorDesempenho>() == null)
        {
            var mon = new GameObject("MonitorDesempenho");
            mon.AddComponent<MonitorDesempenho>();
            relatorio.Add("MonitorDesempenho adicionado (salva FPS/draw calls/triângulos por sessão).");
        }

        var canvasRT = BuscarPorNome<RectTransform>("Canvas_Simulacao");
        if (canvasRT == null) { relatorio.Add("AVISO: Canvas_Simulacao não encontrado."); return; }

        canvasRT.position = PosicaoCanvas;
        canvasRT.eulerAngles = RotacaoCanvas;
        canvasRT.localScale = Vector3.one * EscalaCanvas;
        canvasRT.sizeDelta = new Vector2(940, 720);

        // Fundo escuro atrás das perguntas (melhora o contraste sobre o cenário)
        var fundoT = canvasRT.Find("Fundo");
        GameObject fundo = fundoT != null ? fundoT.gameObject : new GameObject("Fundo", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fundo.layer = canvasRT.gameObject.layer;
        var frt = (RectTransform)fundo.transform;
        frt.SetParent(canvasRT, false);
        frt.SetAsFirstSibling();
        frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
        frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
        frt.localScale = Vector3.one; frt.localRotation = Quaternion.identity;
        frt.anchoredPosition3D = Vector3.zero;
        var img = fundo.GetComponent<Image>();
        img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        img.type = Image.Type.Sliced;
        img.color = CorFundo;
        img.raycastTarget = false;
        EditorUtility.SetDirty(fundo);

        // Painel de resultado ocupa o canvas inteiro, mesmo fundo
        if (score != null && score.painelResultado != null)
        {
            var prt = (RectTransform)score.painelResultado.transform;
            prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one;
            prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
            var pimg = score.painelResultado.GetComponent<Image>();
            if (pimg != null) { pimg.color = new Color(CorFundo.r, CorFundo.g, CorFundo.b, 0.97f); pimg.raycastTarget = false; EditorUtility.SetDirty(pimg); }
        }

        // Textos claros sobre o fundo escuro
        foreach (var nome in new[] { "Texto_Fase", "Texto_Pergunta", "Texto_PontuacaoGlobal", "Texto_DistribuicaoPerfis" })
        {
            var t = BuscarPorNome<TextMeshProUGUI>(nome);
            if (t != null) { t.color = Color.white; EditorUtility.SetDirty(t); }
        }

        EditorUtility.SetDirty(canvasRT);
        relatorio.Add("Candidato atrás da mesa (olhos a 1,35 m); painel como prancheta sobre a mesa, inclinado 30°, abaixo do rosto do NPC.");
    }

    // ------------------------------------------------------------------ Retícula
    private static void ConfigurarReticula(out Image anel)
    {
        anel = null;
        var knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        var dot = BuscarPorNome<Image>("ReticleDot");
        if (dot != null)
        {
            dot.sprite = knob;
            dot.type = Image.Type.Simple;
            dot.color = Color.white;
            dot.raycastTarget = false;
            dot.rectTransform.sizeDelta = new Vector2(8, 8);
            EditorUtility.SetDirty(dot);
        }

        var progresso = BuscarPorNome<Image>("ReticleProgress");
        if (progresso != null)
        {
            progresso.sprite = knob;
            progresso.type = Image.Type.Filled;
            progresso.fillMethod = Image.FillMethod.Radial360;
            progresso.fillOrigin = (int)Image.Origin360.Top;
            progresso.fillClockwise = true;
            progresso.fillAmount = 0f;
            progresso.color = new Color(0.20f, 0.75f, 1f, 0.85f);
            progresso.raycastTarget = false;
            progresso.rectTransform.sizeDelta = new Vector2(30, 30);
            progresso.transform.SetAsFirstSibling(); // fica atrás do ponto
            EditorUtility.SetDirty(progresso);
            anel = progresso;
        }
        relatorio.Add(anel != null ? "Retícula: ponto branco + anel azul que enche durante o olhar." : "AVISO: ReticleProgress não encontrado.");
    }

    // ------------------------------------------------------------------ Botões
    private static void ConfigurarBotoes(DialogueManager dialogue, Image anel)
    {
        var painel = BuscarPorNome<RectTransform>("Painel_Botoes");
        if (painel != null)
        {
            painel.anchorMin = painel.anchorMax = new Vector2(0.5f, 0.5f);
            painel.sizeDelta = new Vector2(860, 440);
            painel.anchoredPosition = new Vector2(0, -115);
            var vlg = painel.GetComponent<VerticalLayoutGroup>();
            if (vlg != null)
            {
                vlg.spacing = 14;
                vlg.childControlWidth = true;
                vlg.childControlHeight = true;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;
                vlg.childAlignment = TextAnchor.UpperCenter;
                EditorUtility.SetDirty(vlg);
            }
        }

        if (dialogue == null || dialogue.botoesAlternativas == null) return;

        foreach (var botao in dialogue.botoesAlternativas)
        {
            if (botao == null) continue;
            var le = ObterOuAdicionar<LayoutElement>(botao.gameObject);
            le.minHeight = 96;
            le.preferredHeight = 96;

            var gaze = ObterOuAdicionar<GazeButton>(botao.gameObject);
            gaze.tempoParaSelecionar = 3f;
            gaze.pausaAposSelecao = 0.6f;
            gaze.ajustarCollider = true;
            if (anel != null) gaze.imagemProgresso = anel;

            var col = botao.GetComponent<BoxCollider>();
            if (col != null) { col.isTrigger = true; col.size = new Vector3(860, 96, 10); col.center = Vector3.zero; }

            // Cor de destaque quando o olhar está no botão
            var cores = botao.colors;
            cores.normalColor = new Color(1f, 1f, 1f, 0.92f);
            cores.highlightedColor = new Color(0.80f, 0.92f, 1f, 1f);
            botao.colors = cores;

            var txt = botao.GetComponentInChildren<TextMeshProUGUI>(true);
            if (txt != null)
            {
                AjustarTexto(txt, 18, 28, new Vector4(20, 6, 20, 6), TextAlignmentOptions.MidlineLeft);
                txt.fontStyle = FontStyles.Normal;
                txt.color = new Color(0.08f, 0.10f, 0.15f, 1f);
            }

            EditorUtility.SetDirty(botao.gameObject);
        }
        relatorio.Add("Botões: altura 96, largura 860, texto escuro com auto-ajuste (18–28), olhar de 3 s com anel de progresso, colliders ajustados.");
    }

    private static void ConfigurarTextos()
    {
        var pergunta = BuscarPorNome<TextMeshProUGUI>("Texto_Pergunta");
        if (pergunta != null)
        {
            pergunta.rectTransform.sizeDelta = new Vector2(860, 150);
            pergunta.rectTransform.anchoredPosition = new Vector2(0, 185);
            AjustarTexto(pergunta, 20, 30, Vector4.zero, TextAlignmentOptions.Center);
        }

        var fase = BuscarPorNome<TextMeshProUGUI>("Texto_Fase");
        if (fase != null)
        {
            fase.rectTransform.sizeDelta = new Vector2(860, 60);
            fase.rectTransform.anchoredPosition = new Vector2(0, 300);
            AjustarTexto(fase, 22, 34, Vector4.zero, TextAlignmentOptions.Center);
            fase.fontStyle = FontStyles.Bold;
        }

        var global = BuscarPorNome<TextMeshProUGUI>("Texto_PontuacaoGlobal");
        if (global != null)
        {
            global.rectTransform.sizeDelta = new Vector2(860, 100);
            global.rectTransform.anchoredPosition = new Vector2(0, 205);
            AjustarTexto(global, 22, 34, Vector4.zero, TextAlignmentOptions.Center);
            global.fontStyle = FontStyles.Bold;
        }

        var dist = BuscarPorNome<TextMeshProUGUI>("Texto_DistribuicaoPerfis");
        if (dist != null)
        {
            dist.rectTransform.sizeDelta = new Vector2(860, 300);
            dist.rectTransform.anchoredPosition = new Vector2(0, 15);
            AjustarTexto(dist, 22, 32, Vector4.zero, TextAlignmentOptions.Center);
        }
        relatorio.Add("Textos de fase, pergunta e resultado: largura 860 e auto-ajuste de fonte.");
    }

    private static void AjustarTexto(TextMeshProUGUI t, float min, float max, Vector4 margem, TextAlignmentOptions alinhamento)
    {
        t.enableAutoSizing = true;
        t.fontSizeMin = min;
        t.fontSizeMax = max;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Truncate;
        t.margin = margem;
        t.alignment = alinhamento;
        t.raycastTarget = false;
        EditorUtility.SetDirty(t);
    }

    // ------------------------------------------------------------------ Botão Recomeçar
    private static void CriarBotaoRecomecar(DialogueManager dialogue, ScoreManager score, Image anel)
    {
        if (dialogue == null || score == null || score.painelResultado == null) return;
        var painel = score.painelResultado.transform;

        var existente = painel.Find("Botao_Recomecar");
        if (existente != null) Object.DestroyImmediate(existente.gameObject);

        var modelo = dialogue.botoesAlternativas.FirstOrDefault(b => b != null);
        if (modelo == null) return;

        var go = Object.Instantiate(modelo.gameObject, painel);
        go.name = "Botao_Recomecar";
        go.SetActive(true);

        var le = go.GetComponent<LayoutElement>();
        if (le != null) Object.DestroyImmediate(le);

        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(420, 96);
        rt.anchoredPosition = new Vector2(0, -245);
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
        rt.localPosition = new Vector3(rt.localPosition.x, rt.localPosition.y, 0);

        var botao = go.GetComponent<Button>();
        botao.onClick = new Button.ButtonClickedEvent();
        UnityEventTools.AddPersistentListener(botao.onClick, new UnityAction(dialogue.ReiniciarSimulacao));

        var txt = go.GetComponentInChildren<TextMeshProUGUI>(true);
        if (txt != null) { txt.text = "Recomeçar"; txt.alignment = TextAlignmentOptions.Center; }

        var gaze = go.GetComponent<GazeButton>();
        if (gaze != null && anel != null) gaze.imagemProgresso = anel;

        var col = go.GetComponent<BoxCollider>();
        if (col != null) col.size = new Vector3(420, 96, 10);

        EditorUtility.SetDirty(go);
        relatorio.Add("Botão 'Recomeçar' criado no painel de resultado (olhar 3 s).");
    }

    // ------------------------------------------------------------------ Cardboard
    private static void ConfigurarCardboard()
    {
        var startups = Object.FindObjectsByType<CardboardStartup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        bool temVrMode = Object.FindObjectsByType<VrModeController>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length > 0;
        if (temVrMode && startups.Length > 0)
        {
            foreach (var s in startups) Object.DestroyImmediate(s);
            relatorio.Add("CardboardStartup duplicado removido (fica só o VrModeController).");
        }

        var cam = Camera.main;
        if (cam != null)
        {
            cam.nearClipPlane = 0.05f; // evita cortar objetos próximos no VR
            EditorUtility.SetDirty(cam);
        }
    }

    // ------------------------------------------------------------------ Limpeza
    [MenuItem("Tools/Limpar arquivos não usados")]
    public static void Limpar()
    {
        string[] caminhos =
        {
            "Assets/CustomHDRPAsset",
            "Assets/New HDRenderPipelineAsset.asset",
            "Assets/_Recovery",
            "Assets/XR/Loaders/ARCoreLoader.asset",
            "Assets/XR/Loaders/SimulationLoader.asset",
            "Assets/XR/Resources/ARCoreRuntimeSettings.asset",
            "Assets/XR/Resources/XRSimulationRuntimeSettings.asset",
            "Assets/XR/Settings/ARCoreSettings.asset",
            "Assets/XR/Settings/XRSimulationSettings.asset",
            "Assets/XR/UserSimulationSettings",
            "Assets/TutorialInfo",
            "Assets/Readme.asset",
        };
        var existentes = caminhos.Where(p => AssetDatabase.IsValidFolder(p) || File.Exists(p)).ToArray();
        if (existentes.Length == 0) { EditorUtility.DisplayDialog("Limpeza", "Nada para remover.", "OK"); return; }

        if (!EditorUtility.DisplayDialog("Limpar arquivos não usados",
            "Estes itens serão movidos para a Lixeira do Windows:\n\n" + string.Join("\n", existentes), "Remover", "Cancelar"))
            return;

        var falhas = new List<string>();
        AssetDatabase.MoveAssetsToTrash(existentes, falhas);

        EditorBuildSettings.RemoveConfigObject("UnityEditor.XR.ARCore.ARCoreSettings");
        EditorBuildSettings.RemoveConfigObject("com.unity.xr.arfoundation.simulation_settings");

        AssetDatabase.Refresh();
        EditorUtility.DisplayDialog("Limpeza", falhas.Count == 0 ? "Itens removidos (estão na Lixeira)." : "Não foi possível remover:\n" + string.Join("\n", falhas), "OK");
    }

    // ------------------------------------------------------------------ utilidades
    private static T ObterOuAdicionar<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        if (c == null) c = go.AddComponent<T>(); // (sem "??": no Editor o GetComponent devolve um "null falso")
        return c;
    }

    private static T Buscar<T>() where T : Object
    {
        return Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
    }

    private static T BuscarPorNome<T>(string nome) where T : Component
    {
        return Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(c => c.gameObject.name == nome);
    }
}
