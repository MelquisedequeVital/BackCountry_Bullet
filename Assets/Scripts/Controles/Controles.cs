using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>Tudo que o jogador faz com uma tecla que pode ser trocada no menu.</summary>
public enum Comando
{
    AndarFrente, AndarTras, AndarEsquerda, AndarDireita,
    Correr, Pular, Esquivar,
    SacarArma, Mirar, Atirar, Recarregar,
    Interagir
}

/// <summary>
/// As teclas do jogo. Os outros scripts perguntam aqui (Apertou / Segurando) em vez de ler o teclado direto,
/// e os textos da tela pedem o nome da tecla atual (NomeDaTecla / Preencher).
/// As teclas padrão ficam no arquivo ControlesDoJogo.inputactions (pasta Resources ao lado deste script);
/// as trocas do jogador ficam salvas em PlayerPrefs. O Esc (pausar) é fixo.
/// </summary>
public static class Controles
{
    private const string Chave = "config_controles";
    private const string Arquivo = "ControlesDoJogo";

    /// <summary>Avisa que alguma tecla mudou (os textos na tela se atualizam).</summary>
    public static event Action AoMudar;

    /// <summary>O menu está esperando uma tecla: nesse meio-tempo o Esc só cancela a espera, não mexe na pausa.</summary>
    public static bool EsperandoTecla { get; set; }

    private struct Ligacao
    {
        public InputAction acao;
        public int indice; // qual "binding" da ação é a tecla trocável
    }

    private static InputActionAsset asset;
    private static readonly Dictionary<Comando, Ligacao> ligacoes = new Dictionary<Comando, Ligacao>();
    private static readonly List<Ligacao> setas = new List<Ligacao>(); // alternativa fixa para andar

    // ---------- Início ----------

