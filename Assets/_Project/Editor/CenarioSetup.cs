using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BackcountryBullet.EditorTools
{
    /// <summary>
    /// Amarra as cenas 2 e 3 a lugares de verdade (em vez de ficarem soltas no meio da estrada):
    ///  - Cena 2: um PARQUE abandonado na vila, ao lado da estrada (carrossel, balanços, pneus, entulho),
    ///    com o Véio Bento na beira dele e os moradores lá dentro.
    ///  - Cena 3: a Dona Socorro na frente da casa assombrada; BARRICADAS na estrada antes do datacenter;
    ///    o PORTAL da NimbusCorp na entrada do datacenter; o robô laranja LÁ DENTRO, entre o portal e a torre.
    ///  - O DATACENTER deixa de ser vazio: prédio industrial, tanques, entulho, pneus e barreiras em volta,
    ///    com uma faixa livre do portal até a torre (a investida do robô laranja precisa de espaço).
    /// Roda sozinho uma vez com a Caatinga aberta. Para refazer: BackCountry → Parque e Datacenter.
    /// Depois de montar o parque ele gera a vila de novo (as casas desviam do parque).
    /// </summary>
    [InitializeOnLoad]
    public static class CenarioSetup
    {
        const string Pasta = "Assets/_Project/Environment/Cenario";
        const string PastaPrefabs = "Assets/_Project/Environment/Prefabs/Cenario";
        const string CaminhoCena = "Assets/_Project/Scenes/Caatinga.unity";
        const string ChaveAuto = "BackCountry.Cenario.v5";
        const string RaizParque = "Parque_Vila", RaizDatacenter = "Datacenter_Industria", RaizBloqueio = "Bloqueio_NimbusCorp";

        // ---- Bloqueio na frente do datacenter (cena 3): um cerco de sucata atravessando o terreno,
        //      com a estrada (e as barricadas) como única passagem ----
        const float CercoAntesDoFim = 9f;      // a linha do cerco passa pelas barricadas (m antes do fim da estrada)
        const float CercoLargura = 50f;        // até onde o cerco vai para cada lado da estrada (m)
        const float PassagemDaEstrada = 4.8f;  // meia largura da passagem livre na estrada (as barricadas ficam nela)
        const float BloqueioInicio = 26f;      // a área bagunçada começa tantos metros antes do fim da estrada

        static readonly string[] Modelos =
        {
            "Parque_Balanco", "Parque_Carrossel", "Parque_Pneus", "Parque_Entulho",
            "Industria_Barreira", "Industria_Predio", "Industria_Tanque", "Industria_Portal",
        };

        // ---- Parque (cena 2): no lado direito da estrada, perto da praça ----
        const float ParqueS = 105f, ParqueLado = 24f;           // centro do parque (m na estrada, m para o lado)
        static readonly Vector3 MeioParque = new Vector3(14f, 0f, 13f); // meia largura (ao longo da estrada, para o lado)
        const float BentoS = 103f, BentoLado = 9f;              // o Bento fica na beira do parque, de frente para a estrada

        // ---- Datacenter (cena 3) ----
        const float LaranjaDepoisDoPortal = 22f, ZonaDepoisDoPortal = 4f, RetornoAntesDaTorre = 6f;
        const float FaixaLivre = 9f; // meia largura da faixa portal → torre sem nada no caminho

        static CenarioSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return; // nunca mexe na cena durante o Play
                if (!Modelos.All(m => File.Exists($"{Pasta}/{m}/{m}.fbx"))) return;
                if (!Modelos.All(m => File.Exists($"{PastaPrefabs}/Cenario_{m}.prefab"))) CriarPrefabs();
                if (EditorPrefs.GetBool(ChaveAuto, false)) return;
                var cena = SceneManager.GetSceneByPath(CaminhoCena);
                if (!cena.isLoaded) return;
                if (Montar(cena)) EditorPrefs.SetBool(ChaveAuto, true);
            };
        }

        [MenuItem("BackCountry/Parque e Datacenter/Recriar prefabs")]
        static void MenuPrefabs() => CriarPrefabs();

        [MenuItem("BackCountry/Parque e Datacenter/Montar parque, datacenter e cena 3 (apaga e monta de novo)")]
        static void MenuMontar()
        {
            var cena = SceneManager.GetSceneByPath(CaminhoCena);
            if (!cena.isLoaded)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                cena = EditorSceneManager.OpenScene(CaminhoCena, OpenSceneMode.Single);
            }
            Montar(cena);
        }

        static void CriarPrefabs()
        {
            Directory.CreateDirectory(PastaPrefabs);
            foreach (var m in Modelos)
            {
                var fbx = TorreEArenaSetup.ImportarModelo($"{Pasta}/{m}", m);
                if (fbx == null) continue;
                var raiz = new GameObject("Cenario_" + m);
                var modelo = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                modelo.transform.SetParent(raiz.transform, false);
                foreach (var t in modelo.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                if (m == "Industria_Portal")
                {
                    // luz fria saindo do anel: dá para ver de longe que ali é a entrada da NimbusCorp
                    var l = new GameObject("Luz_Portal").AddComponent<Light>();
                    l.transform.SetParent(raiz.transform, false);
                    l.transform.localPosition = new Vector3(0f, 5f, 0f);
                    l.type = LightType.Point; l.color = new Color(0.3f, 0.85f, 1f); l.intensity = 3f; l.range = 16f;
                    l.shadows = LightShadows.None;
                }
                PrefabUtility.SaveAsPrefabAsset(raiz, $"{PastaPrefabs}/Cenario_{m}.prefab");
                Object.DestroyImmediate(raiz);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Parque e Datacenter: {Modelos.Length} prefabs prontos em {PastaPrefabs}.");
        }

        // =====================================================================

        class Ctx
        {
            public Scene cena; public Terrain terreno; public List<Vector3> pontos; public List<float> acum;
            public readonly List<(Vector3 c, Quaternion giro, Vector3 meia, bool aplainar)> limpar = new();
            public readonly List<string> log = new();
        }

        static bool Montar(Scene cena)
        {
            var x = new Ctx { cena = cena };
            var layout = Achar(cena, CaatingaLayoutSettings.LayoutRootName);
            var estrada = layout != null ? layout.transform.Find(CaatingaLayoutSettings.EstradaName) : null;
            x.pontos = RoadPath.Sample(RoadPath.GetControlPoints(estrada), 0.5f);
            x.terreno = Object.FindObjectsByType<Terrain>().FirstOrDefault(t => t.gameObject.scene == cena);
            var entrada = Object.FindObjectsByType<PortaDeEntrada>().FirstOrDefault(p => p.gameObject.scene == cena);
            if (x.pontos.Count < 2 || x.terreno == null || entrada == null)
            {
                Debug.LogWarning("Parque e Datacenter: faltou a Estrada, o Terrain ou a entrada da torre (PortaDeEntrada) na Caatinga.");
                return false;
            }
            if (!Modelos.All(m => File.Exists($"{PastaPrefabs}/Cenario_{m}.prefab"))) CriarPrefabs();
            bool estavaSuja = cena.isDirty;
            x.acum = Acumulado(x.pontos);

            foreach (var n in new[] { RaizParque, RaizDatacenter, RaizBloqueio })
            {
                var velho = Achar(cena, n);
                if (velho != null) Undo.DestroyObjectImmediate(velho);
            }

            MontarParque(x);
            // a vila desvia do parque: gera as casas de novo (é ela que põe a casa assombrada perto do datacenter)
            VilaSetup.GerarDeNovo(cena);
            MontarDatacenter(x, entrada.transform);
            MontarCena3(x);
            MontarBloqueio(x);

            VilaSetup.LimparEAplainar(cena, x.terreno, x.limpar);
            EditorSceneManager.MarkSceneDirty(cena);
            AssetDatabase.SaveAssets();
            if (!estavaSuja) EditorSceneManager.SaveScene(cena);
            Debug.Log("Parque e Datacenter: montado. " + (estavaSuja ? "Salve a cena com Ctrl+S. " : "Cena salva. ") +
                      "Refaça o Bake do NavMesh.\n" + string.Join("\n", x.log));
            return true;
        }

        // ---------- Cena 2: parque ----------

        static void MontarParque(Ctx x)
        {
            var raiz = NovaRaiz(x, RaizParque, "Cena2_Praca");
            Vector3 f = Tangente(x.pontos, x.acum, ParqueS), r = Vector3.Cross(Vector3.up, f).normalized;
            Vector3 o = NaEstrada(x.pontos, x.acum, ParqueS) + r * ParqueLado;
            o.y = Altura(x.terreno, NaEstrada(x.pontos, x.acum, ParqueS)); // o chão do parque na altura da estrada
            Quaternion giroParque = Quaternion.LookRotation(f);
            Vector3 P(float ao, float lado) => o + f * ao + r * lado;
            Quaternion OlhandoEstrada(float extra = 0f) => Quaternion.LookRotation(-r) * Quaternion.Euler(0f, extra, 0f);

            // o chão do parque fica plano e sem mato (o resto em volta continua) — antes de pôr as coisas em cima
            VilaSetup.LimparEAplainar(x.cena, x.terreno, new List<(Vector3, Quaternion, Vector3, bool)> { (o, giroParque, MeioParque, true) });

            Colocar(x, raiz, "Parque_Carrossel", P(0f, 0f), Quaternion.Euler(0f, 23f, 0f), 1f);
            Colocar(x, raiz, "Parque_Balanco", P(-8f, -6f), OlhandoEstrada(), 1f);
            Colocar(x, raiz, "Parque_Balanco", P(-9f, 6f), giroParque * Quaternion.Euler(0f, 82f, 4f), 0.95f); // meio torto
            Colocar(x, raiz, "Parque_Pneus", P(7f, -7f), Quaternion.Euler(0f, 40f, 0f), 1.1f);
            Colocar(x, raiz, "Parque_Pneus", P(9f, 3f), Quaternion.Euler(0f, 160f, 0f), 1f);
            Colocar(x, raiz, "Parque_Pneus", P(4f, 9f), Quaternion.Euler(0f, 275f, 0f), 0.9f);
            Colocar(x, raiz, "Parque_Entulho", P(10f, 9.5f), giroParque * Quaternion.Euler(0f, 18f, 0f), 0.32f);
            Colocar(x, raiz, "Industria_Barreira", P(-12f, 10f), giroParque * Quaternion.Euler(0f, 70f, 0f), 1f);

            // Véio Bento na beira do parque, de frente para a estrada; ele chama de um pouco mais longe
            var bento = Achar(x.cena, "NPCTutorial2");
            if (bento != null)
            {
                Vector3 pb = NaEstrada(x.pontos, x.acum, BentoS) + Vector3.Cross(Vector3.up, Tangente(x.pontos, x.acum, BentoS)).normalized * BentoLado;
                Mover(bento, ComAltura(x, pb), OlhandoEstrada(-25f));
                var npc = bento.GetComponent<NPC>();
                if (npc != null) { Undo.RecordObject(npc, "Parque"); npc.distanciaDoChamado = Mathf.Max(npc.distanciaDoChamado, 15f); }
                x.log.Add($"Véio Bento na beira do parque em {bento.transform.position:F0}");
            }
            // moradores dentro do parque
            var lugares = new[] { (P(-5f, -2f), -40f), (P(5f, -4f), 120f), (P(2f, 8.5f), 200f) };
            for (int i = 0; i < lugares.Length; i++)
            {
                var m = Achar(x.cena, $"NPCMorador_{i + 1}");
                if (m != null) Mover(m, ComAltura(x, lugares[i].Item1), Quaternion.Euler(0f, lugares[i].Item2, 0f));
            }
            x.log.Add($"Parque em {o:F0} (s {ParqueS}, lado {ParqueLado})");
        }

        // ---------- Datacenter ----------

        static Vector3 portal, frente, direita; // referência: o portal e a direção portal → torre

        static void MontarDatacenter(Ctx x, Transform entradaDaTorre)
        {
            var raiz = NovaRaiz(x, RaizDatacenter, "Cena4_Torre");
            Vector3 fim = x.pontos[x.pontos.Count - 1];
            Vector3 tFim = Tangente(x.pontos, x.acum, x.acum[x.acum.Count - 1]);
            portal = fim + tFim * 3f;
            portal.y = Altura(x.terreno, portal);
            frente = Plano(entradaDaTorre.position - portal).normalized;
            direita = Vector3.Cross(Vector3.up, frente).normalized;
            float distTorre = Plano(entradaDaTorre.position - portal).magnitude;
            var torre = Achar(x.cena, "Torre_NimbusCorp");
            Vector3 P(float ao, float lado) => portal + frente * ao + direita * lado;
            Quaternion G(float graus) => Quaternion.LookRotation(frente) * Quaternion.Euler(0f, graus, 0f);

            // o portal da NimbusCorp, atravessando o fim da estrada
            Colocar(x, raiz, "Industria_Portal", portal, Quaternion.LookRotation(tFim), 1f, aplainar: true);

            // barricadas na estrada antes do portal (com uma passagem estreita no meio)
            Vector3 B(float antes, float lado) => fim - tFim * antes + Vector3.Cross(Vector3.up, tFim).normalized * lado;
            Quaternion GB(float graus) => Quaternion.LookRotation(tFim) * Quaternion.Euler(0f, graus, 0f);
            Colocar(x, raiz, "Industria_Barreira", B(9f, -4.3f), GB(4f), 1f);
            Colocar(x, raiz, "Industria_Barreira", B(9.3f, -2.1f), GB(-6f), 1f);
            Colocar(x, raiz, "Industria_Barreira", B(8.8f, 3.1f), GB(10f), 1f);
            Colocar(x, raiz, "Industria_Barreira", B(12f, 4.8f), GB(75f) * Quaternion.Euler(0f, 0f, 88f), 1f, deitado: 0.5f); // caída
            Colocar(x, raiz, "Industria_Barreira", B(5.5f, -5.2f), GB(28f), 1f);

            // ---- o que já ocupa espaço: a torre (caixa girada de verdade) e o portal ----
            var ocupado = new List<(Vector3 c, Quaternion giro, Vector2 meia)>();
            var prefabTorre = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Environment/Prefabs/Torre_NimbusCorp.prefab");
            if (torre != null && prefabTorre != null)
            {
                var bt = VilaSetup.LimitesDoPrefab(prefabTorre);
                ocupado.Add((torre.transform.TransformPoint(new Vector3(bt.center.x, 0f, bt.center.z)), torre.transform.rotation,
                             new Vector2(bt.extents.x + 4f, bt.extents.z + 4f)));
            }
            ocupado.Add((portal, Quaternion.LookRotation(tFim), new Vector2(9.5f, 4f)));
            var dcObj = Achar(x.cena, CaatingaLayoutSettings.DatacenterName);
            Vector3 dcc = dcObj != null ? dcObj.transform.position : new Vector3(600f, 0f, 600f);
            var rng = new System.Random(4242);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            int postos = 0, pulados = 0;

            // tenta pôr um objeto: a caixa dele (girada) não pode cair na faixa livre, na torre, em outro objeto
            // nem fora da área do datacenter
            bool Tentar(string modelo, Vector3 p, Quaternion giro, float escala, bool aplainar, float folga = 1.5f, float deitado = 0f)
            {
                var prefab = Prefab(modelo);
                if (prefab == null) return false;
                var b = VilaSetup.LimitesDoPrefab(prefab);
                Vector3 c = p + giro * new Vector3(b.center.x * escala, 0f, b.center.z * escala);
                Vector2 meia = new Vector2(b.extents.x * escala, b.extents.z * escala);
                for (int i = 0; i <= 4; i++)
                    for (int j = 0; j <= 4; j++)
                    {
                        Vector3 q = c + giro * new Vector3(Mathf.Lerp(-meia.x, meia.x, i / 4f), 0f, Mathf.Lerp(-meia.y, meia.y, j / 4f));
                        Vector3 d = Plano(q - portal);
                        float ao = Vector3.Dot(d, frente), lado = Vector3.Dot(d, direita);
                        if (ao > -3f && ao < distTorre + 6f && Mathf.Abs(lado) < FaixaLivre) return false;          // faixa livre
                        if (Mathf.Abs(q.x - dcc.x) > 64f || Mathf.Abs(q.z - dcc.z) > 64f) return false;              // fora do datacenter
                        foreach (var (oc, og, om) in ocupado)
                        {
                            Vector3 l = Quaternion.Inverse(og) * Plano(q - oc);
                            if (Mathf.Abs(l.x) < om.x + folga && Mathf.Abs(l.z) < om.y + folga) return false;
                        }
                    }
                Colocar(x, raiz, modelo, p, giro, escala, aplainar, deitado);
                ocupado.Add((c, giro, meia));
                postos++;
                return true;
            }
            void Fixo(string modelo, float ao, float lado, float giro, float escala, bool aplainar = true)
            {
                if (!Tentar(modelo, P(ao, lado), G(giro), escala, aplainar)) { pulados++; x.log.Add($"{modelo} em ({ao}, {lado}) não coube: pulei"); }
            }
            // espalha N cópias em volta de um ponto (ou no datacenter todo, se raio = 0)
            void Espalhar(string modelo, int n, float ao, float lado, float raioGrupo, float escMin, float escMax, bool aplainar, float folga = 1.5f, bool podeDeitar = false)
            {
                for (int k = 0; k < n; k++)
                    for (int t = 0; t < 30; t++)
                    {
                        Vector3 p = raioGrupo > 0f
                            ? P(ao + R(-raioGrupo, raioGrupo), lado + R(-raioGrupo, raioGrupo))
                            : new Vector3(dcc.x + R(-58f, 58f), 0f, dcc.z + R(-58f, 58f));
                        bool deita = podeDeitar && rng.NextDouble() < 0.3;
                        var giro = Quaternion.Euler(0f, R(0f, 360f), 0f) * (deita ? Quaternion.Euler(0f, 0f, 88f) : Quaternion.identity);
                        if (Tentar(modelo, p, giro, R(escMin, escMax), aplainar, folga, deita ? 0.5f : 0f)) break;
                    }
            }

            // ---- prédios (os maiores primeiro) ----
            Fixo("Industria_Predio", 50f, 50f, -90f, 1f);    // comprido ao longo da faixa, do lado direito
            Fixo("Industria_Predio", 112f, 24f, 180f, 0.8f); // atravessado, atrás da torre
            // ---- portais de enfeite (máquinas desligadas), fora da faixa ----
            Fixo("Industria_Portal", 28f, 24f, -90f, 0.7f);
            Fixo("Industria_Portal", 106f, -29f, -90f, 0.8f);
            // ---- fazenda de tanques do lado esquerdo e alguns soltos ----
            Espalhar("Industria_Tanque", 4, 16f, -30f, 7f, 0.9f, 1.15f, true);
            Espalhar("Industria_Tanque", 4, 44f, -31f, 7f, 0.9f, 1.2f, true);
            Espalhar("Industria_Tanque", 3, 74f, -33f, 6f, 0.85f, 1.1f, true);
            Espalhar("Industria_Tanque", 3, 92f, 40f, 7f, 0.9f, 1.1f, true);
            Espalhar("Industria_Tanque", 3, 0f, 0f, 0f, 0.8f, 1.1f, true);
            // ---- entulho, carros largados, pneus e barreiras por todo lado ----
            Fixo("Parque_Entulho", 58f, -30f, 35f, 0.7f);
            Fixo("Parque_Entulho", 88f, -36f, 20f, 0.45f);
            Espalhar("Parque_Entulho", 4, 0f, 0f, 0f, 0.3f, 0.5f, true, 1f);
            Espalhar("Vila_Carro_Velho", 5, 0f, 0f, 0f, 0.95f, 1.05f, false, 1f);
            Espalhar("Parque_Pneus", 16, 0f, 0f, 0f, 0.9f, 1.3f, false, 0.6f);
            Espalhar("Industria_Barreira", 14, 0f, 0f, 0f, 1f, 1f, false, 0.4f, podeDeitar: true);
            // barreiras fazendo "paredes" ao lado da faixa (o caminho até a torre fica marcado)
            for (int i = 0; i < 7; i++)
            {
                Tentar("Industria_Barreira", P(8f + i * 6f, FaixaLivre + 1.2f), G(R(-8f, 8f)), 1f, false, 0.2f);
                Tentar("Industria_Barreira", P(10f + i * 6f, -FaixaLivre - 1.2f), G(R(-8f, 8f)), 1f, false, 0.2f);
            }
            x.log.Add($"Datacenter: {postos} objetos postos ({pulados} fixos não couberam)");

            // robô laranja e a zona do aviso logo depois do portal; ponto de retorno da torre na frente da entrada
            var zona = Achar(x.cena, "InimigoTutorial3_ZonaAlerta");
            if (zona != null)
            {
                Mover(zona, ComAltura(x, P(ZonaDepoisDoPortal, 0f)), Quaternion.LookRotation(frente));
                if (zona.TryGetComponent<BoxCollider>(out var cx)) { Undo.RecordObject(cx, "Datacenter"); var s = cx.size; s.x = 18f; cx.size = s; }
            }
            var laranja = Achar(x.cena, "InimigoTutorial3");
            if (laranja != null) Mover(laranja, ComAltura(x, P(LaranjaDepoisDoPortal, 0f)), Quaternion.LookRotation(-frente));
            var retorno = Achar(x.cena, "PontoDeRetorno_Torre");
            if (retorno != null)
            {
                Mover(retorno, ComAltura(x, P(distTorre - RetornoAntesDaTorre, 0f)), Quaternion.LookRotation(frente));
                if (retorno.TryGetComponent<BoxCollider>(out var cx)) { Undo.RecordObject(cx, "Datacenter"); var s = cx.size; s.x = 12f; cx.size = s; }
            }
            x.log.Add($"Portal em {portal:F0}; robô laranja {LaranjaDepoisDoPortal} m depois dele; torre a {distTorre:F0} m do portal");
        }

        // ---------- Bloqueio da NimbusCorp ----------

        static void MontarBloqueio(Ctx x)
        {
            var raiz = NovaRaiz(x, RaizBloqueio, "Cena3_Portao");
            float sFim = x.acum[x.acum.Count - 1], sCerco = sFim - CercoAntesDoFim;
            var rng = new System.Random(777);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            // o que não pode ser coberto: casa assombrada, Dona Socorro, portal, objetos do datacenter e casas da vila
            var ocupado = new List<Bounds>();
            void Ocupa(GameObject g, float folga)
            {
                if (g == null) return;
                var b = Limites(g); b.Expand(new Vector3(folga * 2f, 0f, folga * 2f)); ocupado.Add(b);
            }
            Ocupa(Achar(x.cena, "Casa_Assombrada_01"), 3f);
            var socorro = Achar(x.cena, "NPCTutorial3");
            if (socorro != null) ocupado.Add(new Bounds(socorro.transform.position, new Vector3(12f, 10f, 12f)));
            var retorno = Achar(x.cena, "PontoDeRetorno_Portao");
            if (retorno != null) ocupado.Add(new Bounds(retorno.transform.position, new Vector3(10f, 10f, 10f)));
            foreach (var nome in new[] { RaizDatacenter, "Vila_Casas" })
            {
                var g = Achar(x.cena, nome);
                if (g != null) foreach (Transform t in g.transform) Ocupa(t.gameObject, 1f);
            }

            int postos = 0;
            bool Tentar(string modelo, float s, float lado, float giroExtra, float escala, bool deitado = false)
            {
                Vector3 f = Tangente(x.pontos, x.acum, s), r = Vector3.Cross(Vector3.up, f).normalized;
                Vector3 p = NaEstrada(x.pontos, x.acum, s) + r * lado;
                var prefab = Prefab(modelo);
                if (prefab == null) return false;
                var bl = VilaSetup.LimitesDoPrefab(prefab);
                Quaternion giro = Quaternion.LookRotation(f) * Quaternion.Euler(0f, giroExtra, 0f) * (deitado ? Quaternion.Euler(0f, 0f, 88f) : Quaternion.identity);
                // a caixa dele no chão (girada): nada na passagem da estrada nem em cima do que já existe
                Vector3 meia = new Vector3(bl.extents.x * escala, 0f, bl.extents.z * escala);
                Quaternion gy = Quaternion.Euler(0f, giro.eulerAngles.y, 0f);
                for (int i = 0; i <= 3; i++)
                    for (int j = 0; j <= 3; j++)
                    {
                        Vector3 q = p + gy * new Vector3(Mathf.Lerp(-meia.x, meia.x, i / 3f), 0f, Mathf.Lerp(-meia.z, meia.z, j / 3f));
                        if (RoadPath.DistanceXZ(x.pontos, q) < PassagemDaEstrada) return false;
                        foreach (var b in ocupado)
                            if (b.Contains(new Vector3(q.x, b.center.y, q.z))) return false;
                    }
                var go = Colocar(x, raiz, modelo, p, giro, escala, false, deitado ? 0.5f : 0f);
                var nb = Limites(go); nb.Expand(new Vector3(0.6f, 0f, 0.6f)); ocupado.Add(nb);
                postos++;
                return true;
            }

            // 1) o cerco: uma linha de sucata dos dois lados da estrada, na altura das barricadas
            //    (o comprido de cada peça deitado ao longo da linha)
            var pecas = new (string modelo, float comprimento, float giro, float escMin, float escMax)[]
            {
                ("Parque_Entulho", 9f, 0f, 0.32f, 0.42f), ("Vila_Carro_Velho", 5.2f, 90f, 0.95f, 1.05f), ("Parque_Pneus", 2.2f, 0f, 1.1f, 1.4f),
                ("Industria_Barreira", 1.4f, 0f, 1f, 1f), ("Industria_Barreira", 1.4f, 0f, 1f, 1f), ("Parque_Pneus", 2.2f, 90f, 1f, 1.3f),
                ("Parque_Entulho", 8f, 0f, 0.28f, 0.38f), ("Industria_Tanque", 4.2f, 0f, 0.8f, 1f), ("Vila_Carro_Velho", 5.2f, 90f, 0.95f, 1.05f),
                ("Industria_Barreira", 1.4f, 0f, 1f, 1f),
            };
            foreach (float lado in new[] { 1f, -1f })
            {
                float d = PassagemDaEstrada + 1.2f;
                int k = lado > 0 ? 0 : 5;
                while (d < CercoLargura)
                {
                    var (modelo, comp, giro, eMin, eMax) = pecas[k++ % pecas.Length];
                    float esc = R(eMin, eMax), c = comp * (modelo == "Parque_Entulho" ? esc / 0.35f : 1f);
                    bool ok = Tentar(modelo, sCerco + R(-1.5f, 1.5f), lado * (d + c * 0.5f), giro + R(-12f, 12f), esc);
                    d += ok ? c + R(0.2f, 1.2f) : 2f; // se não coube (casa, Socorro...), pula um pouco e segue
                }
            }

            // 2) a área bagunçada antes do cerco: carros largados, pneus, barreiras caídas e entulho
            for (int i = 0; i < 70; i++)
            {
                float s = R(sFim - BloqueioInicio, sFim - 1f), lado = (rng.NextDouble() < 0.5 ? -1f : 1f) * R(PassagemDaEstrada + 1f, CercoLargura);
                double sorteio = rng.NextDouble();
                if (sorteio < 0.35) Tentar("Parque_Pneus", s, lado, R(0f, 360f), R(0.9f, 1.3f));
                else if (sorteio < 0.65) Tentar("Industria_Barreira", s, lado, R(0f, 360f), 1f, deitado: rng.NextDouble() < 0.4);
                else if (sorteio < 0.82) Tentar("Vila_Carro_Velho", s, lado, R(0f, 360f), R(0.95f, 1.05f));
                else if (sorteio < 0.95) Tentar("Parque_Entulho", s, lado, R(0f, 360f), R(0.2f, 0.32f));
                else Tentar("Industria_Tanque", s, lado, R(0f, 360f), R(0.8f, 1f));
            }

            // 3) barreiras de "pista estreitando" dos dois lados da estrada, chegando nas barricadas
            for (int i = 0; i < 5; i++)
            {
                float s = sCerco - 4f - i * 4.5f;
                Tentar("Industria_Barreira", s, PassagemDaEstrada + 0.9f, R(-10f, 10f), 1f);
                Tentar("Industria_Barreira", s - 2f, -(PassagemDaEstrada + 0.9f), R(-10f, 10f), 1f);
            }
            x.log.Add($"Bloqueio da NimbusCorp: {postos} peças (cerco de sucata atravessando o terreno nas barricadas + bagunça em volta)");
        }

        // ---------- Cena 3: Dona Socorro na frente da casa assombrada ----------

        static void MontarCena3(Ctx x)
        {
            var casa = Achar(x.cena, "Casa_Assombrada_01");
            var socorro = Achar(x.cena, "NPCTutorial3");
            if (casa == null || socorro == null) { x.log.Add("Cena 3: não achei a casa assombrada ou a Dona Socorro"); return; }

            Vector3 h = casa.transform.position;
            int iMaisPerto = Enumerable.Range(0, x.pontos.Count).OrderBy(i => Plano(x.pontos[i] - h).sqrMagnitude).First();
            Vector3 paraEstrada = Plano(x.pontos[iMaisPerto] - h).normalized;
            var b = Limites(casa);
            float raioCasa = Mathf.Max(b.extents.x, b.extents.z) * 0.8f;
            Vector3 ps = h + paraEstrada * (raioCasa + 3.5f);
            Mover(socorro, ComAltura(x, ps), Quaternion.LookRotation(paraEstrada) * Quaternion.Euler(0f, -30f, 0f));
            var npcSocorro = socorro.GetComponent<NPC>();
            if (npcSocorro != null) { Undo.RecordObject(npcSocorro, "Cena 3"); npcSocorro.distanciaDoChamado = Mathf.Max(npcSocorro.distanciaDoChamado, 13f); }
            float daEstrada = Plano(x.pontos[Enumerable.Range(0, x.pontos.Count).OrderBy(i => Plano(x.pontos[i] - ps).sqrMagnitude).First()] - ps).magnitude;
            x.log.Add($"Dona Socorro a {daEstrada:F0} m do meio da estrada (chama a até {Mathf.Max(npcSocorro != null ? npcSocorro.distanciaDoChamado : 10f, 13f):F0} m)");
            x.limpar.Add((ps, Quaternion.identity, new Vector3(2.5f, 0f, 2.5f), false));

            // tira carro/bicicleta/casa da vila que tenha caído bem em cima dela (menos a própria casa assombrada)
            var vila = Achar(x.cena, "Vila_Casas");
            if (vila != null)
                foreach (Transform t in vila.transform.Cast<Transform>().ToList())
                    if (t.gameObject != casa && Plano(t.position - ps).magnitude < 7f) { x.log.Add($"tirei {t.name} da frente da Dona Socorro"); Undo.DestroyObjectImmediate(t.gameObject); }

            // ponto de retorno da cena 3: na estrada, um pouco antes dela
            float sSocorro = x.acum[Enumerable.Range(0, x.pontos.Count).OrderBy(i => Plano(x.pontos[i] - ps).sqrMagnitude).First()];
            var retorno = Achar(x.cena, "PontoDeRetorno_Portao");
            if (retorno != null)
            {
                float s = Mathf.Max(0f, sSocorro - 14f);
                Mover(retorno, ComAltura(x, NaEstrada(x.pontos, x.acum, s)), Quaternion.LookRotation(Tangente(x.pontos, x.acum, s)));
            }
            x.log.Add($"Dona Socorro na frente da casa assombrada em {ps:F0} (s {sSocorro:F0})");

            // Depois que o robô laranja cai (lá dentro do pátio), ela aparece no pátio, ao lado do caminho,
            // para a última conversa ("a porta da torre fica bem na frente dela") — o jogador não precisa voltar.
            var npc = socorro.GetComponent<NPC>();
            var raizDc = Achar(x.cena, RaizDatacenter);
            if (npc != null && raizDc != null)
            {
                var ponto = new GameObject("Ponto_SocorroNoPatio").transform;
                ponto.SetParent(raizDc.transform, false);
                Vector3 pp = portal + frente * 10f + direita * (FaixaLivre - 1.5f); // na beira do caminho (dentro da faixa, para dar para falar com ela)
                ponto.SetPositionAndRotation(ComAltura(x, pp), Quaternion.LookRotation(-direita));
                Undo.RegisterCreatedObjectUndo(ponto.gameObject, "Cena 3");
                Undo.RecordObject(npc, "Cena 3");
                foreach (var etapa in npc.conversas)
                    if (etapa.dialogo != null && etapa.dialogo.name.Contains("DepoisDaLuta")) etapa.irParaOPonto = ponto;
                x.log.Add($"Dona Socorro vai para o pátio do datacenter ({ponto.position:F0}) quando o robô laranja cair");
            }
        }

        // =====================================================================
        // Ajudantes
        // =====================================================================

        static GameObject NovaRaiz(Ctx x, string nome, string pai)
        {
            var g = new GameObject(nome);
            SceneManager.MoveGameObjectToScene(g, x.cena);
            var grupo = Achar(x.cena, pai);
            if (grupo != null) g.transform.SetParent(grupo.transform, false);
            Undo.RegisterCreatedObjectUndo(g, "Parque e Datacenter");
            return g;
        }

        static GameObject Prefab(string modelo) => modelo.StartsWith("Vila_")
            ? AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Environment/Prefabs/Vila/{modelo}.prefab") // ex.: o carro velho
            : AssetDatabase.LoadAssetAtPath<GameObject>($"{PastaPrefabs}/Cenario_{modelo}.prefab");

        static float RaioDe(GameObject prefab, float escala, float giro, string modelo)
        {
            var b = VilaSetup.LimitesDoPrefab(prefab);
            return Mathf.Max(b.extents.x, b.extents.z) * escala * (modelo == "Industria_Predio" ? 0.5f : 0.8f);
        }

        static GameObject Colocar(Ctx x, GameObject raiz, string modelo, Vector3 pos, Quaternion giro, float escala, bool aplainar = false, float deitado = 0f)
        {
            var prefab = Prefab(modelo);
            var b = VilaSetup.LimitesDoPrefab(prefab);
            Vector3 meia = new Vector3(b.extents.x * escala, 0f, b.extents.z * escala);
            // apoia no ponto mais baixo do chão embaixo dele (não fica flutuando em terreno inclinado)
            float min = float.MaxValue;
            foreach (var d in new[] { Vector3.zero, new Vector3(1, 0, 1), new Vector3(-1, 0, 1), new Vector3(1, 0, -1), new Vector3(-1, 0, -1) })
                min = Mathf.Min(min, Altura(x.terreno, pos + giro * Vector3.Scale(d, meia * 0.6f)));
            if (aplainar) min = Altura(x.terreno, pos);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, x.cena);
            go.transform.SetParent(raiz.transform, true);
            go.name = $"{modelo}_{raiz.transform.childCount:00}";
            go.transform.SetPositionAndRotation(new Vector3(pos.x, min + deitado, pos.z), giro);
            go.transform.localScale = Vector3.one * escala;
            x.limpar.Add((new Vector3(pos.x, min, pos.z), Quaternion.Euler(0f, giro.eulerAngles.y, 0f), meia, aplainar));
            return go;
        }

        static Vector3 ComAltura(Ctx x, Vector3 p) { p.y = Altura(x.terreno, p); return p; }
        static float Altura(Terrain t, Vector3 p) => t.SampleHeight(p) + t.transform.position.y;

        static void Mover(GameObject go, Vector3 pos, Quaternion rot)
        {
            if (go == null) return;
            Undo.RecordObject(go.transform, "Parque e Datacenter");
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, rot.eulerAngles.y, 0f));
        }

        static Bounds Limites(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static List<float> Acumulado(List<Vector3> p)
        {
            var a = new List<float> { 0f };
            for (int i = 1; i < p.Count; i++) a.Add(a[i - 1] + Plano(p[i] - p[i - 1]).magnitude);
            return a;
        }

        static Vector3 NaEstrada(List<Vector3> p, List<float> a, float s)
        {
            s = Mathf.Clamp(s, 0f, a[a.Count - 1]);
            for (int i = 1; i < p.Count; i++)
                if (a[i] >= s) return Vector3.Lerp(p[i - 1], p[i], Mathf.InverseLerp(a[i - 1], a[i], s));
            return p[p.Count - 1];
        }

        static Vector3 Tangente(List<Vector3> p, List<float> a, float s)
        {
            float fim = a[a.Count - 1];
            Vector3 d = NaEstrada(p, a, Mathf.Min(s + 2f, fim)) - NaEstrada(p, a, Mathf.Max(s - 2f, 0f));
            d = Plano(d);
            return d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward;
        }

        static Vector3 Plano(Vector3 v) { v.y = 0f; return v; }

        static GameObject Achar(Scene cena, string nome)
        {
            foreach (var raiz in cena.GetRootGameObjects())
            {
                if (raiz.name == nome) return raiz;
                var t = raiz.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == nome);
                if (t != null) return t.gameObject;
            }
            return null;
        }
    }
}
