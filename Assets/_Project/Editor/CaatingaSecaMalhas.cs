using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Rng = System.Random;

namespace BackcountryBullet.EditorTools
{
    /// <summary>
    /// Cria por código as plantas low poly da caatinga na estiagem: malhas com LOD, uma textura de paleta,
    /// um único material (opaco, com GPU instancing) e os prefabs. Nada vem de Assets/ThirdParty.
    /// </summary>
    public static class CaatingaSecaMalhas
    {
        public const string Pasta = "Assets/_Project/Environment/CaatingaSeca";
        const string PastaMalhas = Pasta + "/Meshes", PastaPrefabs = Pasta + "/Prefabs";

        // Cada linha da paleta é um degradê da base (esquerda) para a ponta (direita) da planta, em três tons (escuro, médio e claro).
        // Cores da caatinga na estiagem, medidas em docs/Referencias_Estiagem/referencia.png
        enum Cor { GalhoCinza, GalhoMarrom, Umbuzeiro, Mandacaru, Facheiro, XiqueXique, Macambira, Coroa, CoroaTopo, Capim, FolhaSeca, GalhoNoChao }
        static readonly (string baixo, string meio, string ponta)[] Paleta =
        {
            ("6A5B4E", "918479", "A29992"), // galhos cinza
            ("4F3E31", "7F7064", "918479"), // galhos marrons
            ("4F3E31", "6A5B4E", "918479"), // umbuzeiro
            ("4D4A24", "7D7442", "B2977F"), // mandacaru: verde-oliva seco com a ponta cor de palha
            ("4D4A24", "66602F", "B2977F"), // facheiro
            ("4D4A24", "7D7442", "B2977F"), // xique-xique
            ("66602F", "91745C", "B5977D"), // macambira
            ("4D4A24", "66602F", "B2977F"), // coroa-de-frade
            ("624C3A", "7C4A3A", "91745C"), // topo da coroa-de-frade
            ("91745C", "A08468", "B5977D"), // capim
            ("624C3A", "91745C", "B5977D"), // folha seca
            ("624C3A", "91745C", "B5977D"), // galho caído
        };
        static readonly float[] Tons = { 0.84f, 1f, 1.13f };
        const float MeioDaPaleta = 0.72f;

        // Tom da planta que está sendo criada (linha da paleta): as variações de uma espécie saem do mesmo material
        static int tom = 1;

        static Color CorDaPaleta(int linha, float k)
        {
            var (baixo, meio, ponta) = Paleta[linha / Tons.Length];
            Color c = k < MeioDaPaleta ? Color.Lerp(Hex(baixo), Hex(meio), k / MeioDaPaleta) : Color.Lerp(Hex(meio), Hex(ponta), (k - MeioDaPaleta) / (1f - MeioDaPaleta));
            c *= Tons[linha % Tons.Length]; c.a = 1f;
            return c;
        }
        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }

        // ------------------------------------------------------------------ malha

        class Malha
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> t = new List<int>();
            public int Triangulos => t.Count / 3;

            static Vector2 Uv(Cor cor, float k) => new Vector2(Mathf.Lerp(0.05f, 0.95f, k), ((int)cor * Tons.Length + tom + 0.5f) / (Paleta.Length * Tons.Length));

