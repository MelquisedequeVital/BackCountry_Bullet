using System;
using UnityEngine;

/// <summary>
/// Descobre o que a bala acertou: lança um raio invisível do centro da tela (onde fica a mira)
/// e causa dano em quem puder levar dano (IDanificavel, ex.: o script Vida dos robôs).
/// Outros scripts podem "escutar" o evento AoAcertar (por exemplo, para efeitos de impacto).
/// </summary>
public class DisparoRaycast : MonoBehaviour, IReacaoAoTiro
{
    [Tooltip("Quanto de vida cada tiro tira")]
    [Min(0f)]
    public float dano = 25f;

    [Tooltip("Distância máxima que a bala alcança")]
    [Min(0f)]
    public float alcance = 100f;

    [Tooltip("Camadas que a bala pode acertar (deixe Everything se não souber)")]
    public LayerMask camadasAtingiveis = ~0;

    [Tooltip("Desenha a linha do tiro na aba Scene (vermelha = acertou, amarela = errou)")]
    public bool mostrarLinhaDeTeste = true;

    /// <summary>Disparado quando a bala acerta algum objeto.</summary>
    public event Action<RaycastHit> AoAcertar;

    public bool AcertandoACabeca { get; private set; }

    private Camera cameraPrincipal;

    void Awake()
    {
        cameraPrincipal = Camera.main;

        if (cameraPrincipal == null)
            Debug.LogWarning("DisparoRaycast: nenhuma câmera com a tag MainCamera encontrada.", this);
    }

    public void AoAtirar()
    {
        if (cameraPrincipal == null) return;

        Ray raio = CriarRaioDoCentroDaTela();

        if (BuscarPrimeiroAcerto(raio, out RaycastHit acerto, out PontoDaCabeca cabeca))
            RegistrarAcerto(raio, acerto, cabeca);
        else
            RegistrarErro(raio);
    }

    private Ray CriarRaioDoCentroDaTela()
    {
        return cameraPrincipal.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
    }

    // Pega o objeto mais próximo que o raio atravessa, ignorando o próprio atirador
    // (a câmera fica atrás do ombro, então o raio pode passar pelo corpo do jogador).
    // "cabeca" vem preenchida quando o mesmo raio passa pela cabeça do inimigo acertado: a cápsula do corpo envolve
    // a cabeça e é sempre tocada primeiro, por isso a cabeça é conferida à parte. Continua sendo um acerto só.
    private bool BuscarPrimeiroAcerto(Ray raio, out RaycastHit maisProximo, out PontoDaCabeca cabeca)
    {
        RaycastHit[] acertos = Physics.RaycastAll(raio, alcance, camadasAtingiveis, QueryTriggerInteraction.Collide);
        maisProximo = default;
        cabeca = null;
        float menorDistancia = float.MaxValue;

        foreach (RaycastHit acerto in acertos)
        {
            if (acerto.collider.transform.IsChildOf(transform)) continue;
            // Gatilhos não param a bala, a não ser a cabeça (na animação ela pode sair um pouco da cápsula do corpo)
            if (acerto.collider.isTrigger && !acerto.collider.TryGetComponent<PontoDaCabeca>(out _)) continue;

            if (acerto.distance < menorDistancia)
            {
                menorDistancia = acerto.distance;
                maisProximo = acerto;
            }
        }

        if (menorDistancia == float.MaxValue) return false;

        IDanificavel alvo = maisProximo.collider.GetComponentInParent<IDanificavel>();
        if (alvo == null) return true;

        foreach (RaycastHit acerto in acertos)
        {
            if (acerto.collider.TryGetComponent(out PontoDaCabeca ponto) && acerto.collider.GetComponentInParent<IDanificavel>() == alvo)
                cabeca = ponto;
        }
        return true;
    }

    private void RegistrarAcerto(Ray raio, RaycastHit acerto, PontoDaCabeca cabeca)
    {
        if (mostrarLinhaDeTeste)
        {
            Debug.DrawLine(raio.origin, acerto.point, Color.red, 1f);
            Debug.Log($"Acertou: {acerto.collider.name}{(cabeca != null ? " (cabeça)" : "")}", acerto.collider);
        }

        CausarDano(raio, acerto, cabeca);
        AoAcertar?.Invoke(acerto);
    }

    // Procura a Vida no objeto atingido ou nos "pais" dele (o colisor pode estar num filho do robô)
    // O dano é aplicado uma única vez por tiro, já com o multiplicador da cabeça. Tudo em float: 25 x 1,25 = 31,25, sem arredondar.
    private void CausarDano(Ray raio, RaycastHit acerto, PontoDaCabeca cabeca)
    {
        IDanificavel alvo = acerto.collider.GetComponentInParent<IDanificavel>();

        if (alvo == null || !alvo.EstaVivo) return;

        AcertandoACabeca = cabeca != null;
        alvo.ReceberDano(cabeca != null ? dano * cabeca.MultiplicadorAtual : dano, acerto.point, raio.direction);
        AcertandoACabeca = false;
    }

    private void RegistrarErro(Ray raio)
    {
        if (mostrarLinhaDeTeste)
            Debug.DrawRay(raio.origin, raio.direction * alcance, Color.yellow, 1f);
    }
}
