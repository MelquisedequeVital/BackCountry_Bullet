using StarterAssets;
using UnityEngine;

/// <summary>
/// Área invisível que começa uma conversa sozinha quando o jogador entra nela.
/// Ex.: a janela do bar (o Seu Zé continua falando) e a entrada da torre (o Coronel começa a falar).
/// Coloque num objeto com um Collider (ex.: Box Collider); ele vira "Is Trigger" sozinho.
/// </summary>
[RequireComponent(typeof(Collider))]
public class ZonaDeDialogo : MonoBehaviour
{
    public Dialogo dialogo;

    [Tooltip("Quem fala: dá o nome das falas e a câmera enquadra ele e o jogador. " +
             "Vazio = usa o NPC que tem a \"Exigir Conversa\" na lista dele; se não houver, a câmera não muda.")]
    public NPC quemFala;

    [Tooltip("Só começa depois que esta conversa já tiver acontecido (ex.: a da janela só depois da do balcão). Vazio = sem exigência.")]
    public Dialogo exigirConversa;

    [Header("Olhar para os inimigos (ex.: pela janela do bar)")]
    [Tooltip("O jogador e a câmera olham para os inimigos que o NPC pediu para derrotar, em vez de olhar para o NPC. " +
             "Se já estiverem todos mortos, a câmera é a normal.")]
    public bool olharParaOsInimigos;

    [Tooltip("De onde a câmera olha, em relação a este objeto (bolinha azul na aba Scene). Deixe do lado de fora do vidro.")]
    public Vector3 pontoDaCamera = new Vector3(0f, 1.5f, 0f);

    [Tooltip("Campo de visão da câmera, em graus. Menor = mais zoom nos inimigos")]
    [Range(5f, 60f)] public float campoDeVisao = 22f;

    private const float AlturaDoFoco = 1f; // mira no peito dos inimigos, e não nos pés

    private bool jaTocou;

    /// <summary>A conversa já pode acontecer e só falta o jogador chegar (ex.: para mostrar a marcação do lugar).</summary>
    public bool EsperandoOJogador =>
        !jaTocou && dialogo != null && !CaixaDeDialogo.EstaAberta &&
        (exigirConversa == null || CaixaDeDialogo.JaTocou(exigirConversa));

    void Reset() => GetComponent<Collider>().isTrigger = true;

    void Awake() => GetComponent<Collider>().isTrigger = true;

    // "Stay" em vez de "Enter": se o jogador entrar caído ou esquivando, a conversa começa quando ele ficar livre
    void OnTriggerStay(Collider outro)
    {
        if (jaTocou || dialogo == null) return;
        if (outro.GetComponentInParent<IControleMovimento>() == null) return; // só o jogador ativa
        if (exigirConversa != null && !CaixaDeDialogo.JaTocou(exigirConversa)) return;

        CaixaDeDialogo caixa = CaixaDeDialogo.Instancia;
        if (!caixa.JogadorPodeConversar || CaixaDeDialogo.EstaAberta) return;

        jaTocou = true;
        NPC npc = quemFala != null ? quemFala : NPC.DonoDaConversa(exigirConversa);
        caixa.Iniciar(dialogo, npc, null, VistaDosInimigos(npc));
    }

    private CameraDeConversa.Vista? VistaDosInimigos(NPC npc)
    {
        if (!olharParaOsInimigos || npc == null || !npc.CentroDosInimigos(out Vector3 centro)) return null;
        return new CameraDeConversa.Vista(transform.TransformPoint(pontoDaCamera), centro + Vector3.up * AlturaDoFoco, campoDeVisao);
    }

    void OnDrawGizmos()
    {
        if (!TryGetComponent(out BoxCollider caixa)) return;
        Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.25f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawCube(caixa.center, caixa.size);

        if (!olharParaOsInimigos) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawSphere(pontoDaCamera, 0.1f);
    }
}
