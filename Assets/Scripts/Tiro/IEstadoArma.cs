/// <summary>
/// Informa se o personagem está com a arma na mão e se está mirando (só mirando ele pode atirar).
/// O sistema de tiro depende só desta interface, e não do script EquiparArma diretamente.
/// Assim, se um dia você trocar o jeito de equipar armas, o tiro continua funcionando.
/// </summary>
public interface IEstadoArma
{
    bool EstaArmado { get; }
    bool EstaMirando { get; }

    /// <summary>Igual a EstaMirando, mas continua valendo na esquiva armada: câmera e pose não saem da mira no meio dela.</summary>
    bool MiraSegurada { get; }
}
