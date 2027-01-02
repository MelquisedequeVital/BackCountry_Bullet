using UnityEngine;
using UnityEngine.UI;

public class MiraNaTela : MonoBehaviour, IReacaoAoTiro
{
    [Header("Formato (pixels, numa tela 1920x1080)")]
    [Min(1f)] public float comprimentoDaLinha = 11f;
    [Min(1f)] public float espessura = 3f;
    [Tooltip("Ponto no meio da mira (0 = sem ponto)")]
    [Min(0f)] public float tamanhoDoPonto = 3f;

    [Header("Abertura (distância do centro até as linhas)")]
    [Min(0f)] public float aberturaParado = 8f;
    [Min(0f)] public float aberturaAndando = 15f;
    [Tooltip("Abertura parado. A mira só aparece mirando, e começa aberta em 'Abertura Parado' antes de fechar aqui")]
    [Min(0f)] public float aberturaMirando = 4f;
    [Tooltip("Quanto a mira abre a cada tiro")]
    [Min(0f)] public float aberturaPorTiro = 12f;
    [Tooltip("Velocidade com que a mira volta ao normal")]
    [Min(0.1f)] public float velocidadeDeVolta = 12f;

    [Header("Cores")]
    public Color corNormal = new Color(1f, 1f, 1f, 0.9f);
    [Tooltip("Cor quando o centro da tela está em cima de um robô vivo")]
    public Color corNoInimigo = new Color(1f, 0.25f, 0.2f, 1f);
    [Tooltip("Quanto a mira aparece durante a recarga (0 = some, 1 = normal)")]
    [Range(0f, 1f)] public float opacidadeRecarregando = 0.35f;
    [Tooltip("Distância máxima (m) para a mira ficar vermelha em cima de um robô")]
    [Min(1f)] public float alcance = 100f;
    [Tooltip("Camadas que a mira enxerga (as mesmas do tiro)")]
    public LayerMask camadas = ~0;

    private readonly RaycastHit[] acertos = new RaycastHit[16];
    private readonly RectTransform[] linhas = new RectTransform[4];
    private readonly Image[] imagens = new Image[5];
    private IEstadoArma estadoArma;
    private EquiparArma equiparArma;
    private IMunicao municao;
    private CharacterController controlador;
    private Vida vida;
    private Camera cameraPrincipal;
    private GameObject canvas;
    private RectTransform raiz;
    private float abertura;
    private float recuo;
    private Color corAtual;

    void Awake()
    {
        estadoArma = GetComponent<IEstadoArma>();
        equiparArma = GetComponent<EquiparArma>();
        municao = GetComponent<IMunicao>();
        controlador = GetComponent<CharacterController>();
        vida = GetComponent<Vida>();
    }

    void Start()
    {
        cameraPrincipal = Camera.main;
        abertura = aberturaParado;
        corAtual = corNormal;
        Montar();
    }

    void OnDestroy()
    {
        if (canvas != null) Destroy(canvas);
    }

    public void AoAtirar() => recuo += aberturaPorTiro;

    void LateUpdate()
    {
        if (canvas == null) return;
        if (cameraPrincipal == null) cameraPrincipal = Camera.main;

        bool mirando = estadoArma != null && estadoArma.EstaMirando;
        bool vivo = vida == null || vida.EstaVivo;
        bool visivel = mirando && vivo && cameraPrincipal != null && !CaixaDeDialogo.EstaAberta && !FluxoDoJogo.JogoParado;
        raiz.gameObject.SetActive(visivel);
        if (!visivel)
        {
            recuo = 0f;
            abertura = aberturaParado;
            return;
        }

        recuo = Mathf.MoveTowards(recuo, 0f, velocidadeDeVolta * aberturaPorTiro * 0.35f * Time.deltaTime);
        abertura = Mathf.Lerp(abertura, AberturaDesejada() + recuo, 1f - Mathf.Exp(-velocidadeDeVolta * Time.deltaTime));
        Posicionar();

        Color corDesejada = EmCimaDeInimigo() ? corNoInimigo : corNormal;
        corAtual = Color.Lerp(corAtual, corDesejada, 1f - Mathf.Exp(-20f * Time.deltaTime));
        Color cor = corAtual;
        if (municao != null && municao.Recarregando) cor.a *= opacidadeRecarregando;
        foreach (Image imagem in imagens)
        {
            if (imagem != null) imagem.color = cor;
        }
    }

