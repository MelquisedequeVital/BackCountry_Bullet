using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Paredes invisíveis em volta da cidade. Os pontos formam um contorno fechado (visto de cima) e cada par de pontos
/// vira uma parede. Quando o jogador encosta em uma delas, aparece um aviso vermelho no topo da tela.
/// Na aba Scene o contorno aparece em vermelho; com este objeto selecionado, dá para arrastar os pontos.
/// As paredes ficam na camada "Ignore Raycast": seguram o jogador, mas não atrapalham a câmera nem os tiros.
/// </summary>
public class LimiteDaCidade : MonoBehaviour
{
    [Tooltip("Cantos do contorno, em ordem (X e Z em relação a este objeto). O último se liga ao primeiro.")]
    public List<Vector2> pontos = new List<Vector2>();

    [Header("Paredes")]
    [Tooltip("Altura em que as paredes começam (baixo o bastante para não passar por baixo num buraco)")]
    public float inicioDaAltura = -10f;
    [Min(1f)] public float altura = 100f;
    [Min(0.1f)] public float espessura = 1f;

    [Header("Aviso")]
    public string aviso = "VOLTE PARA O CAMINHO";
    [Tooltip("Segundos que o aviso continua na tela depois de desencostar da parede")]
    [Min(0f)] public float duracaoDoAviso = 2f;

    private const int CamadaIgnoreRaycast = 2;
    private const float DistanciaDoToque = 0.6f; // do centro do jogador até a face da parede (o raio dele é uns 0,3)

    void Awake()
    {
        if (pontos.Count < 3)
        {
            Debug.LogWarning("LimiteDaCidade: precisa de pelo menos 3 pontos para fechar o contorno.", this);
            return;
        }
        for (int i = 0; i < pontos.Count; i++) CriarParede(i);
    }

    void Update()
    {
        CaixaDeDialogo caixa = CaixaDeDialogo.Instancia;
        if (caixa.Jogador != null && EstaEncostando(caixa.Jogador.position))
            caixa.MostrarAlerta(aviso, duracaoDoAviso);
    }

    private void CriarParede(int i)
    {
        Vector3 a = Local(i), b = Local(i + 1);
        Vector3 direcao = b - a;
        if (direcao.sqrMagnitude < 0.01f) return;

        var parede = new GameObject("Parede " + i) { layer = CamadaIgnoreRaycast };
        parede.transform.SetParent(transform, false);
        parede.transform.localPosition = (a + b) * 0.5f + Vector3.up * (inicioDaAltura + altura * 0.5f);
        parede.transform.localRotation = Quaternion.LookRotation(direcao);
        // Um pouco mais comprida que o trecho, para não sobrar fresta nos cantos
        parede.AddComponent<BoxCollider>().size = new Vector3(espessura, altura, direcao.magnitude + espessura);
    }

    private bool EstaEncostando(Vector3 posicao)
    {
        Vector3 local = transform.InverseTransformPoint(posicao);
        var jogador = new Vector2(local.x, local.z);
        float limite = espessura * 0.5f + DistanciaDoToque;

        for (int i = 0; i < pontos.Count; i++)
        {
            Vector2 a = pontos[i], trecho = pontos[(i + 1) % pontos.Count] - a;
            float t = Mathf.Clamp01(Vector2.Dot(jogador - a, trecho) / Mathf.Max(trecho.sqrMagnitude, 0.0001f));
            if ((jogador - (a + trecho * t)).sqrMagnitude <= limite * limite) return true;
        }
        return false;
    }

    private Vector3 Local(int i)
    {
        Vector2 p = pontos[i % pontos.Count];
        return new Vector3(p.x, 0f, p.y);
    }

    // O contorno aparece sempre na aba Scene, na altura do chão da cidade
    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.15f, 0.1f);
        Gizmos.matrix = transform.localToWorldMatrix;
        for (int i = 0; i < pontos.Count; i++)
        {
            for (float y = 20f; y <= 32f; y += 4f)
                Gizmos.DrawLine(Local(i) + Vector3.up * y, Local(i + 1) + Vector3.up * y);
            Gizmos.DrawLine(Local(i) + Vector3.up * 16f, Local(i) + Vector3.up * 32f);
        }
    }
}
