using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Mostra no HUD quantos tiros restam na carga (uma bala por tiro; a gasta fica meio transparente) e,
/// durante a recarga, as balas subindo uma por uma com o texto "RECARREGANDO".
/// Com poucas balas elas piscam em vermelho; clicar para atirar sem bala faz as balas tremerem com um clique seco.
/// Monta-se sozinho; por padrão fica logo abaixo da barra de vida do jogador.
/// Coloque no mesmo objeto que tem o componente CargaDaArma.
/// </summary>
public class IndicadorDeMunicao : MonoBehaviour
{
    [Header("Posição (pixels, numa tela 1920x1080)")]
    [Tooltip("Distância da borda esquerda e de cima. O padrão fica embaixo da barra de vida.")]
    public Vector2 margem = new Vector2(40f, 80f);

    [Tooltip("Tamanho de cada bala")]
    public Vector2 tamanhoDaBala = new Vector2(18f, 56f);

    [Tooltip("Espaço entre as balas")]
    public float espacamento = 8f;

    [Header("Aparência")]
    [Tooltip("Imagem da bala. Vazio = usa a BalaDeCarabina (Assets/UI/HUD/Resources)")]
    public Sprite spriteDaBala;

    [Tooltip("Quanto a bala gasta continua aparecendo (0 = some, 1 = igual à cheia)")]
    [Range(0f, 1f)]
    public float opacidadeDaGasta = 0.22f;

    [Tooltip("Tempo (segundos) para a bala disparada ficar transparente")]
    [Min(0.01f)]
    public float tempoParaApagar = 0.15f;

    [Tooltip("Quanto a bala \"pula\" ao terminar de subir na recarga (0 = nada)")]
    [Range(0f, 0.5f)]
    public float puloAoEncaixar = 0.18f;

    public Color corDoTexto = new Color(1f, 0.85f, 0.35f);

    [Header("Pouca munição")]
    [Tooltip("As balas piscam em vermelho quando sobrarem esta quantidade ou menos (0 = nunca)")]
    [Min(0)] public int avisarComQuantas = 2;
    public Color corDoAviso = new Color(1f, 0.25f, 0.2f);
    [Tooltip("Clique seco ao tentar atirar sem bala (durante a recarga)")]
    public AudioClip somSemBala;
    [Range(0f, 1f)] public float volumeSemBala = 0.8f;

    private const string SpritePadrao = "BalaDeCarabina";

    private class Espaco
    {
        public Image sombra;
        public RectTransform bala;
        public Image imagemDaBala;
        public float subida = 1f;
        public float opacidade = 1f;
        public float pulo;
    }

    private IMunicao municao;
    private IEstadoArma estadoArma;
    private GameObject canvas;
    private RectTransform raizDasBalas;
    private Color corDaBala;
    private float tremor;
    private AudioSource fonte;
    private Espaco[] espacos;
    private Text textoDeRecarga;
    private bool estavaRecarregando;
    private int tirosNoComecoDaRecarga;

    void Awake()
    {
        municao = GetComponent<IMunicao>();
        estadoArma = GetComponent<IEstadoArma>();
        if (municao == null)
        {
            Debug.LogWarning("IndicadorDeMunicao: nenhum componente de munição (ex.: CargaDaArma) neste objeto.", this);
            enabled = false;
        }
    }

    void Start()
    {
        if (spriteDaBala == null)
            spriteDaBala = Resources.Load<Sprite>(SpritePadrao);
        if (spriteDaBala == null)
            Debug.LogWarning($"IndicadorDeMunicao: sprite '{SpritePadrao}' não encontrado em nenhuma pasta Resources; usando retângulos.", this);

        Montar();
    }

    void OnDestroy()
    {
        if (canvas != null) Destroy(canvas);
    }

