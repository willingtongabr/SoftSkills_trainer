using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

// Gerenciador de Diálogos: sorteia 14 perguntas por simulação (1, 3, 3, 3, 3, 1 por fase),
// exibe a pergunta (legenda), faz o NPC falar via TTS e repassa a alternativa escolhida ao ScoreManager.
public class DialogueManager : MonoBehaviour
{
    [Header("Fonte de dados")]
    [Tooltip("Arraste aqui o arquivo perguntas.json (importado como Text Asset)")]
    public TextAsset arquivoJSON;

    [Header("Referências de UI")]
    public TextMeshProUGUI textoFaseUI;
    public TextMeshProUGUI textoPerguntaUI;
    public Button[] botoesAlternativas; // 4 botões na cena
    public GameObject painelPerguntas; // Container pai das perguntas/botões

    [Header("Integrações")]
    public ScoreManager scoreManager;
    public NPCVoiceController npcVoice;

    [Header("Sorteio")]
    [Tooltip("Quantidade de perguntas sorteadas em cada fase (Fases 1 a 6). Total = 14.")]
    public int[] qtdPerguntasPorFase = new int[] { 1, 3, 3, 3, 3, 1 };

    private BancoDePerguntas banco;
    private int indiceFase = 0;
    private int indicePergunta = 0;

    // Lista de perguntas sorteadas para a fase atual
    private readonly List<Pergunta> perguntasDaFaseAtual = new List<Pergunta>();

    void Start()
    {
        if (npcVoice == null) npcVoice = FindFirstObjectByType<NPCVoiceController>();
        if (scoreManager == null) scoreManager = FindFirstObjectByType<ScoreManager>();

        if (!CarregarBanco())
        {
            if (textoPerguntaUI != null)
                textoPerguntaUI.text = "Erro ao carregar as perguntas. Verifique o perguntas.json.";
            foreach (Button b in botoesAlternativas)
                if (b != null) b.gameObject.SetActive(false);
            return;
        }

        IniciarFase(0);
    }

    private bool CarregarBanco()
    {
        if (arquivoJSON == null)
        {
            Debug.LogError("DialogueManager: arraste o perguntas.json no campo 'arquivoJSON' no Inspector.");
            return false;
        }

        try
        {
            banco = JsonUtility.FromJson<BancoDePerguntas>(arquivoJSON.text);
        }
        catch (System.Exception e)
        {
            Debug.LogError("DialogueManager: perguntas.json inválido. " + e.Message);
            return false;
        }

        if (banco == null || banco.fases == null || banco.fases.Length == 0)
        {
            Debug.LogError("DialogueManager: nenhuma fase encontrada no perguntas.json.");
            return false;
        }
        return true;
    }

    public void IniciarFase(int novoIndiceFase)
    {
        if (banco == null) return;

        indiceFase = novoIndiceFase;
        indicePergunta = 0;

        if (painelPerguntas != null)
            painelPerguntas.SetActive(true);

        Fase fase = banco.fases[indiceFase];
        if (textoFaseUI != null)
            textoFaseUI.text = $"Fase {fase.numero}: {fase.nome}";

        ConfigurarPerguntasDaFase(fase);

        // Pré-carrega em segundo plano os áudios das perguntas sorteadas para esta fase
        if (npcVoice != null)
            for (int i = 1; i < perguntasDaFaseAtual.Count; i++) npcVoice.PreCarregar(perguntasDaFaseAtual[i].id);

        ExibirPerguntaAtual();
    }

    private void ConfigurarPerguntasDaFase(Fase fase)
    {
        perguntasDaFaseAtual.Clear();

        // Embaralha o pool completo de perguntas da fase e pega as N primeiras
        Pergunta[] poolEmbaralhado = EmbaralharArray(fase.perguntas);

        int quantidadeDesejada = indiceFase < qtdPerguntasPorFase.Length ? qtdPerguntasPorFase[indiceFase] : 1;
        int limite = Mathf.Min(quantidadeDesejada, poolEmbaralhado.Length);

        for (int i = 0; i < limite; i++)
            perguntasDaFaseAtual.Add(poolEmbaralhado[i]);
    }

    private void ExibirPerguntaAtual()
    {
        // Respondeu a cota da fase atual -> avança de fase
        if (indicePergunta >= perguntasDaFaseAtual.Count)
        {
            AvaliarProgressaoDeFase();
            return;
        }

        Pergunta pergunta = perguntasDaFaseAtual[indicePergunta];
        if (textoPerguntaUI != null)
            textoPerguntaUI.text = pergunta.textoNPC; // legenda

        if (npcVoice != null)
            npcVoice.Falar(pergunta.textoNPC, pergunta.id); // áudio gravado (Resources/Audios/<id>) ou TTS

        // Pré-carrega o áudio da próxima pergunta da fase enquanto o candidato responde esta
        if (npcVoice != null && indicePergunta + 1 < perguntasDaFaseAtual.Count)
            npcVoice.PreCarregar(perguntasDaFaseAtual[indicePergunta + 1].id);

        Alternativa[] alternativasEmbaralhadas = EmbaralharArray(pergunta.alternativas);

        for (int i = 0; i < botoesAlternativas.Length; i++)
        {
            if (i >= alternativasEmbaralhadas.Length)
            {
                botoesAlternativas[i].gameObject.SetActive(false);
                continue;
            }

            botoesAlternativas[i].gameObject.SetActive(true);
            Alternativa alternativaEscolhida = alternativasEmbaralhadas[i];

            TextMeshProUGUI textoBotao = botoesAlternativas[i].GetComponentInChildren<TextMeshProUGUI>();
            if (textoBotao != null)
                textoBotao.text = alternativaEscolhida.texto;

            botoesAlternativas[i].onClick.RemoveAllListeners();
            botoesAlternativas[i].onClick.AddListener(() => SelecionarResposta(alternativaEscolhida));
        }
    }

    // Embaralhamento Fisher-Yates
    private T[] EmbaralharArray<T>(T[] original)
    {
        T[] copia = (T[])original.Clone();
        for (int i = copia.Length - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (copia[i], copia[j]) = (copia[j], copia[i]);
        }
        return copia;
    }

    private void SelecionarResposta(Alternativa alternativa)
    {
        if (scoreManager != null)
            scoreManager.RegistrarResposta(alternativa);

        indicePergunta++;
        ExibirPerguntaAtual();
    }

    private void AvaliarProgressaoDeFase()
    {
        bool eraUltimaFase = indiceFase >= banco.fases.Length - 1 || indiceFase >= qtdPerguntasPorFase.Length - 1;

        if (eraUltimaFase)
            FinalizarSimulacao();
        else
            IniciarFase(indiceFase + 1); // avança sequencialmente, sem pontuação mínima
    }

    private void FinalizarSimulacao()
    {
        if (npcVoice != null)
            npcVoice.PararFala();

        if (painelPerguntas != null)
            painelPerguntas.SetActive(false);

        foreach (Button b in botoesAlternativas)
            if (b != null) b.gameObject.SetActive(false);

        if (textoPerguntaUI != null)
            textoPerguntaUI.text = "";

        if (textoFaseUI != null)
            textoFaseUI.text = "Resultado da simulação";

        if (scoreManager != null)
            scoreManager.ExibirResultadoFinal();
    }

    // Ligado ao botão "Recomeçar" do painel de resultado
    public void ReiniciarSimulacao()
    {
        if (scoreManager != null)
            scoreManager.ReiniciarPontuacao();
        IniciarFase(0);
    }
}
