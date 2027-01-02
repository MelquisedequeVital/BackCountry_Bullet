using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class IndicadorDeDirecaoDoDano : MonoBehaviour
{
    [Header("Aparência (pixels, numa tela 1920x1080)")]
    [Tooltip("Distância do centro da tela até o arco")]
    [Min(50f)] public float raio = 260f;
    [Tooltip("Abertura do arco (graus)")]
    [Range(10f, 120f)] public float abertura = 50f;
    public Color cor = new Color(1f, 0.15f, 0.1f, 0.9f);

    [Header("Tempo")]
    [Tooltip("Tempo (s) até o arco sumir")]
    [Min(0.1f)] public float duracao = 1.2f;
    [Tooltip("Quantos arcos podem aparecer ao mesmo tempo")]
    [Range(1, 8)] public int maximoNaTela = 4;

    private const float DistanciaDaOrigem = 10f;
    private const int LadoDaTextura = 256;

    private class Marca
    {
        public RectTransform rect;
        public Image imagem;
        public Vector3 origem;
        public float idade;
    }

    private readonly List<Marca> marcas = new List<Marca>();
    private Vida vida;
    private Transform cameraPrincipal;
    private GameObject canvas;
    private RectTransform raiz;
    private Sprite spriteDoArco;

    void Start()
    {
        vida = GetComponentInParent<Vida>();
        if (vida == null)
        {
            Debug.LogWarning("IndicadorDeDirecaoDoDano: nenhuma Vida neste objeto.", this);
            enabled = false;
            return;
        }
        vida.AoReceberDano += AoReceberDano;
        if (Camera.main != null) cameraPrincipal = Camera.main.transform;

        spriteDoArco = CriarSpriteDoArco();
        Montar();
    }

    void OnDestroy()
    {
        if (vida != null) vida.AoReceberDano -= AoReceberDano;
        if (canvas != null) Destroy(canvas);
        if (spriteDoArco != null)
        {
            Destroy(spriteDoArco.texture);
            Destroy(spriteDoArco);
        }
    }

    void LateUpdate()
    {
        if (canvas == null) return;
        if (cameraPrincipal == null && Camera.main != null) cameraPrincipal = Camera.main.transform;

        foreach (Marca marca in marcas)
        {
            if (!marca.rect.gameObject.activeSelf) continue;

            marca.idade += Time.deltaTime;
            float t = marca.idade / duracao;
            if (t >= 1f || cameraPrincipal == null || !vida.EstaVivo)
            {
                marca.rect.gameObject.SetActive(false);
                continue;
            }

            Vector3 frente = cameraPrincipal.forward;
            frente.y = 0f;
            Vector3 paraAOrigem = marca.origem - vida.transform.position;
            paraAOrigem.y = 0f;
            float angulo = Vector3.SignedAngle(frente, paraAOrigem, Vector3.up);
            marca.rect.localEulerAngles = new Vector3(0f, 0f, -angulo);

            Color c = cor;
            c.a *= t < 0.1f ? t / 0.1f : 1f - (t - 0.1f) / 0.9f;
            marca.imagem.color = c;
        }
    }

    private void AoReceberDano(float quantidade, Vector3 ponto, Vector3 direcao)
    {
        direcao.y = 0f;
        if (canvas == null || direcao.sqrMagnitude < 0.0001f) return;

        Marca marca = PegarMarca();
        marca.origem = vida.transform.position - direcao.normalized * DistanciaDaOrigem;
        marca.idade = 0f;
        marca.rect.gameObject.SetActive(true);
    }

    private Marca PegarMarca()
    {
        Marca maisVelha = null;
        foreach (Marca marca in marcas)
        {
            if (!marca.rect.gameObject.activeSelf) return marca;
            if (maisVelha == null || marca.idade > maisVelha.idade) maisVelha = marca;
        }
        if (marcas.Count >= maximoNaTela) return maisVelha;

        var objeto = new GameObject($"Arco {marcas.Count + 1}", typeof(RectTransform), typeof(Image));
        objeto.transform.SetParent(raiz, false);
        var nova = new Marca { rect = (RectTransform)objeto.transform, imagem = objeto.GetComponent<Image>() };
        nova.rect.anchorMin = nova.rect.anchorMax = nova.rect.pivot = new Vector2(0.5f, 0.5f);
        nova.rect.anchoredPosition = Vector2.zero;
        nova.rect.sizeDelta = Vector2.one * (raio + 40f) * 2f;
        nova.imagem.sprite = spriteDoArco;
        nova.imagem.raycastTarget = false;
        marcas.Add(nova);
        return nova;
    }

    private void Montar()
    {
        canvas = new GameObject("HUD Direção do Dano", typeof(Canvas), typeof(CanvasScaler));
        Canvas c = canvas.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 9;

        CanvasScaler escalador = canvas.GetComponent<CanvasScaler>();
        escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920f, 1080f);
        escalador.matchWidthOrHeight = 0.5f;

        raiz = (RectTransform)canvas.transform;
    }

    private Sprite CriarSpriteDoArco()
    {
        var textura = new Texture2D(LadoDaTextura, LadoDaTextura, TextureFormat.RGBA32, false)
        {
            name = "Arco do Dano",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float lado = raio + 40f;
        float centroDoAnel = raio / lado;
        float espessura = 26f / lado;
        float metadeDaAbertura = abertura * 0.5f;

        var pixels = new Color[LadoDaTextura * LadoDaTextura];
        for (int y = 0; y < LadoDaTextura; y++)
        {
            for (int x = 0; x < LadoDaTextura; x++)
            {
                var p = new Vector2((x + 0.5f) / LadoDaTextura * 2f - 1f, (y + 0.5f) / LadoDaTextura * 2f - 1f);
                float distanciaDoAnel = Mathf.Abs(p.magnitude - centroDoAnel) / (espessura * 0.5f);
                float anguloDoPixel = Mathf.Abs(Vector2.SignedAngle(Vector2.up, p)) / metadeDaAbertura;

                float radial = Mathf.Clamp01(1f - distanciaDoAnel);
                float angular = Mathf.Clamp01(1f - anguloDoPixel);
                float alfa = Mathf.SmoothStep(0f, 1f, radial) * Mathf.SmoothStep(0f, 1f, angular * 1.6f);
                pixels[y * LadoDaTextura + x] = new Color(1f, 1f, 1f, alfa);
            }
        }
        textura.SetPixels(pixels);
        textura.Apply();
        return Sprite.Create(textura, new Rect(0, 0, LadoDaTextura, LadoDaTextura), new Vector2(0.5f, 0.5f), 100f);
    }
}
