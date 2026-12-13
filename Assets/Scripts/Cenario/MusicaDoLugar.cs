using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Música de fundo de um lugar (ex.: a cidade, o bar): entra aos poucos quando o jogador está dentro da área
/// e some aos poucos quando ele sai. Ao voltar, continua de onde parou.
/// Um lugar pode ficar dentro de outro (o bar fica na cidade): toca só o de maior Prioridade,
/// e a troca é suave, com uma música sumindo enquanto a outra entra.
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
    public float duracaoDoFade = 2.5f;

    [Tooltip("Com o jogador em mais de um lugar ao mesmo tempo, toca só a música de maior prioridade (ex.: cidade 0, bar 1)")]
    public int prioridade;

    [Header("Área (em relação a este objeto)")]
    public Vector3 centro;
    public Vector3 tamanho = new Vector3(10f, 3f, 10f);

    private static readonly List<MusicaDoLugar> todas = new List<MusicaDoLugar>();

    private AudioSource fonte;
    private Transform jogador;
    private float intensidade; // 0 = fora, 1 = dentro (muda aos poucos)
    private bool tocando;

    void OnEnable() => todas.Add(this);

    void OnDisable()
    {
        todas.Remove(this);
        intensidade = 0f;
        tocando = false;
        if (fonte != null) fonte.Stop();
    }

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

        float alvo = DeveTocar() ? 1f : 0f;
        intensidade = duracaoDoFade > 0f
            ? Mathf.MoveTowards(intensidade, alvo, Time.deltaTime / duracaoDoFade)
            : alvo;
        // Curva em vez de linha reta: no meio da troca entre duas músicas o som não "afunda"
        fonte.volume = volume * Mathf.Sin(intensidade * Mathf.PI * 0.5f);

        bool deveSoar = intensidade > 0f;
        if (deveSoar == tocando) return;
        tocando = deveSoar;
        if (tocando) fonte.Play(); // depois de um Pause, continua de onde parou
        else fonte.Pause();
    }

    // O jogador está aqui e em nenhum lugar com música de prioridade maior
    private bool DeveTocar()
    {
        if (!JogadorEstaDentro()) return false;
        foreach (MusicaDoLugar outra in todas)
        {
            if (outra.prioridade > prioridade && outra.musica != null && outra.jogador != null && outra.JogadorEstaDentro())
                return false;
        }
        return true;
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
