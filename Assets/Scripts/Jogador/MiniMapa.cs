using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public class MiniMapa : MonoBehaviour
{
    [Header("Tela (pixels, numa tela 1920x1080)")]
    [Tooltip("Diâmetro do mapa")]
    [Min(64f)] public float tamanho = 210f;
    [Tooltip("Distância das bordas direita e de cima")]
    public Vector2 margem = new Vector2(34f, 34f);

    [Header("Mapa")]
    [Tooltip("Quantos metros em volta do jogador aparecem (do centro até a borda)")]
    [Min(5f)] public float alcance = 30f;
    [Tooltip("O mapa gira junto com a câmera (para cima = para onde a câmera olha)")]
    public bool girarComACamera = true;
    [Tooltip("Corta o que estiver mais alto que isto acima do jogador (ex.: telhados, para ver dentro do bar)")]
    [Min(0.5f)] public float cortarAcimaDoJogador = 4f;
    [Tooltip("Resolução da imagem do mapa (maior = mais nítido e mais pesado)")]
    [Min(64)] public int resolucao = 256;
    [Tooltip("Tempo (s) entre uma busca e outra pelo objetivo atual")]
    [Min(0.05f)] public float intervaloDoObjetivo = 0.25f;

    [Header("Texto do objetivo")]
    [Tooltip("Mostra embaixo do mapa o que fazer agora (ex.: \"Fale com Seu Zé\", \"Derrote os robôs (1/3)\")")]
    public bool mostrarTextoDoObjetivo = true;
    [Tooltip("Nome usado em \"Derrote o ...\" quando só falta o chefe")]
    public string nomeDoChefe = "Super Mecha";
    [Tooltip("Texto quando o objetivo é um lugar marcado no chão")]
    public string textoDoLugar = "Vá até o lugar marcado";
    [Tooltip("Texto quando o objetivo fica do outro lado de uma porta")]
    public string textoDaPorta = "Entre pela porta";

    [Header("Cores")]
    public Color corDaBorda = new Color(0.98f, 0.8f, 0.4f, 0.9f);
    public Color corDoFundo = new Color(0.06f, 0.04f, 0.08f, 1f);
    public Color corDoJogador = new Color(0.55f, 0.85f, 1f);
    public Color corDoObjetivo = new Color(1f, 0.82f, 0.3f);
    [Tooltip("Balões dos personagens com conversa pendente")]
    public Color corDosPersonagens = new Color(0.98f, 0.93f, 0.84f);
    [Tooltip("Marca do chefe (aparece quando todos os outros robôs caírem)")]
    public Color corDoChefe = new Color(1f, 0.2f, 0.6f);
    [Tooltip("Pontinhos dos robôs vivos que estão dentro do mapa")]
    public Color corDosInimigos = new Color(1f, 0.25f, 0.2f);
    public Color corDoTextoDoObjetivo = new Color(0.98f, 0.93f, 0.84f);

    private const float AlturaDaCamera = 80f;

    private static Sprite spriteDoCirculo;
    private static Sprite spriteDaSeta;
    private static Sprite spriteDoLosango;
    private static Sprite spriteDoBalao;
    private static Sprite spriteDoBalaoFalando;
    private static Sprite spriteDaEstrela;

    private Transform jogador;
    private Transform cameraPrincipal;
    private Camera cameraDoMapa;
    private RenderTexture imagemDoMapa;
    private GameObject canvas;
    private RectTransform raiz;
    private RectTransform iconeDoJogador;
    private RectTransform iconeDoObjetivo;
    private Text textoDaDistancia;
    private Text textoDoObjetivo;
    private string descricaoDoObjetivo;
    private string descricaoDoChefe;
    private RectTransform camadaDosInimigos;
    private RectTransform camadaDosPersonagens;
    private RectTransform iconeDoChefe;
    private readonly List<RectTransform> baloes = new List<RectTransform>();
    private readonly List<RectTransform> pontosDosInimigos = new List<RectTransform>();
    private readonly List<NPC> personagensPendentes = new List<NPC>();
    private readonly List<Vida> inimigosComuns = new List<Vida>();
    private ZonaDeDialogo[] zonas;
    private Vida vidaDoChefe;
    private bool temObjetivo;
    private bool objetivoSaoInimigos;
    private Vector3 objetivo;
    private NPC personagemDoObjetivo;
    private bool mostrarChefe;
    private Vector3 alvoDoChefe;
    private float proximaBusca;
    private bool nevoaAntes;

    void Start()
    {
        EncontrarJogador();
        if (Camera.main != null) cameraPrincipal = Camera.main.transform;
        zonas = Array.FindAll(FindObjectsByType<ZonaDeDialogo>(), zona => zona.TryGetComponent(out MarcacaoDaZona _));
        EncontrarInimigos();

        CriarCamera();
        MontarTela();

        RenderPipelineManager.beginCameraRendering += AntesDeRenderizar;
        RenderPipelineManager.endCameraRendering += DepoisDeRenderizar;
    }

    void OnDestroy()
    {
        RenderPipelineManager.beginCameraRendering -= AntesDeRenderizar;
        RenderPipelineManager.endCameraRendering -= DepoisDeRenderizar;

        if (canvas != null) Destroy(canvas);
        if (cameraDoMapa != null) Destroy(cameraDoMapa.gameObject);
        if (imagemDoMapa != null)
        {
            imagemDoMapa.Release();
            Destroy(imagemDoMapa);
        }
    }

    void LateUpdate()
    {
        if (canvas == null || jogador == null) return;

        bool visivel = !CaixaDeDialogo.EstaAberta;
        raiz.gameObject.SetActive(visivel);
        cameraDoMapa.enabled = visivel;
        if (!visivel) return;

        float giro = girarComACamera && cameraPrincipal != null ? cameraPrincipal.eulerAngles.y : 0f;

        cameraDoMapa.transform.SetPositionAndRotation(
            jogador.position + Vector3.up * AlturaDaCamera,
            Quaternion.Euler(90f, giro, 0f));

        iconeDoJogador.localEulerAngles = new Vector3(0f, 0f, giro - jogador.eulerAngles.y);

        if (Time.time >= proximaBusca)
        {
            temObjetivo = BuscarObjetivo(out objetivo, out personagemDoObjetivo, out objetivoSaoInimigos, out descricaoDoObjetivo);
            if (temObjetivo) objetivo = PeloCaminho(objetivo, ref descricaoDoObjetivo);
            BuscarPersonagensPendentes();
            mostrarChefe = BuscarChefe(out alvoDoChefe);
            descricaoDoChefe = $"Derrote o {nomeDoChefe}";
            if (mostrarChefe) alvoDoChefe = PeloCaminho(alvoDoChefe, ref descricaoDoChefe);
            if (temObjetivo && DistanciaNoChao(objetivo, alvoDoChefe) < 1f) mostrarChefe = false;
            proximaBusca = Time.time + intervaloDoObjetivo;
        }

        bool inimigosNoMapa = AtualizarInimigos(giro);
        bool mostrarObjetivo = temObjetivo && !(objetivoSaoInimigos && inimigosNoMapa);

        float pulso = 1f + 0.15f * Mathf.Sin(Time.time * 5f);
        AtualizarIcone(iconeDoObjetivo, mostrarObjetivo, objetivo, giro, pulso);
        AtualizarIcone(iconeDoChefe, mostrarChefe, alvoDoChefe, giro, temObjetivo ? 1f : pulso);
        AtualizarBaloes(giro);
        AtualizarDistancia(mostrarObjetivo);
        AtualizarTextoDoObjetivo();
    }

    private void AtualizarTextoDoObjetivo()
    {
        string texto = temObjetivo ? descricaoDoObjetivo : mostrarChefe ? descricaoDoChefe : null;
        bool mostrar = mostrarTextoDoObjetivo && !string.IsNullOrEmpty(texto);
        textoDoObjetivo.enabled = mostrar;
        if (mostrar) textoDoObjetivo.text = texto;
    }

    private void AtualizarIcone(RectTransform icone, bool mostrar, Vector3 alvo, float giro, float escala)
    {
        icone.gameObject.SetActive(mostrar);
        if (!mostrar) return;

        bool foraDoMapa = Posicionar(icone, alvo, giro);
        icone.localScale = Vector3.one * (foraDoMapa ? 0.8f : 1f) * escala;
    }

    private bool AtualizarInimigos(float giro)
    {
        int usados = 0;
        for (int i = 0; i <= inimigosComuns.Count; i++)
        {
            Vida inimigo = i < inimigosComuns.Count ? inimigosComuns[i] : vidaDoChefe;
            if (inimigo == null || !inimigo.EstaVivo) continue;

            if (usados == pontosDosInimigos.Count)
                pontosDosInimigos.Add(CriarIconeComSombra($"Inimigo {usados + 1}", camadaDosInimigos, SpriteDoCirculo(), corDosInimigos, 9f));

            RectTransform ponto = pontosDosInimigos[usados];
            bool foraDoMapa = Posicionar(ponto, inimigo.transform.position, giro);
            ponto.gameObject.SetActive(!foraDoMapa);
            if (!foraDoMapa) usados++;
        }

        for (int i = usados; i < pontosDosInimigos.Count; i++)
            pontosDosInimigos[i].gameObject.SetActive(false);
        return usados > 0;
    }

    private void AtualizarBaloes(float giro)
    {
        while (baloes.Count < personagensPendentes.Count)
            baloes.Add(CriarIconeComSombra($"Personagem {baloes.Count + 1}", camadaDosPersonagens, SpriteDoBalao(), corDosPersonagens, 22f, SpriteDoBalaoFalando()));

        for (int i = 0; i < baloes.Count; i++)
        {
            bool usado = i < personagensPendentes.Count && personagensPendentes[i] != null;
            string semUso = null;
            AtualizarIcone(baloes[i], usado, usado ? PeloCaminho(personagensPendentes[i].transform.position, ref semUso) : Vector3.zero, giro, 1f);
        }
    }

    private void AtualizarDistancia(bool mostrarObjetivo)
    {
        bool mostrar = mostrarObjetivo || mostrarChefe;
        textoDaDistancia.enabled = mostrar;
        if (!mostrar) return;

        Vector3 alvo = mostrarObjetivo ? objetivo : alvoDoChefe;
        textoDaDistancia.color = mostrarObjetivo ? corDoObjetivo : corDoChefe;
        textoDaDistancia.text = $"{DistanciaNoChao(jogador.position, alvo):0} m";
    }

    private bool Posicionar(RectTransform icone, Vector3 alvo, float giro)
    {
        Vector3 diferenca = alvo - jogador.position;
        diferenca.y = 0f;
        Vector3 naTela = Quaternion.Euler(0f, -giro, 0f) * diferenca;

        float raio = tamanho * 0.5f;
        Vector2 posicao = new Vector2(naTela.x, naTela.z) / alcance * raio;
        float limite = raio - icone.sizeDelta.x * 0.75f - 2f;
        bool foraDoMapa = posicao.magnitude > limite;
        if (foraDoMapa) posicao = posicao.normalized * limite;

        icone.anchoredPosition = posicao;
        return foraDoMapa;
    }

    private bool BuscarObjetivo(out Vector3 ponto, out NPC personagem, out bool saoInimigos, out string descricao)
    {
        personagem = null;
        saoInimigos = true;
        foreach (NPC npc in NPC.Todos)
        {
            if (!npc.InimigosPendentes(out ponto, out int derrotados, out int total)) continue;
            descricao = total > 1 ? $"Derrote os robôs ({derrotados}/{total})" : "Derrote o robô";
            return true;
        }
        saoInimigos = false;

        foreach (ZonaDeDialogo zona in zonas)
        {
            if (zona == null || !zona.EsperandoOJogador) continue;
            ponto = zona.transform.position;
            descricao = textoDoLugar;
            return true;
        }

        ponto = Vector3.zero;
        float menorDistancia = float.MaxValue;
        foreach (NPC npc in NPC.Todos)
        {
            if (!npc.TemConversaPendente || !npc.AparecerNoMapa) continue;
            float distancia = (npc.transform.position - jogador.position).sqrMagnitude;
            if (distancia >= menorDistancia) continue;
            menorDistancia = distancia;
            ponto = npc.transform.position;
            personagem = npc;
        }
        descricao = personagem != null ? $"Fale com {personagem.nome}" : null;
        return personagem != null;
    }

    private void BuscarPersonagensPendentes()
    {
        personagensPendentes.Clear();
        foreach (NPC npc in NPC.Todos)
        {
            if (npc.TemConversaPendente && npc.AparecerNoMapa && npc != personagemDoObjetivo)
                personagensPendentes.Add(npc);
        }
    }

    private bool BuscarChefe(out Vector3 ponto)
    {
        ponto = Vector3.zero;
        if (vidaDoChefe == null || !vidaDoChefe.EstaVivo) return false;
        foreach (Vida inimigo in inimigosComuns)
        {
            if (inimigo != null && inimigo.EstaVivo) return false;
        }

        ponto = vidaDoChefe.transform.position;
        return true;
    }

    private Vector3 PeloCaminho(Vector3 alvo, ref string descricao)
    {
        PortaDeEntrada porta = PortaMaisPertoDe(alvo);
        if (porta == null) return alvo;

        Vector3 entrada = porta.transform.position;
        Vector3 chegada = porta.destino.position;
        bool alvoLaDentro = DistanciaNoChao(chegada, alvo) < DistanciaNoChao(entrada, alvo);
        bool jogadorLaFora = DistanciaNoChao(jogador.position, entrada) < DistanciaNoChao(jogador.position, chegada);
        if (!alvoLaDentro || !jogadorLaFora) return alvo;
        descricao = textoDaPorta;
        return entrada;
    }

    private static PortaDeEntrada PortaMaisPertoDe(Vector3 ponto)
    {
        PortaDeEntrada melhor = null;
        float menor = float.MaxValue;
        foreach (PortaDeEntrada porta in PortaDeEntrada.Todas)
        {
            if (porta == null || porta.destino == null) continue;
            float distancia = DistanciaNoChao(porta.destino.position, ponto);
            if (distancia >= menor) continue;
            menor = distancia;
            melhor = porta;
        }
        return melhor;
    }

    private static float DistanciaNoChao(Vector3 a, Vector3 b)
    {
        Vector3 diferenca = a - b;
        diferenca.y = 0f;
        return diferenca.magnitude;
    }

    private void EncontrarInimigos()
    {
        foreach (InimigoBase inimigo in FindObjectsByType<InimigoBase>())
        {
            if (!inimigo.TryGetComponent(out Vida vida)) continue;
            if (inimigo is ChefeMecha) vidaDoChefe = vida;
            else inimigosComuns.Add(vida);
        }
    }

    private void EncontrarJogador()
    {
        GameObject comTag = GameObject.FindGameObjectWithTag("Player");
        if (comTag == null)
        {
            Debug.LogWarning("MiniMapa: nenhum objeto com a tag 'Player' na cena.", this);
            return;
        }
        Vida vida = comTag.GetComponentInParent<Vida>();
        jogador = vida != null ? vida.transform : comTag.transform;
    }

    private void AntesDeRenderizar(ScriptableRenderContext contexto, Camera camera)
    {
        if (camera != cameraDoMapa) return;
        nevoaAntes = RenderSettings.fog;
        RenderSettings.fog = false;
    }

    private void DepoisDeRenderizar(ScriptableRenderContext contexto, Camera camera)
    {
        if (camera != cameraDoMapa) return;
        RenderSettings.fog = nevoaAntes;
    }

    private void CriarCamera()
    {
        imagemDoMapa = new RenderTexture(resolucao, resolucao, 16) { name = "MiniMapa" };

        var objeto = new GameObject("Camera do MiniMapa");
        cameraDoMapa = objeto.AddComponent<Camera>();
        cameraDoMapa.orthographic = true;
        cameraDoMapa.orthographicSize = alcance;
        cameraDoMapa.targetTexture = imagemDoMapa;
        cameraDoMapa.clearFlags = CameraClearFlags.SolidColor;
        cameraDoMapa.backgroundColor = corDoFundo;
        cameraDoMapa.nearClipPlane = Mathf.Max(0.3f, AlturaDaCamera - cortarAcimaDoJogador);
        cameraDoMapa.farClipPlane = AlturaDaCamera + 200f;
        cameraDoMapa.allowHDR = false;
        cameraDoMapa.allowMSAA = false;
        cameraDoMapa.depth = -10f;

        int camadaDeUi = LayerMask.NameToLayer("UI");
        if (camadaDeUi >= 0) cameraDoMapa.cullingMask = ~(1 << camadaDeUi);

        UniversalAdditionalCameraData dados = cameraDoMapa.GetUniversalAdditionalCameraData();
        dados.renderShadows = false;
        dados.renderPostProcessing = false;
        dados.antialiasing = AntialiasingMode.None;
    }

    private void MontarTela()
    {
        canvas = new GameObject("HUD MiniMapa", typeof(Canvas), typeof(CanvasScaler));
        Canvas c = canvas.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 10;

        CanvasScaler escalador = canvas.GetComponent<CanvasScaler>();
        escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920f, 1080f);
        escalador.matchWidthOrHeight = 0.5f;

        raiz = new GameObject("MiniMapa", typeof(RectTransform)).GetComponent<RectTransform>();
        raiz.SetParent(canvas.transform, false);
        raiz.anchorMin = raiz.anchorMax = new Vector2(1f, 1f);
        raiz.pivot = new Vector2(0.5f, 0.5f);
        raiz.sizeDelta = Vector2.one * tamanho;
        raiz.anchoredPosition = new Vector2(-margem.x - tamanho * 0.5f, -margem.y - tamanho * 0.5f);

        CriarIcone("Borda", raiz, SpriteDoCirculo(), corDaBorda, tamanho + 8f);

        RectTransform mascara = CriarIcone("Mascara", raiz, SpriteDoCirculo(), Color.white, tamanho);
        mascara.gameObject.AddComponent<Mask>().showMaskGraphic = false;

        var objetoDoMapa = new GameObject("Mapa", typeof(RectTransform), typeof(RawImage));
        objetoDoMapa.transform.SetParent(mascara, false);
        RectTransform rectDoMapa = (RectTransform)objetoDoMapa.transform;
        rectDoMapa.anchorMin = Vector2.zero;
        rectDoMapa.anchorMax = Vector2.one;
        rectDoMapa.offsetMin = rectDoMapa.offsetMax = Vector2.zero;
        RawImage mapa = objetoDoMapa.GetComponent<RawImage>();
        mapa.texture = imagemDoMapa;
        mapa.raycastTarget = false;

        camadaDosInimigos = new GameObject("Inimigos", typeof(RectTransform)).GetComponent<RectTransform>();
        camadaDosInimigos.SetParent(raiz, false);
        camadaDosInimigos.sizeDelta = Vector2.zero;

        camadaDosPersonagens = new GameObject("Personagens", typeof(RectTransform)).GetComponent<RectTransform>();
        camadaDosPersonagens.SetParent(raiz, false);
        camadaDosPersonagens.sizeDelta = Vector2.zero;

        iconeDoChefe = CriarIconeComSombra("Chefe", raiz, SpriteDaEstrela(), corDoChefe, 22f);
        iconeDoObjetivo = CriarIconeComSombra("Objetivo", raiz, SpriteDoLosango(), corDoObjetivo, 20f);
        iconeDoJogador = CriarIconeComSombra("Jogador", raiz, SpriteDaSeta(), corDoJogador, 24f);

        var objetoTexto = new GameObject("Distancia", typeof(RectTransform), typeof(Text));
        objetoTexto.transform.SetParent(raiz, false);
        RectTransform rectTexto = (RectTransform)objetoTexto.transform;
        rectTexto.anchorMin = rectTexto.anchorMax = new Vector2(0.5f, 0f);
        rectTexto.pivot = new Vector2(0.5f, 1f);
        rectTexto.anchoredPosition = new Vector2(0f, -8f);
        rectTexto.sizeDelta = new Vector2(tamanho, 28f);

        textoDaDistancia = objetoTexto.GetComponent<Text>();
        textoDaDistancia.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        textoDaDistancia.fontSize = 20;
        textoDaDistancia.fontStyle = FontStyle.Bold;
        textoDaDistancia.alignment = TextAnchor.UpperCenter;
        textoDaDistancia.color = corDoObjetivo;
        textoDaDistancia.raycastTarget = false;

        Outline contorno = objetoTexto.AddComponent<Outline>();
        contorno.effectColor = new Color(0f, 0f, 0f, 0.8f);
        contorno.effectDistance = new Vector2(2f, -2f);

        var objetoDoObjetivo = new GameObject("Objetivo (texto)", typeof(RectTransform), typeof(Text));
        objetoDoObjetivo.transform.SetParent(raiz, false);
        RectTransform rectDoObjetivo = (RectTransform)objetoDoObjetivo.transform;
        rectDoObjetivo.anchorMin = rectDoObjetivo.anchorMax = new Vector2(0.5f, 0f);
        rectDoObjetivo.pivot = new Vector2(0.5f, 1f);
        rectDoObjetivo.anchoredPosition = new Vector2(0f, -34f);
        rectDoObjetivo.sizeDelta = new Vector2(tamanho + margem.x * 2f - 8f, 50f);

        textoDoObjetivo = objetoDoObjetivo.GetComponent<Text>();
        textoDoObjetivo.font = textoDaDistancia.font;
        textoDoObjetivo.fontSize = 18;
        textoDoObjetivo.fontStyle = FontStyle.Bold;
        textoDoObjetivo.alignment = TextAnchor.UpperCenter;
        textoDoObjetivo.horizontalOverflow = HorizontalWrapMode.Wrap;
        textoDoObjetivo.color = corDoTextoDoObjetivo;
        textoDoObjetivo.raycastTarget = false;
        textoDoObjetivo.enabled = false;

        Outline contornoDoObjetivo = objetoDoObjetivo.AddComponent<Outline>();
        contornoDoObjetivo.effectColor = new Color(0f, 0f, 0f, 0.8f);
        contornoDoObjetivo.effectDistance = new Vector2(2f, -2f);
    }

    private static RectTransform CriarIconeComSombra(string nome, Transform pai, Sprite sprite, Color cor, float lado, Sprite spriteDaFrente = null)
    {
        RectTransform icone = CriarIcone(nome, pai, sprite, cor, lado);
        RectTransform sombra = CriarIcone("Sombra", icone, sprite, new Color(0f, 0f, 0f, 0.85f), lado * 1.4f);
        sombra.SetAsFirstSibling();
        RectTransform frente = CriarIcone("Frente", icone, spriteDaFrente != null ? spriteDaFrente : sprite, cor, lado);
        frente.SetAsLastSibling();
        icone.GetComponent<Image>().enabled = false;
        return icone;
    }

    private static RectTransform CriarIcone(string nome, Transform pai, Sprite sprite, Color cor, float lado)
    {
        var objeto = new GameObject(nome, typeof(RectTransform), typeof(Image));
        objeto.transform.SetParent(pai, false);

        Image imagem = objeto.GetComponent<Image>();
        imagem.sprite = sprite;
        imagem.color = cor;
        imagem.raycastTarget = false;

        RectTransform rect = (RectTransform)objeto.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.one * lado;
        return rect;
    }

    private static Sprite SpriteDoCirculo() =>
        spriteDoCirculo != null ? spriteDoCirculo : spriteDoCirculo = CriarSprite("Circulo", 128, p => p.sqrMagnitude <= 0.97f * 0.97f);

    private static Sprite SpriteDoLosango() =>
        spriteDoLosango != null ? spriteDoLosango : spriteDoLosango = CriarSprite("Losango", 64, p => Mathf.Abs(p.x) + Mathf.Abs(p.y) <= 0.7f);

    private static Sprite SpriteDoBalao() =>
        spriteDoBalao != null ? spriteDoBalao : spriteDoBalao = CriarSprite("Balao", 64, DentroDoBalao);

    private static Sprite SpriteDoBalaoFalando() =>
        spriteDoBalaoFalando != null ? spriteDoBalaoFalando : spriteDoBalaoFalando = CriarSprite("Balao Falando", 64, p =>
            DentroDoBalao(p) &&
            new Vector2(p.x + 0.27f, p.y - 0.15f).sqrMagnitude > 0.1f * 0.1f &&
            new Vector2(p.x, p.y - 0.15f).sqrMagnitude > 0.1f * 0.1f &&
            new Vector2(p.x - 0.27f, p.y - 0.15f).sqrMagnitude > 0.1f * 0.1f);

    private static bool DentroDoBalao(Vector2 p) =>
        new Vector2(p.x, p.y - 0.15f).sqrMagnitude <= 0.6f * 0.6f ||
        DentroDoTriangulo(p, new Vector2(-0.35f, -0.2f), new Vector2(0.05f, -0.35f), new Vector2(-0.5f, -0.8f));

    private static Sprite SpriteDaEstrela() =>
        spriteDaEstrela != null ? spriteDaEstrela : spriteDaEstrela = CriarSprite("Estrela", 64, p =>
            Mathf.Pow(Mathf.Abs(p.x), 0.65f) + Mathf.Pow(Mathf.Abs(p.y), 0.65f) <= 0.9f);

    private static Sprite SpriteDaSeta() =>
        spriteDaSeta != null ? spriteDaSeta : spriteDaSeta = CriarSprite("Seta", 64, p =>
            DentroDoTriangulo(p, new Vector2(0f, 0.7f), new Vector2(0.5f, -0.55f), new Vector2(0f, -0.25f)) ||
            DentroDoTriangulo(p, new Vector2(0f, 0.7f), new Vector2(0f, -0.25f), new Vector2(-0.5f, -0.55f)));

    private static bool DentroDoTriangulo(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float Lado(Vector2 u, Vector2 v, Vector2 w) => (u.x - w.x) * (v.y - w.y) - (v.x - w.x) * (u.y - w.y);
        float d1 = Lado(p, a, b), d2 = Lado(p, b, c), d3 = Lado(p, c, a);
        bool temNegativo = d1 < 0f || d2 < 0f || d3 < 0f;
        bool temPositivo = d1 > 0f || d2 > 0f || d3 > 0f;
        return !(temNegativo && temPositivo);
    }

    private static Sprite CriarSprite(string nome, int lado, Func<Vector2, bool> dentro)
    {
        const int amostras = 4;
        var textura = new Texture2D(lado, lado, TextureFormat.RGBA32, false)
        {
            name = nome,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color[lado * lado];
        for (int y = 0; y < lado; y++)
        {
            for (int x = 0; x < lado; x++)
            {
                int cobertos = 0;
                for (int sy = 0; sy < amostras; sy++)
                {
                    for (int sx = 0; sx < amostras; sx++)
                    {
                        var p = new Vector2(
                            (x + (sx + 0.5f) / amostras) / lado * 2f - 1f,
                            (y + (sy + 0.5f) / amostras) / lado * 2f - 1f);
                        if (dentro(p)) cobertos++;
                    }
                }
                pixels[y * lado + x] = new Color(1f, 1f, 1f, cobertos / (float)(amostras * amostras));
            }
        }
        textura.SetPixels(pixels);
        textura.Apply();

        return Sprite.Create(textura, new Rect(0f, 0f, lado, lado), new Vector2(0.5f, 0.5f));
    }
}
