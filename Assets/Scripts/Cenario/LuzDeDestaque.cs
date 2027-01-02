using UnityEngine;

/// <summary>
/// Luz que destaca um personagem importante (o facho do poste em cima dos NPCs da história).
/// Diferente da LuzNoturna, fica acesa o dia todo: de dia precisa ser bem mais forte para aparecer no sol.
/// </summary>
[RequireComponent(typeof(Light))]
public class LuzDeDestaque : MonoBehaviour
{
    [Min(0f)] public float intensidadeDeDia = 400f;
    [Min(0f)] public float intensidadeDeNoite = 90f;

    private Light luz;
    private bool noite;

    void Awake()
    {
        luz = GetComponent<Light>();
        Aplicar(EhNoite());
    }

    void Update()
    {
        bool agora = EhNoite();
        if (agora != noite) Aplicar(agora); // o jogador pode trocar a iluminação no menu de pausa
    }

    private static bool EhNoite()
    {
        return IluminacaoDoJogo.Instancia == null || IluminacaoDoJogo.Instancia.Atual == IluminacaoDoJogo.Periodo.Noite;
    }

    private void Aplicar(bool deNoite)
    {
        noite = deNoite;
        luz.intensity = noite ? intensidadeDeNoite : intensidadeDeDia;
    }
}
