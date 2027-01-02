using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class NumerosDeDano : MonoBehaviour
{
    [Header("Aparência")]
    [Min(8)] public int tamanhoDaFonte = 30;
    [Tooltip("Tamanho do número do golpe que derruba o robô")]
    [Min(8)] public int tamanhoNoGolpeFinal = 42;
    public Color corDoDano = Color.white;
    public Color corDoGolpeFinal = new Color(1f, 0.55f, 0.15f);

    [Header("Tipos de acerto")]
    [Tooltip("Tiro na cabeça")]
    public Color corNaCabeca = new Color(1f, 0.85f, 0.2f);
    [Min(8)] public int tamanhoNaCabeca = 38;
    [Tooltip("Ponto fraco aberto (ex.: Brutamontes cansado, chefe atordoado): o dano é multiplicado")]
    public Color corNoPontoFraco = new Color(1f, 0.3f, 0.85f);
    [Min(8)] public int tamanhoNoPontoFraco = 40;
    [Tooltip("Acerto na armadura: o dano é reduzido")]
    public Color corNaArmadura = new Color(0.62f, 0.66f, 0.72f);
    [Min(8)] public int tamanhoNaArmadura = 24;

    [Header("Movimento")]
    [Tooltip("Quanto o número sobe (m) até sumir")]
    public float subida = 1.2f;
    [Tooltip("Tempo (s) que o número fica na tela")]
    [Min(0.1f)] public float duracao = 0.8f;
    [Tooltip("Espalha os números para os lados (m), para tiros seguidos não ficarem um em cima do outro")]
    [Min(0f)] public float espalhamento = 0.35f;

    private class Numero
    {
        public RectTransform rect;
        public Text texto;
        public Vector3 posicao;
        public float idade;
        public Color cor;
        public float pulo;
    }

    private readonly List<Numero> numeros = new List<Numero>();
    private readonly List<(Vida vida, Action<float, Vector3, Vector3> aoReceberDano)> inscritos =
        new List<(Vida, Action<float, Vector3, Vector3>)>();
    private GameObject canvas;
    private RectTransform raiz;
    private Camera cameraPrincipal;
    private Font fonte;
    private DisparoRaycast disparo;

    void Start()
    {
        cameraPrincipal = Camera.main;
        disparo = GetComponent<DisparoRaycast>();
        fonte = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Montar();

        foreach (InimigoBase inimigo in FindObjectsByType<InimigoBase>())
        {
            if (!inimigo.TryGetComponent(out Vida vida)) continue;
            Action<float, Vector3, Vector3> aoReceberDano = (quantidade, ponto, direcao) => Mostrar(vida, quantidade, ponto);
            vida.AoReceberDano += aoReceberDano;
            inscritos.Add((vida, aoReceberDano));
        }
    }

    void OnDestroy()
    {
        foreach (var (vida, aoReceberDano) in inscritos)
        {
            if (vida != null) vida.AoReceberDano -= aoReceberDano;
        }
        if (canvas != null) Destroy(canvas);
    }

    void LateUpdate()
    {
        if (canvas == null) return;
        if (cameraPrincipal == null) cameraPrincipal = Camera.main;

        foreach (Numero numero in numeros)
        {
            if (!numero.rect.gameObject.activeSelf) continue;

            numero.idade += Time.deltaTime;
            float t = numero.idade / duracao;
            if (t >= 1f || cameraPrincipal == null)
            {
                numero.rect.gameObject.SetActive(false);
                continue;
            }

            float subiu = 1f - (1f - t) * (1f - t);
            Vector3 naTela = cameraPrincipal.WorldToScreenPoint(numero.posicao + Vector3.up * subida * subiu);
            bool naFrente = naTela.z > 0f;
            numero.texto.enabled = naFrente;
            if (!naFrente) continue;

            RectTransformUtility.ScreenPointToLocalPointInRectangle(raiz, naTela, null, out Vector2 local);
            numero.rect.anchoredPosition = local;
            numero.rect.localScale = Vector3.one * (1f + numero.pulo * Mathf.Clamp01(1f - t / 0.15f));

            Color cor = numero.cor;
            cor.a = Mathf.Clamp01((1f - t) / 0.4f);
            numero.texto.color = cor;
        }
    }

    private void Mostrar(Vida vida, float quantidade, Vector3 ponto)
    {
        if (canvas == null) return;

        float multiplicador = MultiplicadorDoAlvo(vida);
        bool golpeFinal = !vida.EstaVivo;
        bool pontoFraco = multiplicador > 1f;
        bool naCabeca = disparo != null && disparo.AcertandoACabeca;
        bool naArmadura = multiplicador < 1f && !naCabeca;
        bool critico = pontoFraco || naCabeca;

        Numero numero = PegarNumeroLivre();
        Vector2 lado = UnityEngine.Random.insideUnitCircle * espalhamento;
        numero.posicao = ponto + new Vector3(lado.x, 0.2f, lado.y);
        numero.idade = 0f;
        numero.pulo = critico || golpeFinal ? 1f : 0.6f;
        numero.texto.text = Mathf.CeilToInt(quantidade) + (critico ? "!" : "");

        if (golpeFinal) Aplicar(numero, corDoGolpeFinal, tamanhoNoGolpeFinal);
        else if (pontoFraco) Aplicar(numero, corNoPontoFraco, tamanhoNoPontoFraco);
        else if (naCabeca) Aplicar(numero, corNaCabeca, tamanhoNaCabeca);
        else if (naArmadura) Aplicar(numero, corNaArmadura, tamanhoNaArmadura);
        else Aplicar(numero, corDoDano, tamanhoDaFonte);

        numero.texto.enabled = false;
        numero.rect.SetAsLastSibling();
        numero.rect.gameObject.SetActive(true);
    }

    private static void Aplicar(Numero numero, Color cor, int tamanho)
    {
        numero.cor = cor;
        numero.texto.fontSize = tamanho;
    }

    private static float MultiplicadorDoAlvo(Vida vida)
    {
        float multiplicador = 1f;
        foreach (IModificadorDeDano modificador in vida.GetComponents<IModificadorDeDano>())
            multiplicador *= modificador.MultiplicadorDeDano;
        return multiplicador;
    }

    private Numero PegarNumeroLivre()
    {
        foreach (Numero numero in numeros)
        {
            if (!numero.rect.gameObject.activeSelf) return numero;
        }

        var objeto = new GameObject($"Dano {numeros.Count + 1}", typeof(RectTransform), typeof(Text));
        objeto.transform.SetParent(raiz, false);
        var novo = new Numero { rect = (RectTransform)objeto.transform, texto = objeto.GetComponent<Text>() };
        novo.rect.anchorMin = novo.rect.anchorMax = new Vector2(0.5f, 0.5f);
        novo.rect.sizeDelta = new Vector2(160f, 60f);

        novo.texto.font = fonte;
        novo.texto.fontStyle = FontStyle.Bold;
        novo.texto.alignment = TextAnchor.MiddleCenter;
        novo.texto.horizontalOverflow = HorizontalWrapMode.Overflow;
        novo.texto.verticalOverflow = VerticalWrapMode.Overflow;
        novo.texto.raycastTarget = false;

        Outline contorno = objeto.AddComponent<Outline>();
        contorno.effectColor = new Color(0f, 0f, 0f, 0.85f);
        contorno.effectDistance = new Vector2(2f, -2f);

        numeros.Add(novo);
        return novo;
    }

    private void Montar()
    {
        canvas = new GameObject("HUD Números de Dano", typeof(Canvas), typeof(CanvasScaler));
        Canvas c = canvas.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 8;

        CanvasScaler escalador = canvas.GetComponent<CanvasScaler>();
        escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920f, 1080f);
        escalador.matchWidthOrHeight = 0.5f;

        raiz = (RectTransform)canvas.transform;
    }
}