    void LateUpdate()
    {
        if (canvas == null) return;

        bool recarregando = municao.Recarregando;
        if (recarregando && !estavaRecarregando)
            tirosNoComecoDaRecarga = municao.TirosRestantes;
        estavaRecarregando = recarregando;

        if (recarregando && TentouAtirar())
        {
            tremor = 1f;
            TocarSemBala();
        }
        tremor = Mathf.MoveTowards(tremor, 0f, Time.unscaledDeltaTime * 4f);
        raizDasBalas.anchoredPosition = new Vector2(Mathf.Sin(Time.unscaledTime * 60f) * 8f * tremor, 0f);

        bool poucaMunicao = !recarregando && municao.TirosRestantes <= avisarComQuantas;
        float aviso = poucaMunicao ? Mathf.PingPong(Time.unscaledTime * 3f, 1f) : 0f;

        for (int i = 0; i < espacos.Length; i++)
        {
            if (recarregando && i >= tirosNoComecoDaRecarga)
                AtualizarSubindo(espacos[i], i);
            else
                AtualizarParada(espacos[i], i < municao.TirosRestantes);

            Aplicar(espacos[i], aviso);
        }

        textoDeRecarga.enabled = recarregando;
        if (recarregando)
        {
            Color cor = Color.Lerp(corDoTexto, corDoAviso, tremor);
            cor.a = Mathf.Lerp(0.45f, 1f, Mathf.Max(tremor, Mathf.PingPong(Time.unscaledTime * 2.5f, 1f)));
            textoDeRecarga.color = cor;
        }
    }

    private bool TentouAtirar()
    {
        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return false;
        bool armado = estadoArma == null || estadoArma.EstaArmado;
        return armado && !CaixaDeDialogo.EstaAberta && !FluxoDoJogo.JogoParado;
    }

    private void TocarSemBala()
    {
        if (somSemBala == null) return;
        if (fonte == null)
        {
            fonte = gameObject.AddComponent<AudioSource>();
            fonte.playOnAwake = false;
            fonte.spatialBlend = 0f;
        }
        fonte.PlayOneShot(somSemBala, volumeSemBala);
    }

    private void AtualizarSubindo(Espaco espaco, int indice)
    {
        int faltando = espacos.Length - tirosNoComecoDaRecarga;
        float t = faltando > 0
            ? Mathf.Clamp01(municao.ProgressoDaRecarga * faltando - (indice - tirosNoComecoDaRecarga))
            : 1f;

        float subidaAnterior = espaco.subida;
        espaco.subida = 1f - Mathf.Pow(1f - t, 3f);
        espaco.opacidade = 1f;

        if (subidaAnterior < 1f && espaco.subida >= 1f)
            espaco.pulo = 1f;
    }

    private void AtualizarParada(Espaco espaco, bool cheia)
    {
        if (espaco.subida < 1f) espaco.pulo = 1f;
        espaco.subida = 1f;
        espaco.opacidade = Mathf.MoveTowards(espaco.opacidade, cheia ? 1f : 0f, Time.deltaTime / tempoParaApagar);
    }

    private void Aplicar(Espaco espaco, float aviso)
    {
        espaco.pulo = Mathf.MoveTowards(espaco.pulo, 0f, Time.deltaTime * 6f);

        espaco.bala.anchoredPosition = new Vector2(0f, -(1f - espaco.subida) * tamanhoDaBala.y);
        espaco.bala.localScale = Vector3.one * (1f + puloAoEncaixar * espaco.pulo);

        Color cor = Color.Lerp(corDaBala, corDoAviso, aviso);
        cor.a = espaco.opacidade;
        espaco.imagemDaBala.color = cor;
    }

    // =====================================================================
    // Montagem
    // =====================================================================

    private void Montar()
    {
        canvas = new GameObject("HUD Munição", typeof(Canvas), typeof(CanvasScaler));
        Canvas c = canvas.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 10;

        CanvasScaler escalador = canvas.GetComponent<CanvasScaler>();
        escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920f, 1080f);
        escalador.matchWidthOrHeight = 0.5f;