    // O projeto entra no Play sem recarregar os scripts: o que é estático precisa ser zerado aqui
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Zerar()
    {
        if (asset != null)
        {
            asset.Disable();
            UnityEngine.Object.Destroy(asset);
        }
        asset = null;
        ligacoes.Clear();
        setas.Clear();
        AoMudar = null;
        EsperandoTecla = false;
        SceneManager.sceneLoaded -= AoCarregarCena;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Iniciar()
    {
        Preparar();
        SceneManager.sceneLoaded -= AoCarregarCena;
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    private static void AoCarregarCena(Scene cena, LoadSceneMode modo) => AplicarNoJogador();

    private static void Preparar()
    {
        if (asset != null) return;

        // Cópia própria: o PlayerInput liga e desliga as ações do arquivo original por conta dele
        asset = UnityEngine.Object.Instantiate(Resources.Load<InputActionAsset>(Arquivo));
        asset.hideFlags = HideFlags.HideAndDontSave;

        InputAction andar = asset.FindAction("Player/Move", true);
        Registrar(Comando.AndarFrente, andar, "<Keyboard>/w");
        Registrar(Comando.AndarTras, andar, "<Keyboard>/s");
        Registrar(Comando.AndarEsquerda, andar, "<Keyboard>/a");
        Registrar(Comando.AndarDireita, andar, "<Keyboard>/d");
        Registrar(Comando.Correr, asset.FindAction("Player/Sprint", true));
        Registrar(Comando.Pular, asset.FindAction("Player/Jump", true));
        Registrar(Comando.Esquivar, asset.FindAction("Jogo/Esquivar", true));
        Registrar(Comando.SacarArma, asset.FindAction("Jogo/SacarArma", true));
        Registrar(Comando.Mirar, asset.FindAction("Jogo/Mirar", true));
        Registrar(Comando.Atirar, asset.FindAction("Jogo/Atirar", true));
        Registrar(Comando.Recarregar, asset.FindAction("Jogo/Recarregar", true));
        Registrar(Comando.Interagir, asset.FindAction("Jogo/Interagir", true));

        for (int i = 0; i < andar.bindings.Count; i++)
            if (andar.bindings[i].path.EndsWith("Arrow")) setas.Add(new Ligacao { acao = andar, indice = i });

        Carregar();
        asset.FindActionMap("Jogo", true).Enable();
    }

    private static void Registrar(Comando comando, InputAction acao, string teclaPadrao = null)
    {
        for (int i = 0; i < acao.bindings.Count; i++)
        {
            InputBinding ligacao = acao.bindings[i];
            bool serve = teclaPadrao != null
                ? ligacao.path == teclaPadrao
                : !ligacao.isComposite && ligacao.groups.Contains("KeyboardMouse");
            if (!serve) continue;
            ligacoes[comando] = new Ligacao { acao = acao, indice = i };
            return;
        }
        Debug.LogError($"Controles: '{comando}' sem tecla padrão em {Arquivo}.inputactions.");
    }

    // ---------- Leitura durante o jogo ----------

    /// <summary>A tecla foi apertada neste quadro (só para os comandos do mapa "Jogo"; andar, correr e pular vêm do PlayerInput).</summary>
    public static bool Apertou(Comando comando) => Acao(comando).WasPressedThisFrame();

    /// <summary>A tecla está sendo segurada.</summary>
    public static bool Segurando(Comando comando) => Acao(comando).IsPressed();

    private static InputAction Acao(Comando comando)
    {
        Preparar();
        return ligacoes[comando].acao;
    }

    // ---------- Troca de teclas (menu) ----------

    /// <summary>Caminho da tecla atual no Input System (ex.: "&lt;Keyboard&gt;/q").</summary>
    public static string Tecla(Comando comando)
    {
        Preparar();
        Ligacao l = ligacoes[comando];
        return l.acao.bindings[l.indice].effectivePath;
    }

    /// <summary>Quem já usa esta tecla, fora o próprio comando (nulo se estiver livre).</summary>
    public static Comando? QuemUsa(string tecla, Comando menosEste)
    {
        foreach (Comando comando in ligacoes.Keys)
            if (comando != menosEste && MesmaTecla(Tecla(comando), tecla)) return comando;
        return null;
    }

    /// <summary>Troca a tecla do comando. Se ela já for de outro comando, os dois trocam entre si (nenhum fica sem tecla).</summary>
    public static void Trocar(Comando comando, string tecla)
    {
        Comando? dono = QuemUsa(tecla, comando);
        string antiga = Tecla(comando);
        Definir(comando, tecla);
        if (dono.HasValue) Definir(dono.Value, antiga);
        Concluir();
    }

    /// <summary>Volta todas as teclas ao padrão.</summary>
    public static void RestaurarPadrao()
    {
        Preparar();
        asset.RemoveAllBindingOverrides();
        Concluir();
    }

    private static void Definir(Comando comando, string tecla)
    {
        Ligacao l = ligacoes[comando];
        if (MesmaTecla(l.acao.bindings[l.indice].path, tecla)) l.acao.RemoveBindingOverride(l.indice);
        else l.acao.ApplyBindingOverride(l.indice, tecla);
    }

    private static void Concluir()
    {
        AjustarSetas();
        PlayerPrefs.SetString(Chave, asset.SaveBindingOverridesAsJson());
        PlayerPrefs.Save();
        AplicarNoJogador();
        AoMudar?.Invoke();
    }

    // As setas também andam; mas, se o jogador usar uma delas em algum comando, ela deixa de andar
    private static void AjustarSetas()
    {
        foreach (Ligacao seta in setas)
        {
            string tecla = seta.acao.bindings[seta.indice].path;
            bool emUso = false;
            foreach (Comando comando in ligacoes.Keys) emUso |= MesmaTecla(Tecla(comando), tecla);
            if (emUso) seta.acao.ApplyBindingOverride(seta.indice, "");
            else seta.acao.RemoveBindingOverride(seta.indice);
        }
    }

    private static void Carregar()
    {
        string salvo = PlayerPrefs.GetString(Chave, "");
        if (string.IsNullOrEmpty(salvo)) return;
        try
        {
            asset.LoadBindingOverridesFromJson(salvo);
            if (TodosTemTeclaPropria()) return;
        }
        catch (Exception erro)
        {
            Debug.LogWarning($"Controles: teclas salvas ilegíveis ({erro.Message}). Voltando ao padrão.");
        }
        asset.RemoveAllBindingOverrides();
    }

    private static bool TodosTemTeclaPropria()
    {
        var usadas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Ligacao l in ligacoes.Values)
        {
            string tecla = l.acao.bindings[l.indice].effectivePath;
            if (string.IsNullOrEmpty(tecla) || !usadas.Add(tecla)) return false;
        }
        return true;
    }

    // Andar, correr e pular são lidos pelo PlayerInput do Starter Assets, que tem a cópia dele das ações
    private static void AplicarNoJogador()
    {
        Preparar();
        string trocas = asset.SaveBindingOverridesAsJson();
        foreach (PlayerInput entrada in PlayerInput.all)
        {
            if (entrada.actions == null) continue;
            entrada.actions.RemoveAllBindingOverrides();
            entrada.actions.LoadBindingOverridesFromJson(trocas);
        }
    }

    private static bool MesmaTecla(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    // ---------- Nomes e textos ----------

    private static readonly Dictionary<string, string> nomes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "<Mouse>/leftButton", "Botão esquerdo" }, { "<Mouse>/rightButton", "Botão direito" },
        { "<Mouse>/middleButton", "Botão do meio" }, { "<Mouse>/backButton", "Botão lateral 1" },
        { "<Mouse>/forwardButton", "Botão lateral 2" },
        { "<Keyboard>/leftShift", "Shift" }, { "<Keyboard>/rightShift", "Shift direito" },
        { "<Keyboard>/leftCtrl", "Ctrl esquerdo" }, { "<Keyboard>/rightCtrl", "Ctrl direito" },
        { "<Keyboard>/leftAlt", "Alt" }, { "<Keyboard>/rightAlt", "Alt Gr" },
        { "<Keyboard>/space", "Espaço" }, { "<Keyboard>/enter", "Enter" }, { "<Keyboard>/tab", "Tab" },
        { "<Keyboard>/backspace", "Backspace" }, { "<Keyboard>/capsLock", "Caps Lock" },
        { "<Keyboard>/upArrow", "Seta para cima" }, { "<Keyboard>/downArrow", "Seta para baixo" },
        { "<Keyboard>/leftArrow", "Seta esquerda" }, { "<Keyboard>/rightArrow", "Seta direita" },
        { "<Keyboard>/insert", "Insert" }, { "<Keyboard>/delete", "Delete" }, { "<Keyboard>/home", "Home" },
        { "<Keyboard>/end", "End" }, { "<Keyboard>/pageUp", "Page Up" }, { "<Keyboard>/pageDown", "Page Down" },
    };

