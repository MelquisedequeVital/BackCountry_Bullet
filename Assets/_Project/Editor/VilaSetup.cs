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
    /// Vila meio abandonada em volta da estrada, na Caatinga:
    ///  - importa os modelos de Environment/Vila (casas, capela, carro, bicicleta, arco) e cria os prefabs Vila_*;
    ///  - põe o arco atravessando a estrada (entrada da vila) e, só DEPOIS dele, grupinhos de casas espalhados
    ///    pelo mato dos dois lados da estrada (a estrada fica livre), carros e bicicletas largados,
    ///    cada um com giro, tamanho, inclinação e cor um pouco diferentes;
    ///  - põe a única casa assombrada (janelas piscando) perto do datacenter;
    ///  - aplaina o terreno embaixo de cada casa e tira a vegetação de dentro dela.
    /// Os lugares partem da "distância ao longo da estrada" (s, m a partir do P00). Regras: nada no meio da estrada,
    /// longe dos NPCs, inimigos, zonas e pontos de retorno, fora do datacenter e de terreno muito torto.
    /// Para mudar a quantidade de casas, mexa nas constantes "Grupos", "CasasPorGrupo..." e "LadoMin/Max".
    /// Tudo fica dentro do objeto "Vila_Casas" na cena: rodar de novo apaga e gera igual (a semente é fixa).
    /// Menu: BackCountry → Vila.
    /// </summary>
    [InitializeOnLoad]
    public static class VilaSetup
    {
        const string Pasta = "Assets/_Project/Environment/Vila";
        const string PastaPrefabs = "Assets/_Project/Environment/Prefabs/Vila";
        const string PastaVariantes = Pasta + "/Variantes";
        const string CaminhoCena = "Assets/_Project/Scenes/Caatinga.unity";
        const string NomeRaiz = "Vila_Casas";
        const int Semente = 1907;

        static readonly string[] Modelos =
        {
            "Casa_Cabana", "Casa_Musgo", "Casa_TelhadoEnferrujado", "Casa_Assombrada", "Capela_Ruina",
            "Casa_Abandonada", "Carro_Velho", "Bicicleta", "Arco_Entrada",
        };

        enum Tipo { Casa, Carro, Bicicleta, Arco }
        enum Pose { Normal, Encostada, Deitada, Tombado }

        // ---- Como a vila é gerada: só DEPOIS do arco, espalhada pelo mato em grupinhos ----
        // O arco atravessa a estrada na entrada da vila. Se ele já estiver na cena (ex.: movido à mão), fica onde está;
        // senão vai para SDoArco. As casas começam um pouco depois dele.
        const float SDoArco = 2f;
        const float CasasDepoisDoArco = 8f;
        // A ÁREA DA VILA: do arco até VilaFim (m na estrada), com LarguraDaVila para cada lado da estrada
        // (borda irregular). Dentro: chão de terra batida, mato ralo e as casas. Fora: caatinga fechada.
        const float VilaFim = 200f;
        const float LarguraMedia = 60f, LarguraVariacao = 15f, BordaDaVila = 10f;
        const float ChaoBatido = 0.8f;                 // quanto do chão vira terra batida (0 a 1)
        const float MatoQueSai = 0.85f;                // quanto do mato/árvore some dentro da vila (0 a 1)
        const int Grupos = 24;                         // grupinhos de casas
        const int CasasPorGrupoMin = 2, CasasPorGrupoMax = 5;
        const float RaioDoGrupo = 28f;                 // quão espalhadas ficam as casas de um grupo (m)
        const float LadoMin = 15f;                     // distância mínima do meio do grupo até a estrada (m)
        const int CarrosNaEstrada = 4, CarrosNasCasas = 6, Bicicletas = 14;
        const int MaxCapelas = 2;
        // A casa assombrada (só uma) fica perto do datacenter, à esquerda do fim da estrada
        const float SAssombrada = 222f, LadoAssombrada = -17f; // perto da estrada: a Dona Socorro fica na frente e chama quem passa

        static readonly (string modelo, float peso)[] TiposDeCasa =
        {
            ("Casa_Cabana", 3f), ("Casa_TelhadoEnferrujado", 3f), ("Casa_Musgo", 2.2f), ("Casa_Abandonada", 2.6f), ("Capela_Ruina", 0.6f),
        };
        static readonly string[] VariantesDeCasa = { null, "Poeira", "Sol", "Poeira" };
        static readonly string[] VariantesDeCarro = { "Ferrugem", "Azul", "Verde", null };
        static readonly string[] VariantesDeBicicleta = { "Vermelha", "Azul", null };

        static readonly Dictionary<string, Color> Tintas = new()
        {
            { "Poeira", new Color(0.82f, 0.78f, 0.72f) }, { "Sol", new Color(1.08f, 0.98f, 0.84f) },
            { "Ferrugem", new Color(0.9f, 0.62f, 0.45f) }, { "Azul", new Color(0.62f, 0.74f, 0.92f) },
            { "Verde", new Color(0.66f, 0.8f, 0.6f) }, { "Vermelha", new Color(1f, 0.55f, 0.5f) },
        };

        // Personagens e marcadores que precisam de espaço em volta
        static readonly string[] Protegidos =
        {
            // (a Dona Socorro não entra: ela fica de propósito na frente da casa assombrada)
            "Jogador", "NPCTutorial1", "NPCTutorial1_ZonaJanela", "NPCTutorial2",
            "NPCMorador_1", "NPCMorador_2", "NPCMorador_3", "InimigoTutorial1_A", "InimigoTutorial1_B",
            "InimigoTutorial2_A", "InimigoTutorial2_B", "InimigoTutorial2_C", "InimigoTutorial3",
            "InimigoTutorial2_ZonaAlerta", "InimigoTutorial3_ZonaAlerta", "PontoDeRetorno_Praca", "PontoDeRetorno_Portao",
        };

        static VilaSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return; // nunca mexe na cena durante o Play
                // uma vez: repinta o chão da vila e a estrada (a estrada tinha sumido debaixo da terra batida)
                const string chaveChao = "BackCountry.Vila.ChaoComEstrada.v1";
                var cenaAberta = SceneManager.GetSceneByPath(CaminhoCena);
                if (!EditorPrefs.GetBool(chaveChao, false) && cenaAberta.isLoaded && Achar(cenaAberta, NomeRaiz) != null)
                {
                    RepintarChao(cenaAberta);
                    EditorPrefs.SetBool(chaveChao, true);
                }
                if (!Modelos.All(m => File.Exists($"{Pasta}/{m}/{m}.fbx"))) return;
                // Versão do layout: quando muda, refaz os materiais/prefabs e gera a vila de novo (uma vez por máquina)
                const string chave = "BackCountry.Vila.Versao";
                const int versao = 2;
                bool faltaPrefab = !Modelos.All(m => File.Exists($"{PastaPrefabs}/Vila_{m}.prefab"));
                bool versaoVelha = EditorPrefs.GetInt(chave, 0) < versao;
                if (!faltaPrefab && !versaoVelha) return;
                var cena = SceneManager.GetSceneByPath(CaminhoCena);
                if (versaoVelha && !cena.isLoaded) { if (faltaPrefab) CriarPrefabs(); return; } // espera a Caatinga estar aberta
                CriarPrefabs();
                if (cena.isLoaded) Gerar(cena);
                EditorPrefs.SetInt(chave, versao);
            };
        }

        /// <summary>Gera a vila de novo (chamado depois de reposicionar as cenas, para as casas desviarem dos lugares novos).</summary>
        internal static void GerarDeNovo(Scene cena)
        {
            if (!Modelos.All(m => File.Exists($"{PastaPrefabs}/Vila_{m}.prefab"))) return;
            Gerar(cena);
        }

        [MenuItem("BackCountry/Vila/Recriar prefabs das casas")]
        static void MenuPrefabs() => CriarPrefabs();

        [MenuItem("BackCountry/Vila/Gerar a vila na Caatinga (apaga e gera de novo)")]
        static void MenuGerar()
        {
            var cena = SceneManager.GetSceneByPath(CaminhoCena);
            if (!cena.isLoaded)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                cena = EditorSceneManager.OpenScene(CaminhoCena, OpenSceneMode.Single);
            }
            Gerar(cena);
        }

        // =====================================================================
        // Prefabs
        // =====================================================================

        static void CriarPrefabs()
        {
            Directory.CreateDirectory(PastaPrefabs);
            foreach (var m in Modelos)
            {
                var fbx = TorreEArenaSetup.ImportarModelo($"{Pasta}/{m}", m);
                if (fbx == null) continue;
                var raiz = new GameObject("Vila_" + m);
                var modelo = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                modelo.transform.SetParent(raiz.transform, false);
                foreach (var t in modelo.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);

                if (m == "Casa_Assombrada")
                {
                    // janelas piscando: a emissão do material das janelas + duas luzes quentes que acompanham
                    raiz.AddComponent<LuzQuePisca>();
                    var b = Limites(modelo);
                    foreach (var (n, alt) in new[] { ("Luz_Janela_Baixo", 0.45f), ("Luz_Janela_Torre", 0.75f) })
                    {
                        var l = new GameObject(n).AddComponent<Light>();
                        l.transform.SetParent(raiz.transform, false);
                        l.transform.localPosition = new Vector3(b.center.x, b.min.y + b.size.y * alt, b.center.z);
                        l.type = LightType.Point; l.color = new Color(1f, 0.7f, 0.35f); l.intensity = 2.5f; l.range = 12f;
                        l.shadows = LightShadows.None;
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(raiz, $"{PastaPrefabs}/Vila_{m}.prefab");
                Object.DestroyImmediate(raiz);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Vila: {Modelos.Length} prefabs prontos em {PastaPrefabs}.");
        }

        /// <summary>Cópia do material com a cor multiplicada (casas mais velhas/empoeiradas, carros e bicicletas de outra cor).</summary>
        static Material Variante(Material original, string nome)
        {
            if (original == null || nome == null || !Tintas.TryGetValue(nome, out var tinta)) return original;
            if (original.renderQueue >= 3000 || original.IsKeywordEnabled("_EMISSION")) return original; // vidro e luz ficam iguais
            if (!AssetDatabase.IsValidFolder(PastaVariantes)) AssetDatabase.CreateFolder(Pasta, "Variantes");
            string caminho = $"{PastaVariantes}/{original.name}_{nome}.mat";
            var v = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (v == null) { v = new Material(original); AssetDatabase.CreateAsset(v, caminho); }
            else v.CopyPropertiesFromMaterial(original);
            var c = original.GetColor("_BaseColor");
            v.SetColor("_BaseColor", new Color(c.r * tinta.r, c.g * tinta.g, c.b * tinta.b, c.a));
            EditorUtility.SetDirty(v);
            return v;
        }

        // =====================================================================
        // Geração na cena
        // =====================================================================

        class Ctx
        {
            public Scene cena; public Terrain terreno; public List<Vector3> pontos; public List<float> acum;
            public System.Random rng; public GameObject raiz;
            public List<Vector3> protegidos; public Bounds? bar; public Rect datacenter;
            public (Vector3 a, Vector3 b)? corredor;
            public readonly List<Bounds> reservas = new(); // ex.: o parque
            public (float ini, float fim) limite;          // começo e fim da vila na estrada (m)
            public List<(Vector3 p, float s)> grossa;      // a estrada amostrada a cada ~2 m (para as contas da área)
            public readonly List<(Vector3 c, float r)> ocupados = new();
            public readonly List<(Vector3 c, Quaternion giro, Vector3 meia, bool aplainar)> limpar = new();
            public readonly List<(GameObject go, float raio)> casas = new();
            public readonly Dictionary<string, int> contagem = new();
            public float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            public T Um<T>(IList<T> l) => l[rng.Next(l.Count)];
        }

        static void Gerar(Scene cena)
        {
            var layout = Achar(cena, CaatingaLayoutSettings.LayoutRootName);
            var estrada = layout != null ? layout.transform.Find(CaatingaLayoutSettings.EstradaName) : null;
            var x = new Ctx { cena = cena, rng = new System.Random(Semente) };
            x.pontos = RoadPath.Sample(RoadPath.GetControlPoints(estrada), 0.5f);
            x.terreno = Object.FindObjectsByType<Terrain>().FirstOrDefault(t => t.gameObject.scene == cena);
            if (x.pontos.Count < 2 || x.terreno == null) { Debug.LogWarning("Vila: faltou a Estrada ou o Terrain na Caatinga."); return; }
            bool estavaSuja = cena.isDirty;
            x.acum = Acumulado(x.pontos);

            // o arco que já está na cena (talvez ajustado à mão) continua exatamente onde está
            var arcoVelho = Achar(cena, "Arco_Entrada_01");
            (Vector3 pos, Quaternion rot, float esc)? poseDoArco = arcoVelho != null
                ? (arcoVelho.transform.position, arcoVelho.transform.rotation, arcoVelho.transform.lossyScale.x) : null;

            var velha = Achar(cena, NomeRaiz);
            if (velha != null) Undo.DestroyObjectImmediate(velha);
            x.raiz = new GameObject(NomeRaiz);
            SceneManager.MoveGameObjectToScene(x.raiz, cena);
            Undo.RegisterCreatedObjectUndo(x.raiz, "Gerar vila");

            x.protegidos = Protegidos.Select(n => Achar(cena, n)).Where(g => g != null).Select(g => g.transform.position).ToList();
            var bar = Achar(cena, "Bar_ZeFerrugem");
            x.bar = bar != null ? Limites(bar) : (Bounds?)null;
            var dc = Achar(cena, CaatingaLayoutSettings.DatacenterName);
            Vector3 dcc = dc != null ? dc.transform.position : new Vector3(600f, 0f, 600f);
            x.datacenter = new Rect(dcc.x - 60f, dcc.z - 60f, 120f, 120f);

            // 1) o arco, atravessando a estrada na entrada da vila
            float sArco = SDoArco;
            if (poseDoArco.HasValue)
            {
                var (p, r, e) = poseDoArco.Value;
                var arco = Colocar(x, Tipo.Arco, "Arco_Entrada", p, r, e, null, Pose.Normal);
                arco.transform.SetPositionAndRotation(p, r); // sem reencaixar no chão: fica como estava
                int i = Enumerable.Range(0, x.pontos.Count).OrderBy(k => Plano(x.pontos[k] - p).sqrMagnitude).First();
                sArco = x.acum[i];
            }
            else
            {
                Vector3 frente = Tangente(x.pontos, x.acum, SDoArco);
                Colocar(x, Tipo.Arco, "Arco_Entrada", NaEstrada(x.pontos, x.acum, SDoArco), Quaternion.LookRotation(frente), 1f, null, Pose.Normal);
            }
            float SInicio = sArco + CasasDepoisDoArco;

            // corredor entre a janela do bar e os robôs azuis: nada de casa no meio (o jogador vê os robôs pela janela)
            // áreas reservadas por outras ferramentas (o parque da praça): casa nenhuma em cima
            foreach (var nome in new[] { "Parque_Vila" })
            {
                var area = Achar(cena, nome);
                if (area == null || area.GetComponentsInChildren<Renderer>().Length == 0) continue;
                var b = Limites(area); b.Expand(new Vector3(8f, 0f, 8f));
                x.reservas.Add(b);
            }

            var roboAzul = Achar(cena, "InimigoTutorial1_A");
            if (x.bar.HasValue && roboAzul != null) x.corredor = (x.bar.Value.center, roboAzul.transform.position);

            // 2) a casa assombrada, sozinha, perto do datacenter
            {
                Vector3 frente = Tangente(x.pontos, x.acum, SAssombrada), dir = Vector3.Cross(Vector3.up, frente).normalized;
                bool ok = false;
                float raio = Raio("Casa_Assombrada", 1f);
                for (int t = 0; t < 12 && !ok; t++)
                {
                    Vector3 p = NaEstrada(x.pontos, x.acum, SAssombrada - t * 3f) + dir * (LadoAssombrada - t * 1.5f);
                    if (!Valido(x, p, raio, 8f)) continue;
                    Colocar(x, Tipo.Casa, "Casa_Assombrada", p, GiroParaEstrada(x, p, 20f), 1f, null, Pose.Normal);
                    ok = true;
                }
                if (!ok) Debug.LogWarning("Vila: não achei lugar para a casa assombrada perto do datacenter.");
            }

            // 3) a área da vila: chão de terra batida e mato ralo dentro dela (fora continua a caatinga fechada)
            x.limite = (sArco - 4f, VilaFim);
            DemarcarVila(x);

            // 4) grupinhos de casas espalhados por toda a área da vila, dos dois lados da estrada
            for (int g = 0; g < Grupos; g++)
            {
                float s = Mathf.Lerp(SInicio, VilaFim - 6f, (g + x.R(0.1f, 0.9f)) / Grupos);
                float largura = LarguraDaVila(s);
                float lado = (g % 2 == 0 ? 1f : -1f) * (x.rng.NextDouble() < 0.3 ? -1f : 1f) * x.R(LadoMin, Mathf.Max(LadoMin + 2f, largura - 10f));
                Vector3 frente = Tangente(x.pontos, x.acum, s), dir = Vector3.Cross(Vector3.up, frente).normalized;
                Vector3 centro = NaEstrada(x.pontos, x.acum, s) + dir * lado;
                int n = x.rng.Next(CasasPorGrupoMin, CasasPorGrupoMax + 1);
                for (int k = 0; k < n; k++)
                {
                    string modelo = SortearCasa(x);
                    float escala = x.R(0.85f, 1.15f), raio = Raio(modelo, escala);
                    for (int t = 0; t < 16; t++)
                    {
                        Vector2 d = Random2(x) * RaioDoGrupo;
                        Vector3 p = centro + new Vector3(d.x, 0f, d.y);
                        if (PesoDaVila(x, p) < 0.75f) continue;     // casa só dentro da vila
                        if (!Valido(x, p, raio, 7f)) continue;
                        // a maioria olha mais ou menos para a estrada; umas ficam tortas, de qualquer jeito
                        Quaternion giro = x.rng.NextDouble() < 0.25 ? Quaternion.Euler(0f, x.R(0f, 360f), 0f) : GiroParaEstrada(x, p, 50f);
                        var casa = Colocar(x, Tipo.Casa, modelo, p, giro, escala, x.Um(VariantesDeCasa), Pose.Normal);
                        x.casas.Add((casa, raio));
                        break;
                    }
                }
            }

            // 5) carros: alguns largados na beira da estrada, outros no quintal das casas
            for (int i = 0; i < CarrosNaEstrada; i++)
                for (int t = 0; t < 12; t++)
                {
                    float s = x.R(SInicio, VilaFim), lado = (x.rng.NextDouble() < 0.5 ? -1f : 1f) * x.R(5f, 9f);
                    Vector3 frente = Tangente(x.pontos, x.acum, s);
                    Vector3 p = NaEstrada(x.pontos, x.acum, s) + Vector3.Cross(Vector3.up, frente).normalized * lado;
                    if (!Valido(x, p, Raio("Carro_Velho", 1f), 3.6f)) continue;
                    var giro = Quaternion.LookRotation(frente) * Quaternion.Euler(0f, x.R(-35f, 35f) + (x.rng.NextDouble() < 0.5 ? 180f : 0f), 0f);
                    Colocar(x, Tipo.Carro, "Carro_Velho", p, giro, x.R(0.95f, 1.05f), x.Um(VariantesDeCarro), x.rng.NextDouble() < 0.35 ? Pose.Tombado : Pose.Normal);
                    break;
                }
            for (int i = 0; i < CarrosNasCasas && x.casas.Count > 0; i++)
                PertoDeUmaCasa(x, Tipo.Carro, "Carro_Velho", 2.5f, 5f, () => x.Um(VariantesDeCarro), () => x.rng.NextDouble() < 0.4 ? Pose.Tombado : Pose.Normal);

            // 5) bicicletas encostadas nas casas ou caídas no quintal
            for (int i = 0; i < Bicicletas && x.casas.Count > 0; i++)
                PertoDeUmaCasa(x, Tipo.Bicicleta, "Bicicleta", 0.6f, 3f, () => x.Um(VariantesDeBicicleta), () => x.rng.NextDouble() < 0.5 ? Pose.Encostada : Pose.Deitada);

            int removidos = LimparEAplainar(cena, x.terreno, x.limpar);

            EditorSceneManager.MarkSceneDirty(cena);
            AssetDatabase.SaveAssets();
            if (!estavaSuja) EditorSceneManager.SaveScene(cena);
            Debug.Log($"Vila: {x.ocupados.Count} objetos colocados depois do arco ({removidos} plantas/objetos tirados de baixo deles): " +
                      string.Join(", ", x.contagem.Select(kv => $"{kv.Value}x {kv.Key}")) + ". " +
                      (estavaSuja ? "Salve a cena com Ctrl+S. " : "Cena salva. ") + "Refaça o Bake do NavMesh.");
        }

        // =====================================================================
        // Área da vila
        // =====================================================================

        static float LarguraDaVila(float s) =>
            LarguraMedia + (Mathf.PerlinNoise(s * 0.018f, 3.7f) - 0.5f) * 2f * LarguraVariacao;

        /// <summary>1 dentro da vila, 0 fora, com uma borda suave e irregular de BordaDaVila metros.</summary>
        static float PesoDaVila(Ctx x, Vector3 p)
        {
            if (x.grossa == null)
            {
                x.grossa = new List<(Vector3, float)>();
                for (int i = 0; i < x.pontos.Count; i += 4) x.grossa.Add((x.pontos[i], x.acum[i]));
            }
            float melhor = float.MaxValue, s = 0f;
            foreach (var (q, sq) in x.grossa)
            {
                float d2 = (q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z);
                if (d2 < melhor) { melhor = d2; s = sq; }
            }
            float d = Mathf.Sqrt(melhor);
            float foraDoLado = d - LarguraDaVila(s);
            float foraDaPonta = Mathf.Max(x.limite.ini - s, s - x.limite.fim) * 2.5f; // nas pontas a vila acaba mais rápido
            float fora = Mathf.Max(foraDoLado, foraDaPonta) + (Mathf.PerlinNoise(p.x * 0.045f, p.z * 0.045f) - 0.5f) * 14f;
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-BordaDaVila * 0.5f, BordaDaVila * 0.5f, fora));
        }

        /// <summary>Pinta o chão da vila de terra batida e tira a maior parte do mato de dentro dela.</summary>
        const float MeiaEstrada = 3f, Acostamento = 2.5f; // iguais ao CaatingaLayout / CaatingaPaint

        /// <summary>
        /// Chão da vila: terra VERMELHA com manchas de terra batida e cascalho (a mesma terra batida da estrada
        /// em tudo deixava a estrada invisível). Depois repinta a estrada por cima — miolo de terra batida e
        /// acostamento de cascalho, como o TerrainPainter faz — para ela se destacar dentro da vila.
        /// </summary>
        static void PintarChaoDaVila(Ctx x, float minX, float maxX, float minZ, float maxZ)
        {
            var td = x.terreno.terrainData;
            Vector3 origem = x.terreno.transform.position, tam = td.size;
            var camadas = td.terrainLayers;
            int Indice(string parte) => System.Array.FindIndex(camadas, l => l != null && l.name.Contains(parte));
            int batida = Indice("Batida"), cascalho = Indice("Cascalho"), vermelha = Indice("Vermelha");
            if (batida < 0) return;
            if (vermelha < 0) vermelha = batida;

            int res = td.alphamapResolution, n = camadas.Length;
            int ax0 = Mathf.Clamp(Mathf.FloorToInt((minX - origem.x) / tam.x * res), 0, res - 1);
            int az0 = Mathf.Clamp(Mathf.FloorToInt((minZ - origem.z) / tam.z * res), 0, res - 1);
            int ax1 = Mathf.Clamp(Mathf.CeilToInt((maxX - origem.x) / tam.x * res), 0, res - 1);
            int az1 = Mathf.Clamp(Mathf.CeilToInt((maxZ - origem.z) / tam.z * res), 0, res - 1);
            var mapa = td.GetAlphamaps(ax0, az0, ax1 - ax0 + 1, az1 - az0 + 1);
            var alvo = new float[n];

            void Sobrepor(int z, int xx, int camada, float quanto)
            {
                if (quanto <= 0f || camada < 0) return;
                for (int c = 0; c < n; c++) mapa[z, xx, c] *= 1f - quanto;
                mapa[z, xx, camada] += quanto;
            }

            for (int z = 0; z < mapa.GetLength(0); z++)
                for (int xx = 0; xx < mapa.GetLength(1); xx++)
                {
                    var p = new Vector3(origem.x + (ax0 + xx + 0.5f) / res * tam.x, 0f, origem.z + (az0 + z + 0.5f) / res * tam.z);
                    float w = PesoDaVila(x, p);
                    if (w > 0.001f)
                    {
                        // terra vermelha com manchas de terra batida e de cascalho
                        System.Array.Clear(alvo, 0, n);
                        float mancha = Mathf.PerlinNoise(p.x * 0.07f + 11f, p.z * 0.07f + 7f);
                        float bat = Mathf.Clamp01(0.25f + (mancha - 0.5f) * 0.9f);
                        float cas = cascalho >= 0 && Mathf.PerlinNoise(p.x * 0.15f + 40f, p.z * 0.15f) > 0.7f ? 0.35f : 0f;
                        alvo[vermelha] += 1f - bat - cas; alvo[batida] += bat; if (cascalho >= 0) alvo[cascalho] += cas;
                        float a = w * ChaoBatido;
                        for (int c = 0; c < n; c++) mapa[z, xx, c] = mapa[z, xx, c] * (1f - a) + alvo[c] * a;
                    }
                    // a estrada por cima (dentro da caixa da vila)
                    float d = DistanciaDaEstrada(x, p) + (Mathf.PerlinNoise(p.x * 0.25f, p.z * 0.25f) - 0.5f) * 1.2f;
                    if (d < MeiaEstrada + Acostamento + 1f)
                    {
                        Sobrepor(z, xx, cascalho, (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(MeiaEstrada, MeiaEstrada + Acostamento, d))) * 0.55f);
                        Sobrepor(z, xx, batida, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(MeiaEstrada - 0.6f, MeiaEstrada + 0.6f, d)));
                    }
                    float soma = 0f;
                    for (int c = 0; c < n; c++) soma += mapa[z, xx, c];
                    if (soma > 0f) for (int c = 0; c < n; c++) mapa[z, xx, c] /= soma;
                }
            td.SetAlphamaps(ax0, az0, mapa);
        }

        /// <summary>Distância (no chão) até o meio da estrada: acha o trecho perto pela amostra grossa e refina.</summary>
        static float DistanciaDaEstrada(Ctx x, Vector3 p)
        {
            PesoDaVila(x, p); // garante a amostra grossa
            int melhor = 0; float m2 = float.MaxValue;
            for (int i = 0; i < x.grossa.Count; i++)
            {
                var q = x.grossa[i].p; float d2 = (q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z);
                if (d2 < m2) { m2 = d2; melhor = i; }
            }
            int ini = Mathf.Max(1, melhor * 4 - 10), fim = Mathf.Min(x.pontos.Count - 1, melhor * 4 + 10);
            float best = float.MaxValue;
            var pp = new Vector2(p.x, p.z);
            for (int i = ini; i <= fim; i++)
            {
                var a = new Vector2(x.pontos[i - 1].x, x.pontos[i - 1].z); var b = new Vector2(x.pontos[i].x, x.pontos[i].z);
                var ab = b - a; float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(pp - a, ab) / ab.sqrMagnitude) : 0f;
                best = Mathf.Min(best, Vector2.Distance(pp, a + ab * t));
            }
            return best;
        }

        /// <summary>Só repinta o chão da vila e a estrada (sem mexer em casas nem no mato).</summary>
        internal static void RepintarChao(Scene cena)
        {
            var layout = Achar(cena, CaatingaLayoutSettings.LayoutRootName);
            var estrada = layout != null ? layout.transform.Find(CaatingaLayoutSettings.EstradaName) : null;
            var x = new Ctx { cena = cena, rng = new System.Random(Semente) };
            x.pontos = RoadPath.Sample(RoadPath.GetControlPoints(estrada), 0.5f);
            x.terreno = Object.FindObjectsByType<Terrain>().FirstOrDefault(t => t.gameObject.scene == cena);
            if (x.pontos.Count < 2 || x.terreno == null) return;
            x.acum = Acumulado(x.pontos);
            float sArco = SDoArco;
            var arco = Achar(cena, "Arco_Entrada_01");
            if (arco != null)
            {
                int i = Enumerable.Range(0, x.pontos.Count).OrderBy(k => Plano(x.pontos[k] - arco.transform.position).sqrMagnitude).First();
                sArco = x.acum[i];
            }
            x.limite = (sArco - 4f, VilaFim);
            var naVila = x.pontos.Where((q, i) => x.acum[i] >= x.limite.ini - 30f && x.acum[i] <= x.limite.fim + 30f).ToList();
            float m = LarguraMedia + LarguraVariacao + BordaDaVila + 15f;
            Undo.RegisterCompleteObjectUndo(x.terreno.terrainData, "Repintar chão da vila");
            PintarChaoDaVila(x, naVila.Min(q => q.x) - m, naVila.Max(q => q.x) + m, naVila.Min(q => q.z) - m, naVila.Max(q => q.z) + m);
            x.terreno.Flush();
            EditorUtility.SetDirty(x.terreno.terrainData);
            AssetDatabase.SaveAssets();
            Debug.Log("Vila: chão da vila repintado (terra vermelha com manchas) e a estrada repintada por cima — ela volta a aparecer.");
        }

        [MenuItem("BackCountry/Vila/Repintar o chão da vila e a estrada")]
        static void MenuRepintar()
        {
            var cena = SceneManager.GetSceneByPath(CaminhoCena);
            if (cena.isLoaded) RepintarChao(cena);
        }

        static void DemarcarVila(Ctx x)
        {
            var td = x.terreno.terrainData;
            Vector3 origem = x.terreno.transform.position, tam = td.size;
            Undo.RegisterCompleteObjectUndo(td, "Gerar vila");

            // caixa da vila (para não varrer o terreno inteiro)
            var naVila = x.pontos.Where((q, i) => x.acum[i] >= x.limite.ini - 30f && x.acum[i] <= x.limite.fim + 30f).ToList();
            if (naVila.Count == 0) return;
            float m = LarguraMedia + LarguraVariacao + BordaDaVila + 15f;
            float minX = naVila.Min(q => q.x) - m, maxX = naVila.Max(q => q.x) + m, minZ = naVila.Min(q => q.z) - m, maxZ = naVila.Max(q => q.z) + m;

            PintarChaoDaVila(x, minX, maxX, minZ, maxZ);

            // --- árvores: quase todas saem de dentro da vila (sobra uma aqui e outra ali) ---
            var arvores = td.treeInstances;
            var ficam = arvores.Where(t =>
            {
                Vector3 p = origem + Vector3.Scale(t.position, tam);
                if (p.x < minX || p.x > maxX || p.z < minZ || p.z > maxZ) return true;
                float w = PesoDaVila(x, p);
                float sorte = Mathf.Abs(Mathf.Sin(p.x * 12.9898f + p.z * 78.233f) * 43758.5453f) % 1f; // sempre igual para a mesma árvore
                return sorte >= w * MatoQueSai;
            }).ToArray();
            int tiradas = arvores.Length - ficam.Length;
            td.treeInstances = ficam;

            // --- capim: bem mais ralo dentro da vila ---
            int dres = td.detailResolution;
            int dx0 = Mathf.Clamp(Mathf.FloorToInt((minX - origem.x) / tam.x * dres), 0, dres - 1);
            int dz0 = Mathf.Clamp(Mathf.FloorToInt((minZ - origem.z) / tam.z * dres), 0, dres - 1);
            int dx1 = Mathf.Clamp(Mathf.CeilToInt((maxX - origem.x) / tam.x * dres), 0, dres - 1);
            int dz1 = Mathf.Clamp(Mathf.CeilToInt((maxZ - origem.z) / tam.z * dres), 0, dres - 1);
            var pesos = new float[dz1 - dz0 + 1, dx1 - dx0 + 1];
            for (int z = 0; z < pesos.GetLength(0); z++)
                for (int xx = 0; xx < pesos.GetLength(1); xx++)
                    pesos[z, xx] = PesoDaVila(x, new Vector3(origem.x + (dx0 + xx + 0.5f) / dres * tam.x, 0f, origem.z + (dz0 + z + 0.5f) / dres * tam.z));
            for (int camada = 0; camada < td.detailPrototypes.Length; camada++)
            {
                var mapa = td.GetDetailLayer(dx0, dz0, dx1 - dx0 + 1, dz1 - dz0 + 1, camada);
                for (int z = 0; z < mapa.GetLength(0); z++)
                    for (int xx = 0; xx < mapa.GetLength(1); xx++)
                        if (mapa[z, xx] > 0) mapa[z, xx] = Mathf.FloorToInt(mapa[z, xx] * (1f - pesos[z, xx] * MatoQueSai));
                td.SetDetailLayer(dx0, dz0, camada, mapa);
            }
            x.terreno.Flush();
            EditorUtility.SetDirty(td);
            Debug.Log($"Vila: área demarcada (estrada de {x.limite.ini:0} a {x.limite.fim:0} m, ~{LarguraMedia:0} m para cada lado): " +
                      $"chão de terra batida e {tiradas} árvores tiradas de dentro.");
        }

        static string SortearCasa(Ctx x)
        {
            for (int t = 0; t < 10; t++)
            {
                float total = TiposDeCasa.Sum(c => c.peso), r = x.R(0f, total);
                foreach (var (m, peso) in TiposDeCasa)
                {
                    if ((r -= peso) > 0f) continue;
                    if (m == "Capela_Ruina" && x.contagem.TryGetValue(m, out int n) && n >= MaxCapelas) break;
                    return m;
                }
            }
            return "Casa_Cabana";
        }

        static void PertoDeUmaCasa(Ctx x, Tipo tipo, string modelo, float folgaMin, float folgaMax, System.Func<string> variante, System.Func<Pose> pose)
        {
            float raio = Raio(modelo, 1f);
            for (int t = 0; t < 16; t++)
            {
                var (casa, raioCasa) = x.Um(x.casas);
                Vector2 d = Random2(x).normalized;
                Vector3 p = casa.transform.position + new Vector3(d.x, 0f, d.y) * (raioCasa + raio + x.R(folgaMin, folgaMax));
                if (!Valido(x, p, raio, 3.6f, folga: 0.3f)) continue;
                Colocar(x, tipo, modelo, p, Quaternion.Euler(0f, x.R(0f, 360f), 0f), 1f, variante(), pose());
                return;
            }
        }

        static GameObject Colocar(Ctx x, Tipo tipo, string modelo, Vector3 pos, Quaternion giro, float escala, string variante, Pose pose)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PastaPrefabs}/Vila_{modelo}.prefab");
            var b = LimitesDoPrefab(prefab);
            pos.y = AlturaMin(x.terreno, pos, giro, b.extents * escala * 0.5f);

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, x.cena);
            go.transform.SetParent(x.raiz.transform, true);
            x.contagem[modelo] = x.contagem.TryGetValue(modelo, out int n) ? n + 1 : 1;
            go.name = $"{modelo}_{x.contagem[modelo]:00}";
            Quaternion inclinacao = pose switch
            {
                Pose.Encostada => Quaternion.Euler(x.R(9f, 14f), 0f, 0f),   // apoiada no pezinho/parede
                Pose.Deitada => Quaternion.Euler(86f, 0f, 0f),             // caída de lado
                Pose.Tombado => Quaternion.Euler(0f, 0f, x.R(5f, 8f)),      // carro com um pneu murcho/afundado
                _ => Quaternion.identity,
            };
            float ajusteY = pose == Pose.Deitada ? b.extents.z * 0.85f : pose == Pose.Tombado ? -0.12f : 0f;
            if (tipo == Tipo.Casa) ajusteY -= 0.08f; // um tiquinho enterrada: sem fresta embaixo
            go.transform.SetPositionAndRotation(pos + Vector3.up * ajusteY, giro * inclinacao);
            go.transform.localScale = Vector3.one * escala;

            if (variante != null)
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterials = r.sharedMaterials.Select(m => Variante(m, variante)).ToArray();

            x.ocupados.Add((pos, Raio(modelo, escala)));
            bool aplainar = tipo == Tipo.Casa || tipo == Tipo.Arco;
            x.limpar.Add((pos, giro, new Vector3(b.extents.x * escala, 0f, b.extents.z * escala), aplainar));
            return go;
        }

        static float Raio(string modelo, float escala)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PastaPrefabs}/Vila_{modelo}.prefab");
            var b = LimitesDoPrefab(prefab);
            // a casa abandonada tem tábuas espalhadas em volta: o "corpo" dela é menor que a caixa
            float f = modelo == "Casa_Abandonada" ? 0.6f : modelo.StartsWith("Casa") || modelo.StartsWith("Capela") ? 0.75f : 1f;
            return Mathf.Max(b.extents.x, b.extents.z) * escala * f;
        }

        static Quaternion GiroParaEstrada(Ctx x, Vector3 p, float variacao)
        {
            Vector3 maisPerto = x.pontos.OrderBy(q => Plano(q - p).sqrMagnitude).First();
            Vector3 d = Plano(maisPerto - p);
            if (d.sqrMagnitude < 0.01f) d = Vector3.forward;
            return Quaternion.LookRotation(d) * Quaternion.Euler(0f, x.R(-variacao, variacao), 0f);
        }

        static Vector2 Random2(Ctx x)
        {
            float a = x.R(0f, Mathf.PI * 2f), r = Mathf.Sqrt((float)x.rng.NextDouble());
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
        }

        static bool Valido(Ctx x, Vector3 p, float raio, float distEstrada, float folga = 1.5f)
        {
            if (RoadPath.DistanceXZ(x.pontos, p) - raio < distEstrada) return false;                         // estrada livre
            if (p.x < 305f + raio || p.x > 695f - raio || p.z < 305f + raio || p.z > 695f - raio) return false; // área jogável
            var dc = x.datacenter; dc.xMin -= raio + 4f; dc.yMin -= raio + 4f; dc.xMax += raio + 4f; dc.yMax += raio + 4f;
            if (dc.Contains(new Vector2(p.x, p.z))) return false;                                             // fora do datacenter
            foreach (var q in x.protegidos) if (Plano(p - q).magnitude < raio + 4f) return false;
            if (x.bar.HasValue)
            {
                var b = x.bar.Value; b.Expand(new Vector3(6f, 0f, 6f));
                if (Plano(b.ClosestPoint(new Vector3(p.x, b.center.y, p.z)) - p).magnitude < raio) return false;
            }
            foreach (var (c, r) in x.ocupados) if (Plano(p - c).magnitude < raio + r + folga) return false;
            foreach (var b in x.reservas)
                if (Plano(b.ClosestPoint(new Vector3(p.x, b.center.y, p.z)) - p).magnitude < raio) return false;
            if (x.corredor.HasValue)
            {
                Vector3 a = Plano(x.corredor.Value.a), b = Plano(x.corredor.Value.b), q = Plano(p);
                float t = Mathf.Clamp01(Vector3.Dot(q - a, b - a) / Mathf.Max((b - a).sqrMagnitude, 0.01f));
                if ((a + (b - a) * t - q).magnitude < raio + 6f) return false;
            }
            // terreno muito torto embaixo (morro, beira de rio): não
            float min = float.MaxValue, max = float.MinValue;
            foreach (var d in new[] { Vector3.zero, Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                float h = x.terreno.SampleHeight(p + d * raio);
                min = Mathf.Min(min, h); max = Mathf.Max(max, h);
            }
            return max - min < 3f;
        }

        // =====================================================================
        // Terreno e vegetação
        // =====================================================================

        internal static int LimparEAplainar(Scene cena, Terrain terreno, List<(Vector3 c, Quaternion giro, Vector3 meia, bool aplainar)> areas)
        {
            var td = terreno.terrainData;
            Vector3 origem = terreno.transform.position, tam = td.size;
            Undo.RegisterCompleteObjectUndo(td, "Gerar vila");
            const float transicao = 5f, margem = 1.5f;

            float Dist(Vector3 p, (Vector3 c, Quaternion giro, Vector3 meia, bool aplainar) a)
            {
                Vector3 l = Quaternion.Inverse(a.giro) * (p - a.c);
                float dx = Mathf.Max(0f, Mathf.Abs(l.x) - a.meia.x), dz = Mathf.Max(0f, Mathf.Abs(l.z) - a.meia.z);
                return Mathf.Sqrt(dx * dx + dz * dz);
            }
            bool Dentro(Vector3 p) => areas.Any(a => Dist(p, a) < margem);

            // relevo: chão plano embaixo das casas e do arco, com rampa suave até o terreno de volta
            int res = td.heightmapResolution;
            foreach (var a in areas.Where(x => x.aplainar))
            {
                float raio = Mathf.Max(a.meia.x, a.meia.z) * 1.5f + transicao;
                int x0 = Mathf.Clamp(Mathf.FloorToInt((a.c.x - raio - origem.x) / tam.x * (res - 1)), 0, res - 1);
                int z0 = Mathf.Clamp(Mathf.FloorToInt((a.c.z - raio - origem.z) / tam.z * (res - 1)), 0, res - 1);
                int x1 = Mathf.Clamp(Mathf.CeilToInt((a.c.x + raio - origem.x) / tam.x * (res - 1)), 0, res - 1);
                int z1 = Mathf.Clamp(Mathf.CeilToInt((a.c.z + raio - origem.z) / tam.z * (res - 1)), 0, res - 1);
                var h = td.GetHeights(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
                float alvo = (a.c.y - origem.y) / tam.y;
                for (int z = 0; z < h.GetLength(0); z++)
                    for (int x = 0; x < h.GetLength(1); x++)
                    {
                        var p = new Vector3(origem.x + (x0 + x) / (float)(res - 1) * tam.x, 0f, origem.z + (z0 + z) / (float)(res - 1) * tam.z);
                        float peso = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, transicao, Dist(p, a)));
                        if (peso > 0f) h[z, x] = Mathf.Lerp(h[z, x], alvo, peso);
                    }
                td.SetHeights(x0, z0, h);
            }

            int removidos = 0;
            var arvores = td.treeInstances;
            var ficam = arvores.Where(t => !Dentro(origem + Vector3.Scale(t.position, tam))).ToArray();
            removidos += arvores.Length - ficam.Length;
            td.treeInstances = ficam;

            int dres = td.detailResolution;
            for (int camada = 0; camada < td.detailPrototypes.Length; camada++)
            {
                var mapa = td.GetDetailLayer(0, 0, dres, dres, camada);
                bool mudou = false;
                foreach (var a in areas)
                {
                    float r = Mathf.Max(a.meia.x, a.meia.z) * 1.5f + margem;
                    int cx0 = Mathf.Clamp(Mathf.FloorToInt((a.c.x - r - origem.x) / tam.x * dres), 0, dres - 1);
                    int cz0 = Mathf.Clamp(Mathf.FloorToInt((a.c.z - r - origem.z) / tam.z * dres), 0, dres - 1);
                    int cx1 = Mathf.Clamp(Mathf.CeilToInt((a.c.x + r - origem.x) / tam.x * dres), 0, dres - 1);
                    int cz1 = Mathf.Clamp(Mathf.CeilToInt((a.c.z + r - origem.z) / tam.z * dres), 0, dres - 1);
                    for (int z = cz0; z <= cz1; z++)
                        for (int x = cx0; x <= cx1; x++)
                        {
                            if (mapa[z, x] == 0) continue;
                            var p = new Vector3(origem.x + (x + 0.5f) / dres * tam.x, 0f, origem.z + (z + 0.5f) / dres * tam.z);
                            if (Dist(p, a) < margem) { mapa[z, x] = 0; mudou = true; }
                        }
                }
                if (mudou) td.SetDetailLayer(0, 0, camada, mapa);
            }
            terreno.Flush();
            EditorUtility.SetDirty(td);

            foreach (var raiz in cena.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t => t.name == "Scatter").ToList())
            {
                var alvos = raiz.GetComponentsInChildren<Transform>(true)
                    .Where(t => t != raiz && (t.GetComponent<Renderer>() != null || PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)))
                    .Select(t => PrefabUtility.GetOutermostPrefabInstanceRoot(t.gameObject) ?? t.gameObject)
                    .Distinct().Where(g => g != null && g.transform.IsChildOf(raiz) && Dentro(g.transform.position)).ToList();
                foreach (var g in alvos) { if (g == null) continue; Undo.DestroyObjectImmediate(g); removidos++; }
            }
            return removidos;
        }

        // =====================================================================
        // Ajudantes
        // =====================================================================

        /// <summary>A menor altura do terreno nos cantos e no meio (a casa não fica flutuando em terreno inclinado).</summary>
        static float AlturaMin(Terrain t, Vector3 c, Quaternion giro, Vector3 meia)
        {
            float min = float.MaxValue;
            foreach (var d in new[] { Vector3.zero, new Vector3(1, 0, 1), new Vector3(-1, 0, 1), new Vector3(1, 0, -1), new Vector3(-1, 0, -1) })
                min = Mathf.Min(min, t.SampleHeight(c + giro * Vector3.Scale(d, meia)) + t.transform.position.y);
            return min;
        }

        internal static Bounds LimitesDoPrefab(GameObject prefab)
        {
            var rs = prefab.GetComponentsInChildren<MeshFilter>(true).Where(m => m.sharedMesh != null).ToList();
            var b = new Bounds(Vector3.zero, Vector3.zero); bool primeiro = true;
            foreach (var mf in rs)
            {
                var mb = mf.sharedMesh.bounds; var m = mf.transform.localToWorldMatrix; // o prefab está na origem
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (primeiro) { b = new Bounds(p, Vector3.zero); primeiro = false; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        static Bounds Limites(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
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

        // s < 0: continua reto para trás a partir do começo da estrada (a parte da vila antes do P00)
        static Vector3 NaEstrada(List<Vector3> p, List<float> a, float s)
        {
            if (s <= 0f) return p[0] + Tangente(p, a, 0f) * s;
            for (int i = 1; i < p.Count; i++)
                if (a[i] >= s) return Vector3.Lerp(p[i - 1], p[i], Mathf.InverseLerp(a[i - 1], a[i], s));
            return p[p.Count - 1];
        }

        static Vector3 Tangente(List<Vector3> p, List<float> a, float s)
        {
            Vector3 Em(float x)
            {
                x = Mathf.Clamp(x, 0f, a[a.Count - 1]);
                for (int i = 1; i < p.Count; i++)
                    if (a[i] >= x) return Vector3.Lerp(p[i - 1], p[i], Mathf.InverseLerp(a[i - 1], a[i], x));
                return p[p.Count - 1];
            }
            float c = Mathf.Max(s, 0f);
            return Plano(Em(c + 2f) - Em(c - 2f)).normalized;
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
