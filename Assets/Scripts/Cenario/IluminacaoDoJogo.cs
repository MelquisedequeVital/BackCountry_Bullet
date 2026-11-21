using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Iluminação da Caatinga em três períodos: MANHÃ, TARDE e NOITE. Funciona dentro do jogo:
/// a escolha do jogador (Configurações → Imagem → Iluminação) fica salva e é aplicada quando a cena começa;
/// mudar no menu de pausa aplica na hora.
/// Cada período guarda: sol (ou lua), céu, luz ambiente, névoa, pós-processamento, se as luzes da noite
/// acendem (tudo que tem o componente LuzNoturna: postes, luzes da torre e do datacenter) e o brilho da fachada da torre.
/// Fica no objeto "Iluminacao" da Caatinga. No Editor, os botões do Inspector trocam a cena entre os períodos.
/// </summary>
[ExecuteAlways]
public class IluminacaoDoJogo : MonoBehaviour
{
    public enum Periodo { Manha, Tarde, Noite }

    [Serializable]
    public class Ajuste
    {
        [Header("Sol / lua")]
        public Vector3 rotacaoDoSol = new Vector3(40f, 250f, 0f);
        public Color corDoSol = Color.white;
        public float intensidadeDoSol = 2f;
        [Range(0f, 1f)] public float forcaDaSombra = 0.75f;
        [Header("Céu e ambiente")]
        public Material ceu;
        public Color ambienteCeu = Color.gray, ambienteHorizonte = Color.gray, ambienteChao = Color.gray;
        [Header("Névoa")]
        public Color nevoa = Color.gray;
        public float nevoaInicio = 150f, nevoaFim = 1400f;
        [Header("Pós-processamento")]
        public float exposicao = 0f;
        public float contraste = 0f, saturacao = 0f;
        public Color filtro = Color.white;
        public float temperatura = 0f, tom = 0f;
        public float bloomLimiar = 1f, bloomIntensidade = 0.2f;
        [Range(0f, 1f)] public float vinheta = 0.15f;
        [Header("Luzes")]
        [Tooltip("Acende tudo que tem LuzNoturna (postes, luzes da torre e do datacenter)")]
        public bool luzesNoturnas;
        [Tooltip("Brilho da fachada da torre (multiplica a própria textura)")]
        public Color brilhoDaFachada = new Color(0.36f, 0.36f, 0.36f);
    }

    const string ChavePrefs = "config_iluminacao";

    [Tooltip("Período usado quando o jogador ainda não escolheu nada no menu")]
    public Periodo padrao = Periodo.Noite;
    public Ajuste manha = new Ajuste(), tarde = new Ajuste(), noite = new Ajuste();

    [Header("Referências (preenchidas pelo Editor)")]
    public Light sol;
    public Volume volume;
    [Tooltip("Nome do material da fachada da torre")]
    public string materialDaFachada = "TORRE_Fachada";

    /// <summary>A iluminação da cena aberta (pode ser nula, ex.: no menu principal).</summary>
    public static IluminacaoDoJogo Instancia { get; private set; }

    /// <summary>O período escolhido pelo jogador (salvo). Sem escolha ainda: o padrão da cena (Noite).</summary>
    public static Periodo Escolhido
    {
        get => PlayerPrefs.HasKey(ChavePrefs) ? (Periodo)Mathf.Clamp(PlayerPrefs.GetInt(ChavePrefs), 0, 2)
                                              : (Instancia != null ? Instancia.padrao : Periodo.Noite);
        set
        {
            PlayerPrefs.SetInt(ChavePrefs, (int)value);
            if (Instancia != null && Application.isPlaying) Instancia.Aplicar(value);
        }
    }

    public Periodo Atual { get; private set; }
    private MaterialPropertyBlock bloco; // criado na hora de usar (o Unity não deixa criar na declaração do campo)

    void OnEnable() { Instancia = this; }
    void OnDisable() { if (Instancia == this) Instancia = null; }

    void Start()
    {
        if (Application.isPlaying) Aplicar(Escolhido);
    }

    public Ajuste DoPeriodo(Periodo p) => p == Periodo.Manha ? manha : p == Periodo.Tarde ? tarde : noite;

    /// <summary>Aplica um período: no jogo, só nesta partida (não mexe nos arquivos do projeto).</summary>
    public void Aplicar(Periodo p)
    {
        Atual = p;
        var a = DoPeriodo(p);

        if (sol == null) sol = RenderSettings.sun;
        if (sol != null)
        {
            sol.transform.rotation = Quaternion.Euler(a.rotacaoDoSol);
            sol.color = a.corDoSol;
            sol.intensity = a.intensidadeDoSol;
            sol.shadowStrength = a.forcaDaSombra;
        }

        if (a.ceu != null) RenderSettings.skybox = a.ceu;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = a.ambienteCeu;
        RenderSettings.ambientEquatorColor = a.ambienteHorizonte;
        RenderSettings.ambientGroundColor = a.ambienteChao;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = a.nevoa;
        RenderSettings.fogStartDistance = a.nevoaInicio;
        RenderSettings.fogEndDistance = a.nevoaFim;

        // no jogo usa uma cópia do perfil (volume.profile); no Editor, o próprio arquivo (fica salvo na cena)
        var perfil = volume == null ? null : (Application.isPlaying ? volume.profile : volume.sharedProfile);
        if (perfil != null)
        {
            if (perfil.TryGet(out ColorAdjustments ca))
            {
                ca.postExposure.Override(a.exposicao); ca.contrast.Override(a.contraste);
                ca.saturation.Override(a.saturacao); ca.colorFilter.Override(a.filtro);
            }
            if (perfil.TryGet(out WhiteBalance wb)) { wb.temperature.Override(a.temperatura); wb.tint.Override(a.tom); }
            if (perfil.TryGet(out Bloom bl)) { bl.threshold.Override(a.bloomLimiar); bl.intensity.Override(a.bloomIntensidade); }
            if (perfil.TryGet(out Vignette vg)) vg.intensity.Override(a.vinheta);
        }

        if (Application.isPlaying) BrilhoNoturnoDoRobo.GarantirEmTodos(); // cada robô ganha a luz dele (acende à noite)
        foreach (var luz in FindObjectsByType<LuzNoturna>(FindObjectsInactive.Include))
            luz.gameObject.SetActive(a.luzesNoturnas);

        AplicarFachada(a.brilhoDaFachada);
        DynamicGI.UpdateEnvironment();
    }

    void AplicarFachada(Color brilho)
    {
        foreach (var r in FindObjectsByType<Renderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || mats[i].name != materialDaFachada) continue;
                if (Application.isPlaying)
                {
                    if (bloco == null) bloco = new MaterialPropertyBlock();
                    r.GetPropertyBlock(bloco, i);
                    bloco.SetColor("_EmissionColor", brilho);
                    r.SetPropertyBlock(bloco, i);
                }
                else mats[i].SetColor("_EmissionColor", brilho); // no Editor muda o material (vira o padrão da build)
            }
        }
    }
}
