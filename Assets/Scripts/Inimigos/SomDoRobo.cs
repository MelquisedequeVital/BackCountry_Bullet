using UnityEngine;

/// <summary>
/// Sons de um robô inimigo: andando, levando tiro, atirando e morrendo.
/// O som vem do robô (3D): quanto mais longe ele está, mais baixo fica.
/// Coloque no mesmo objeto que tem a Vida do robô. Um som vazio simplesmente não toca.
/// </summary>
[RequireComponent(typeof(Vida))]
public class SomDoRobo : MonoBehaviour
{
    [Header("Andar")]
    [Tooltip("Toca em repetição enquanto o robô se move")]
    public AudioClip somAndando;
    [Range(0f, 1f)] public float volumeAndando = 0.08f;

    [Header("Levar tiro")]
    public AudioClip somDeImpacto;
    [Range(0f, 1f)] public float volumeDoImpacto = 0.12f;

    [Header("Atirar (só o robô atirador)")]
    public AudioClip somDoDisparo;
    [Range(0f, 1f)] public float volumeDoDisparo = 0.16f;

    [Header("Morrer")]
    public AudioClip somDaMorte;
    [Range(0f, 1f)] public float volumeDaMorte = 0.7f;

    [Header("Ajustes")]
    [Tooltip("Variação aleatória do tom dos impactos e disparos")]
    [Range(0f, 0.3f)] public float variacaoDeTom = 0.06f;

    [Tooltip("Até esta distância (metros) o som fica no volume cheio")]
    [Min(0.1f)] public float distanciaVolumeCheio = 4f;

    [Tooltip("A partir desta distância (metros) não se ouve mais nada")]
    [Min(1f)] public float distanciaMaxima = 30f;

    private const float VelocidadeMinima = 0.3f; // abaixo disso (m/s) conta como parado
    private const float DuracaoDoFade = 0.2f;    // o som de andar entra e sai sem "estalo"

    private Vida vida;
    private InimigoAtirador atirador;
    private AudioSource fonteAndando;
    private AudioSource fonteTiros;
    private AudioSource fonteMorte;
    private Vector3 posicaoAnterior;

    void Awake()
    {
        vida = GetComponent<Vida>();
        atirador = GetComponent<InimigoAtirador>(); // só existe no robô atirador

        fonteAndando = CriarFonte();
        fonteAndando.clip = somAndando;
        fonteAndando.loop = true;
        fonteAndando.volume = 0f;
        fonteTiros = CriarFonte();
        fonteMorte = CriarFonte();
    }

    void OnEnable()
    {
        posicaoAnterior = transform.position;
        vida.AoReceberDano += TocarImpacto;
        vida.AoMorrer += TocarMorte;
        if (atirador != null) atirador.AoAtirar += TocarDisparo;
    }

    void OnDisable()
    {
        vida.AoReceberDano -= TocarImpacto;
        vida.AoMorrer -= TocarMorte;
        if (atirador != null) atirador.AoAtirar -= TocarDisparo;
    }

    // Mede o quanto o robô andou de verdade, então vale também para a investida do brutamontes
    void Update()
    {
        if (somAndando == null || Time.deltaTime <= 0f) return;

        float velocidade = (transform.position - posicaoAnterior).magnitude / Time.deltaTime;
        posicaoAnterior = transform.position;

        bool andando = vida.EstaVivo && velocidade > VelocidadeMinima;
        if (andando && !fonteAndando.isPlaying)
        {
            fonteAndando.time = Random.Range(0f, somAndando.length * 0.9f); // dois robôs não andam em coro
            fonteAndando.Play();
        }

        float alvo = andando ? volumeAndando : 0f;
        fonteAndando.volume = Mathf.MoveTowards(fonteAndando.volume, alvo, volumeAndando * Time.deltaTime / DuracaoDoFade);
        if (!andando && fonteAndando.volume <= 0f && fonteAndando.isPlaying) fonteAndando.Stop();
    }

    private void TocarImpacto(float quantidade, Vector3 ponto, Vector3 direcao) => TocarVariado(somDeImpacto, volumeDoImpacto);

    private void TocarDisparo() => TocarVariado(somDoDisparo, volumeDoDisparo);

    private void TocarMorte()
    {
        if (somDaMorte != null) fonteMorte.PlayOneShot(somDaMorte, volumeDaMorte);
    }

    private void TocarVariado(AudioClip som, float volume)
    {
        if (som == null) return;
        fonteTiros.pitch = 1f + Random.Range(-variacaoDeTom, variacaoDeTom);
        fonteTiros.PlayOneShot(som, volume);
    }

    private AudioSource CriarFonte()
    {
        AudioSource nova = gameObject.AddComponent<AudioSource>();
        nova.playOnAwake = false;
        nova.spatialBlend = 1f;
        nova.dopplerLevel = 0f;
        nova.rolloffMode = AudioRolloffMode.Linear;
        nova.minDistance = distanciaVolumeCheio;
        nova.maxDistance = distanciaMaxima;
        return nova;
    }
}
