using UnityEngine;
using StarterAssets;

public class GirarComMouse : MonoBehaviour
{
    [Header("Referências")]
    [Tooltip("Arraste aqui a PlayerAimCamera da Hierarchy")]
    public GameObject cameraCombate;

    [Header("Ajustes")]
    [Tooltip("Velocidade com que o personagem gira para acompanhar o mouse")]
    public float velocidadeGiro = 15f;

    [Tooltip("Graus que o corpo (e a arma) fica virado em relação à câmera enquanto mira, para a arma aparecer melhor. " +
             "Positivo = direita, negativo = esquerda, 0 = reto. Valores altos fazem o cano apontar para fora da mira.")]
    [Range(-45f, 45f)]
    public float giroDoCorpo = 10f;

    private Transform cameraPrincipal;
    private ThirdPersonController controller;
    private EquiparArma scriptEquipar;
    private IEstadoEsquiva estadoEsquiva;
    private bool mirando;

    void Start()
    {
        ConfigurarReferencias();
        AtualizarCameraCombate(false);
    }

    void Update()
    {
        VerificarMira();
    }

    // Morto, o jogador perde este componente: a câmera e o giro do corpo não podem ficar presos na mira
    void OnDisable()
    {
        if (!mirando || !gameObject.scene.isLoaded) return;
        mirando = false;
        AtualizarCameraCombate(false);
        if (controller != null) controller.girarComMovimento = true;
    }

    // Roda após o movimento para alinhar o corpo com a câmera enquanto estiver mirando
    void LateUpdate()
    {
        GirarPersonagemComCamera();
    }

    // 1. Pega a câmera principal, o controlador e o script de equipar arma
    private void ConfigurarReferencias()
    {
        if (Camera.main != null)
        {
            cameraPrincipal = Camera.main.transform;
        }

        controller = GetComponent<ThirdPersonController>();
        scriptEquipar = GetComponent<EquiparArma>();
        estadoEsquiva = GetComponent<IEstadoEsquiva>();
    }

    // 2. Ativa a câmera aproximada e trava o giro automático só enquanto segura a mira.
    //    Com a arma na mão sem mirar, a câmera é livre, igual a desarmado.
    private void VerificarMira()
    {
        if (FluxoDoJogo.JogoParado) return; // na pausa a câmera fica onde está

        bool mirandoAgora = scriptEquipar != null && scriptEquipar.MiraSegurada;

        if (mirandoAgora != mirando)
        {
            mirando = mirandoAgora;
            AtualizarCameraCombate(mirando);
        }

        if (controller != null)
        {
            // Mirando = corpo acompanha o mouse. Sem mirar = corpo anda livre.
            controller.girarComMovimento = !mirando;
        }
    }

    // 3. Liga ou desliga a câmera aproximada sobre o ombro
    private void AtualizarCameraCombate(bool ativar)
    {
        if (cameraCombate != null)
        {
            cameraCombate.SetActive(ativar);
        }
    }

    // 4. Mantém o personagem apontado para a câmera enquanto estiver mirando.
    //    Pausa durante o mergulho, que precisa olhar para a direção do pulo.
    private void GirarPersonagemComCamera()
    {
        if (!mirando || cameraPrincipal == null || EstaMergulhando() || CaixaDeDialogo.EstaAberta) return; // na conversa, quem vira o jogador é o diálogo

        Vector3 frenteCamera = cameraPrincipal.forward;
        frenteCamera.y = 0f;

        if (frenteCamera.sqrMagnitude > 0.001f)
        {
            Quaternion rotacaoAlvo = Quaternion.LookRotation(frenteCamera) * Quaternion.Euler(0f, giroDoCorpo, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, rotacaoAlvo, velocidadeGiro * Time.deltaTime);
        }
    }

    private bool EstaMergulhando()
    {
        bool mergulhando = estadoEsquiva != null && estadoEsquiva.TipoAtual == TipoDeEsquiva.Mergulho;
        bool derrubado = TryGetComponent(out IDerrubavel derrubavel) && derrubavel.EstaDerrubado;
        return mergulhando || derrubado; // caído (derrubada) conta igual ao mergulho
    }
}
