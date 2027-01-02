using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Lista de teclas da aba Controles (menu principal e pausa): mostra cada ação com a tecla atual e deixa trocar.
/// Clicar na tecla abre "Pressione uma tecla..."; se ela já estiver em uso, oferece trocar as duas entre si.
/// As linhas são montadas ao abrir, copiando a aparência do botão e do texto que já existem na aba.
/// </summary>
public class ListaDeControles : MonoBehaviour
{
    [Tooltip("Botão da aba que serve de modelo para os botões das teclas")]
    public Button modeloDoBotao;
    [Tooltip("Texto da aba que serve de modelo para o nome das ações")]
    public TMP_Text modeloDoTexto;

    [Header("Tamanho da lista (pixels, duas colunas)")]
    public float topo = 36f;
    public float alturaDaLinha = 40f;
    public float larguraDaColuna = 490f;
    public float larguraDoBotao = 190f;

    private readonly Dictionary<Comando, TMP_Text> textosDasTeclas = new Dictionary<Comando, TMP_Text>();
    private GameObject janela;
    private TMP_Text mensagem;
    private Button botaoTrocar;
    private Button botaoCancelar;
    private InputActionRebindingExtensions.RebindingOperation espera;
    private Comando comandoEscolhido;
    private string teclaEscolhida;

    void Awake()
    {
        var comandos = (Comando[])Enum.GetValues(typeof(Comando));
        int porColuna = (comandos.Length + 2 + 1) / 2; // + olhar e pausar, que são fixos
        for (int i = 0; i < comandos.Length; i++)
        {
            Comando comando = comandos[i];
            Button botao = CriarLinha(i, porColuna, Controles.Descricao(comando));
            botao.onClick.AddListener(() => EsperarTecla(comando));
            textosDasTeclas[comando] = botao.GetComponentInChildren<TMP_Text>();
        }
        CriarLinhaFixa(comandos.Length, porColuna, "Olhar em volta", "MOUSE");
        CriarLinhaFixa(comandos.Length + 1, porColuna, "Pausar (fixo)", "ESC");
        MontarJanela();
    }

    void OnEnable()
    {
        Controles.AoMudar += Atualizar;
        Atualizar();
    }

    void OnDisable()
    {
        Controles.AoMudar -= Atualizar;
        LimparEspera();
        if (janela != null) janela.SetActive(false);
        Controles.EsperandoTecla = false;
    }

    /// <summary>Botão "Restaurar teclas padrão".</summary>
    public void RestaurarPadrao() => Controles.RestaurarPadrao();

    private void Atualizar()
    {
        foreach (KeyValuePair<Comando, TMP_Text> linha in textosDasTeclas)
            linha.Value.text = Controles.NomeDaTecla(linha.Key).ToUpperInvariant();
    }

    // ---------- Esperando a tecla ----------

    private void EsperarTecla(Comando comando)
    {
        if (espera != null) return;
        comandoEscolhido = comando;
        teclaEscolhida = null;
        Controles.EsperandoTecla = true;

        // Sem nada selecionado, Enter e Espaço não "clicam" no botão que ficou por baixo
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        AbrirJanela($"{Controles.Descricao(comando).ToUpperInvariant()}\n\n<size=130%><color=#FACC66>Pressione uma tecla...</color></size>\n\n" +
                    "<size=70%>Teclado ou botão do mouse. ESC cancela.</size>", false);

        espera = new InputActionRebindingExtensions.RebindingOperation()
            .WithExpectedControlType("Button")
            .WithControlsHavingToMatchPath("<Keyboard>")
            .WithControlsHavingToMatchPath("<Mouse>")
            .WithControlsExcluding("<Pointer>/press")
            .WithControlsExcluding("<Keyboard>/anyKey")
            .WithControlsExcluding("<Keyboard>/shift").WithControlsExcluding("<Keyboard>/ctrl").WithControlsExcluding("<Keyboard>/alt")
            .WithControlsExcluding("<Keyboard>/leftMeta").WithControlsExcluding("<Keyboard>/rightMeta")
            .WithCancelingThrough("<Keyboard>/escape")
            .OnApplyBinding((operacao, tecla) => teclaEscolhida = tecla)
            .OnComplete(_ => AoEscolher())
            .OnCancel(_ => StartCoroutine(Fechar()))
            .Start();
    }

    private void AoEscolher()
    {
        LimparEspera();
        Comando? dono = Controles.QuemUsa(teclaEscolhida, comandoEscolhido);
        if (dono == null)
        {
            Controles.Trocar(comandoEscolhido, teclaEscolhida);
            StartCoroutine(Fechar());
            return;
        }

        string tecla = Controles.NomeDaTecla(teclaEscolhida).ToUpperInvariant();
        AbrirJanela($"<color=#FACC66>{tecla}</color> já é usado em\n<color=#FACC66>{Controles.Descricao(dono.Value).ToUpperInvariant()}</color>\n\n" +
                    $"<size=75%>Trocar as duas? \"{Controles.Descricao(dono.Value)}\" passa a ser " +
                    $"{Controles.NomeDaTecla(comandoEscolhido).ToUpperInvariant()}.</size>", true);
    }

