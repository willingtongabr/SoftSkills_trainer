using UnityEngine;

// Voz do NPC: toca o áudio gravado da pergunta (Assets/Resources/Audios/<id>.ogg, gerado no ElevenLabs).
// Se o áudio não existir, usa o Text-to-Speech nativo do Android (pt-BR) como reserva.
// A animação de fala dura exatamente o tempo do áudio.
public class NPCVoiceController : MonoBehaviour
{
    [Header("Componentes do NPC")]
    [Tooltip("Animator do NPC (transição Idle <-> Sitting Talking).")]
    public Animator npcAnimator;

    [Tooltip("Fonte de áudio do NPC (criada automaticamente se estiver vazia).")]
    public AudioSource audioSource;

    [Header("Áudios gravados")]
    [Tooltip("Pasta dentro de Resources com os arquivos <id>.ogg")]
    public string pastaAudios = "Audios";

    [Header("Parâmetro de Animação")]
    [Tooltip("Nome exato da variável Bool no Animator Controller.")]
    public string parametroFala = "isTalking";

    [Header("Text-to-Speech (Android)")]
    public string idioma = "pt";
    public string pais = "BR";
    [Range(0.5f, 2f)] public float velocidadeFala = 1.0f;
    [Range(0.5f, 2f)] public float tomVoz = 1.0f;

    [Tooltip("Caracteres por segundo usados para estimar a duração da fala no Editor")]
    public float caracteresPorSegundo = 14f;

    private bool falando = false;
    private float fimEstimado = 0f;
    private float inicioFala = 0f;
#pragma warning disable 0414
    private string textoPendente = null;
#pragma warning restore 0414
    private bool tocandoClip = false;

#if UNITY_ANDROID && !UNITY_EDITOR
    private AndroidJavaObject tts;
    private volatile bool ttsPronto = false;
    private volatile bool ttsIniciado = false;
    private volatile int statusInit = 1; // 0 = SUCCESS
    private bool idiomaConfigurado = false;

    private class OnInitListener : AndroidJavaProxy
    {
        private readonly NPCVoiceController dono;
        public OnInitListener(NPCVoiceController d) : base("android.speech.tts.TextToSpeech$OnInitListener") { dono = d; }
        // Chamado em uma thread Java: só grava flags, o resto acontece no Update.
        public void onInit(int status) { dono.statusInit = status; dono.ttsIniciado = true; }
    }
#endif

    void Awake()
    {
        if (npcAnimator == null) npcAnimator = GetComponentInChildren<Animator>();
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            {
                var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                tts = new AndroidJavaObject("android.speech.tts.TextToSpeech", activity, new OnInitListener(this));
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError("NPCVoiceController: falha ao criar o TextToSpeech. " + e.Message);
        }
#endif
    }

    void Update()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (ttsIniciado && !idiomaConfigurado)
        {
            idiomaConfigurado = true;
            if (statusInit == 0 && tts != null)
            {
                using (var locale = new AndroidJavaObject("java.util.Locale", idioma, pais))
                {
                    int r = tts.Call<int>("setLanguage", locale);
                    if (r < 0) Debug.LogWarning("NPCVoiceController: voz pt-BR indisponível no aparelho (código " + r + "). Instale em Configurações > Conversão de texto em voz.");
                }
                tts.Call<int>("setSpeechRate", velocidadeFala);
                tts.Call<int>("setPitch", tomVoz);
                ttsPronto = true;
                if (textoPendente != null) { string t = textoPendente; textoPendente = null; Falar(t); }
            }
            else
            {
                Debug.LogError("NPCVoiceController: TTS não inicializou (status " + statusInit + ").");
            }
        }

