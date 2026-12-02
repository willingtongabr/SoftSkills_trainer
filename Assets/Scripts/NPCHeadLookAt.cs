using UnityEngine;

// Faz o NPC manter contato visual com o candidato usando o Look At do Animator (IK humanoide).
// Deve ficar no MESMO objeto do Animator, e a camada Base precisa ter "IK Pass" ligado
// (o menu Tools > Configurar Entrevista VR faz isso automaticamente).
[RequireComponent(typeof(Animator))]
public class NPCHeadLookAt : MonoBehaviour
{
    [Header("Alvo do Olhar")]
    [Tooltip("Câmera do candidato. Se vazio, usa a Main Camera.")]
    public Transform vrCamera;

    [Header("Pesos do Look At")]
    [Range(0f, 1f)] public float pesoGeral = 1f;
    [Range(0f, 1f)] public float pesoCorpo = 0.15f;
    [Range(0f, 1f)] public float pesoCabeca = 0.8f;
    [Range(0f, 1f)] public float pesoOlhos = 1f;
    [Range(0f, 1f)] public float limite = 0.5f;

    [Tooltip("Velocidade para suavizar o movimento do olhar")]
    public float suavizacao = 3f;

    private Animator animator;
    private Vector3 alvoSuavizado;
    private bool inicializado = false;

    void Awake()
    {
        animator = GetComponent<Animator>();
        if (animator != null && !animator.isHuman)
            Debug.LogWarning("NPCHeadLookAt: o Animator não é Humanoid, o Look At não terá efeito.");
    }

    void Start()
    {
        if (vrCamera == null && Camera.main != null)
            vrCamera = Camera.main.transform;
    }

    void OnAnimatorIK(int layerIndex)
    {
        if (animator == null || vrCamera == null) return;

        Vector3 alvo = vrCamera.position;
        if (!inicializado) { alvoSuavizado = alvo; inicializado = true; }
        alvoSuavizado = Vector3.Lerp(alvoSuavizado, alvo, Time.deltaTime * suavizacao);

        animator.SetLookAtWeight(pesoGeral, pesoCorpo, pesoCabeca, pesoOlhos, limite);
        animator.SetLookAtPosition(alvoSuavizado);
    }
}