        raizDasBalas = new GameObject("Balas", typeof(RectTransform)).GetComponent<RectTransform>();
        raizDasBalas.SetParent(canvas.transform, false);
        raizDasBalas.anchorMin = Vector2.zero;
        raizDasBalas.anchorMax = Vector2.one;
        raizDasBalas.offsetMin = raizDasBalas.offsetMax = Vector2.zero;

        MontarBalas();
        MontarTextoDeRecarga();
    }

    private void MontarBalas()
    {
        corDaBala = spriteDaBala != null ? Color.white : new Color(1f, 0.85f, 0.35f);
        Color corDaSombra = corDaBala;
        corDaSombra.a = opacidadeDaGasta;

        espacos = new Espaco[municao.Capacidade];
        for (int i = 0; i < espacos.Length; i++)
        {
            var objetoDaMascara = new GameObject($"Bala {i + 1}", typeof(RectTransform), typeof(RectMask2D));
            objetoDaMascara.transform.SetParent(raizDasBalas, false);
            RectTransform mascara = (RectTransform)objetoDaMascara.transform;
            Vector2 folga = new Vector2(tamanhoDaBala.x * 0.5f, tamanhoDaBala.y * 0.4f);
            Vector2 posicao = margem + new Vector2(i * (tamanhoDaBala.x + espacamento) - folga.x * 0.5f, -folga.y);
            AncorarNoCanto(mascara, posicao, tamanhoDaBala + folga);

            var espaco = new Espaco();
            espaco.sombra = CriarImagemDaBala("Gasta", mascara, corDaSombra).GetComponent<Image>();
            espaco.bala = CriarImagemDaBala("Cheia", mascara, corDaBala);
            espaco.imagemDaBala = espaco.bala.GetComponent<Image>();
            espacos[i] = espaco;
        }
    }

    private RectTransform CriarImagemDaBala(string nome, Transform pai, Color cor)
    {
        var objeto = new GameObject(nome, typeof(RectTransform), typeof(Image));
        objeto.transform.SetParent(pai, false);

        Image imagem = objeto.GetComponent<Image>();
        imagem.sprite = spriteDaBala;
        imagem.preserveAspect = true;
        imagem.color = cor;
        imagem.raycastTarget = false;

        RectTransform rect = (RectTransform)objeto.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = tamanhoDaBala;
        return rect;
    }

    private void MontarTextoDeRecarga()
    {
        float larguraDasBalas = municao.Capacidade * (tamanhoDaBala.x + espacamento);

        var objetoTexto = new GameObject("Recarregando", typeof(RectTransform), typeof(Text));
        objetoTexto.transform.SetParent(raizDasBalas, false);
        RectTransform rectTexto = (RectTransform)objetoTexto.transform;
        AncorarNoCanto(rectTexto, margem + new Vector2(larguraDasBalas + 6f, 0f), new Vector2(240f, tamanhoDaBala.y));

        textoDeRecarga = objetoTexto.GetComponent<Text>();
        textoDeRecarga.text = "RECARREGANDO";
        textoDeRecarga.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        textoDeRecarga.fontSize = 20;
        textoDeRecarga.fontStyle = FontStyle.Bold;
        textoDeRecarga.alignment = TextAnchor.MiddleLeft;
        textoDeRecarga.color = corDoTexto;
        textoDeRecarga.raycastTarget = false;
        textoDeRecarga.enabled = false;

        Outline contorno = objetoTexto.AddComponent<Outline>();
        contorno.effectColor = new Color(0f, 0f, 0f, 0.8f);
        contorno.effectDistance = new Vector2(2f, -2f);
    }

    private static void AncorarNoCanto(RectTransform rect, Vector2 posicao, Vector2 tamanho)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(posicao.x, -posicao.y);
        rect.sizeDelta = tamanho;
    }
}
