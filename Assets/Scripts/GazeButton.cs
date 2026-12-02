using UnityEngine;
using UnityEngine.UI;

// Seleção por fixação do olhar (dwell time). O raio sai do centro da câmera (retícula).
// Depois de selecionar, o botão só volta a contar quando o olhar sai dele — assim a próxima
// pergunta, que aparece no mesmo lugar, não é respondida sozinha.
[RequireComponent(typeof(Button))]
public class GazeButton : MonoBehaviour
{
    [Header("Configurações do Gaze")]
    [Tooltip("Tempo em segundos que o candidato precisa olhar para selecionar a resposta")]
    public float tempoParaSelecionar = 3.0f;

    [Tooltip("Pausa (s) depois de qualquer seleção antes de aceitar outra")]
    public float pausaAposSelecao = 0.6f;

    [Tooltip("Alcance do raio do olhar em metros")]
    public float alcance = 10f;

    [Header("UI Feedback")]
    [Tooltip("Imagem do tipo Filled que preenche enquanto o candidato olha")]
    public Image imagemProgresso;

    [Header("Collider")]
    [Tooltip("Ajusta o BoxCollider automaticamente ao tamanho do botão")]
    public bool ajustarCollider = true;

    // Compartilhado entre todos os botões: momento da última seleção
    private static float ultimaSelecao = -10f;

    private Button botao;
    private BoxCollider col;
    private RectTransform rect;
    private Camera cam;
    private bool olhandoParaEsteBotao = false;
    private bool precisaSairAntes = false;
    private float tempoOlhando = 0f;

    void Awake()
    {
        botao = GetComponent<Button>();
        col = GetComponent<BoxCollider>();
        rect = transform as RectTransform;
        cam = Camera.main;
        if (imagemProgresso != null)
            imagemProgresso.fillAmount = 0f;
    }

    void OnEnable()
    {
        AjustarCollider();
    }

    void OnRectTransformDimensionsChange()
    {
        AjustarCollider();
    }

    private void AjustarCollider()
    {
        if (!ajustarCollider || rect == null) return;
        if (col == null) col = GetComponent<BoxCollider>();
        if (col == null) col = gameObject.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.size = new Vector3(rect.rect.width, rect.rect.height, 10f);
        col.center = new Vector3((0.5f - rect.pivot.x) * rect.rect.width, (0.5f - rect.pivot.y) * rect.rect.height, 0f);
    }

    void Update()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        bool atingiuEsteBotao = false;
        Ray ray = new Ray(cam.transform.position, cam.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, alcance, ~0, QueryTriggerInteraction.Collide))
        {
            if (hit.transform == transform || hit.transform.IsChildOf(transform))
                atingiuEsteBotao = true;
        }

        if (!atingiuEsteBotao)
        {
            precisaSairAntes = false; // o olhar saiu: libera o botão
            if (olhandoParaEsteBotao) ResetarOlhar();
            return;
        }

        bool emPausa = Time.unscaledTime - ultimaSelecao < pausaAposSelecao;
        if (precisaSairAntes || emPausa || !botao.interactable)
        {
            if (olhandoParaEsteBotao) ResetarOlhar();
            return;
        }

        olhandoParaEsteBotao = true;
        tempoOlhando += Time.deltaTime;

        if (imagemProgresso != null)
            imagemProgresso.fillAmount = Mathf.Clamp01(tempoOlhando / tempoParaSelecionar);

        if (tempoOlhando >= tempoParaSelecionar)
            ExecutarClique();
    }

    private void ExecutarClique()
    {
        ResetarOlhar();
        precisaSairAntes = true;
        ultimaSelecao = Time.unscaledTime;
        if (botao != null && botao.interactable)
            botao.onClick.Invoke();
    }

    public void ResetarOlhar()
    {
        olhandoParaEsteBotao = false;
        tempoOlhando = 0f;
        if (imagemProgresso != null)
            imagemProgresso.fillAmount = 0f;
    }

    void OnDisable()
    {
        ResetarOlhar();
    }
}
