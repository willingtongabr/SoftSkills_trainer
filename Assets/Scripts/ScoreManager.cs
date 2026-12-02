using UnityEngine;
using TMPro;

// Acumula a soma bruta dos 4 perfis e exibe o resultado final.
// Pontuação global = soma de 'assertivo'. Percentuais = cada perfil / soma dos 4, com uma casa decimal.
public class ScoreManager : MonoBehaviour
{
    [Header("UI de resultado")]
    public GameObject painelResultado;
    public TextMeshProUGUI textoPontuacaoGlobal;
    public TextMeshProUGUI textoDistribuicaoPerfis;

    private int somaAssertivo = 0;
    private int somaPassivo = 0;
    private int somaRigido = 0;
    private int somaProlixo = 0;

    void Start()
    {
        if (painelResultado != null)
            painelResultado.SetActive(false);
    }

    public void RegistrarResposta(Alternativa alternativa)
    {
        somaAssertivo += alternativa.assertivo;
        somaPassivo += alternativa.passivo;
        somaRigido += alternativa.rigido;
        somaProlixo += alternativa.prolixo;
    }

    public void ExibirResultadoFinal()
    {
        if (painelResultado != null)
            painelResultado.SetActive(true);

        int somaTotal = somaAssertivo + somaPassivo + somaRigido + somaProlixo;

        if (textoPontuacaoGlobal != null)
            float global = somaAssertivo / 42f * 100f;
            textoPontuacaoGlobal.text = $"Pontuação global (assertividade): {global:F1} / 100";

        if (textoDistribuicaoPerfis != null)
        {
            if (somaTotal > 0)
            {
                textoDistribuicaoPerfis.text =
                    $"Assertivo: {Percentual(somaAssertivo, somaTotal):F1}%\n" +
                    $"Passivo: {Percentual(somaPassivo, somaTotal):F1}%\n" +
                    $"Rígido: {Percentual(somaRigido, somaTotal):F1}%\n" +
                    $"Prolixo: {Percentual(somaProlixo, somaTotal):F1}%";
            }
            else
            {
                textoDistribuicaoPerfis.text = "Nenhuma resposta registrada.";
            }
        }
    }

    private float Percentual(int valor, int total) => (valor / (float)total) * 100f;

    // Zera a pontuação para recomeçar a simulação
    public void ReiniciarPontuacao()
    {
        somaAssertivo = somaPassivo = somaRigido = somaProlixo = 0;
        if (painelResultado != null)
            painelResultado.SetActive(false);
    }
}
