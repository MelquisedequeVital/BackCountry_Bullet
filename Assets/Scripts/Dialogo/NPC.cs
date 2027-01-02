using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Personagem com quem o jogador conversa apertando E.
/// As conversas são tocadas em ordem, uma de cada vez. Uma conversa pode ficar trancada até um inimigo morrer
/// (ex.: o Seu Zé só agradece depois que o robô azul cai) e pode mudar o NPC de lugar quando for liberada
/// (ex.: o Seu Zé aparece na porta do bar).
/// Coloque no objeto raiz do NPC (o mesmo do modelo).
/// </summary>
public class NPC : MonoBehaviour
{
    [Serializable]
    public class Etapa
    {
        public Dialogo dialogo;

        [Tooltip("A conversa só fica disponível depois que esta outra conversa já tiver acontecido " +
                 "(ex.: o agradecimento só depois do pedido da janela). Vazio = sem exigência.")]
        public Dialogo exigirConversa;

        [Tooltip("A conversa só fica disponível depois que TODOS estes inimigos morrerem " +
                 "(arraste os inimigos da cena). Lista vazia = disponível já.")]
        public List<Vida> liberarQuandoMorrerem = new List<Vida>();

        [Tooltip("Quando a conversa for liberada, o NPC vai para este ponto (posição e direção). Vazio = fica onde está.")]
        public Transform irParaOPonto;

        [Tooltip("Começa sozinha assim que for liberada, sem precisar apertar E")]
        public bool comecarSozinha;

        [Tooltip("Só para \"Comecar Sozinha\": o jogador precisa estar a esta distância (m) do NPC. " +
                 "0 = em qualquer lugar (ex.: a fala depois do boss morrer).")]
        [Min(0f)] public float distanciaParaComecar;

        [Tooltip("Dica (caixa amarela) que aparece quando o último inimigo da lista morre, chamando o jogador de volta. " +
                 "{nome} vira o nome do NPC. Fica na tela até a próxima conversa. Vazio = sem dica.")]
        [TextArea(2, 4)] public string dicaAoLiberar;
    }

    [Tooltip("Nome do personagem: aparece nas falas dele e no aviso \"[E] Falar com ...\". Mude aqui para renomear.")]
    public string nome = "NPC";

    [Header("Conversas")]
    [Tooltip("Tocadas em ordem: a primeira na primeira vez que o jogador apertar E, a segunda na próxima, e assim por diante")]
    public List<Etapa> conversas = new List<Etapa>();

    [Tooltip("Depois da última conversa, apertar E toca esta (ex.: uma fala curta). Vazio = não conversa mais.")]
    public Dialogo conversaRepetida;

    [Tooltip("Distância (m) para aparecer o \"[E] Falar\"")]
    [Min(0.5f)] public float distanciaParaFalar = 2.5f;

    [Tooltip("Vira para o jogador durante a conversa")]
    public bool virarParaOJogador = true;

    [Header("Chamado de longe")]
    [Tooltip("Fala solta (legenda) quando o jogador chega perto pela primeira vez, sem travar o jogador. Ex.: \"Ei, tu! Chega aqui!\"")]
    public Dialogo chamadoDeLonge;
    [Min(0f)] public float distanciaDoChamado = 10f;

    [Header("Mini mapa")]
    [Tooltip("Só aparece no mini mapa depois que esta conversa tocar (ex.: o alerta do robô laranja, ao passar pelo portão). Vazio = aparece sempre.")]
    public Dialogo aparecerNoMapaDepoisDe;

    private static readonly List<NPC> todos = new List<NPC>();

    public static IReadOnlyList<NPC> Todos => todos;

    public bool TemConversaPendente => etapaAtual < conversas.Count && EstaLiberada(conversas[etapaAtual]);

    public bool AparecerNoMapa => aparecerNoMapaDepoisDe == null || CaixaDeDialogo.JaTocou(aparecerNoMapaDepoisDe);

    private int etapaAtual;
    private bool chamadoFeito;
    private bool jaFoiParaOPonto;
    private bool esperandoALuta; // já conversou e ainda tem inimigo vivo: quando o último cair, mostra a dica

    void OnEnable() => todos.Add(this);
    void OnDisable() => todos.Remove(this);

    void Update()
    {
        CaixaDeDialogo caixa = CaixaDeDialogo.Instancia;
        if (caixa.Jogador == null) return;

        AtualizarEtapaLiberada(caixa);
        TentarChamarDeLonge(caixa);
    }

    // ---------- Conversa ----------

    /// <summary>A conversa que tocaria agora se o jogador apertasse E (nula se não há nenhuma disponível).</summary>
    public Dialogo ProximaConversa()
    {
        if (etapaAtual < conversas.Count)
        {
            Etapa etapa = conversas[etapaAtual];
            return EstaLiberada(etapa) ? etapa.dialogo : null;
        }
        return conversaRepetida;
    }

    public void Conversar()
    {
        Dialogo dialogo = ProximaConversa();
        if (dialogo == null) return;

        chamadoFeito = true; // já está conversando: não precisa mais chamar de longe
        bool ehUmaEtapa = etapaAtual < conversas.Count;

        CaixaDeDialogo.Instancia.Iniciar(dialogo, this, () =>
        {
            if (!ehUmaEtapa) return;
            etapaAtual++;
            jaFoiParaOPonto = false;
            esperandoALuta = false;
        });
    }

    private static bool EstaLiberada(Etapa etapa)
    {
        return ConversaExigidaJaAconteceu(etapa) && !TemInimigoVivo(etapa);
    }

