using UnityEngine;

/// <summary>
/// Música de fundo de um lugar (ex.: o bar): entra aos poucos quando o jogador está dentro da área
/// e some aos poucos quando ele sai. Ao voltar, continua de onde parou.
/// A área é uma caixa na posição e no giro deste objeto (aparece em rosa na aba Scene, com ele selecionado).
/// </summary>
public class MusicaDoLugar : MonoBehaviour
{
    public AudioClip musica;

    [Tooltip("Volume com o jogador dentro do lugar (baixo = só de fundo)")]
    [Range(0f, 1f)]
    public float volume = 0.15f;

    [Tooltip("Segundos para a música entrar ou sumir")]
    [Min(0f)]
    public float duracaoDoFade = 1.5f;

    [Header("Área (em relação a este objeto)")]
    public Vector3 centro;
    public Vector3 tamanho = new Vector3(10f, 3f, 10f);

    private AudioSource fonte;
    private Transform jogador;
    private float intensidade; // 0 = fora, 1 = dentro (muda aos poucos)

    void Awake()
    {
        fonte = gameObject.AddComponent<AudioSource>();
        fonte.clip = musica;
        fonte.loop = true;
        fonte.playOnAwake = false;
        fonte.spatialBlend = 0f; // mesmo volume em todo o lugar
        fonte.volume = 0f;
    }

    void Start()
    {
        GameObject comTag = GameObject.FindGameObjectWithTag("Player");
        if (comTag == null) return;

        // A tag pode estar num objeto de dentro do modelo; quem anda é o objeto que tem a Vida
        Vida vida = comTag.GetComponentInParent<Vida>();
        jogador = vida != null ? vida.transform : comTag.transform;
    }

    void Update()
    {
        if (musica == null || jogador == null) return;

        float alvo = JogadorEstaDentro() ? 1f : 0f;
        intensidade = duracaoDoFade > 0f
            ? Mathf.MoveTowards(intensidade, alvo, Time.deltaTime / duracaoDoFade)
            : alvo;
        fonte.volume = volume * intensidade;

        if (intensidade > 0f && !fonte.isPlaying) fonte.Play(); // depois de um Pause, continua de onde parou
        else if (intensidade <= 0f && fonte.isPlaying) fonte.Pause();
    }

    private bool JogadorEstaDentro()
    {
        Vector3 local = transform.InverseTransformPoint(jogador.position + Vector3.up); // altura do peito
        return new Bounds(centro, tamanho).Contains(local);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.7f, 0.25f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawCube(centro, tamanho);
    }
}
