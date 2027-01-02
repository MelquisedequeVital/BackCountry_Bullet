using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Rng = System.Random;

namespace BackcountryBullet.EditorTools
{
    /// <summary>
    /// Distribui a caatinga seca pela cena (menu Backcountry Bullet > Caatinga Seca). Com a mesma seed o resultado é igual.
    /// Só mexe no que criou: o grupo "Cenario/Vegetacao_CaatingaSeca" e a camada de detalhe do capim próprio.
    /// </summary>
    public static class CaatingaSecaGerador
    {
        public const string NomeDoGrupo = "Vegetacao_CaatingaSeca";
        const string CaminhoConfig = CaatingaSecaMalhas.Pasta + "/CaatingaSeca.asset";

        // Scripts que marcam lugares importantes: em volta deles não nasce nada
        static readonly HashSet<string> Pontos = new HashSet<string>
            { "NPC", "PontoDeRetorno", "PortaDeEntrada", "InimigoIA", "InimigoAtirador", "InimigoBrutamontes", "ThirdPersonController" };

        [MenuItem("Backcountry Bullet/Caatinga Seca/Gerar de novo")]
        static void MenuGerar() { var c = Config(); if (c != null) Gerar(c); }

        [MenuItem("Backcountry Bullet/Caatinga Seca/Limpar")]
        static void MenuLimpar() { var c = Config(); if (c != null) Limpar(c); }

        static CaatingaSecaConfig Config()
        {
            var c = AssetDatabase.LoadAssetAtPath<CaatingaSecaConfig>(CaminhoConfig);
            if (c == null) Debug.LogError("[Caatinga Seca] Configuração não encontrada em " + CaminhoConfig);
            return c;
        }

        // ------------------------------------------------------------------ limpar

        public static void Limpar(CaatingaSecaConfig c)
        {
            var cenario = GameObject.Find("Cenario");
            var grupo = cenario != null ? cenario.transform.Find(NomeDoGrupo) : null;
            if (grupo != null) { Object.DestroyImmediate(grupo.gameObject); EditorSceneManager.MarkSceneDirty(cenario.scene); }

            var terreno = TerrainReliefGenerator.FindTerrain();
            int camada = terreno != null ? CamadaDoCapim(terreno.terrainData, c, false) : -1;
            if (camada < 0) return;
            var td = terreno.terrainData;
            td.SetDetailLayer(0, 0, camada, new int[td.detailHeight, td.detailWidth]);
            EditorUtility.SetDirty(td);
        }

        static int CamadaDoCapim(TerrainData td, CaatingaSecaConfig c, bool criar)
        {
            var protos = td.detailPrototypes;
            for (int i = 0; i < protos.Length; i++) if (c.capim != null && protos[i].prototype == c.capim) return i;
            if (!criar || c.capim == null) return -1;
            var lista = new List<DetailPrototype>(protos)
            {
                new DetailPrototype
                {
                    prototype = c.capim, usePrototypeMesh = true, useInstancing = true, renderMode = DetailRenderMode.VertexLit,
                    minWidth = 0.8f, maxWidth = 1.35f, minHeight = 0.7f, maxHeight = 1.25f, noiseSpread = 0.3f, useDensityScaling = true, density = 1f,
                    healthyColor = Color.white, dryColor = Color.white
                }
            };
            td.detailPrototypes = lista.ToArray();
            return lista.Count - 1;
        }

        // ------------------------------------------------------------------ gerar