    private void ConfirmarTroca()
    {
        Controles.Trocar(comandoEscolhido, teclaEscolhida);
        StartCoroutine(Fechar());
    }

    void Update()
    {
        // Na pergunta de tecla repetida, o Esc também cancela
        bool perguntando = janela.activeSelf && espera == null && botaoCancelar.gameObject.activeSelf;
        if (perguntando && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            StartCoroutine(Fechar());
    }

    // Só fecha quando o mouse já foi solto: senão o mesmo clique apertaria o botão que está atrás da janela.
    // O quadro a mais impede que o Esc que cancelou também tire o jogo da pausa.
    private IEnumerator Fechar()
    {
        LimparEspera();
        botaoTrocar.gameObject.SetActive(false);
        botaoCancelar.gameObject.SetActive(false);
        yield return null;
        while (Mouse.current != null && (Mouse.current.leftButton.isPressed || Mouse.current.leftButton.wasReleasedThisFrame)) yield return null;
        janela.SetActive(false);
        Controles.EsperandoTecla = false;
    }

    private void LimparEspera()
    {
        espera?.Dispose();
        espera = null;
    }

    // ---------- Montagem ----------

    private Button CriarLinha(int indice, int porColuna, string descricao)
    {
        float x = indice < porColuna ? -(larguraDaColuna + 20f) * 0.5f : (larguraDaColuna + 20f) * 0.5f;
        float y = topo - (indice % porColuna) * alturaDaLinha;

        TMP_Text rotulo = Instantiate(modeloDoTexto, transform);
        rotulo.name = "Acao " + descricao;
        rotulo.text = descricao;
        rotulo.enableAutoSizing = true;
        rotulo.fontSizeMin = 14f;
        rotulo.fontSizeMax = 24f;
        rotulo.alignment = TextAlignmentOptions.Left;
        rotulo.textWrappingMode = TextWrappingModes.NoWrap;
        Posicionar(rotulo.rectTransform, x - larguraDoBotao * 0.5f - 6f, y, larguraDaColuna - larguraDoBotao - 12f, alturaDaLinha);

        Button botao = CriarBotao("Tecla " + descricao, transform, "");
        Posicionar((RectTransform)botao.transform, x + (larguraDaColuna - larguraDoBotao) * 0.5f, y, larguraDoBotao, alturaDaLinha - 6f);
        return botao;
    }

    private void CriarLinhaFixa(int indice, int porColuna, string descricao, string tecla)
    {
        Button botao = CriarLinha(indice, porColuna, descricao);
        botao.GetComponentInChildren<TMP_Text>().text = tecla;
        botao.interactable = false;
    }

    private Button CriarBotao(string nome, Transform pai, string texto)
    {
        Button botao = Instantiate(modeloDoBotao, pai);
        botao.name = nome;
        botao.onClick = new Button.ButtonClickedEvent(); // a cópia não herda o que o modelo faz
        TMP_Text rotulo = botao.GetComponentInChildren<TMP_Text>();
        rotulo.text = texto;
        rotulo.enableAutoSizing = true;
        rotulo.fontSizeMin = 14f;
        rotulo.fontSizeMax = 22f;
        rotulo.textWrappingMode = TextWrappingModes.NoWrap;
        return botao;
    }

    // Janela por cima do painel inteiro: também segura os cliques enquanto espera a tecla
    private void MontarJanela()
    {
        janela = new GameObject("JanelaDeTecla", typeof(RectTransform), typeof(Image));
        janela.transform.SetParent(transform.parent, false);
        var area = (RectTransform)janela.transform;
        area.anchorMin = Vector2.zero;
        area.anchorMax = Vector2.one;
        area.offsetMin = area.offsetMax = Vector2.zero;
        janela.GetComponent<Image>().color = new Color(0.06f, 0.16f, 0.18f, 1f);

        mensagem = Instantiate(modeloDoTexto, janela.transform);
        mensagem.name = "Mensagem";
        mensagem.fontSize = 38f;
        mensagem.alignment = TextAlignmentOptions.Center;
        Posicionar(mensagem.rectTransform, 0f, 60f, 900f, 340f);

        botaoTrocar = CriarBotao("Trocar", janela.transform, "TROCAR AS DUAS");
        Posicionar((RectTransform)botaoTrocar.transform, -170f, -190f, 300f, 60f);
        botaoTrocar.onClick.AddListener(ConfirmarTroca);

        botaoCancelar = CriarBotao("Cancelar", janela.transform, "CANCELAR");
        Posicionar((RectTransform)botaoCancelar.transform, 170f, -190f, 300f, 60f);
        botaoCancelar.onClick.AddListener(() => StartCoroutine(Fechar()));
        janela.SetActive(false);
    }

    private void AbrirJanela(string texto, bool comBotoes)
    {
        mensagem.text = texto;
        botaoTrocar.gameObject.SetActive(comBotoes);
        botaoCancelar.gameObject.SetActive(comBotoes);
        janela.transform.SetAsLastSibling();
        janela.SetActive(true);
    }

    private static void Posicionar(RectTransform rect, float x, float y, float largura, float altura)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(largura, altura);
    }
}
