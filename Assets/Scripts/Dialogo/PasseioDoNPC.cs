using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;

[RequireComponent(typeof(Animator))]
public class PasseioDoNPC : MonoBehaviour
{
    [Header("Rota")]
    [Tooltip("Pontos do passeio, em metros a partir de onde o NPC começa (x = lado, z = frente do mundo). " +
             "Ele vai de um ponto ao outro e volta ao primeiro. Vazio = uma volta em círculo em torno do começo.")]
    public Vector3[] rota;
    [Tooltip("Tamanho da volta em círculo quando a rota está vazia (m)")]
    [Min(1f)] public float raioDaVolta = 5f;
    [Tooltip("Quantos pontos tem a volta em círculo")]
    [Range(3, 12)] public int pontosDaVolta = 5;

    [Header("Andar")]
    [Min(0.1f)] public float velocidade = 1.1f;
    [Tooltip("Velocidade (m/s) em que a animação de andar foi feita, para os pés não escorregarem")]
    [Min(0.1f)] public float velocidadeDaAnimacao = 1.1f;
    [Min(1f)] public float velocidadeDeGiro = 240f;
    [Tooltip("Tempo (s) parado em cada ponto: sorteado entre x e y")]
    public Vector2 pausaNosPontos = new Vector2(1.5f, 4f);
    [Tooltip("Distância (m) em que ele percebe um obstáculo na frente e desvia")]
    [Min(0.2f)] public float distanciaDeDesvio = 1.2f;
    [Tooltip("Largura do corpo (m), usada no colisor e para desviar")]
    [Min(0.1f)] public float raioDoCorpo = 0.3f;

    [Header("Conversa")]
    [Tooltip("Para de andar quando o jogador chega a esta distância (m), para dar para conversar")]
    [Min(0f)] public float pararPertoDoJogador = 3.5f;

    [Header("Animações")]
    public AnimationClip animacaoParado;
    public AnimationClip animacaoAndando;

    private readonly List<Vector3> pontos = new List<Vector3>();
    private readonly List<Vector3> caminho = new List<Vector3>();
    private NavMeshPath calculo;
    private Animator animator;
    private PlayableGraph grafo;
    private AnimationMixerPlayable mistura;
    private AnimationClipPlayable andando;
    private Transform jogador;
    private int pontoAtual;
    private int cantoAtual;
    private float esperaAte;
    private float pesoDoAndar;
    private float velocidadeAtual;
    private float preso;
    private float alturaDoCorpo = 1.8f;
    private static readonly float[] angulosDeDesvio = { 0f, 35f, -35f, 70f, -70f, 100f, -100f };

    void Start()
    {
        animator = GetComponent<Animator>();
        animator.applyRootMotion = false;
        calculo = new NavMeshPath();
        CriarColisor();
        MontarRota();
        MontarAnimacao();

        GameObject comTag = GameObject.FindGameObjectWithTag("Player");
        if (comTag != null) jogador = comTag.transform;

        pontoAtual = pontos.Count > 1 ? 1 : 0;
        esperaAte = Time.time + Random.Range(0f, pausaNosPontos.y);
    }

    void OnDestroy()
    {
        if (grafo.IsValid()) grafo.Destroy();
    }

    void Update()
    {
        bool andar = pontos.Count > 1 && !DeveParar() && Time.time >= esperaAte;
        velocidadeAtual = Mathf.MoveTowards(velocidadeAtual, andar ? velocidade : 0f, velocidade * 3f * Time.deltaTime);

        if (andar || velocidadeAtual > 0f) Andar();
        AtualizarAnimacao();
    }

    private bool DeveParar()
    {
        if (CaixaDeDialogo.EstaAberta || FluxoDoJogo.JogoParado) return true;
        if (jogador == null) return false;
        Vector3 distancia = jogador.position - transform.position;
        distancia.y = 0f;
        return distancia.magnitude <= pararPertoDoJogador;
    }

    private void Andar()
    {
        if (caminho.Count == 0) CalcularCaminho();
        if (cantoAtual >= caminho.Count) return;

        Vector3 alvo = caminho[cantoAtual];
        Vector3 direcao = alvo - transform.position;
        direcao.y = 0f;

        if (direcao.magnitude < 0.15f)
        {
            cantoAtual++;
            if (cantoAtual >= caminho.Count) ChegouNoPonto();
            return;
        }

        if (!DirecaoLivre(direcao.normalized, out Vector3 livre))
        {
            preso += Time.deltaTime;
            if (preso > 1.5f)
            {
                preso = 0f;
                ChegouNoPonto();
            }
            return;
        }
        preso = 0f;

        Quaternion giro = Quaternion.LookRotation(livre);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, giro, velocidadeDeGiro * Time.deltaTime);

