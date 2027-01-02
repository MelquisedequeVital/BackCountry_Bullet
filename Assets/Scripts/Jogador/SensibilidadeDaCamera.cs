using UnityEngine;

/// <summary>
/// Sensibilidade do mouse escolhida no menu: uma para andar com a câmera livre e outra para quando o jogador mira.
/// 1 = a sensibilidade original do jogo. Fica salva (PlayerPrefs) e vale na hora, inclusive pela pausa.
/// </summary>
public static class SensibilidadeDaCamera
{
    public const float Minima = 0.1f;
    public const float Maxima = 3f;
    public const float Padrao = 1f;

    private const string ChaveNormal = "config_sensibilidadeNormal";
    private const string ChaveAoMirar = "config_sensibilidadeAoMirar";

    private static float? normal, aoMirar; // lidos uma vez só: a câmera consulta todo quadro

    public static float Normal
    {
        get => normal ??= Ler(ChaveNormal);
        set => normal = Gravar(ChaveNormal, value);
    }

    public static float AoMirar
    {
        get => aoMirar ??= Ler(ChaveAoMirar);
        set => aoMirar = Gravar(ChaveAoMirar, value);
    }

    public static void RestaurarPadrao()
    {
        Normal = Padrao;
        AoMirar = Padrao;
    }

    // Relê o que está salvo ao começar o jogo (no Editor os valores estáticos podem sobrar da sessão anterior)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Recarregar() => normal = aoMirar = null;

    private static float Ler(string chave) => Mathf.Clamp(PlayerPrefs.GetFloat(chave, Padrao), Minima, Maxima);

    private static float Gravar(string chave, float valor)
    {
        valor = Mathf.Clamp(valor, Minima, Maxima);
        PlayerPrefs.SetFloat(chave, valor);
        return valor;
    }
}
