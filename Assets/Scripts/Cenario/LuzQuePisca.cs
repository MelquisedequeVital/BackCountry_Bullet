using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Faz as luzes de um objeto piscarem como lâmpada com mau contato (ex.: as janelas da casa assombrada da vila):
/// a emissão dos materiais cujo nome contém "Material Que Pisca" e as Lights filhas sobem e descem juntas,
/// com uma oscilação suave e "apagões" curtos de vez em quando.
/// Coloque no objeto da casa; as Lights filhas são achadas sozinhas.
/// </summary>
public class LuzQuePisca : MonoBehaviour
{
    [Tooltip("Parte do nome do material que brilha (as janelas)")]
    public string materialQuePisca = "LuzDaJanela";
    [Tooltip("Quão rápido a luz oscila")]
    [Min(0.1f)] public float velocidade = 7f;
    [Tooltip("Brilho mínimo durante a oscilação (0 a 1)")]
    [Range(0f, 1f)] public float minimo = 0.35f;
    [Tooltip("Chance por segundo de dar um apagão curto")]
    [Range(0f, 5f)] public float apagoesPorSegundo = 0.6f;
    [Tooltip("Duração de cada apagão (s)")]
    public Vector2 duracaoDoApagao = new Vector2(0.05f, 0.35f);

    private readonly List<(Material mat, Color cor)> materiais = new List<(Material, Color)>();
    private readonly List<(Light luz, float intensidade)> luzes = new List<(Light, float)>();
    private float semente, fimDoApagao;

    void Start()
    {
        semente = Random.value * 100f;
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            var mats = r.materials; // cópias só deste objeto (não mexe no material do projeto)
            foreach (var m in mats)
                if (m.name.Contains(materialQuePisca) && m.HasProperty("_EmissionColor"))
                    materiais.Add((m, m.GetColor("_EmissionColor")));
        }
        foreach (var l in GetComponentsInChildren<Light>()) luzes.Add((l, l.intensity));
    }

    void Update()
    {
        if (Time.time < fimDoApagao) { Aplicar(0.02f); return; }
        if (Random.value < apagoesPorSegundo * Time.deltaTime)
        {
            fimDoApagao = Time.time + Random.Range(duracaoDoApagao.x, duracaoDoApagao.y);
            Aplicar(0.02f);
            return;
        }
        float n = Mathf.PerlinNoise(semente, Time.time * velocidade);
        Aplicar(Mathf.Lerp(minimo, 1f, n));
    }

    private void Aplicar(float brilho)
    {
        foreach (var (mat, cor) in materiais) mat.SetColor("_EmissionColor", cor * brilho);
        foreach (var (luz, intensidade) in luzes) luz.intensity = intensidade * brilho;
    }
}
