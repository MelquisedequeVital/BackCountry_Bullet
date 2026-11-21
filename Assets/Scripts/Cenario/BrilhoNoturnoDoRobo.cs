using UnityEngine;

/// <summary>
/// Luz colorida que sai do corpo de um robô à noite (efeito cyberpunk): azul nos robôs azuis, roxa nos roxos,
/// laranja no laranja e magenta no Super Mecha. Fica num objeto filho com LuzNoturna (a IluminacaoDoJogo
/// liga à noite e desliga de dia) e apaga sozinha quando o robô morre.
/// É criada pela IluminacaoDoJogo quando a partida começa: não precisa pôr à mão.
/// </summary>
public class BrilhoNoturnoDoRobo : MonoBehaviour
{
    private Vida vida;
    private Light luz;
    private float intensidade;

    /// <summary>Põe a luz em todos os robôs da cena que ainda não têm.</summary>
    public static void GarantirEmTodos()
    {
        foreach (var inimigo in FindObjectsByType<InimigoBase>(FindObjectsInactive.Include))
        {
            if (inimigo.GetComponentInChildren<BrilhoNoturnoDoRobo>(true) != null) continue;
            string nome = inimigo.name;
            bool chefe = inimigo is ChefeMecha;
            Color cor = chefe ? new Color(1f, 0.2f, 0.75f)
                      : nome.Contains("Tutorial1") ? new Color(0.2f, 0.55f, 1f)
                      : nome.Contains("Tutorial2") ? new Color(0.7f, 0.3f, 1f)
                      : nome.Contains("Tutorial3") ? new Color(1f, 0.5f, 0.1f)
                      : new Color(0.2f, 0.9f, 1f);
            var go = new GameObject("BrilhoNoturno");
            go.transform.SetParent(inimigo.transform, false);
            go.transform.localPosition = new Vector3(0f, chefe ? 4.5f : 1.4f, 0f);
            go.AddComponent<LuzNoturna>();
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = cor;
            l.range = chefe ? 16f : 7f;
            l.intensity = chefe ? 9f : 5f;
            l.shadows = LightShadows.None;
            var b = go.AddComponent<BrilhoNoturnoDoRobo>();
            b.vida = inimigo.GetComponentInParent<Vida>();
            if (b.vida == null) b.vida = inimigo.GetComponentInChildren<Vida>(); // (Unity: nada de ?? com componentes)
            b.luz = l;
            b.intensidade = l.intensity;
        }
    }

    void Update()
    {
        if (luz == null) return;
        bool vivo = vida == null || vida.EstaVivo;
        // pulsa de leve (cara de máquina ligada); apaga quando o robô cai
        luz.intensity = vivo ? intensidade * (0.85f + 0.15f * Mathf.Sin(Time.time * 3f + transform.position.x)) : 0f;
    }
}
