using UnityEngine;

/// <summary>
/// Brilho suave que mostra ao jogador onde fica uma zona de diálogo (ex.: sobre a janela do bar).
/// É uma luz só: cobre o objeto redondo inteiro e vai sumindo para fora, sem borda marcada.
/// Aparece quando a conversa da zona fica disponível (ex.: depois da do balcão) e some aos poucos quando ela começa.
/// Coloque no mesmo objeto da ZonaDeDialogo.
/// </summary>
[RequireComponent(typeof(ZonaDeDialogo))]
public class MarcacaoDaZona : MonoBehaviour
{
    public Color cor = new Color(1f, 0.82f, 0.3f, 1f);

    [Tooltip("Força do brilho (baixo = mais discreto)")]
    [Range(0f, 1f)] public float intensidade = 0.55f;

    [Tooltip("Segundos de cada pulsação")]
    [Min(0.1f)] public float duracaoDoPulso = 2.5f;

    [Tooltip("Segundos para aparecer e para sumir")]
    [Min(0.01f)] public float duracaoDoFade = 0.8f;

    [Header("Lugar")]
    [Tooltip("Centro do brilho em relação a este objeto (ex.: o centro da janela, um pouco à frente da parede)")]
    public Vector3 centro = new Vector3(0f, 1.5f, 0f);

    [Tooltip("Raio (m) do que o brilho cobre: o da janela com a moldura")]
    [Min(0.01f)] public float raio = 0.45f;

    [Tooltip("Quanto o brilho se espalha para fora (m)")]
    [Min(0.01f)] public float alcance = 0.35f;

    private const int TamanhoDaTextura = 256;

    private ZonaDeDialogo zona;
    private SpriteRenderer brilho;
    private Texture2D textura;
    private float visibilidade; // 0 = escondida, 1 = aparecendo por inteiro

    void Awake()
    {
        zona = GetComponent<ZonaDeDialogo>();
        CriarBrilho();
        Aplicar(0f);
    }

    void OnDestroy()
    {
        if (brilho != null) Destroy(brilho.sprite);
        Destroy(textura);
    }

    void Update()
    {
        visibilidade = Mathf.MoveTowards(visibilidade, zona.EsperandoOJogador ? 1f : 0f, Time.deltaTime / duracaoDoFade);
        float pulso = 0.5f + 0.5f * Mathf.Sin(Time.time * 2f * Mathf.PI / duracaoDoPulso);
        Aplicar(visibilidade * Mathf.Lerp(0.35f, 1f, pulso));
    }

    private void Aplicar(float forca)
    {
        Color atual = cor;
        atual.a = cor.a * intensidade * forca;
        brilho.color = atual;
        brilho.enabled = forca > 0f;
    }

    private void CriarBrilho()
    {
        float raioTotal = raio + alcance;
        textura = new Texture2D(TamanhoDaTextura, TamanhoDaTextura, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color[TamanhoDaTextura * TamanhoDaTextura];
        float meio = (TamanhoDaTextura - 1) * 0.5f;
        for (int y = 0; y < TamanhoDaTextura; y++)
        {
            for (int x = 0; x < TamanhoDaTextura; x++)
            {
                float distancia = new Vector2(x - meio, y - meio).magnitude / meio * raioTotal;
                pixels[y * TamanhoDaTextura + x] = new Color(1f, 1f, 1f, Opacidade(distancia));
            }
        }
        textura.SetPixels(pixels);
        textura.Apply();

        var objeto = new GameObject("Brilho da Marcacao");
        objeto.transform.SetParent(transform, false);
        objeto.transform.localPosition = centro;
        objeto.transform.localScale = Vector3.one * (raioTotal * 2f);
        brilho = objeto.AddComponent<SpriteRenderer>();
        brilho.sprite = Sprite.Create(textura, new Rect(0f, 0f, TamanhoDaTextura, TamanhoDaTextura),
                                    new Vector2(0.5f, 0.5f), TamanhoDaTextura); // 1 metro de largura
    }

    // Cheio no centro e caindo devagar até sumir fora da janela
    private float Opacidade(float distancia)
    {
        float inicioDaQueda = raio * 0.4f;
        return Mathf.SmoothStep(1f, 0f, (distancia - inicioDaQueda) / (raio + alcance - inicioDaQueda));
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = cor;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireSphere(centro, raio);
    }
}