        if (falando && !tocandoClip && ttsPronto && Time.time - inicioFala > 0.5f)
        {
            bool aindaFalando = false;
            try { aindaFalando = tts.Call<bool>("isSpeaking"); } catch { }
            if (!aindaFalando) PararFala();
            return;
        }
#endif
        if (falando && tocandoClip && audioSource != null && !audioSource.isPlaying && Time.time - inicioFala > 0.2f)
            PararFala();
        else if (falando && Time.time >= fimEstimado)
            PararFala();
    }

    // Áudios pré-carregados (evita travada ao carregar na hora de tocar)
    private readonly System.Collections.Generic.Dictionary<int, AudioClip> cache = new System.Collections.Generic.Dictionary<int, AudioClip>();
    private readonly System.Collections.Generic.Dictionary<int, ResourceRequest> carregando = new System.Collections.Generic.Dictionary<int, ResourceRequest>();

    /// <summary>Começa a carregar o áudio de uma pergunta em segundo plano.</summary>
    public void PreCarregar(int idPergunta)
    {
        if (cache.ContainsKey(idPergunta) || carregando.ContainsKey(idPergunta)) return;
        var req = Resources.LoadAsync<AudioClip>($"{pastaAudios}/{idPergunta}");
        carregando[idPergunta] = req;
        req.completed += _ =>
        {
            carregando.Remove(idPergunta);
            var c = req.asset as AudioClip;
            if (c != null) { c.LoadAudioData(); cache[idPergunta] = c; }
        };
    }

    private AudioClip ObterClip(int idPergunta)
    {
        if (cache.TryGetValue(idPergunta, out var c) && c != null) return c;
        if (carregando.TryGetValue(idPergunta, out var req) && req.isDone) return req.asset as AudioClip;
        return Resources.Load<AudioClip>($"{pastaAudios}/{idPergunta}");
    }

    /// <summary>Toca o áudio gravado da pergunta; se não existir, fala o texto via TTS.</summary>
    public void Falar(string textoNPC, int idPergunta)
    {
        AudioClip clip = ObterClip(idPergunta);
        if (clip != null && audioSource != null)
        {
            PararFala();
            audioSource.clip = clip;
            audioSource.Play();
            tocandoClip = true;
            falando = true;
            inicioFala = Time.time;
            fimEstimado = Time.time + clip.length + 0.5f; // limite de segurança; o normal é parar quando o áudio termina
            if (npcAnimator != null) npcAnimator.SetBool(parametroFala, true);
            return;
        }
        Falar(textoNPC);
    }

    /// <summary>Faz o NPC falar o texto via TTS e ativa a animação de fala.</summary>
    public void Falar(string textoNPC)
    {
        if (string.IsNullOrEmpty(textoNPC)) return;
        tocandoClip = false;

        falando = true;
        inicioFala = Time.time;
        // Estimativa usada no Editor e como limite de segurança no aparelho
        fimEstimado = Time.time + Mathf.Max(1.5f, textoNPC.Length / Mathf.Max(1f, caracteresPorSegundo)) + 1f;

        if (npcAnimator != null)
            npcAnimator.SetBool(parametroFala, true);

#if UNITY_ANDROID && !UNITY_EDITOR
        if (tts == null) return;
        if (!ttsPronto) { textoPendente = textoNPC; return; }
        try
        {
            // speak(CharSequence, int queueMode, Bundle params, String utteranceId) — QUEUE_FLUSH = 0
            using (var parametros = new AndroidJavaObject("android.os.Bundle"))
            {
                tts.Call<int>("speak", textoNPC, 0, parametros, "fala_npc");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError("NPCVoiceController: erro no speak. " + e.Message);
        }
#endif
    }

    /// <summary>Interrompe a fala e volta o NPC ao Idle.</summary>
    public void PararFala()
    {
        falando = false;
        if (tocandoClip && audioSource != null && audioSource.isPlaying) audioSource.Stop();
        tocandoClip = false;
        if (npcAnimator != null)
            npcAnimator.SetBool(parametroFala, false);
#if UNITY_ANDROID && !UNITY_EDITOR
        if (tts != null && ttsPronto)
        {
            try { if (tts.Call<bool>("isSpeaking")) tts.Call<int>("stop"); } catch { }
        }
#endif
    }

    void OnDestroy()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (tts != null)
        {
            try { tts.Call<int>("stop"); tts.Call("shutdown"); } catch { }
            tts.Dispose();
            tts = null;
        }
#endif
    }
}