        float passo = Mathf.Min(velocidadeAtual * Time.deltaTime, direcao.magnitude);
        Vector3 novaPosicao = transform.position + livre * passo;
        novaPosicao.y = Mathf.Lerp(transform.position.y, AlturaDoChao(novaPosicao, alvo.y), 10f * Time.deltaTime);
        transform.position = novaPosicao;
    }

    private bool DirecaoLivre(Vector3 direcao, out Vector3 livre)
    {
        foreach (float angulo in angulosDeDesvio)
        {
            livre = Quaternion.Euler(0f, angulo, 0f) * direcao;
            if (!TemObstaculo(livre)) return true;
        }
        livre = Vector3.zero;
        return false;
    }

    private bool TemObstaculo(Vector3 direcao)
    {
        Vector3 origem = transform.position + Vector3.up * (alturaDoCorpo * 0.5f);
        foreach (RaycastHit acerto in Physics.SphereCastAll(origem, raioDoCorpo, direcao, distanciaDeDesvio, ~0, QueryTriggerInteraction.Ignore))
        {
            if (acerto.collider.transform.IsChildOf(transform)) continue;
            if (acerto.normal.y > 0.6f || acerto.distance <= 0f) continue;
            if (jogador != null && acerto.collider.transform.IsChildOf(jogador.root)) continue;
            return true;
        }
        return false;
    }

    private void CriarColisor()
    {
        float maisAlto = 0f;
        foreach (Renderer corpo in GetComponentsInChildren<Renderer>())
            maisAlto = Mathf.Max(maisAlto, corpo.bounds.max.y - transform.position.y);
        if (maisAlto > 0f) alturaDoCorpo = Mathf.Clamp(maisAlto, 1.2f, 2.2f);

        if (GetComponent<Collider>() != null) return;
        var capsula = gameObject.AddComponent<CapsuleCollider>();
        capsula.radius = raioDoCorpo;
        capsula.height = alturaDoCorpo;
        capsula.center = new Vector3(0f, alturaDoCorpo * 0.5f, 0f);

        var corpoRigido = gameObject.AddComponent<Rigidbody>();
        corpoRigido.isKinematic = true;
        corpoRigido.useGravity = false;
    }

    private void ChegouNoPonto()
    {
        pontoAtual = (pontoAtual + 1) % pontos.Count;
        caminho.Clear();
        esperaAte = Time.time + Random.Range(pausaNosPontos.x, pausaNosPontos.y);
    }

    private void CalcularCaminho()
    {
        caminho.Clear();
        cantoAtual = 0;
        Vector3 destino = pontos[pontoAtual];

        if (NavMesh.SamplePosition(transform.position, out NavMeshHit origem, 2f, NavMesh.AllAreas) &&
            NavMesh.CalculatePath(origem.position, destino, NavMesh.AllAreas, calculo) &&
            calculo.status == NavMeshPathStatus.PathComplete)
        {
            caminho.AddRange(calculo.corners);
            return;
        }
        caminho.Add(destino);
    }

    private float AlturaDoChao(Vector3 posicao, float alturaDoCaminho)
    {
        var raio = new Ray(posicao + Vector3.up * 2f, Vector3.down);
        foreach (RaycastHit acerto in Physics.RaycastAll(raio, 5f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (acerto.collider.transform.IsChildOf(transform)) continue;
            if (acerto.collider.attachedRigidbody != null) continue;
            return acerto.point.y;
        }
        return alturaDoCaminho;
    }

    private void MontarRota()
    {
        Vector3 comeco = transform.position;
        pontos.Clear();
        pontos.Add(comeco);

        if (rota != null && rota.Length > 0)
        {
            foreach (Vector3 ponto in rota) AdicionarPonto(comeco + ponto);
            return;
        }

        float fase = Mathf.Repeat(comeco.x * 37f + comeco.z * 91f, 360f);
        for (int i = 1; i < pontosDaVolta; i++)
        {
            float angulo = (fase + i * 360f / pontosDaVolta) * Mathf.Deg2Rad;
            Vector3 centro = comeco - new Vector3(Mathf.Cos(fase * Mathf.Deg2Rad), 0f, Mathf.Sin(fase * Mathf.Deg2Rad)) * raioDaVolta;
            AdicionarPonto(centro + new Vector3(Mathf.Cos(angulo), 0f, Mathf.Sin(angulo)) * raioDaVolta);
        }
    }

    private void AdicionarPonto(Vector3 ponto)
    {
        if (NavMesh.SamplePosition(ponto, out NavMeshHit perto, 3f, NavMesh.AllAreas)) ponto = perto.position;
        pontos.Add(ponto);
    }

    private void MontarAnimacao()
    {
        if (animacaoParado == null || animacaoAndando == null) return;

        grafo = PlayableGraph.Create($"Passeio {name}");
        grafo.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        mistura = AnimationMixerPlayable.Create(grafo, 2);

        var parado = AnimationClipPlayable.Create(grafo, animacaoParado);
        andando = AnimationClipPlayable.Create(grafo, animacaoAndando);
        parado.SetTime(Random.Range(0f, animacaoParado.length));
        andando.SetTime(Random.Range(0f, animacaoAndando.length));
        grafo.Connect(parado, 0, mistura, 0);
        grafo.Connect(andando, 0, mistura, 1);
        mistura.SetInputWeight(0, 1f);

        AnimationPlayableOutput.Create(grafo, "Animacao", animator).SetSourcePlayable(mistura);
        grafo.Play();
    }

    private void AtualizarAnimacao()
    {
        if (!grafo.IsValid()) return;
        pesoDoAndar = Mathf.MoveTowards(pesoDoAndar, velocidadeAtual > 0.05f ? 1f : 0f, 4f * Time.deltaTime);
        mistura.SetInputWeight(0, 1f - pesoDoAndar);
        mistura.SetInputWeight(1, pesoDoAndar);
        andando.SetSpeed(Mathf.Max(0.3f, velocidadeAtual / velocidadeDaAnimacao));
    }

    void OnDrawGizmosSelected()
    {
        if (rota == null || rota.Length == 0) return;
        Vector3 comeco = Application.isPlaying && pontos.Count > 0 ? pontos[0] : transform.position;
        Gizmos.color = new Color(0.4f, 1f, 0.5f);
        Vector3 anterior = comeco;
        foreach (Vector3 ponto in rota)
        {
            Vector3 atual = comeco + ponto;
            Gizmos.DrawLine(anterior + Vector3.up * 0.2f, atual + Vector3.up * 0.2f);
            Gizmos.DrawSphere(atual + Vector3.up * 0.2f, 0.2f);
            anterior = atual;
        }
        Gizmos.DrawLine(anterior + Vector3.up * 0.2f, comeco + Vector3.up * 0.2f);
    }
}