            /// <summary>Tubo que segue os pontos. costelas > 0 alterna o raio para formar as quinas do cacto.</summary>
            public void Tubo(IReadOnlyList<Vector3> p, IReadOnlyList<float> raio, int lados, Cor cor, float k0, float k1, float costelas = 0f, bool ponta = true)
            {
                int inicio = v.Count, n = p.Count;
                Vector3 dir = (p[1] - p[0]).normalized;
                Vector3 lado = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                for (int i = 0; i < n; i++)
                {
                    Vector3 d = i == 0 ? p[1] - p[0] : i == n - 1 ? p[i] - p[i - 1] : p[i + 1] - p[i - 1];
                    d.Normalize();
                    lado = Vector3.ProjectOnPlane(lado, d).normalized;
                    Vector3 cima = Vector3.Cross(d, lado);
                    for (int s = 0; s < lados; s++)
                    {
                        float a = s * Mathf.PI * 2f / lados;
                        float r = raio[i] * (costelas > 0f && s % 2 == 1 ? 1f - costelas : 1f);
                        v.Add(p[i] + (lado * Mathf.Cos(a) + cima * Mathf.Sin(a)) * r);
                        float claro = costelas > 0f && s % 2 == 1 ? -0.25f : 0f; // sulco mais escuro
                        uv.Add(Uv(cor, Mathf.Clamp01(Mathf.Lerp(k0, k1, i / (n - 1f)) + claro)));
                    }
                }
                for (int i = 0; i < n - 1; i++)
                    for (int s = 0; s < lados; s++)
                    {
                        int a = inicio + i * lados + s, b = inicio + i * lados + (s + 1) % lados, c = a + lados, e = b + lados;
                        if (costelas > 0f) { int k = v.Count; foreach (int j in new[] { a, b, c, e }) { v.Add(v[j]); uv.Add(uv[j]); } a = k; b = k + 1; c = k + 2; e = k + 3; }
                        t.Add(a); t.Add(b); t.Add(c);
                        t.Add(b); t.Add(e); t.Add(c);
                    }
                if (!ponta) return;
                int topo = v.Count, ultimo = inicio + (n - 1) * lados;
                v.Add(p[n - 1] + (p[n - 1] - p[n - 2]).normalized * raio[n - 1] * 0.8f);
                uv.Add(Uv(cor, k1));
                for (int s = 0; s < lados; s++) { t.Add(ultimo + s); t.Add(ultimo + (s + 1) % lados); t.Add(topo); }
            }

            /// <summary>Folha espinhosa: lâmina fechada de 3 lados, visível dos dois lados sem material especial.</summary>
            public void Lamina(Vector3 a, Vector3 meio, Vector3 fim, float largura, Cor cor)
            {
                Vector3 d = (meio - a).normalized, l = Vector3.Cross(d, Vector3.up);
                if (l.sqrMagnitude < 0.001f) l = Vector3.right;
                l = l.normalized * largura; Vector3 baixo = Vector3.Cross(l, d).normalized * largura * 0.45f;
                if (baixo.y > 0f) baixo = -baixo;
                int i = v.Count;
                v.Add(a - l); v.Add(a + l); v.Add(a + baixo);
                v.Add(meio - l * 0.7f); v.Add(meio + l * 0.7f); v.Add(meio + baixo);
                v.Add(fim);
                for (int k = 0; k < 7; k++) uv.Add(Uv(cor, k < 3 ? 0f : k < 6 ? 0.55f : 1f));
                Faixa(i, i + 1, i + 3, i + 4, l, d); Faixa(i + 1, i + 2, i + 4, i + 5, l, d); Faixa(i + 2, i, i + 5, i + 3, l, d);
                Ponta(i + 3, i + 4, i + 6, (v[i + 3] + v[i + 4] + v[i + 5]) / 3f); Ponta(i + 4, i + 5, i + 6, (v[i + 3] + v[i + 4] + v[i + 5]) / 3f); Ponta(i + 5, i + 3, i + 6, (v[i + 3] + v[i + 4] + v[i + 5]) / 3f);
                void Faixa(int a0, int b0, int a1, int b1, Vector3 _, Vector3 __)
                {
                    Vector3 c = (v[i] + v[i + 1] + v[i + 2] + v[i + 3] + v[i + 4] + v[i + 5]) / 6f;
                    Ponta(a0, b0, a1, c); Ponta(b0, b1, a1, c);
                }
            }

            /// <summary>Capim: lâmina de 3 triângulos.</summary>
            public void Fio(Vector3 a, Vector3 fim, float largura, Cor cor)
            {
                Vector3 l = Vector3.Cross(fim - a, Vector3.up); l = (l.sqrMagnitude < 0.0001f ? Vector3.right : l.normalized) * largura;
                Vector3 f = Vector3.Cross(l, fim - a).normalized * largura;
                int i = v.Count;
                v.Add(a - l); v.Add(a + l); v.Add(a + f); v.Add(fim);
                uv.Add(Uv(cor, 0f)); uv.Add(Uv(cor, 0.1f)); uv.Add(Uv(cor, 0f)); uv.Add(Uv(cor, 1f));
                Vector3 c = (v[i] + v[i + 1] + v[i + 2] + v[i + 3]) / 4f;
                Ponta(i, i + 1, i + 3, c); Ponta(i + 1, i + 2, i + 3, c); Ponta(i + 2, i, i + 3, c);
            }

