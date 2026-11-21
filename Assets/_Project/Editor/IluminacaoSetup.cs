using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace BackcountryBullet.EditorTools
{
    /// <summary>
    /// Monta a iluminação da Caatinga em três períodos (Manhã, Tarde, Noite) que funcionam DENTRO DO JOGO
    /// (componente IluminacaoDoJogo no objeto "Iluminacao"):
    ///  - os três céus (gerados por código), o Global Volume e o sol;
    ///  - as luzes da noite (Iluminacao_Noite): torre como ponto central (luzes de baixo, topo, feixes) e neon no datacenter;
    ///  - os POSTES de luz cyberpunk ao longo da estrada e no pátio do datacenter (acendem à noite);
    ///  - a opção "Iluminação" na aba Imagem das Configurações (menu principal e pausa).
    /// Trocar no Editor: selecione "Iluminacao" e use os botões, ou o menu BackCountry → Iluminacao.
    /// A NOITE é o padrão.
    /// </summary>
    [InitializeOnLoad]
    public static class IluminacaoSetup
    {
        const string CaminhoCena = "Assets/_Project/Scenes/Caatinga.unity";
        const string CenaMenu = "Assets/Scenes/MenuPrincipal.unity";
        const string PrefabTelas = "Assets/UI/Telas/Resources/TelasDoJogo.prefab";
        const string ChaveSistema = "BackCountry.Iluminacao.Sistema.v1";
        const string ChaveMenu = "BackCountry.Iluminacao.OpcaoNoMenu.v1";
        const string RaizNoite = "Iluminacao_Noite", RaizPostes = "Postes_Estrada";
        const string PastaMat = "Assets/_Project/Environment/Materials";
        const string PastaTex = "Assets/_Project/Environment/Textures";
        const string PrefabTorre = "Assets/_Project/Environment/Prefabs/Torre_NimbusCorp.prefab";
        const string PastaPoste = "Assets/_Project/Environment/Cenario/Industria_Poste";
        const string PrefabPoste = "Assets/_Project/Environment/Prefabs/Cenario/Cenario_Industria_Poste.prefab";

        static readonly Color Ciano = new Color(0.2f, 0.9f, 1f), Magenta = new Color(1f, 0.25f, 0.85f), Roxo = new Color(0.55f, 0.3f, 1f);

        static IluminacaoSetup()
        {
            EditorApplication.delayCall += TentarAuto;
            EditorApplication.playModeStateChanged += e => { if (e == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += TentarAuto; };
        }

        // Uma vez: monta o sistema na Caatinga (com a NOITE) e põe a opção no menu do jogo. Nunca durante o Play.
        static void TentarAuto()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorPrefs.GetBool(ChaveMenu, false) && AdicionarOpcaoNoMenu()) EditorPrefs.SetBool(ChaveMenu, true);
            if (EditorPrefs.GetBool(ChaveSistema, false))
            {
                // v2: postes mais fortes, halo, noite mais clara (refaz os valores dos períodos e reaplica o padrão)
                const string chaveV2 = "BackCountry.Iluminacao.Sistema.v2";
                var cenaV2 = SceneManager.GetActiveScene();
                if (EditorPrefs.GetBool(chaveV2, false) || cenaV2.path != CaminhoCena) return;
                bool sujaV2 = cenaV2.isDirty;
                AtualizarPrefabDoPoste();
                var c2 = Configurar(cenaV2);
                if (c2 == null) return;
                c2.Aplicar(c2.padrao);
                EditorSceneManager.MarkSceneDirty(cenaV2);
                AssetDatabase.SaveAssets();
                if (!sujaV2) EditorSceneManager.SaveScene(cenaV2);
                EditorPrefs.SetBool(chaveV2, true);
                Debug.Log("Iluminação: postes mais fortes (com halo) e noite mais clara aplicados.");
                return;
            }
            var ativa = SceneManager.GetActiveScene();
            if (ativa.path != CaminhoCena) return;
            bool estavaSuja = ativa.isDirty;
            var comp = Configurar(ativa, refazer: true); // refaz as luzes da noite (agora elas ligam e desligam sozinhas)
            if (comp == null) return;
            comp.padrao = IluminacaoDoJogo.Periodo.Noite;
            comp.Aplicar(IluminacaoDoJogo.Periodo.Noite);
            EditorSceneManager.MarkSceneDirty(ativa);
            AssetDatabase.SaveAssets();
            if (!estavaSuja) EditorSceneManager.SaveScene(ativa);
            EditorPrefs.SetBool(ChaveSistema, true);
            Debug.Log("Iluminação: sistema montado (Manhã, Tarde, Noite) e a NOITE aplicada como padrão.");
        }

        // ---------- menu ----------

        [MenuItem("BackCountry/Iluminacao/Manha", false, 1)] static void MenuManha() => Aplicar(IluminacaoDoJogo.Periodo.Manha);
        [MenuItem("BackCountry/Iluminacao/Tarde", false, 2)] static void MenuTarde() => Aplicar(IluminacaoDoJogo.Periodo.Tarde);
        [MenuItem("BackCountry/Iluminacao/Noite", false, 3)] static void MenuNoite() => Aplicar(IluminacaoDoJogo.Periodo.Noite);
        [MenuItem("BackCountry/Iluminacao/Remontar postes e luzes da noite", false, 20)]
        static void MenuRemontar() { if (Preparar(out var cena)) { Configurar(cena, refazer: true)?.Aplicar(IluminacaoDoJogo.Escolhido); EditorSceneManager.MarkSceneDirty(cena); } }
        [MenuItem("BackCountry/Iluminacao/Colocar a opcao no menu do jogo", false, 21)]
        static void MenuOpcao() => AdicionarOpcaoNoMenu();
        [MenuItem("Tools/Backcountry Bullet/Iluminacao: Manha")] static void MenuManha2() => MenuManha();
        [MenuItem("Tools/Backcountry Bullet/Iluminacao: Tarde")] static void MenuTarde2() => MenuTarde();
        [MenuItem("Tools/Backcountry Bullet/Iluminacao: Noite")] static void MenuNoite2() => MenuNoite();

        /// <summary>Troca a cena para um período (e ele vira o padrão de quem ainda não escolheu no menu do jogo).</summary>
        public static void Aplicar(IluminacaoDoJogo.Periodo p)
        {
            if (!Preparar(out var cena)) return;
            var comp = Configurar(cena);
            if (comp == null) return;
            Undo.RecordObject(comp, "Iluminação");
            comp.padrao = p;
            comp.Aplicar(p);
            EditorUtility.SetDirty(comp);
            EditorSceneManager.MarkSceneDirty(cena);
            AssetDatabase.SaveAssets();
            Debug.Log($"Iluminação: {p}. Salve a cena com Ctrl+S.");
        }

        /// <summary>Atualiza os valores dos três períodos no objeto Iluminacao e reaplica o período padrão.
        /// A névoa termina perto dos 500 m: a câmera do jogador não desenha nada além disso (corta sem "parede").</summary>
        public static void ReaplicarPeriodos(Scene cena)
        {
            var comp = Configurar(cena);
            if (comp == null) return;
            comp.Aplicar(comp.padrao);
            EditorUtility.SetDirty(comp);
        }

        static bool Preparar(out Scene cena)
        {
            cena = default;
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Iluminação: saia do Play para trocar (no jogo, use Configurações → Imagem)."); return false; }
            cena = SceneManager.GetSceneByPath(CaminhoCena);
            if (!cena.isLoaded)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
                cena = EditorSceneManager.OpenScene(CaminhoCena, OpenSceneMode.Single);
            }
            SceneManager.SetActiveScene(cena);
            return true;
        }

        // =====================================================================
        // Montagem
        // =====================================================================

        /// <summary>Garante céus, volume, sol, luzes da noite, postes e o componente com os três períodos.</summary>
        static IluminacaoDoJogo Configurar(Scene cena, bool refazer = false)
        {
            // sol, Global Volume (com Color Adjustments, White Balance, Bloom, Vignette) e câmera
            CaatingaAtmosphereSetup.Apply();
            var (ceuManha, ceuTarde, ceuNoite) = GarantirCeus();

            if (refazer || Achar(cena, RaizNoite) == null) MontarLuzesDaNoite(cena);
            if (refazer || Achar(cena, RaizPostes) == null) MontarPostes(cena);

            // objeto de controle (limpa o componente antigo, se tiver ficado "faltando")
            var go = cena.GetRootGameObjects().FirstOrDefault(g => g.name == "Iluminacao");
            if (go == null) { go = new GameObject("Iluminacao"); SceneManager.MoveGameObjectToScene(go, cena); go.transform.SetAsFirstSibling(); }
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
            var comp = go.GetComponent<IluminacaoDoJogo>();
            if (comp == null) comp = go.AddComponent<IluminacaoDoJogo>();
            Undo.RecordObject(comp, "Iluminação");
            comp.sol = CaatingaAtmosphereSetup.FindSun();
            comp.volume = Object.FindObjectsByType<Volume>().FirstOrDefault(v => v.isGlobal && v.gameObject.scene == cena);
            PreencherPeriodos(comp, ceuManha, ceuTarde, ceuNoite);
            EditorUtility.SetDirty(comp);
            return comp;
        }

        static void PreencherPeriodos(IluminacaoDoJogo c, Material ceuManha, Material ceuTarde, Material ceuNoite)
        {
            c.manha = new IluminacaoDoJogo.Ajuste
            {
                rotacaoDoSol = new Vector3(32f, 250f, 0f), corDoSol = new Color(1f, 0.94f, 0.84f), intensidadeDoSol = 2.2f, forcaDaSombra = 0.75f,
                ceu = ceuManha,
                ambienteCeu = new Color(0.66f, 0.75f, 0.88f), ambienteHorizonte = new Color(0.68f, 0.68f, 0.64f), ambienteChao = new Color(0.46f, 0.38f, 0.32f),
                nevoa = new Color(0.72f, 0.8f, 0.9f), nevoaInicio = 110f, nevoaFim = 520f,
                exposicao = 0.25f, contraste = 8f, saturacao = -4f, filtro = Color.white, temperatura = -2f, tom = 0f,
                bloomLimiar = 1.1f, bloomIntensidade = 0.2f, vinheta = 0.12f,
                luzesNoturnas = false, brilhoDaFachada = Color.white * 0.36f,
            };
            c.tarde = new IluminacaoDoJogo.Ajuste
            {
                rotacaoDoSol = new Vector3(22f, 65f, 0f), corDoSol = new Color(1f, 0.78f, 0.56f), intensidadeDoSol = 2.6f, forcaDaSombra = 0.75f,
                ceu = ceuTarde,
                ambienteCeu = new Color(0.72f, 0.74f, 0.88f), ambienteHorizonte = new Color(0.95f, 0.76f, 0.6f), ambienteChao = new Color(0.55f, 0.43f, 0.35f),
                nevoa = new Color(0.95f, 0.8f, 0.66f), nevoaInicio = 120f, nevoaFim = 520f,
                exposicao = 0.45f, contraste = 6f, saturacao = 4f, filtro = new Color(1.03f, 0.99f, 0.94f), temperatura = 12f, tom = 4f,
                bloomLimiar = 1f, bloomIntensidade = 0.35f, vinheta = 0.12f,
                luzesNoturnas = false, brilhoDaFachada = Color.white * 0.36f,
            };
            // noite mais clara que a primeira versão: luar mais forte, ambiente mais alto e mais exposição
            c.noite = new IluminacaoDoJogo.Ajuste
            {
                rotacaoDoSol = new Vector3(38f, 215f, 0f), corDoSol = new Color(0.62f, 0.72f, 0.98f), intensidadeDoSol = 1.15f, forcaDaSombra = 0.55f,
                ceu = ceuNoite,
                ambienteCeu = new Color(0.42f, 0.44f, 0.7f), ambienteHorizonte = new Color(0.46f, 0.34f, 0.6f), ambienteChao = new Color(0.22f, 0.18f, 0.25f),
                nevoa = new Color(0.17f, 0.14f, 0.3f), nevoaInicio = 70f, nevoaFim = 460f,
                exposicao = 1.0f, contraste = 14f, saturacao = 18f, filtro = new Color(0.95f, 0.97f, 1.06f), temperatura = -16f, tom = 8f,
                bloomLimiar = 0.75f, bloomIntensidade = 1.3f, vinheta = 0.18f,
                luzesNoturnas = true, brilhoDaFachada = new Color(0.45f, 1.05f, 1.5f) * 1.3f,
            };
        }

        static (Material manha, Material tarde, Material noite) GarantirCeus()
        {
            Material Ceu(string nome, string tex, System.Func<Texture2D> gerar, float exposicao)
            {
                string caminho = $"{PastaMat}/{nome}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(caminho);
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(tex) ?? gerar();
                if (m == null) { m = new Material(Shader.Find("Skybox/Panoramic")) { name = nome }; AssetDatabase.CreateAsset(m, caminho); }
                m.shader = Shader.Find("Skybox/Panoramic");
                m.SetTexture("_MainTex", t);
                m.SetFloat("_Mapping", 1f); m.SetFloat("_ImageType", 0f); m.SetFloat("_Exposure", exposicao); m.SetFloat("_Rotation", 0f);
                m.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f));
                EditorUtility.SetDirty(m);
                return m;
            }
            var manha = Ceu("M_Ceu_Caatinga", CaatingaAtmosphereSetup.SkyTexturePath,
                () => CaatingaAtmosphereSetup.BuildCloudSky(CaatingaAtmosphereSetup.SkyTexturePath, 2048, 1024, 31), 1f);
            var tarde = Ceu("M_Ceu_Tardezinha", CaatingaAtmosphereSetup.SkyTardeTexturePath,
                () => CaatingaAtmosphereSetup.BuildCloudSky(CaatingaAtmosphereSetup.SkyTardeTexturePath, 2048, 1024, 31,
                    zenith: new Color(0.4f, 0.52f, 0.78f), horizon: new Color(1f, 0.76f, 0.52f), ground: new Color(0.55f, 0.45f, 0.38f),
                    cloudLit: new Color(1f, 0.88f, 0.72f), cloudDark: new Color(0.78f, 0.62f, 0.62f)), 1.2f);
            string texNoite = $"{PastaTex}/T_Ceu_Noite.png";
            var noite = Ceu("M_Ceu_Noite", texNoite,
                () => CaatingaAtmosphereSetup.BuildCloudSky(texNoite, 2048, 1024, 31,
                    zenith: new Color(0.02f, 0.03f, 0.08f), horizon: new Color(0.2f, 0.11f, 0.3f), ground: new Color(0.06f, 0.05f, 0.07f),
                    cloudLit: new Color(0.36f, 0.24f, 0.46f), cloudDark: new Color(0.09f, 0.08f, 0.16f), estrelas: 2600, coberturaDeNuvem: 0.6f), 1.15f);
            return (manha, tarde, noite);
        }

        // ---------- luzes da noite: a torre e o datacenter ----------

        static void MontarLuzesDaNoite(Scene cena)
        {
            var velha = Achar(cena, RaizNoite);
            if (velha != null) Undo.DestroyObjectImmediate(velha);
            var raiz = new GameObject(RaizNoite);
            SceneManager.MoveGameObjectToScene(raiz, cena);
            raiz.AddComponent<LuzNoturna>(); // liga só à noite
            Undo.RegisterCreatedObjectUndo(raiz, "Noite");
            int n = 0;

            var torre = Achar(cena, "Torre_NimbusCorp");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabTorre);
            if (torre != null && prefab != null)
            {
                var b = VilaSetup.LimitesDoPrefab(prefab);
                var t = torre.transform;
                Vector3 L(float x, float y, float z) => t.TransformPoint(new Vector3(x, y, z));
                float hx = b.extents.x, hz = b.extents.z, topo = b.max.y;
                Vector3 centro = L(b.center.x, 0f, b.center.z);
                var quinas = new[] { (1, 1), (-1, 1), (1, -1), (-1, -1) };
                for (int i = 0; i < quinas.Length; i++)
                {
                    var (sx, sz) = quinas[i];
                    Vector3 p = L(b.center.x + sx * (hx + 3f), 0.5f, b.center.z + sz * (hz + 3f));
                    Spot(raiz, $"Torre_LuzDeBaixo_{i}", p, centro + Vector3.up * topo * 0.55f, i % 2 == 0 ? Ciano : Magenta, 60f, 140f, 38f); n++;
                }
                foreach (var (alt, cor) in new[] { (12f, Ciano), (45f, Roxo), (80f, Magenta) })
                {
                    Ponto(raiz, $"Torre_Brilho_{alt:0}_Frente", L(b.center.x, alt, b.min.z - 4f), cor, 9f, 45f); n++;
                    Ponto(raiz, $"Torre_Brilho_{alt:0}_Tras", L(b.center.x, alt, b.max.z + 4f), cor, 9f, 45f); n++;
                }
                Ponto(raiz, "Torre_Patio", L(b.center.x, 6f, b.min.z - 18f), Ciano, 7f, 38f); n++;
                Vector3 alto = L(b.center.x, topo + 1.5f, b.center.z);
                Ponto(raiz, "Torre_Topo", alto, new Color(1f, 0.15f, 0.2f), 10f, 60f); n++;
                Objeto(raiz, "Torre_Topo_Lampada", PrimitiveType.Sphere, alto, Quaternion.identity, Vector3.one * 2.2f, Mat("NOITE_LuzVermelha", new Color(1f, 0.15f, 0.2f), 6f, 1f));
                var feixe = Mat("NOITE_Feixe", Ciano, 2.2f, 0.12f);
                foreach (var (nome, inclinacao) in new[] { ("Torre_Feixe_A", new Vector3(10f, 0f, 8f)), ("Torre_Feixe_B", new Vector3(-9f, 0f, -12f)) })
                {
                    var giro = Quaternion.Euler(inclinacao);
                    Objeto(raiz, nome, PrimitiveType.Cylinder, alto + giro * Vector3.up * 160f, giro, new Vector3(2.4f, 160f, 2.4f), feixe);
                }
            }

            var dc = Achar(cena, "Datacenter_Industria");
            if (dc != null)
            {
                int k = 0;
                foreach (Transform t in dc.transform)
                {
                    var rs = t.GetComponentsInChildren<Renderer>();
                    if (rs.Length == 0) continue;
                    var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    string nome = t.name;
                    if (nome.StartsWith("Industria_Predio"))
                    {
                        for (int j = -1; j <= 1; j++)
                        {
                            Vector3 ao = b.extents.x > b.extents.z ? new Vector3(b.extents.x * 0.6f * j, 0f, 0f) : new Vector3(0f, 0f, b.extents.z * 0.6f * j);
                            Ponto(raiz, $"Predio_Telhado_{k}_{j + 1}", b.center + ao + Vector3.up * (b.extents.y + 2f), Magenta, 5f, 26f); n++;
                        }
                        Ponto(raiz, $"Predio_Chao_{k}", new Vector3(b.center.x, b.min.y + 2f, b.center.z), Ciano, 4f, 30f); n++;
                    }
                    else if (nome.StartsWith("Industria_Portal")) { Ponto(raiz, $"Portal_{k}", b.center, Ciano, 8f, 28f); n++; }
                    else if (nome.StartsWith("Industria_Tanque") && k % 2 == 0)
                    { Ponto(raiz, $"Tanque_{k}", new Vector3(b.center.x, b.max.y + 0.8f, b.center.z), k % 4 == 0 ? Roxo : Ciano, 3f, 14f); n++; }
                    k++;
                }
            }

            var bar = Achar(cena, "Bar_ZeFerrugem");
            if (bar != null) { var b = Limites(bar); Ponto(raiz, "Bar_Fachada", b.center + Vector3.up * (b.extents.y + 1.5f), new Color(1f, 0.75f, 0.45f), 3f, 18f); n++; }
            var parque = Achar(cena, "Parque_Vila");
            if (parque != null) { var b = Limites(parque); Ponto(raiz, "Parque_Poste", b.center + Vector3.up * 6f, new Color(1f, 0.7f, 0.4f), 3f, 26f); n++; }
            Debug.Log($"Iluminação: {n} luzes da noite em {RaizNoite}.");
        }

        // ---------- postes ----------

        static GameObject GarantirPrefabDoPoste()
        {
            var existente = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPoste);
            if (existente != null) return existente;
            var fbx = TorreEArenaSetup.ImportarModelo(PastaPoste, "Industria_Poste");
            if (fbx == null) return null;
            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPoste));
            var raiz = new GameObject("Cenario_Industria_Poste");
            var modelo = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            modelo.transform.SetParent(raiz.transform, false);
            foreach (var tr in modelo.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(tr.gameObject, StaticEditorFlags.BatchingStatic);

            // a luz sai de baixo das cabeças do poste (a parte com o material POSTE_Luz)
            Vector3 lampada = new Vector3(0f, 6.2f, 0f);
            foreach (var mr in modelo.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                int i = System.Array.FindIndex(mr.sharedMaterials, m => m != null && m.name == "POSTE_Luz");
                if (i < 0 || i >= mf.sharedMesh.subMeshCount) continue;
                var sb = mf.sharedMesh.GetSubMesh(i).bounds;
                lampada = mf.transform.TransformPoint(new Vector3(sb.center.x, sb.min.y, sb.center.z));
            }
            var luz = new GameObject("Luz_Do_Poste");
            luz.transform.SetParent(raiz.transform, false);
            luz.transform.localPosition = lampada - Vector3.up * 0.2f;
            luz.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // para baixo
            var l = luz.AddComponent<Light>();
            l.type = LightType.Spot; l.shadows = LightShadows.None;
            luz.AddComponent<LuzNoturna>();
            AjustarLuzesDoPoste(raiz.transform);
            var salvo = PrefabUtility.SaveAsPrefabAsset(raiz, PrefabPoste);
            Object.DestroyImmediate(raiz);
            return salvo;
        }

        /// <summary>Luz do poste forte (cone para baixo) + halo ciano em volta da cabeça, e a lâmpada brilhando mais.</summary>
        static void AjustarLuzesDoPoste(Transform raiz)
        {
            var luz = raiz.Find("Luz_Do_Poste");
            if (luz == null) return;
            var l = luz.GetComponent<Light>();
            l.type = LightType.Spot; l.color = new Color(0.62f, 0.92f, 1f);
            l.intensity = 24f; l.range = 30f; l.spotAngle = 135f; l.innerSpotAngle = 70f;
            var halo = raiz.Find("Halo_Do_Poste");
            if (halo == null)
            {
                halo = new GameObject("Halo_Do_Poste").transform;
                halo.SetParent(raiz, false);
                halo.gameObject.AddComponent<LuzNoturna>();
                halo.gameObject.AddComponent<Light>();
            }
            halo.localPosition = luz.localPosition + Vector3.up * 0.4f;
            var h = halo.GetComponent<Light>();
            h.type = LightType.Point; h.color = new Color(0.3f, 0.95f, 1f); h.intensity = 6f; h.range = 11f; h.shadows = LightShadows.None;
            var lampada = AssetDatabase.LoadAssetAtPath<Material>(PastaPoste + "/Materiais/POSTE_Luz.mat");
            if (lampada != null) { lampada.SetColor("_EmissionColor", new Color(0.55f, 0.95f, 1f) * 10f); EditorUtility.SetDirty(lampada); }
        }

        /// <summary>Postes que já existem: deixa a luz mais forte (edita o prefab; os postes da cena acompanham).</summary>
        static void AtualizarPrefabDoPoste()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPoste) == null) return;
            var raiz = PrefabUtility.LoadPrefabContents(PrefabPoste);
            try { AjustarLuzesDoPoste(raiz.transform); PrefabUtility.SaveAsPrefabAsset(raiz, PrefabPoste); }
            finally { PrefabUtility.UnloadPrefabContents(raiz); }
        }

        static void MontarPostes(Scene cena)
        {
            var prefab = GarantirPrefabDoPoste();
            if (prefab == null) { Debug.LogWarning("Iluminação: não achei o modelo do poste em " + PastaPoste); return; }
            var velho = Achar(cena, RaizPostes);
            if (velho != null) Undo.DestroyObjectImmediate(velho);
            var raiz = new GameObject(RaizPostes);
            SceneManager.MoveGameObjectToScene(raiz, cena);
            Undo.RegisterCreatedObjectUndo(raiz, "Postes");

            var layout = Achar(cena, CaatingaLayoutSettings.LayoutRootName);
            var estrada = layout != null ? layout.transform.Find(CaatingaLayoutSettings.EstradaName) : null;
            var pts = RoadPath.Sample(RoadPath.GetControlPoints(estrada), 0.5f);
            var terreno = Object.FindObjectsByType<Terrain>().FirstOrDefault(t => t.gameObject.scene == cena);
            if (pts.Count < 2 || terreno == null) return;
            var acum = new List<float> { 0f };
            for (int i = 1; i < pts.Count; i++) acum.Add(acum[i - 1] + Vector3.Distance(Plano(pts[i]), Plano(pts[i - 1])));
            float total = acum[acum.Count - 1];
            Vector3 Em(float s) { s = Mathf.Clamp(s, 0f, total); for (int i = 1; i < pts.Count; i++) if (acum[i] >= s) return Vector3.Lerp(pts[i - 1], pts[i], Mathf.InverseLerp(acum[i - 1], acum[i], s)); return pts[pts.Count - 1]; }
            Vector3 Frente(float s) => Plano(Em(s + 2f) - Em(s - 2f)).normalized;

            // lugares que não podem ter poste em cima (personagens, zonas, pontos de retorno)
            var livres = new[] { "Jogador", "NPCTutorial1", "NPCTutorial2", "NPCTutorial3", "NPCMorador_1", "NPCMorador_2", "NPCMorador_3",
                                 "InimigoTutorial1_A", "InimigoTutorial1_B", "InimigoTutorial2_A", "InimigoTutorial2_B", "InimigoTutorial2_C",
                                 "InimigoTutorial3", "PontoDeRetorno_Praca", "PontoDeRetorno_Portao", "PontoDeRetorno_Torre" }
                .Select(nm => Achar(cena, nm)).Where(g => g != null).Select(g => g.transform.position).ToList();
            Physics.SyncTransforms();
            int postos = 0;
            bool Tentar(Vector3 p, Quaternion giro)
            {
                p.y = terreno.SampleHeight(p) + terreno.transform.position.y;
                if (livres.Any(q => Vector3.Distance(Plano(q), Plano(p)) < 4f)) return false;
                if (Physics.CheckSphere(p + Vector3.up * 2f, 1.1f, ~0, QueryTriggerInteraction.Ignore)) return false; // algo em cima (casa, sucata...)
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, cena);
                go.transform.SetParent(raiz.transform, true);
                go.transform.SetPositionAndRotation(p, giro);
                go.name = $"Poste_{++postos:00}";
                return true;
            }

            // ao longo da estrada, alternando os lados, um a cada ~24 m (do arco até o datacenter)
            var arco = Achar(cena, "Arco_Entrada_01");
            float sIni = 8f;
            if (arco != null) { int i = Enumerable.Range(0, pts.Count).OrderBy(k => (Plano(pts[k]) - Plano(arco.transform.position)).sqrMagnitude).First(); sIni = acum[i] + 10f; }
            int lado = 1;
            for (float s = sIni; s < total - 4f; s += 24f, lado = -lado)
            {
                Vector3 f = Frente(s), r = Vector3.Cross(Vector3.up, f).normalized;
                Quaternion giro = Quaternion.LookRotation(-r * lado); // a "cabeça" do poste virada para a estrada
                for (float desloca = 0f; desloca <= 6f; desloca += 3f) // se tiver algo no lugar, tenta um pouco mais à frente
                    if (Tentar(Em(s + desloca) + Vector3.Cross(Vector3.up, Frente(s + desloca)).normalized * 6.8f * lado, giro)) break;
            }

            // pátio do datacenter: dos dois lados do caminho portal → torre
            var entrada = Object.FindObjectsByType<PortaDeEntrada>().FirstOrDefault(pe => pe.gameObject.scene == cena);
            if (entrada != null)
            {
                Vector3 portal = Em(total) + Frente(total) * 3f;
                Vector3 fr = Plano(entrada.transform.position - portal).normalized, di = Vector3.Cross(Vector3.up, fr).normalized;
                float dist = Plano(entrada.transform.position - portal).magnitude;
                for (float ao = 10f; ao < dist - 4f; ao += 14f)
                    foreach (float sinal in new[] { 1f, -1f })
                        Tentar(portal + fr * ao + di * 11.8f * sinal, Quaternion.LookRotation(-di * sinal));
            }
            Debug.Log($"Iluminação: {postos} postes de luz colocados em {RaizPostes} (acendem à noite).");
        }

        // =====================================================================
        // Opção "Iluminação" no menu do jogo (Configurações → Imagem)
        // =====================================================================

        /// <summary>Põe a linha "Iluminação" (Manhã / Tarde / Noite) na aba Imagem, no menu principal e na pausa.</summary>
        static bool AdicionarOpcaoNoMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return false;
            bool ok = true;

            // pausa (prefab das telas do jogo)
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabTelas) != null)
            {
                var raiz = PrefabUtility.LoadPrefabContents(PrefabTelas);
                try { if (CriarLinha(raiz)) PrefabUtility.SaveAsPrefabAsset(raiz, PrefabTelas); }
                finally { PrefabUtility.UnloadPrefabContents(raiz); }
            }
            else ok = false;

            // menu principal (abre a cena junto, se precisar, e fecha depois)
            var cena = SceneManager.GetSceneByPath(CenaMenu);
            bool abriu = false;
            if (!cena.isLoaded)
            {
                if (!File.Exists(CenaMenu)) return false;
                cena = EditorSceneManager.OpenScene(CenaMenu, OpenSceneMode.Additive);
                abriu = true;
            }
            bool mudou = false;
            foreach (var g in cena.GetRootGameObjects()) mudou |= CriarLinha(g);
            if (mudou) EditorSceneManager.SaveScene(cena);
            if (abriu) EditorSceneManager.CloseScene(cena, true);
            Debug.Log("Iluminação: opção \"Iluminação\" (Manhã / Tarde / Noite) na aba Imagem das Configurações (menu principal e pausa).");
            return ok;
        }

        /// <summary>Copia a linha "Resolução" (rótulo + lista) para uma linha nova "Iluminação" logo abaixo.</summary>
        static bool CriarLinha(GameObject raiz)
        {
            var menu = raiz.GetComponentInChildren<MenuConfiguracoes>(true);
            if (menu == null || menu.dropdownResolucao == null) return false;
            if (menu.dropdownIluminacao != null) return false; // já tem
            var lista = menu.dropdownResolucao;
            var pai = lista.transform.parent;
            var rotulo = pai.GetComponentsInChildren<TMPro.TMP_Text>(true)
                .FirstOrDefault(t => t.transform.parent == pai && t.text.StartsWith("Resolu"));
            float passo = 110f;

            var novaLista = Object.Instantiate(lista.gameObject, pai);
            novaLista.name = "DropdownIluminacao";
            var rl = (RectTransform)novaLista.transform;
            rl.anchoredPosition = ((RectTransform)lista.transform).anchoredPosition - new Vector2(0f, passo);
            var dd = novaLista.GetComponent<TMPro.TMP_Dropdown>();
            dd.onValueChanged = new TMPro.TMP_Dropdown.DropdownEvent(); // tira a ligação com "MudarResolucao" (a cópia herdaria)
            dd.ClearOptions();
            dd.AddOptions(new List<string> { "Manhã", "Tarde", "Noite" });
            dd.SetValueWithoutNotify(2);

            if (rotulo != null)
            {
                var novoRotulo = Object.Instantiate(rotulo.gameObject, pai);
                novoRotulo.name = "RotuloIluminacao";
                ((RectTransform)novoRotulo.transform).anchoredPosition = ((RectTransform)rotulo.transform).anchoredPosition - new Vector2(0f, passo);
                novoRotulo.GetComponent<TMPro.TMP_Text>().text = "Iluminação";
            }
            menu.dropdownIluminacao = dd;
            EditorUtility.SetDirty(menu);
            return true;
        }

        // =====================================================================
        // Ajudantes
        // =====================================================================

        static Light Ponto(GameObject pai, string nome, Vector3 pos, Color cor, float intensidade, float alcance)
        {
            var l = new GameObject(nome).AddComponent<Light>();
            l.transform.SetParent(pai.transform, false);
            l.transform.position = pos;
            l.type = LightType.Point; l.color = cor; l.intensity = intensidade; l.range = alcance;
            l.shadows = LightShadows.None;
            return l;
        }

        static Light Spot(GameObject pai, string nome, Vector3 pos, Vector3 alvo, Color cor, float intensidade, float alcance, float angulo)
        {
            var l = new GameObject(nome).AddComponent<Light>();
            l.transform.SetParent(pai.transform, false);
            l.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(alvo - pos));
            l.type = LightType.Spot; l.color = cor; l.intensity = intensidade; l.range = alcance; l.spotAngle = angulo;
            l.shadows = LightShadows.None;
            return l;
        }

        static void Objeto(GameObject pai, string nome, PrimitiveType tipo, Vector3 pos, Quaternion giro, Vector3 escala, Material mat)
        {
            var g = GameObject.CreatePrimitive(tipo);
            g.name = nome;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(pai.transform, false);
            g.transform.SetPositionAndRotation(pos, giro);
            g.transform.localScale = escala;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static Material Mat(string nome, Color cor, float brilho, float alfa)
        {
            string caminho = $"{PastaMat}/{nome}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, caminho); }
            m.SetColor("_BaseColor", new Color(cor.r, cor.g, cor.b, alfa));
            m.SetColor("_EmissionColor", cor * brilho);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            if (alfa < 1f)
            {
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)RenderQueue.Transparent;
                m.SetShaderPassEnabled("ShadowCaster", false);
                m.SetShaderPassEnabled("DepthOnly", false);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Vector3 Plano(Vector3 v) { v.y = 0f; return v; }

        static Bounds Limites(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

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

    /// <summary>Botões no Inspector do objeto "Iluminacao": Manhã, Tarde e Noite.</summary>
    [CustomEditor(typeof(IluminacaoDoJogo))]
    public class IluminacaoDoJogoEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            var c = (IluminacaoDoJogo)target;
            EditorGUILayout.LabelField("Padrão do jogo (quem ainda não escolheu no menu)", c.padrao.ToString(), EditorStyles.boldLabel);
            EditorGUILayout.Space();
            bool jogando = EditorApplication.isPlayingOrWillChangePlaymode;
            var alto = GUILayout.Height(32f);
            if (jogando)
            {
                // no Play: troca só nesta partida (como o menu do jogo faz)
                EditorGUILayout.HelpBox("No Play a troca vale só para esta partida (igual ao menu Configurações → Imagem).", MessageType.Info);
                if (GUILayout.Button("Manhã", alto)) IluminacaoDoJogo.Escolhido = IluminacaoDoJogo.Periodo.Manha;
                if (GUILayout.Button("Tarde", alto)) IluminacaoDoJogo.Escolhido = IluminacaoDoJogo.Periodo.Tarde;
                if (GUILayout.Button("Noite", alto)) IluminacaoDoJogo.Escolhido = IluminacaoDoJogo.Periodo.Noite;
            }
            else
            {
                GUI.backgroundColor = new Color(1f, 0.95f, 0.7f);
                if (GUILayout.Button("Manhã", alto)) IluminacaoSetup.Aplicar(IluminacaoDoJogo.Periodo.Manha);
                GUI.backgroundColor = new Color(1f, 0.78f, 0.5f);
                if (GUILayout.Button("Tarde", alto)) IluminacaoSetup.Aplicar(IluminacaoDoJogo.Periodo.Tarde);
                GUI.backgroundColor = new Color(0.45f, 0.6f, 1f);
                if (GUILayout.Button("Noite (cyberpunk)", alto)) IluminacaoSetup.Aplicar(IluminacaoDoJogo.Periodo.Noite);
                GUI.backgroundColor = Color.white;
                EditorGUILayout.HelpBox("O botão também define o padrão do jogo. Salve a cena (Ctrl+S) depois de trocar.", MessageType.None);
            }
            EditorGUILayout.Space();
            DrawDefaultInspector();
        }
    }
}