    private float AberturaDesejada()
    {
        if (equiparArma != null && equiparArma.EstaMirando) return aberturaMirando;

        if (controlador != null)
        {
            Vector3 velocidade = controlador.velocity;
            velocidade.y = 0f;
            if (velocidade.sqrMagnitude > 0.25f) return aberturaAndando;
        }
        return aberturaParado;
    }

    private bool EmCimaDeInimigo()
    {
        Ray raio = cameraPrincipal.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        int quantos = Physics.RaycastNonAlloc(raio, acertos, alcance, camadas, QueryTriggerInteraction.Collide);

        float menorDistancia = float.MaxValue;
        Collider maisPerto = null;
        for (int i = 0; i < quantos; i++)
        {
            Collider colisor = acertos[i].collider;
            if (colisor.transform.IsChildOf(transform)) continue;
            if (colisor.isTrigger && !colisor.TryGetComponent<PontoDaCabeca>(out _)) continue;
            if (acertos[i].distance >= menorDistancia) continue;
            menorDistancia = acertos[i].distance;
            maisPerto = colisor;
        }

        if (maisPerto == null) return false;
        Vida alvo = maisPerto.GetComponentInParent<Vida>();
        return alvo != null && alvo != vida && alvo.EstaVivo;
    }

    private void Posicionar()
    {
        float centroDaLinha = abertura + comprimentoDaLinha * 0.5f;
        linhas[0].anchoredPosition = new Vector2(0f, centroDaLinha);
        linhas[1].anchoredPosition = new Vector2(0f, -centroDaLinha);
        linhas[2].anchoredPosition = new Vector2(-centroDaLinha, 0f);
        linhas[3].anchoredPosition = new Vector2(centroDaLinha, 0f);
    }

    private void Montar()
    {
        canvas = new GameObject("HUD Mira", typeof(Canvas), typeof(CanvasScaler));
        Canvas c = canvas.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 10;

        CanvasScaler escalador = canvas.GetComponent<CanvasScaler>();
        escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920f, 1080f);
        escalador.matchWidthOrHeight = 0.5f;

        raiz = new GameObject("Mira", typeof(RectTransform)).GetComponent<RectTransform>();
        raiz.SetParent(canvas.transform, false);
        raiz.anchorMin = raiz.anchorMax = new Vector2(0.5f, 0.5f);
        raiz.sizeDelta = Vector2.zero;

        var vertical = new Vector2(espessura, comprimentoDaLinha);
        var horizontal = new Vector2(comprimentoDaLinha, espessura);
        linhas[0] = CriarPeca("Cima", vertical, 0);
        linhas[1] = CriarPeca("Baixo", vertical, 1);
        linhas[2] = CriarPeca("Esquerda", horizontal, 2);
        linhas[3] = CriarPeca("Direita", horizontal, 3);
        if (tamanhoDoPonto > 0f) CriarPeca("Ponto", Vector2.one * tamanhoDoPonto, 4);

        Posicionar();
    }

    private RectTransform CriarPeca(string nome, Vector2 tamanho, int indice)
    {
        var objeto = new GameObject(nome, typeof(RectTransform), typeof(Image));
        objeto.transform.SetParent(raiz, false);
        RectTransform rect = (RectTransform)objeto.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = tamanho;

        Image imagem = objeto.GetComponent<Image>();
        imagem.color = corNormal;
        imagem.raycastTarget = false;
        imagens[indice] = imagem;

        Outline contorno = objeto.AddComponent<Outline>();
        contorno.effectColor = new Color(0f, 0f, 0f, 0.6f);
        contorno.effectDistance = new Vector2(1f, -1f);
        return rect;
    }
}