    /// <summary>Nome da tecla atual do comando, para mostrar ao jogador (ex.: "Q", "Ctrl esquerdo").</summary>
    public static string NomeDaTecla(Comando comando) => NomeDaTecla(Tecla(comando));

    public static string NomeDaTecla(string tecla)
    {
        if (nomes.TryGetValue(tecla, out string nome)) return nome;

        // Letras e símbolos: o nome que está no teclado do jogador (muda com o idioma do teclado)
        InputControl controle = InputSystem.FindControl(tecla);
        string local = controle != null ? controle.displayName : null;
        if (string.IsNullOrWhiteSpace(local))
            local = InputControlPath.ToHumanReadableString(tecla, InputControlPath.HumanReadableStringOptions.OmitDevice);
        return local.Length == 1 ? local.ToUpperInvariant() : local.Replace("Numpad", "Num");
    }

    /// <summary>O que o comando faz, como aparece na lista do menu.</summary>
    public static string Descricao(Comando comando)
    {
        switch (comando)
        {
            case Comando.AndarFrente: return "Andar para frente";
            case Comando.AndarTras: return "Andar para trás";
            case Comando.AndarEsquerda: return "Andar para a esquerda";
            case Comando.AndarDireita: return "Andar para a direita";
            case Comando.SacarArma: return "Sacar / guardar a arma";
            case Comando.Mirar: return "Mirar (segurar)";
            case Comando.Interagir: return "Falar / passar as falas";
            default: return comando.ToString();
        }
    }

    private static readonly Regex marcador = new Regex(@"\{(\w+)\}");

    /// <summary>
    /// Troca os marcadores do texto pela tecla atual: {andar}, {correr}, {pular}, {esquivar}, {sacar}, {mirar},
    /// {atirar}, {recarregar} e {interagir}. Em MAIÚSCULAS, o nome sai em maiúsculas. Outros marcadores ficam como estão.
    /// </summary>
    public static string Preencher(string texto)
    {
        if (string.IsNullOrEmpty(texto) || texto.IndexOf('{') < 0) return texto;
        return marcador.Replace(texto, achado =>
        {
            string palavra = achado.Groups[1].Value;
            string nome = NomeDoMarcador(palavra.ToLowerInvariant());
            if (nome == null) return achado.Value;
            if (palavra == palavra.ToUpperInvariant()) return nome.ToUpperInvariant();
            return nome.StartsWith("Botão") ? nome + " do mouse" : nome; // no meio da frase, por extenso
        });
    }

    private static string NomeDoMarcador(string palavra)
    {
        switch (palavra)
        {
            case "andar":
                return $"{NomeDaTecla(Comando.AndarFrente)} {NomeDaTecla(Comando.AndarEsquerda)} " +
                       $"{NomeDaTecla(Comando.AndarTras)} {NomeDaTecla(Comando.AndarDireita)}";
            case "correr": return NomeDaTecla(Comando.Correr);
            case "pular": return NomeDaTecla(Comando.Pular);
            case "esquivar": return NomeDaTecla(Comando.Esquivar);
            case "sacar": return NomeDaTecla(Comando.SacarArma);
            case "mirar": return NomeDaTecla(Comando.Mirar);
            case "atirar": return NomeDaTecla(Comando.Atirar);
            case "recarregar": return NomeDaTecla(Comando.Recarregar);
            case "interagir": return NomeDaTecla(Comando.Interagir);
            default: return null;
        }
    }
}
