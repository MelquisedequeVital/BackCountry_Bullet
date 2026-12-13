using UnityEngine;

/// <summary>
/// Som dos passos do jogador, com sons diferentes para terra e para chão sólido (bar, galpão...).
/// A própria animação de andar e correr avisa quando o pé toca o chão (evento OnFootstep).
/// O chão é "de terra" quando o que está embaixo do pé é o Terrain; qualquer outra coisa é chão sólido.
/// Coloque no mesmo objeto do Animator do jogador.
/// </summary>
public class SomDePassos : MonoBehaviour
{
    [Header("Sons")]
    public AudioClip[] passosNaTerra;
    public AudioClip[] passosNoChaoSolido;

    [Header("Ajustes")]
    [Range(0f, 1f)]
    public float volume = 0.35f;

    [Tooltip("Variação aleatória do tom, para os passos não ficarem repetitivos")]
    [Range(0f, 0.3f)]
    public float variacaoDeTom = 0.06f;

    // Andar e correr se misturam na animação, e os dois avisam: o intervalo evita passo dobrado
    private const float IntervaloMinimo = 0.2f;
    private const float PesoMinimoDaAnimacao = 0.3f; // armado, o andar lento tem peso 0,5

    private readonly RaycastHit[] acertos = new RaycastHit[8];
    private AudioSource fonte;
    private AudioClip ultimoSom;
    private float proximoPassoPermitido;

    void Awake()
    {
        fonte = gameObject.AddComponent<AudioSource>();
        fonte.playOnAwake = false;
        fonte.spatialBlend = 0f;
    }

    // Chamado pelas animações de andar e correr
    private void OnFootstep(AnimationEvent evento)
    {
        if (evento.animatorClipInfo.weight < PesoMinimoDaAnimacao || Time.time < proximoPassoPermitido) return;

        AudioClip som = Sortear(PisandoNaTerra() ? passosNaTerra : passosNoChaoSolido);
        if (som == null) return;

        proximoPassoPermitido = Time.time + IntervaloMinimo;
        ultimoSom = som;
        fonte.pitch = 1f + Random.Range(-variacaoDeTom, variacaoDeTom);
        fonte.PlayOneShot(som, volume);
    }

    // Procura o chão mais próximo embaixo do personagem, ignorando os colisores dele mesmo
    private bool PisandoNaTerra()
    {
        int quantos = Physics.RaycastNonAlloc(transform.position + Vector3.up * 0.5f, Vector3.down, acertos, 1.5f,
                                              Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Collider chao = null;
        float menorDistancia = float.MaxValue;
        for (int i = 0; i < quantos; i++)
        {
            if (acertos[i].distance >= menorDistancia || acertos[i].transform.IsChildOf(transform)) continue;
            menorDistancia = acertos[i].distance;
            chao = acertos[i].collider;
        }
        return chao is TerrainCollider;
    }

    // Sorteia sem repetir o passo anterior
    private AudioClip Sortear(AudioClip[] sons)
    {
        if (sons == null || sons.Length == 0) return null;
        int indice = Random.Range(0, sons.Length);
        if (sons[indice] == ultimoSom) indice = (indice + 1) % sons.Length;
        return sons[indice];
    }
}