        public static string Gerar(CaatingaSecaConfig c)
        {
            Limpar(c);
            var terreno = TerrainReliefGenerator.FindTerrain();
            var layout = TerrainReliefGenerator.FindLayout();
            var cenario = GameObject.Find("Cenario");
            if (terreno == null || layout == null || cenario == null) { Debug.LogError("[Caatinga Seca] Abra a cena Caatinga (faltou Terrain, _Layout ou Cenario)."); return null; }

            var mapa = new Mapa(c, terreno, layout);
            var grupo = new GameObject(NomeDoGrupo).transform;
            grupo.SetParent(cenario.transform, false);
            var ocupado = new Grade(4f);
            var resumo = new System.Text.StringBuilder();

            foreach (var esp in c.especies)
            {
                var prefabs = esp.prefabs.FindAll(p => p != null);
                if (prefabs.Count == 0 || esp.porHectare <= 0f) continue;
                // cada espécie tem a própria sequência: mudar uma não embaralha as outras
                var g = new Rng(c.seed * 31 + Semente(esp.nome));
                var pai = new GameObject(esp.nome).transform; pai.SetParent(grupo, false);
                bool tronco = prefabs[0].GetComponent<Collider>() != null;
                int feitos = 0;

                List<Vector2> centros = esp.pertoDePedra ? EmVoltaDasPedras(mapa, esp, c, g) : Sortear(mapa, esp, c, g);
                foreach (var centro in centros)
                {
                    int membros = g.Next(esp.colonia.x, esp.colonia.y + 1);
                    for (int m = 0; m < membros; m++)
                    {
                        float ang = F(g, 0f, Mathf.PI * 2f), r = m == 0 ? 0f : esp.raioDaColonia * Mathf.Sqrt(F(g, 0f, 1f));
                        Vector2 p = centro + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                        float escala = F(g, esp.escala.x, esp.escala.y), giro = F(g, 0f, 360f), ix = F(g, -esp.inclinacao, esp.inclinacao), iz = F(g, -esp.inclinacao, esp.inclinacao);
                        var prefab = prefabs[g.Next(prefabs.Count)];
                        if (!mapa.Livre(p, tronco) || !ocupado.Cabe(p, esp.espaco)) continue;

                        var o = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pai);
                        o.transform.SetPositionAndRotation(mapa.NoChao(p), mapa.Ladeira(p, esp.acompanhaOChao) * Quaternion.Euler(ix, giro, iz));
                        o.transform.localScale = Vector3.one * escala;
                        AssentarNoChao.NoTerreno(o.transform, terreno); // pela base da malha: o pivô sozinho deixa vão na ladeira
                        ocupado.Por(p, esp.espaco); feitos++;
                    }
                }
                resumo.Append($"{esp.nome} {feitos}, ");
            }
            int tufos = PintarCapim(c, mapa, terreno.terrainData);
            EditorSceneManager.MarkSceneDirty(cenario.scene);
            string texto = $"[Caatinga Seca] seed {c.seed}: {resumo}capim {tufos} tufos.";
            Debug.Log(texto);
            return texto;
        }

        // Sorteia pontos na faixa em volta da estrada e aceita conforme a densidade do lugar
        static List<Vector2> Sortear(Mapa mapa, CaatingaSecaConfig.Especie esp, CaatingaSecaConfig c, Rng g)
        {
            var l = new List<Vector2>(); var a = mapa.area;
            int tentativas = Mathf.RoundToInt(esp.porHectare * c.densidadeGeral * a.width * a.height / 10000f);
            for (int i = 0; i < tentativas; i++)
            {
                var p = new Vector2(F(g, a.xMin, a.xMax), F(g, a.yMin, a.yMax));
                float aceita = (float)g.NextDouble();
                if (aceita < mapa.Densidade(p, esp.agrupamento, esp.nasAreasLiberadas)) l.Add(p);
            }
            return l;
        }

        static List<Vector2> EmVoltaDasPedras(Mapa mapa, CaatingaSecaConfig.Especie esp, CaatingaSecaConfig c, Rng g)
        {
            var l = new List<Vector2>();
            foreach (var b in mapa.pedras)
            {
                float n = esp.porHectare * c.densidadeGeral; int quantas = Mathf.FloorToInt(n) + (g.NextDouble() < n % 1f ? 1 : 0);
                for (int i = 0; i < quantas; i++)
                {
                    float ang = F(g, 0f, Mathf.PI * 2f), folga = F(g, 0.2f, 1.6f);
                    l.Add(new Vector2(b.center.x + Mathf.Cos(ang) * (b.extents.x + folga), b.center.z + Mathf.Sin(ang) * (b.extents.z + folga)));
                }
            }
            return l;
        }

        static int PintarCapim(CaatingaSecaConfig c, Mapa mapa, TerrainData td)
        {
            if (c.capim == null || c.capimPorCelula <= 0) return 0;
            int camada = CamadaDoCapim(td, c, true), w = td.detailWidth, h = td.detailHeight, total = 0;
            var dados = new int[h, w]; var g = new Rng(c.seed * 31 + 7);
            for (int z = 0; z < h; z++)
                for (int x = 0; x < w; x++)
                {
                    double sorte = g.NextDouble();
                    var p = new Vector2(mapa.origem.x + (x + 0.5f) / w * td.size.x, mapa.origem.z + (z + 0.5f) / h * td.size.z);
                    if (!mapa.area.Contains(p)) continue;
                    float d = mapa.Densidade(p, 0.85f, c.capimNasAreasLiberadas) * c.densidadeGeral * c.capimPorCelula;
                    int n = Mathf.FloorToInt(d) + (sorte < d % 1f ? 1 : 0);
                    if (n <= 0 || !mapa.Livre(p, false)) continue;
                    dados[z, x] = n; total += n;
                }
            td.SetDetailLayer(0, 0, camada, dados);
            EditorUtility.SetDirty(td);
            return total;
        }

        static float F(Rng g, float a, float b) => Mathf.Lerp(a, b, (float)g.NextDouble());
        static int Semente(string s) { int h = 17; foreach (char ch in s) h = unchecked(h * 31 + ch); return h; }