            // Tira os vértices que nenhum triângulo usa (sobram dos anéis do cacto)
            void DescartarSobras()
            {
                var novo = new int[v.Count]; for (int i = 0; i < novo.Length; i++) novo[i] = -1;
                var v2 = new List<Vector3>(); var uv2 = new List<Vector2>();
                for (int i = 0; i < t.Count; i++)
                {
                    int a = t[i];
                    if (novo[a] < 0) { novo[a] = v2.Count; v2.Add(v[a]); uv2.Add(uv[a]); }
                    t[i] = novo[a];
                }
                v.Clear(); v.AddRange(v2); uv.Clear(); uv.AddRange(uv2);
            }

            // Triângulo com a face sempre virada para fora do centro dado
            void Ponta(int a, int b, int c, Vector3 centro)
            {
                Vector3 n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                bool fora = Vector3.Dot(n, (v[a] + v[b] + v[c]) / 3f - centro) >= 0f;
                t.Add(a); t.Add(fora ? b : c); t.Add(fora ? c : b);
            }

            public Mesh Criar(string nome)
            {
                DescartarSobras();
                var m = new Mesh { name = nome };
                m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
                m.RecalculateNormals(); m.RecalculateBounds();
                m.UploadMeshData(false);
                return m;
            }
        }

        // ------------------------------------------------------------------ galhos

        class Ramo { public List<Vector3> p = new List<Vector3>(); public List<float> r = new List<float>(); public int nivel; public int ordem; }

        static float F(Rng g, float a, float b) => Mathf.Lerp(a, b, (float)g.NextDouble());
        static Vector3 Dir(Rng g, float anguloDoTopo, float giro) =>
            Quaternion.Euler(0f, giro, 0f) * Quaternion.Euler(anguloDoTopo, 0f, 0f) * Vector3.up;

        /// <summary>Galho retorcido que se divide. subir puxa para cima (positivo) ou deixa cair (negativo).</summary>
        static void Crescer(Rng g, List<Ramo> lista, Vector3 pos, Vector3 dir, float comp, float raio, int nivel, int niveis, int filhos, float torto, float subir, float abertura)
        {
            var ramo = new Ramo { nivel = nivel, ordem = lista.Count };
            lista.Add(ramo);
            int segs = nivel == 0 ? 5 : nivel == 1 ? 3 : 2;
            ramo.p.Add(pos); ramo.r.Add(raio);
            for (int i = 1; i <= segs; i++)
            {
                dir = (dir + new Vector3(F(g, -torto, torto), F(g, -torto, torto) * 0.5f + subir, F(g, -torto, torto))).normalized;
                pos += dir * (comp / segs);
                ramo.p.Add(pos); ramo.r.Add(Mathf.Max(0.007f, Mathf.Lerp(raio, raio * 0.5f, i / (float)segs)));
            }
            if (nivel + 1 >= niveis) return;
            float giro = F(g, 0f, 360f);
            for (int f = 0; f < filhos; f++)
            {
                int em = f == 0 ? segs : Mathf.Max(1, segs - f % segs);
                giro += 360f / filhos + F(g, -35f, 35f);
                Vector3 eixo = Quaternion.AngleAxis(giro, dir) * Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.95f ? Vector3.right : Vector3.up).normalized;
                Vector3 d = Quaternion.AngleAxis(F(g, abertura * 0.6f, abertura * 1.3f) * (f == 0 ? 0.5f : 1f), eixo) * dir;
                Crescer(g, lista, ramo.p[em], d, comp * F(g, 0.55f, 0.8f), ramo.r[em] * 0.72f, nivel + 1, niveis, filhos, torto, subir, abertura);
            }
        }

        // lod 0 = tudo; 1 = menos pontos e metade dos galhos finos; 2 = só a silhueta, galhos mais grossos para não piscar
        static void Desenhar(Malha m, List<Ramo> ramos, int lod, Cor cor, int niveis)
        {
            foreach (var r in ramos)
            {
                int ultimo = niveis - 1;
                if (lod == 1 && r.nivel == ultimo && ultimo > 0 && r.ordem % 2 == 1) continue;
                if (lod == 2 && r.nivel == ultimo && ultimo > 1) continue;
                int passo = lod == 0 ? 1 : lod == 1 ? 2 : 99;
                var p = new List<Vector3>(); var raio = new List<float>();
                for (int i = 0; i < r.p.Count - 1; i += passo) { p.Add(r.p[i]); raio.Add(r.r[i] * (lod == 2 ? 1.7f : lod == 1 ? 1.25f : 1f)); }
                p.Add(r.p[r.p.Count - 1]); raio.Add(r.r[r.r.Count - 1] * (lod == 2 ? 1.8f : lod == 1 ? 1.3f : 1f));
                int lados = lod == 0 ? (r.nivel == 0 && r.r[0] > 0.05f ? 5 : 3) : 3;
                float k = niveis > 1 ? r.nivel / (float)(niveis) : 0.3f;
                m.Tubo(p, raio, lados, cor, k, Mathf.Min(1f, k + 1f / niveis), 0f, lod == 0);
            }
        }

        static Malha Mata(int seed, int lod, Cor cor, int troncos, float comp, float raio, int niveis, int filhos, float torto, float subir, float abertura, float inclina, float folhas = 0f)
        {
            var g = new Rng(seed); var ramos = new List<Ramo>();
            for (int i = 0; i < troncos; i++)
            {
                float giro = i * 360f / troncos + F(g, -30f, 30f);
                Vector3 d = Dir(g, F(g, inclina * 0.4f, inclina), giro);
                Crescer(g, ramos, new Vector3(d.x, -0.15f, d.z) * (troncos > 1 ? 0.25f : 1f) + Vector3.down * 0.08f, d, comp * F(g, 0.8f, 1.15f), raio * F(g, 0.8f, 1.1f), 0, niveis, filhos, torto, subir, abertura);
            }
            var m = new Malha(); Desenhar(m, ramos, lod, cor, niveis);
            if (folhas > 0f && lod < 2)
                foreach (var r in ramos)
                {
                    if (r.nivel != niveis - 1 || g.NextDouble() > folhas || (lod == 1 && r.ordem % 2 == 1)) continue;
                    Vector3 p = r.p[r.p.Count - 1];
                    for (int f = 0; f < 3; f++)
                        m.Fio(Vector3.Lerp(p, r.p[r.p.Count - 2], f * 0.35f), p + new Vector3(F(g, -0.1f, 0.1f), F(g, -0.13f, 0.02f), F(g, -0.1f, 0.1f)), 0.022f, Cor.FolhaSeca);
                }
            return m;
        }

        // ------------------------------------------------------------------ cactos

        static void Coluna(Malha m, Vector3 a, Vector3 cotovelo, float topo, float raio, int lod, Cor cor, int quinas, float k0 = 0.35f)
        {
            // sobe reto a partir do cotovelo (braço em candelabro) ou do chão
            var p = new List<Vector3>(); var r = new List<float>();
            bool braco = (cotovelo - a).sqrMagnitude > 0.001f;
            if (braco)
            {
                p.Add(a); r.Add(raio * 0.75f);
                p.Add(Vector3.Lerp(a, cotovelo, 0.75f) + Vector3.down * 0.05f); r.Add(raio * 0.9f);
                if (lod < 2) { p.Add(cotovelo + Vector3.up * 0.15f); r.Add(raio); }
            }
            else { p.Add(a + Vector3.down * 0.2f); r.Add(raio * 0.85f); }
            Vector3 fim = new Vector3(cotovelo.x, topo, cotovelo.z);
            if (lod == 0) { p.Add(Vector3.Lerp(cotovelo, fim, 0.5f)); r.Add(raio * 1.05f); }
            p.Add(Vector3.Lerp(cotovelo, fim, 0.93f)); r.Add(raio * 0.9f);
            p.Add(fim); r.Add(raio * 0.45f);
            int lados = lod == 0 ? quinas * 2 : lod == 1 ? 5 : 3;
            m.Tubo(p, r, lados, cor, k0, 1f, lod == 0 ? 0.36f : 0f, lod < 2);
        }

        /// <summary>Tronco lenhoso curto e muitas hastes finas de altura parecida (candelabro fechado). Sem coluna central grossa: isso seria saguaro.</summary>
        static Malha Mandacaru(int seed, int lod, float altura, int hastes)
        {
            var g = new Rng(seed); var m = new Malha();
            float tronco = altura * 0.34f;
            m.Tubo(new[] { Vector3.down * 0.2f, new Vector3(0.03f, tronco * 0.5f, 0.02f), new Vector3(0f, tronco, 0f) }, new[] { 0.13f, 0.1f, 0.095f }, lod == 0 ? 6 : 4, Cor.Mandacaru, 0f, 0.3f, 0f, false);
            Coluna(m, Vector3.up * (tronco - 0.1f), Vector3.up * tronco, altura * F(g, 0.86f, 0.96f), 0.082f, lod, Cor.Mandacaru, 5);
            float giro = F(g, 0f, 360f);
            for (int i = 0; i < hastes; i++)
            {
                giro += 360f / hastes * 2f + F(g, -22f, 22f);
                float nasce = tronco * F(g, 0.62f, 1f), fora = F(g, 0.22f, 0.62f), topo = altura * F(g, 0.66f, 1.04f);
                Vector3 d = Quaternion.Euler(0f, giro, 0f) * Vector3.forward;
                Vector3 cot = d * fora + Vector3.up * (nasce + 0.14f + fora * 0.35f);
                Coluna(m, Vector3.up * nasce, cot, topo, 0.072f, lod, Cor.Mandacaru, 5);
                if (i % 2 != 0 || lod == 2) continue;
                // haste que nasce da haste
                Vector3 d2 = Quaternion.Euler(0f, giro + F(g, -60f, 60f), 0f) * Vector3.forward;
                float n2 = Mathf.Lerp(cot.y, topo, F(g, 0.2f, 0.4f));
                Vector3 c2 = new Vector3(cot.x, n2 + 0.16f, cot.z) + d2 * F(g, 0.17f, 0.26f);
                Coluna(m, new Vector3(cot.x, n2, cot.z), c2, topo * F(g, 0.86f, 1f), 0.06f, lod, Cor.Mandacaru, 5);
            }
            return m;
        }

        /// <summary>Facheiro: feixe de hastes finas e altas, ramificando desde baixo, nenhuma dominante.</summary>
        static Malha Facheiro(int seed, int lod)
        {
            var g = new Rng(seed); var m = new Malha();
            Coluna(m, Vector3.zero, Vector3.zero, 4.7f, 0.085f, lod, Cor.Facheiro, 6, 0f);
            for (int i = 0; i < 9; i++)
            {
                Vector3 d = Quaternion.Euler(0f, i * 80f + F(g, -18f, 18f), 0f) * Vector3.forward;
                float nasce = F(g, 0.35f, 2.1f);
                Vector3 cot = d * F(g, 0.16f, 0.55f) + Vector3.up * (nasce + 0.4f);
                Coluna(m, Vector3.up * nasce, cot, F(g, 3.1f, 5.6f), 0.06f, lod, Cor.Facheiro, 6);
            }
            return m;
        }

        static Malha XiqueXique(int seed, int lod)
        {
            var g = new Rng(seed); var m = new Malha(); int n = 12;
            for (int i = 0; i < n; i++)
            {
                // deita no chão e depois sobe em curva
                Vector3 d = Quaternion.Euler(0f, i * 360f / n + F(g, -18f, 18f), 0f) * Vector3.forward;
                float fora = F(g, 0.35f, 0.95f), alto = F(g, 0.45f, 1.05f);
                Vector3 s = Quaternion.Euler(0f, 90f, 0f) * d * F(g, -0.12f, 0.12f);
                var p = new List<Vector3> { d * 0.05f + Vector3.down * 0.05f, d * fora * 0.5f + Vector3.up * 0.06f, d * fora * 0.85f + s * 0.4f + Vector3.up * alto * 0.2f, d * fora + s + Vector3.up * alto * 0.55f, d * fora * 0.97f + s * 1.3f + Vector3.up * alto };
                var r = new List<float> { 0.05f, 0.062f, 0.065f, 0.062f, 0.03f };
                if (lod > 0) { p.RemoveAt(3); r.RemoveAt(3); p.RemoveAt(1); r.RemoveAt(1); }
                m.Tubo(p, r, lod == 0 ? 8 : 3, Cor.XiqueXique, 0.1f, 1f, lod == 0 ? 0.25f : 0f, lod == 0);
            }
            return m;
        }

        static Malha CoroaDeFrade()
        {
            var m = new Malha();
            m.Tubo(new[] { new Vector3(0, -0.05f, 0), new Vector3(0, 0.1f, 0), new Vector3(0, 0.21f, 0), new Vector3(0, 0.25f, 0) }, new[] { 0.12f, 0.18f, 0.13f, 0.05f }, 12, Cor.Coroa, 0.1f, 1f, 0.2f);
            m.Tubo(new[] { new Vector3(0, 0.2f, 0), new Vector3(0, 0.3f, 0) }, new[] { 0.06f, 0.055f }, 6, Cor.CoroaTopo, 0f, 1f);
            return m;
        }

        static Malha Macambira(int seed)
        {
            var g = new Rng(seed); var m = new Malha();
            for (int i = 0; i < 16; i++)
            {
                float giro = i * 137.5f, abre = Mathf.Lerp(20f, 72f, i / 15f), c = F(g, 0.45f, 0.7f);
                Vector3 d = Dir(g, abre, giro), d2 = Dir(g, abre + 30f, giro);
                m.Lamina(d * 0.03f, d * c * 0.55f, d * c * 0.55f + d2 * c * 0.5f, 0.028f, Cor.Macambira);
            }
            return m;
        }

        static Malha TufoDeCapim(int seed)
        {
            var g = new Rng(seed); var m = new Malha();
            for (int i = 0; i < 11; i++)
            {
                Vector3 d = Dir(g, F(g, 8f, 48f), i * 360f / 11f + F(g, -20f, 20f));
                Vector3 a = new Vector3(d.x, 0f, d.z) * 0.08f;
                m.Fio(a, a + d * F(g, 0.22f, 0.42f), 0.011f, Cor.Capim);
            }
            return m;
        }

        static Malha GalhoCaido(int seed, int lod)
        {
            var g = new Rng(seed); var ramos = new List<Ramo>();
            Crescer(g, ramos, new Vector3(-0.8f, 0.05f, 0f), new Vector3(1f, 0.02f, 0.1f).normalized, 1.5f, 0.045f, 0, 3, 2, 0.16f, -0.02f, 38f);
            foreach (var r in ramos) for (int i = 0; i < r.p.Count; i++) { var q = r.p[i]; q.y = Mathf.Clamp(q.y - 0.03f, 0f, 0.38f); r.p[i] = q; }
            var m = new Malha(); Desenhar(m, ramos, lod, Cor.GalhoNoChao, 3);
            return m;
        }

        // ------------------------------------------------------------------ assets

        public static void CriarTudo(CaatingaSecaConfig c)
        {
            foreach (var p in new[] { Pasta, PastaMalhas, PastaPrefabs }) if (!AssetDatabase.IsValidFolder(p)) { Directory.CreateDirectory(p); AssetDatabase.Refresh(); }
            var mat = CriarMaterial();

            var jurema = new[] { Jurema(11), Jurema(27), Jurema(63) };
            System.Func<int, Malha> Jurema(int s) => lod => Mata(s, lod, Cor.GalhoCinza, 6, 1.3f, 0.034f, 3, 3, 0.6f, 0.1f, 52f, 46f);
            var arbusto = new[] { Arbusto(5), Arbusto(18), Arbusto(33) };
            System.Func<int, Malha> Arbusto(int s) => lod => Mata(s, lod, Cor.GalhoMarrom, 6, 0.68f, 0.018f, 3, 3, 0.62f, 0.12f, 50f, 58f);
            var catingueira = new[] { Catingueira(3), Catingueira(44) };
            System.Func<int, Malha> Catingueira(int s) => lod => Mata(s, lod, Cor.GalhoCinza, 2, 1.9f, 0.1f, 4, 3, 0.5f, 0.12f, 44f, 26f); // sem folhas: estiagem

            var e = new Dictionary<string, List<GameObject>>
            {
                ["Umbuzeiro"] = new List<GameObject> { Prefab(c, mat, "Umbuzeiro_01", 0, lod => Umbuzeiro(8, lod), 0.24f, 1.8f) },
                ["Catingueira"] = new List<GameObject> { Prefab(c, mat, "Catingueira_01", 0, catingueira[0], 0.18f, 2f, 0), Prefab(c, mat, "Catingueira_02", 0, catingueira[1], 0.18f, 2f, 2) },
                ["Mandacaru"] = new List<GameObject> { Prefab(c, mat, "Mandacaru_01", 0, lod => Mandacaru(2, lod, 4.6f, 8), 0.2f, 3f, 0), Prefab(c, mat, "Mandacaru_02", 0, lod => Mandacaru(9, lod, 3.5f, 6), 0.2f, 2.4f, 2) },
                ["Facheiro"] = new List<GameObject> { Prefab(c, mat, "Facheiro_01", 0, lod => Facheiro(4, lod), 0.22f, 4.5f) },
                ["Jurema"] = new List<GameObject> { Prefab(c, mat, "Jurema_01", 1, jurema[0], 0f, 0f, 1), Prefab(c, mat, "Jurema_02", 1, jurema[1], 0f, 0f, 2), Prefab(c, mat, "Jurema_03", 1, jurema[2], 0f, 0f, 0) },
                ["ArbustoSeco"] = new List<GameObject> { Prefab(c, mat, "ArbustoSeco_01", 1, arbusto[0], 0f, 0f, 1), Prefab(c, mat, "ArbustoSeco_02", 1, arbusto[1], 0f, 0f, 2), Prefab(c, mat, "ArbustoSeco_03", 1, arbusto[2], 0f, 0f, 0) },
                ["XiqueXique"] = new List<GameObject> { Prefab(c, mat, "XiqueXique_01", 2, lod => XiqueXique(6, lod), 0f, 0f, 0), Prefab(c, mat, "XiqueXique_02", 2, lod => XiqueXique(21, lod), 0f, 0f, 2) },
                ["Macambira"] = new List<GameObject> { Prefab(c, mat, "Macambira_01", 3, lod => Macambira(7), 0f, 0f) },
                ["CoroaDeFrade"] = new List<GameObject> { Prefab(c, mat, "CoroaDeFrade_01", 3, lod => CoroaDeFrade(), 0f, 0f) },
                ["GalhoCaido"] = new List<GameObject> { Prefab(c, mat, "GalhoCaido_01", 3, lod => GalhoCaido(13, lod), 0f, 0f) },
            };
            foreach (var esp in c.especies) if (e.TryGetValue(esp.nome, out var lista)) esp.prefabs = lista;

            // Capim: um só renderer, sem LODGroup nem sombra (é desenhado pelo terreno)
            tom = 1;
            var capim = new GameObject("CapimSeco_Tufo");
            capim.AddComponent<MeshFilter>().sharedMesh = SalvarMalha(TufoDeCapim(3).Criar("CapimSeco_Tufo"));
            var mr = capim.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off;
            c.capim = PrefabUtility.SaveAsPrefabAsset(capim, $"{PastaPrefabs}/CapimSeco_Tufo.prefab");
            Object.DestroyImmediate(capim);
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
        }

        static Malha Umbuzeiro(int seed, int lod)
        {
            // tronco curto e grosso, copa baixa e larga em guarda-chuva
            var g = new Rng(seed); var ramos = new List<Ramo>();
            var tronco = new Ramo { nivel = 0 };
            tronco.p.AddRange(new[] { new Vector3(0, -0.2f, 0), new Vector3(0.06f, 0.5f, 0.03f), new Vector3(-0.03f, 1f, 0.06f), new Vector3(0.05f, 1.45f, 0f) });
            tronco.r.AddRange(new[] { 0.34f, 0.25f, 0.23f, 0.24f });
            ramos.Add(tronco);
            for (int i = 0; i < 7; i++)
            {
                int antes = ramos.Count;
                Crescer(g, ramos, tronco.p[3] + Vector3.down * F(g, 0.05f, 0.35f), Dir(g, F(g, 48f, 66f), i * 360f / 7f + F(g, -18f, 18f)), F(g, 1.5f, 1.95f), 0.11f, 1, 4, 3, 0.28f, 0f, 36f);
            }
            // achata a copa
            foreach (var r in ramos) for (int i = 0; i < r.p.Count; i++) { var q = r.p[i]; if (q.y > 2.2f) q.y = 2.2f + (q.y - 2.2f) * 0.55f; if (r.nivel > 0) q.y = Mathf.Max(q.y, 1.15f); r.p[i] = q; }
            var m = new Malha(); Desenhar(m, ramos, lod, Cor.Umbuzeiro, 4);
            return m;
        }

        static Material CriarMaterial()
        {
            string png = Pasta + "/CaatingaSeca_Paleta.png", mat = Pasta + "/CaatingaSeca.mat";
            const int w = 32, linha = 4;
            int linhas = Paleta.Length * Tons.Length;
            var tex = new Texture2D(w, linha * linhas, TextureFormat.RGB24, false);
            for (int y = 0; y < tex.height; y++) for (int x = 0; x < w; x++) tex.SetPixel(x, y, CorDaPaleta(y / linha, x / (w - 1f)));
            File.WriteAllBytes(png, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(png);
            var imp = (TextureImporter)AssetImporter.GetAtPath(png);
            imp.npotScale = TextureImporterNPOTScale.None; imp.mipmapEnabled = false; imp.wrapMode = TextureWrapMode.Clamp;
            imp.textureCompression = TextureImporterCompression.Uncompressed; imp.SaveAndReimport();

            var m = AssetDatabase.LoadAssetAtPath<Material>(mat);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, mat); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(png));
            m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", 0.08f); m.SetFloat("_Metallic", 0f);
            m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Mesh SalvarMalha(Mesh nova)
        {
            string caminho = $"{PastaMalhas}/{nova.name}.asset";
            var velha = AssetDatabase.LoadAssetAtPath<Mesh>(caminho);
            if (velha == null) { AssetDatabase.CreateAsset(nova, caminho); return nova; }
            // Reescreve o mesmo asset (mantém o GUID e as referências); Clear + Upload manda a malha nova para a GPU
            velha.Clear();
            velha.SetVertices(nova.vertices); velha.SetUVs(0, nova.uv); velha.SetTriangles(nova.triangles, 0);
            velha.RecalculateNormals(); velha.RecalculateBounds(); velha.UploadMeshData(false);
            EditorUtility.SetDirty(velha); Object.DestroyImmediate(nova);
            return velha;
        }

        // porte: 0 = grande (3 LODs + colisor no tronco), 1 = arbusto (3 LODs), 2 = média (2 LODs), 3 = pequena (1 LOD)
        static GameObject Prefab(CaatingaSecaConfig c, Material mat, string nome, int porte, System.Func<int, Malha> criar, float raioTronco, float alturaTronco, int tomDaPlanta = 1)
        {
            tom = tomDaPlanta;
            var raiz = new GameObject(nome);
            int n = porte <= 1 ? 3 : porte == 2 ? 2 : 1;
            Vector3 dist = porte == 0 ? c.lodGrande : c.lodArbusto;
            var lods = new LOD[n]; var rs = new Renderer[n];
            for (int i = 0; i < n; i++)
            {
                var filho = new GameObject(nome + "_LOD" + i); filho.transform.SetParent(raiz.transform, false);
                filho.AddComponent<MeshFilter>().sharedMesh = SalvarMalha(criar(i).Criar(nome + "_LOD" + i));
                var r = filho.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
                int sombra = porte == 0 ? c.sombraGrande : porte == 1 ? c.sombraArbusto : 0;
                r.shadowCastingMode = i < sombra ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.lightProbeUsage = LightProbeUsage.BlendProbes; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                rs[i] = r;
            }
            var grupo = raiz.AddComponent<LODGroup>();
            for (int i = 0; i < n; i++) lods[i] = new LOD(0.5f - i * 0.1f, new[] { rs[i] });
            grupo.SetLODs(lods); grupo.RecalculateBounds();
            for (int i = 0; i < n; i++)
            {
                float d = i == n - 1 ? (porte == 3 ? c.cortePequena : porte == 2 ? c.cortePequena * 1.6f : dist.z) : i == 0 ? dist.x : dist.y;
                // tamanho na tela (0..1) naquela distância, já contando o LOD Bias da qualidade atual
                lods[i].screenRelativeTransitionHeight = Mathf.Min(0.95f - i * 0.05f, grupo.size * QualitySettings.lodBias / (2f * d * Mathf.Tan(c.campoDeVisao * 0.5f * Mathf.Deg2Rad)));
            }
            grupo.SetLODs(lods); grupo.fadeMode = LODFadeMode.None;
            if (raioTronco > 0f)
            {
                var col = raiz.AddComponent<CapsuleCollider>();
                col.radius = raioTronco; col.height = alturaTronco; col.center = Vector3.up * alturaTronco * 0.5f;
            }
            // Sem BatchingStatic: o static batching tiraria as plantas do GPU Resident Drawer
            foreach (var t in raiz.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.OccludeeStatic);
            var prefab = PrefabUtility.SaveAsPrefabAsset(raiz, $"{PastaPrefabs}/{nome}.prefab");
            Object.DestroyImmediate(raiz);
            return prefab;
        }
    }
}
