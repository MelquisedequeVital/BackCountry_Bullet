using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BackcountryBullet.EditorTools
{
    /// <summary>
    /// Assenta pedras, cactos e matos no chão pela BASE DA MALHA (não pelo pivô): em ladeira o objeto desce até não sobrar
    /// vão em nenhum lado. O chão é só o terreno; para a coroa-de-frade que nasce sobre o lajedo, é a malha visível da pedra
    /// (o colisor dos lajedos é uma caixa mais alta que a pedra, e quem se apoiava nele ficava no ar).
    /// Os geradores chamam daqui; o menu Backcountry Bullet > Objetos no chão verifica e corrige a cena inteira.
    /// </summary>
    public static class AssentarNoChao
    {
        /// <summary>Vão aceito entre a base e o chão (m).</summary>
        public const float Tolerancia = 0.03f;
        const float Enterro = 0.02f;

        static readonly Dictionary<Mesh, Vector3[]> cache = new Dictionary<Mesh, Vector3[]>();

        // ------------------------------------------------------------------ base da malha

        static Vector3[] Vertices(Mesh m)
        {
            if (!cache.TryGetValue(m, out var v) || v.Length != m.vertexCount) cache[m] = v = m.vertices;
            return v;
        }

        static IEnumerable<MeshFilter> Malhas(GameObject o)
        {
            var lod = o.GetComponentInChildren<LODGroup>();
            if (lod != null && lod.lodCount > 0)
            {
                foreach (var r in lod.GetLODs()[0].renderers)
                    if (r != null && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null) yield return mf;
            }
            else
                foreach (var mf in o.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null) yield return mf;
        }

        // Pedra é arredondada embaixo: conta uma faixa maior da base, para ela ficar encravada e não pousada na ponta
        static float Faixa(string nome) => nome.StartsWith("Rocha") || nome.Contains("Coroa") ? 0.12f : 0.05f;

        /// <summary>Pontos da base do objeto (os mais baixos no eixo "para cima" dele), levados para o mundo por "paraMundo".</summary>
        static List<Vector3> Base(GameObject o, Matrix4x4 paraMundo)
        {
            var pontos = new List<Vector3>(); var inv = o.transform.worldToLocalMatrix;
            foreach (var mf in Malhas(o))
            {
                var m = paraMundo * inv * mf.transform.localToWorldMatrix;
                foreach (var v in Vertices(mf.sharedMesh)) pontos.Add(m.MultiplyPoint3x4(v));
            }
            if (pontos.Count == 0) return pontos;
            Vector3 cima = paraMundo.MultiplyVector(Vector3.up).normalized;
            float min = float.MaxValue, max = float.MinValue;
            foreach (var p in pontos) { float h = Vector3.Dot(p, cima); min = Mathf.Min(min, h); max = Mathf.Max(max, h); }
            float limite = min + Mathf.Max(0.03f, (max - min) * Faixa(o.name));
            pontos.RemoveAll(p => Vector3.Dot(p, cima) > limite);
            return pontos;
        }

        static float MaiorVao(List<Vector3> pontos, Func<Vector3, float> chao)
        {
            float vao = float.MinValue;
            foreach (var p in pontos) vao = Mathf.Max(vao, p.y - chao(p));
            return vao;
        }

        static Func<Vector3, float> Chao(Terrain t) { float y = t.transform.position.y; return p => t.SampleHeight(p) + y; }

        // ------------------------------------------------------------------ assentar

        /// <summary>Desce o objeto até a base inteira encostar no terreno. Devolve quanto mexeu.</summary>
        public static float NoTerreno(Transform t, Terrain terreno)
        {
            var pontos = Base(t.gameObject, t.localToWorldMatrix);
            if (pontos.Count == 0) return 0f;
            var chao = Chao(terreno);
            float vao = MaiorVao(pontos, chao);
            if (vao <= 0f) return 0f;

            // Lajedo é baixo e largo: descer o esconderia. Engrossa para baixo, com o topo no mesmo lugar
            if (t.name.StartsWith("Rocha_Lajedo"))
            {
                float baixo = float.MaxValue, alto = float.MinValue;
                foreach (var mf in Malhas(t.gameObject)) foreach (var v in Vertices(mf.sharedMesh))
                { float h = t.InverseTransformPoint(mf.transform.TransformPoint(v)).y; baixo = Mathf.Min(baixo, h); alto = Mathf.Max(alto, h); }
                var escala = t.localScale; float altura = (alto - baixo) * escala.y, fator = (altura + (vao + Enterro) * 1.15f) / altura;
                t.localScale = new Vector3(escala.x, escala.y * fator, escala.z);
                t.position += t.up * (alto * (escala.y - t.localScale.y));
                return vao + Enterro;
            }

            // Pedra larga em ladeira sumiria se só descesse: inclina junto com o terreno quando isso enterra menos
            if (t.name.StartsWith("Rocha"))
            {
                Vector3 origem = t.position; var giro = t.rotation;
                Vector3 meio = Vector3.zero; foreach (var p in pontos) meio += p / pontos.Count;
                t.rotation = Quaternion.FromToRotation(t.up, Normal(terreno, meio, Raio(pontos, meio))) * giro;
                float inclinada = MaiorVao(Base(t.gameObject, t.localToWorldMatrix), chao);
                if (inclinada < vao * 0.7f)
                {
                    t.position = origem + Vector3.down * (inclinada + Enterro); // pode subir: a pedra volta a aparecer
                    return Mathf.Abs(inclinada + Enterro);
                }
                t.rotation = giro;
            }
            t.position += Vector3.down * (vao + Enterro);
            return vao + Enterro;
        }

        static float Raio(List<Vector3> pontos, Vector3 meio)
        {
            float r = 0.5f; foreach (var p in pontos) r = Mathf.Max(r, new Vector2(p.x - meio.x, p.z - meio.z).magnitude); return r;
        }

        // Inclinação média do terreno embaixo do objeto inteiro (a de um ponto só engana em chão ondulado)
        static Vector3 Normal(Terrain t, Vector3 p, float raio)
        {
            float dx = t.SampleHeight(p + Vector3.right * raio) - t.SampleHeight(p - Vector3.right * raio);
            float dz = t.SampleHeight(p + Vector3.forward * raio) - t.SampleHeight(p - Vector3.forward * raio);
            return new Vector3(-dx, 2f * raio, -dz).normalized;
        }

        /// <summary>Quanto descer um prefab que vai virar árvore do terreno naquela matriz.</summary>
        public static float DescidaDoPrefab(GameObject prefab, Matrix4x4 m, Terrain terreno)
        {
            var pontos = Base(prefab, m);
            return pontos.Count == 0 ? 0f : Mathf.Max(0f, MaiorVao(pontos, Chao(terreno)) + Enterro);
        }

        /// <summary>Superfície visível das pedras (colisores de malha temporários, só enquanto a ferramenta roda).</summary>
        public class Pedras : IDisposable
        {
            readonly List<(MeshCollider col, Vector3 centro)> lista = new List<(MeshCollider, Vector3)>();
            readonly GameObject raiz;
            public Pedras()
            {
                raiz = new GameObject("~PedrasTemporarias") { hideFlags = HideFlags.HideAndDontSave };
                var scatter = GameObject.Find("Cenario/Scatter");
                if (scatter != null) foreach (Transform g in scatter.transform) if (g.name.StartsWith("Rochas")) foreach (Transform t in g)
                    foreach (var mf in Malhas(t.gameObject))
                    {
                        var o = new GameObject(t.name) { hideFlags = HideFlags.HideAndDontSave, layer = 2 }; // Ignore Raycast: não atrapalha o raio do gerador
                        o.transform.SetParent(raiz.transform, false);
                        o.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation); o.transform.localScale = mf.transform.lossyScale;
                        var c = o.AddComponent<MeshCollider>(); c.sharedMesh = mf.sharedMesh;
                        lista.Add((c, mf.GetComponent<Renderer>().bounds.center));
                    }
                Physics.SyncTransforms();
            }
            public void Dispose() => Object.DestroyImmediate(raiz);

            /// <summary>A pedra que está embaixo (ou mais perto) deste ponto.</summary>
            public (MeshCollider col, Vector3 centro) Perto(Vector3 p)
            {
                (MeshCollider, Vector3) melhor = default; float d = float.MaxValue;
                foreach (var l in lista) { float e = (l.col.bounds.ClosestPoint(p) - p).sqrMagnitude; if (e < d) { d = e; melhor = l; } }
                return d < 4f ? melhor : default;
            }
            public static float Altura(MeshCollider c, Vector3 p, float terreno) =>
                c != null && c.Raycast(new Ray(new Vector3(p.x, c.bounds.max.y + 1f, p.z), Vector3.down), out var h, c.bounds.size.y + 2f) ? Mathf.Max(h.point.y, terreno) : terreno;
        }

        /// <summary>Assenta a planta na malha visível da pedra; se ela está na beirada, puxa para o miolo até caber inteira.</summary>
        public static float NaPedra(Transform t, Pedras pedras, Terrain terreno)
        {
            var (col, centro) = pedras.Perto(t.position);
            if (col == null) return NoTerreno(t, terreno);
            var chao = Chao(terreno); Vector3 origem = t.position, melhor = origem; float menor = float.MaxValue;
            var pontos = Base(t.gameObject, t.localToWorldMatrix);
            if (pontos.Count == 0) return 0f;
            for (int k = 0; k <= 20; k++)
            {
                Vector3 passo = new Vector3(centro.x - origem.x, 0f, centro.z - origem.z) * (k / 20f);
                float min = float.MaxValue, max = float.MinValue, vao = float.MinValue; bool fora = false;
                foreach (var p in pontos)
                {
                    float terra = chao(p + passo), h = Pedras.Altura(col, p + passo, terra);
                    min = Mathf.Min(min, h); max = Mathf.Max(max, h); vao = Mathf.Max(vao, p.y - h); fora |= h <= terra;
                }
                float nota = max - min + (fora ? 10f : 0f);
                if (nota < menor - 0.01f) { menor = nota; melhor = origem + passo + Vector3.down * (vao + Enterro); }
                if (nota < 0.06f) break;
            }
            t.position = melhor;
            return Vector3.Distance(origem, melhor);
        }

        // ------------------------------------------------------------------ cena inteira

        static bool SobrePedra(Transform grupo) => grupo.name.StartsWith("Coroa_De_Frade");

        static IEnumerable<(Transform grupo, Transform obj)> Objetos()
        {
            foreach (var nome in new[] { "Cenario/Scatter", "Cenario/" + CaatingaSecaGerador.NomeDoGrupo })
            {
                var raiz = GameObject.Find(nome);
                if (raiz != null) foreach (Transform g in raiz.transform) foreach (Transform t in g) yield return (g, t);
            }
        }

        static Matrix4x4 MatrizDaArvore(TreeInstance a, TreePrototype p, Terrain t) =>
            Matrix4x4.TRS(t.transform.position + Vector3.Scale(a.position, t.terrainData.size), Quaternion.Euler(0f, a.rotation * Mathf.Rad2Deg, 0f),
                          new Vector3(a.widthScale, a.heightScale, a.widthScale));

        static float VaoAtual(Transform g, Transform t, Terrain terreno, Pedras pedras)
        {
            var pontos = Base(t.gameObject, t.localToWorldMatrix);
            if (pontos.Count == 0) return float.MinValue;
            var chao = Chao(terreno);
            var col = SobrePedra(g) ? pedras.Perto(t.position).col : null;
            return MaiorVao(pontos, p => Pedras.Altura(col, p, chao(p)));
        }

        [MenuItem("Backcountry Bullet/Objetos no chão/Verificar objetos voando")]
        static void MenuVerificar() => Verificar();

        /// <summary>Lista no Console tudo que tem vão maior que a tolerância. Devolve quantos são (0 = tudo no chão).</summary>
        public static int Verificar()
        {
            var terreno = TerrainReliefGenerator.FindTerrain();
            if (terreno == null) { Debug.LogError("[Objetos no chão] Abra a cena Caatinga."); return -1; }
            int total = 0, ruins = 0;
            using (var pedras = new Pedras())
                foreach (var (g, t) in Objetos())
                {
                    total++;
                    float vao = VaoAtual(g, t, terreno, pedras);
                    if (vao <= Tolerancia) continue;
                    ruins++;
                    Debug.LogWarning($"[Objetos no chão] {g.name}/{t.name} em {t.position:F1}: vão de {vao:F2} m", t);
                }
            var td = terreno.terrainData; var protos = td.treePrototypes;
            foreach (var a in td.treeInstances)
            {
                total++;
                var prefab = protos[a.prototypeIndex].prefab;
                var pontos = Base(prefab, MatrizDaArvore(a, protos[a.prototypeIndex], terreno));
                float vao = pontos.Count == 0 ? 0f : MaiorVao(pontos, Chao(terreno));
                if (vao <= Tolerancia) continue;
                ruins++;
                Debug.LogWarning($"[Objetos no chão] árvore do terreno {prefab.name}: vão de {vao:F2} m");
            }
            Debug.Log($"[Objetos no chão] {total} verificados, {ruins} voando (tolerância {Tolerancia * 100f:F0} cm).");
            return ruins;
        }

        [MenuItem("Backcountry Bullet/Objetos no chão/Assentar tudo")]
        static void MenuAssentar() => AssentarTudo();

        /// <summary>Corrige todos os objetos do cenário, inclusive os que não vieram de um gerador. Devolve um resumo por grupo.</summary>
        public static string AssentarTudo()
        {
            var terreno = TerrainReliefGenerator.FindTerrain();
            if (terreno == null) { Debug.LogError("[Objetos no chão] Abra a cena Caatinga."); return null; }
            var resumo = new SortedDictionary<string, (int n, float maior)>();
            void Anotar(string nome, float d) { resumo.TryGetValue(nome, out var r); resumo[nome] = (r.n + 1, Mathf.Max(r.maior, d)); }

            // Primeiro o que fica no terreno; depois o que nasce em cima das pedras, já no lugar definitivo delas
            foreach (bool emPedra in new[] { false, true })
                using (var pedras = new Pedras())
                    foreach (var (g, t) in Objetos())
                    {
                        if (SobrePedra(g) != emPedra || VaoAtual(g, t, terreno, pedras) <= Tolerancia) continue;
                        Undo.RecordObject(t, "Assentar no chão");
                        Anotar(g.name, emPedra ? NaPedra(t, pedras, terreno) : NoTerreno(t, terreno));
                        PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                    }

            var td = terreno.terrainData; var protos = td.treePrototypes; var arvores = td.treeInstances; bool mudou = false;
            for (int i = 0; i < arvores.Length; i++)
            {
                float d = DescidaDoPrefab(protos[arvores[i].prototypeIndex].prefab, MatrizDaArvore(arvores[i], protos[arvores[i].prototypeIndex], terreno), terreno);
                if (d <= Tolerancia + Enterro) continue;
                arvores[i].position.y -= d / td.size.y; mudou = true; Anotar("Árvores do terreno", d);
            }
            if (mudou) { td.SetTreeInstances(arvores, false); EditorUtility.SetDirty(td); }

            EditorSceneManager.MarkSceneDirty(terreno.gameObject.scene);
            var sb = new System.Text.StringBuilder("[Objetos no chão] assentados: ");
            foreach (var r in resumo) sb.Append($"{r.Key} {r.Value.n} (até {r.Value.maior:F2} m), ");
            Debug.Log(sb.ToString());
            return sb.ToString();
        }
    }
}