        // ------------------------------------------------------------------ onde pode nascer

        class Mapa
        {
            public readonly Rect area; public readonly Vector3 origem;
            public readonly List<Bounds> pedras = new List<Bounds>();
            readonly CaatingaSecaConfig c; readonly Terrain terreno; readonly TerrainData td;
            readonly List<Vector3> estrada; readonly List<Rect> proibido = new List<Rect>();
            readonly List<Vector2> pontos = new List<Vector2>(); readonly List<(Vector2 a, Vector2 b)> rotas = new List<(Vector2, Vector2)>();
            readonly Vector2 desvio; readonly Collider[] buffer = new Collider[16];

            public Mapa(CaatingaSecaConfig c, Terrain terreno, Transform layout)
            {
                this.c = c; this.terreno = terreno; td = terreno.terrainData; origem = terreno.transform.position;
                estrada = RoadPath.Sample(RoadPath.GetControlPoints(layout.Find("Estrada")), 2f);
                var g = new Rng(c.seed); desvio = new Vector2(F(g, 0f, 5000f), F(g, 0f, 5000f));

                Vector2 min = Vector2.one * 99999f, max = -min;
                foreach (var e in estrada) { min = Vector2.Min(min, new Vector2(e.x, e.z)); max = Vector2.Max(max, new Vector2(e.x, e.z)); }
                min -= Vector2.one * c.alcanceMaximo; max += Vector2.one * c.alcanceMaximo;
                min = Vector2.Max(min, new Vector2(origem.x + 2f, origem.z + 2f)); max = Vector2.Min(max, new Vector2(origem.x + td.size.x - 2f, origem.z + td.size.z - 2f));
                area = Rect.MinMaxRect(min.x, min.y, max.x, max.y);

                var casas = GameObject.Find("Vila_Casas");
                if (casas != null) foreach (Transform t in casas.transform)
                    if (t.name.StartsWith("Casa") || t.name.StartsWith("Arco") || t.name.StartsWith("Capela")) Proibir(Limites(t), c.folgaDasCasas);
                foreach (var col in Object.FindObjectsByType<Collider>())
                    if (col.isTrigger && !col.GetComponent<PontoDaCabeca>() && col.bounds.size.x < 45f && col.bounds.size.z < 45f) Proibir(col.bounds, 1f); // gatilhos de fala, alerta etc.

                foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
                {
                    if (mb == null || !Pontos.Contains(mb.GetType().Name)) continue;
                    pontos.Add(new Vector2(mb.transform.position.x, mb.transform.position.z));
                    if (mb.GetType().Name.StartsWith("Inimigo")) Rota(mb.transform.position);
                }
                var scatter = GameObject.Find("Cenario/Scatter");
                if (scatter != null) foreach (Transform gr in scatter.transform) foreach (Transform t in gr)
                    if (c.nomesDePedra.Exists(n => t.name.StartsWith(n)) && area.Contains(new Vector2(t.position.x, t.position.z))) pedras.Add(Limites(t));
                Physics.SyncTransforms();
            }

            static Bounds Limites(Transform t)
            {
                var b = new Bounds(t.position, Vector3.zero); bool primeiro = true;
                foreach (var r in t.GetComponentsInChildren<Renderer>()) { if (primeiro) { b = r.bounds; primeiro = false; } else b.Encapsulate(r.bounds); }
                return b;
            }
            void Proibir(Bounds b, float folga) => proibido.Add(Rect.MinMaxRect(b.min.x - folga, b.min.z - folga, b.max.x + folga, b.max.z + folga));

            // Caminho que o inimigo faz até o trecho mais perto da estrada
            void Rota(Vector3 de)
            {
                Vector3 alvo = estrada[0]; foreach (var e in estrada) if ((e - de).sqrMagnitude < (alvo - de).sqrMagnitude) alvo = e;
                var caminho = new NavMeshPath();
                if (!NavMesh.SamplePosition(de, out var a, 5f, -1) || !NavMesh.SamplePosition(alvo, out var b, 5f, -1) || !NavMesh.CalculatePath(a.position, b.position, -1, caminho)) return;
                for (int i = 1; i < caminho.corners.Length; i++) rotas.Add((new Vector2(caminho.corners[i - 1].x, caminho.corners[i - 1].z), new Vector2(caminho.corners[i].x, caminho.corners[i].z)));
            }

            public Vector3 NoChao(Vector2 p) => new Vector3(p.x, terreno.SampleHeight(new Vector3(p.x, 0f, p.y)) + origem.y, p.y);

            public Quaternion Ladeira(Vector2 p, float quanto) => Quaternion.Slerp(Quaternion.identity,
                Quaternion.FromToRotation(Vector3.up, td.GetInterpolatedNormal((p.x - origem.x) / td.size.x, (p.y - origem.z) / td.size.z)), quanto);