    private static bool ConversaExigidaJaAconteceu(Etapa etapa) =>
        etapa.exigirConversa == null || CaixaDeDialogo.JaTocou(etapa.exigirConversa);

    private static bool TemInimigoVivo(Etapa etapa)
    {
        foreach (Vida inimigo in etapa.liberarQuandoMorrerem)
        {
            if (inimigo != null && inimigo.EstaVivo) return true;
        }
        return false;
    }

    /// <summary>O ponto no meio dos inimigos vivos que este NPC pediu para derrotar (falso se não há nenhum).</summary>
    public bool CentroDosInimigos(out Vector3 centro)
    {
        centro = Vector3.zero;
        int quantos = 0;
        foreach (Etapa etapa in conversas)
        {
            foreach (Vida inimigo in etapa.liberarQuandoMorrerem)
            {
                if (inimigo == null || !inimigo.EstaVivo) continue;
                centro += inimigo.transform.position;
                quantos++;
            }
        }
        if (quantos == 0) return false;
        centro /= quantos;
        return true;
    }

    public bool InimigosPendentes(out Vector3 centro, out int derrotados, out int total)
    {
        centro = Vector3.zero;
        derrotados = 0;
        total = 0;
        if (etapaAtual == 0 || etapaAtual >= conversas.Count) return false;

        Etapa etapa = conversas[etapaAtual];
        if (!ConversaExigidaJaAconteceu(etapa)) return false;

        int quantos = 0;
        total = etapa.liberarQuandoMorrerem.Count;
        foreach (Vida inimigo in etapa.liberarQuandoMorrerem)
        {
            if (inimigo == null || !inimigo.EstaVivo)
            {
                derrotados++;
                continue;
            }
            centro += inimigo.transform.position;
            quantos++;
        }
        if (quantos == 0) return false;
        centro /= quantos;
        return true;
    }

    /// <summary>O NPC da cena que tem esta conversa na lista dele (ou nulo).</summary>
    public static NPC DonoDaConversa(Dialogo dialogo)
    {
        if (dialogo == null) return null;
        foreach (NPC npc in todos)
        {
            foreach (Etapa etapa in npc.conversas)
            {
                if (etapa.dialogo == dialogo) return npc;
            }
        }
        return null;
    }

    // Quando a próxima conversa é liberada: muda de lugar (se tiver ponto) e começa sozinha (se for o caso)
    private void AtualizarEtapaLiberada(CaixaDeDialogo caixa)
    {
        if (etapaAtual >= conversas.Count) return;
        Etapa etapa = conversas[etapaAtual];
        if (!EstaLiberada(etapa))
        {
            // Só vale depois do pedido do NPC: quem mata os robôs antes de conversar não recebe "volte para falar"
            if (etapaAtual > 0 && ConversaExigidaJaAconteceu(etapa)) esperandoALuta = true;
            return;
        }

        if (esperandoALuta && !CaixaDeDialogo.EstaAberta)
        {
            esperandoALuta = false;
            MostrarDicaDeVoltar(caixa, etapa);
        }

        if (etapa.irParaOPonto != null && !jaFoiParaOPonto)
        {
            transform.SetPositionAndRotation(etapa.irParaOPonto.position, etapa.irParaOPonto.rotation);
            jaFoiParaOPonto = true;
        }

        bool pertoOBastante = etapa.distanciaParaComecar <= 0f ||
                              DistanciaAte(caixa.Jogador.position) <= etapa.distanciaParaComecar;
        if (etapa.comecarSozinha && pertoOBastante && caixa.JogadorPodeConversar && !CaixaDeDialogo.EstaAberta)
            Conversar();
    }

    private void MostrarDicaDeVoltar(CaixaDeDialogo caixa, Etapa etapa)
    {
        if (string.IsNullOrWhiteSpace(etapa.dicaAoLiberar)) return;
        caixa.EsconderDica(); // tira as dicas antigas e o tempo delas: esta fica até a próxima conversa
        caixa.AdicionarDica(etapa.dicaAoLiberar.Replace("{nome}", nome));
    }

    private void TentarChamarDeLonge(CaixaDeDialogo caixa)
    {
        if (chamadoFeito || chamadoDeLonge == null || CaixaDeDialogo.EstaAberta) return;
        if (DistanciaAte(caixa.Jogador.position) > distanciaDoChamado) return;

        chamadoFeito = true;
        caixa.MostrarLegenda(chamadoDeLonge, this);
    }

    // ---------- Procura ----------

    /// <summary>O NPC mais próximo da posição que está perto o bastante e tem conversa disponível (ou nulo).</summary>
    public static NPC MaisProximoDisponivel(Vector3 posicao)
    {
        NPC melhor = null;
        float menorDistancia = float.MaxValue;

        foreach (NPC npc in todos)
        {
            float distancia = npc.DistanciaAte(posicao);
            if (distancia > npc.distanciaParaFalar || distancia >= menorDistancia) continue;
            if (npc.ProximaConversa() == null) continue;

            melhor = npc;
            menorDistancia = distancia;
        }
        return melhor;
    }

    private float DistanciaAte(Vector3 posicao)
    {
        Vector3 diferenca = posicao - transform.position;
        diferenca.y = 0f;
        return diferenca.magnitude;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, distanciaParaFalar);
        if (chamadoDeLonge != null)
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f);
            Gizmos.DrawWireSphere(transform.position, distanciaDoChamado);
        }
    }
}
