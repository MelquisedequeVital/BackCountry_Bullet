using UnityEngine;

/// <summary>
/// Marca a cabeça de um inimigo: fica num colisor (trigger) preso ao osso da cabeça, então acompanha a animação.
/// Só o tiro da arma (DisparoRaycast) consulta isto; nenhum outro dano muda.
/// </summary>
[RequireComponent(typeof(Collider))]
public class PontoDaCabeca : MonoBehaviour
{
    [Tooltip("Dano do tiro na cabeça em relação ao corpo (1.25 = 25% a mais)")]
    [Min(1f)]
    public float multiplicador = 1.25f;

    private IModificadorDeDano[] modificadores;

    void Awake()
    {
        modificadores = GetComponentsInParent<IModificadorDeDano>(true);
    }

    /// <summary>
    /// O multiplicador valendo agora. Com o ponto fraco do inimigo aberto (ex.: Brutamontes cansado, chefe atordoado)
    /// devolve 1: o bônus dele já é maior e os dois não se acumulam.
    /// </summary>
    public float MultiplicadorAtual
    {
        get
        {
            foreach (IModificadorDeDano modificador in modificadores)
                if (modificador.MultiplicadorDeDano > 1f) return 1f;
            return multiplicador;
        }
    }
}