            /// <summary>0 = nada, 1 = mata cheia: estrada, manchas irregulares e áreas onde havia casas.</summary>
            public float Densidade(Vector2 p, float agrupamento, float tetoLiberada)
            {
                float e = RoadPath.DistanceXZ(estrada, new Vector3(p.x, 0f, p.y));
                if (e < c.estradaLivre || e > c.alcanceMaximo) return 0f;
                float d = Mathf.Lerp(c.densidadeNaBeira, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(c.estradaLivre, c.mataCheia, e)));
                d *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(c.alcanceMaximo - 15f, c.alcanceMaximo, e));

                Vector2 q = (p + desvio) / c.tamanhoDasManchas;
                float ruido = Mathf.PerlinNoise(q.x, q.y) * 0.65f + Mathf.PerlinNoise(q.x * 2.7f + 31f, q.y * 2.7f + 7f) * 0.35f;
                float mancha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(c.clareiras - 0.1f, c.clareiras + 0.16f, ruido));
                d *= Mathf.Lerp(1f, mancha, agrupamento);

                foreach (var a in c.areasLiberadas)
                    if ((new Vector2(a.x, a.y) - p).sqrMagnitude < a.z * a.z) { d = Mathf.Min(d, tetoLiberada * Mathf.Lerp(0.35f, 1f, mancha)); break; }
                return d;
            }

            public bool Livre(Vector2 p, bool tronco)
            {
                if (RoadPath.DistanceXZ(estrada, new Vector3(p.x, 0f, p.y)) < (tronco ? c.estradaLivreParaTroncos : c.estradaLivre)) return false;
                foreach (var r in proibido) if (r.Contains(p)) return false;
                foreach (var q in pontos) if ((q - p).sqrMagnitude < c.folgaDosPontos * c.folgaDosPontos) return false;
                foreach (var (a, b) in rotas)
                {
                    var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 0.001f));
                    if ((a + ab * t - p).sqrMagnitude < c.folgaDasRotas * c.folgaDasRotas) return false;
                }
                float u = (p.x - origem.x) / td.size.x, v = (p.y - origem.z) / td.size.z;
                if (td.GetSteepness(u, v) > c.inclinacaoMaxima) return false;
                Vector3 chao = NoChao(p); float raio = c.folgaDosColisores + (tronco ? 0.4f : 0f);
                int n = Physics.OverlapCapsuleNonAlloc(chao, chao + Vector3.up * 3f, raio, buffer, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                    if (!(buffer[i] is TerrainCollider) && !buffer[i].transform.root.name.StartsWith("Limite") && !DoGerador(buffer[i].transform)) return false;
                return true;
            }

            static bool DoGerador(Transform t) { while (t != null) { if (t.name == NomeDoGrupo) return true; t = t.parent; } return false; }
        }

        /// <summary>Grade simples para manter o espaço entre plantas sem comparar todas com todas.</summary>
        class Grade
        {
            readonly float cel; readonly Dictionary<Vector2Int, List<Vector3>> g = new Dictionary<Vector2Int, List<Vector3>>();
            public Grade(float cel) { this.cel = cel; }
            Vector2Int C(Vector2 p) => new Vector2Int(Mathf.FloorToInt(p.x / cel), Mathf.FloorToInt(p.y / cel));
            public void Por(Vector2 p, float e) { var k = C(p); if (!g.TryGetValue(k, out var l)) g[k] = l = new List<Vector3>(); l.Add(new Vector3(p.x, p.y, e)); }
            public bool Cabe(Vector2 p, float e)
            {
                var k = C(p);
                for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++)
                    if (g.TryGetValue(k + new Vector2Int(x, y), out var l)) foreach (var o in l)
                    { float m = (e + o.z) * 0.5f; if ((new Vector2(o.x, o.y) - p).sqrMagnitude < m * m) return false; }
                return true;
            }
        }
    }

    [CustomEditor(typeof(CaatingaSecaConfig))]
    public class CaatingaSecaConfigEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            var c = (CaatingaSecaConfig)target;
            EditorGUILayout.HelpBox("Abra a cena Caatinga antes de gerar. Depois de gerar, refaça o NavMesh (objeto NavMesh > Bake): troncos e cactos grandes têm colisor.", MessageType.Info);
            if (GUILayout.Button("Gerar de novo")) CaatingaSecaGerador.Gerar(c);
            if (GUILayout.Button("Recriar malhas e gerar")) { CaatingaSecaMalhas.CriarTudo(c); CaatingaSecaGerador.Gerar(c); }
            if (GUILayout.Button("Limpar o que foi gerado")) CaatingaSecaGerador.Limpar(c);
            EditorGUILayout.Space();
            DrawDefaultInspector();
        }
    }
}
