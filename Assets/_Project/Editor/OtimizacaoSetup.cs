using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BackcountryBullet.EditorTools
{
    /// <summary>
    /// Otimizações de desempenho da Caatinga (roda sozinho uma vez, fora do Play; menu: BackCountry → Otimizar):
    ///  1. Props pequenos e repetidos (pneus, barreiras, entulho, carros, bicicletas): colisão em CAIXA em vez de
    ///     colisão com a malha inteira.
    ///  2. Corte por distância (LODGroup com "Culled"): objeto pequeno some quando fica minúsculo na tela;
    ///     marcos da paisagem (torre, arco, prédios, casa assombrada) continuam sempre visíveis.
    ///  3. Tira o "Static Batching" dos prefabs do cenário: com ele o Unity duplica a malha de cada cópia na memória
    ///     e desliga o GPU Resident Drawer do URP (que desenha as cópias repetidas de uma vez só).
    ///  4. Terreno: árvores com o modelo completo só perto (depois viram billboard), menos árvores em detalhe total.
    ///  5. Remove a câmera "Main Camera" desligada que sobrou na Caatinga.
    /// (A névoa de cada período termina antes do fim da câmera — ver IluminacaoSetup — e o URP do PC tem a
    ///  distância de sombra menor e sem sombra de luz extra.)
    /// </summary>
    [InitializeOnLoad]
    public static class OtimizacaoSetup
    {
        const string CaminhoCena = "Assets/_Project/Scenes/Caatinga.unity";
        const string Chave = "BackCountry.Otimizacao.v1";
        const string PrefabsEnv = "Assets/_Project/Environment/Prefabs";

        // modelo (pasta/nome) → props com colisão em caixa (fator da altura da caixa)
        static readonly (string pasta, string modelo, string prefab, float altura)[] PropsEmCaixa =
        {
            ("Assets/_Project/Environment/Vila/Bicicleta", "Bicicleta", PrefabsEnv + "/Vila/Vila_Bicicleta.prefab", 1f),
            ("Assets/_Project/Environment/Vila/Carro_Velho", "Carro_Velho", PrefabsEnv + "/Vila/Vila_Carro_Velho.prefab", 1f),
            ("Assets/_Project/Environment/Cenario/Parque_Pneus", "Parque_Pneus", PrefabsEnv + "/Cenario/Cenario_Parque_Pneus.prefab", 1f),
            ("Assets/_Project/Environment/Cenario/Parque_Entulho", "Parque_Entulho", PrefabsEnv + "/Cenario/Cenario_Parque_Entulho.prefab", 0.6f),
            ("Assets/_Project/Environment/Cenario/Industria_Barreira", "Industria_Barreira", PrefabsEnv + "/Cenario/Cenario_Industria_Barreira.prefab", 1f),
        };

        // prefab → a partir de que tamanho na tela (0 a 1 da altura) ele some. Ausente = nunca some.
        static readonly Dictionary<string, float> Corte = new()
        {
            { "Vila_Bicicleta", 0.025f }, { "Cenario_Parque_Pneus", 0.025f }, { "Cenario_Industria_Barreira", 0.025f },
            { "Vila_Carro_Velho", 0.015f }, { "Cenario_Parque_Entulho", 0.012f }, { "Cenario_Parque_Balanco", 0.015f },
            { "Cenario_Parque_Carrossel", 0.012f }, { "Cenario_Industria_Tanque", 0.01f }, { "Cenario_Industria_Poste", 0.012f },
            { "Vila_Casa_Cabana", 0.008f }, { "Vila_Casa_Musgo", 0.008f }, { "Vila_Casa_TelhadoEnferrujado", 0.008f },
            { "Vila_Casa_Abandonada", 0.008f }, { "Vila_Capela_Ruina", 0.006f },
        };

        static OtimizacaoSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorPrefs.GetBool(Chave, false)) return;
                var cena = SceneManager.GetActiveScene();
                if (cena.path != CaminhoCena) return;
                if (Otimizar(cena)) EditorPrefs.SetBool(Chave, true);
            };
        }

        [MenuItem("BackCountry/Otimizar (colisões, corte por distância, batching, terreno)")]
        static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Otimização: saia do Play primeiro."); return; }
            var cena = SceneManager.GetSceneByPath(CaminhoCena);
            if (!cena.isLoaded) { Debug.LogWarning("Otimização: abra a Caatinga primeiro."); return; }
            Otimizar(cena);
        }

        static bool Otimizar(Scene cena)
        {
            bool estavaSuja = cena.isDirty;
            var log = new List<string>();

            // 1) colisão em caixa nos props pequenos
            foreach (var (pasta, modelo, prefab, altura) in PropsEmCaixa)
            {
                var imp = AssetImporter.GetAtPath($"{pasta}/{modelo}.fbx") as ModelImporter;
                if (imp != null && imp.addCollider) { imp.addCollider = false; imp.SaveAndReimport(); }
                if (AssetDatabase.LoadAssetAtPath<GameObject>(prefab) == null) continue;
                var raiz = PrefabUtility.LoadPrefabContents(prefab);
                try
                {
                    foreach (var mc in raiz.GetComponentsInChildren<MeshCollider>(true)) Object.DestroyImmediate(mc);
                    var cx = raiz.GetComponent<BoxCollider>();
                    if (cx == null) cx = raiz.AddComponent<BoxCollider>();
                    var b = Limites(raiz);
                    cx.center = new Vector3(b.center.x, b.min.y + b.size.y * altura * 0.5f, b.center.z);
                    cx.size = new Vector3(b.size.x, b.size.y * altura, b.size.z);
                    PrefabUtility.SaveAsPrefabAsset(raiz, prefab);
                }
                finally { PrefabUtility.UnloadPrefabContents(raiz); }
            }
            log.Add($"colisão em caixa em {PropsEmCaixa.Length} tipos de prop");

            // 2) corte por distância e 3) sem static batching, em todos os prefabs do cenário
            int prefabs = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabsEnv }))
            {
                string caminho = AssetDatabase.GUIDToAssetPath(guid);
                string nome = System.IO.Path.GetFileNameWithoutExtension(caminho);
                var raiz = PrefabUtility.LoadPrefabContents(caminho);
                try
                {
                    foreach (var t in raiz.GetComponentsInChildren<Transform>(true))
                    {
                        var f = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                        if ((f & StaticEditorFlags.BatchingStatic) != 0)
                            GameObjectUtility.SetStaticEditorFlags(t.gameObject, f & ~StaticEditorFlags.BatchingStatic);
                    }
                    var lod = raiz.GetComponent<LODGroup>();
                    if (Corte.TryGetValue(nome, out float corte))
                    {
                        if (lod == null) lod = raiz.AddComponent<LODGroup>();
                        var rs = raiz.GetComponentsInChildren<Renderer>(true);
                        lod.SetLODs(new[] { new LOD(corte, rs) });
                        lod.fadeMode = LODFadeMode.None;
                        lod.RecalculateBounds();
                    }
                    PrefabUtility.SaveAsPrefabAsset(raiz, caminho);
                    prefabs++;
                }
                finally { PrefabUtility.UnloadPrefabContents(raiz); }
            }
            log.Add($"{prefabs} prefabs sem static batching; corte por distância em {Corte.Count} tipos");

            // objetos da cena que ficaram marcados à mão (fora de prefab)
            int naCena = 0;
            foreach (var raizCena in cena.GetRootGameObjects())
                foreach (var t in raizCena.GetComponentsInChildren<Transform>(true))
                {
                    if (PrefabUtility.IsPartOfPrefabInstance(t.gameObject)) continue;
                    var f = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                    if ((f & StaticEditorFlags.BatchingStatic) == 0 || t.GetComponent<Terrain>() != null) continue;
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, f & ~StaticEditorFlags.BatchingStatic);
                    naCena++;
                }
            if (naCena > 0) log.Add($"{naCena} objetos soltos da cena sem static batching");

            // 4) terreno
            var terreno = Object.FindObjectsByType<Terrain>().FirstOrDefault(t => t.gameObject.scene == cena);
            if (terreno != null)
            {
                Undo.RecordObject(terreno, "Otimizar terreno");
                terreno.treeDistance = 500f;              // a câmera corta em 500 m
                terreno.treeBillboardDistance = 140f;     // depois disso a árvore vira "foto" (billboard)
                terreno.treeCrossFadeLength = 20f;
                terreno.treeMaximumFullLODCount = 400;    // era 50.000
                terreno.heightmapPixelError = 8f;
                terreno.detailObjectDistance = 60f;
                EditorUtility.SetDirty(terreno);
                log.Add("terreno: árvores completas até 140 m (depois billboard), no máximo 400 em detalhe total");
            }

            // 5) câmera desligada que sobrou
            var camVelha = cena.GetRootGameObjects().FirstOrDefault(g => g.name == "Main Camera" && !g.activeSelf);
            if (camVelha != null) { Undo.DestroyObjectImmediate(camVelha); log.Add("câmera 'Main Camera' desligada removida"); }

            IluminacaoSetup.ReaplicarPeriodos(cena); // névoa terminando antes do fim da câmera

            EditorSceneManager.MarkSceneDirty(cena);
            AssetDatabase.SaveAssets();
            if (!estavaSuja) EditorSceneManager.SaveScene(cena);
            Debug.Log("Otimização: " + string.Join("; ", log) + ". Refaça o Bake do NavMesh.");
            return true;
        }

        static Bounds Limites(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(Vector3.zero, Vector3.one);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }
    }
}
