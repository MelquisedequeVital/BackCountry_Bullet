using System;
using System.Collections.Generic;
using UnityEngine;

namespace BackcountryBullet.EditorTools
{
    /// <summary>
    /// Parâmetros da vegetação de caatinga na estiagem. Mudou um valor? Use os botões do Inspector:
    /// "Gerar de novo" (distribuição) ou "Recriar malhas e gerar" (distâncias de LOD, sombras e formas).
    /// A mesma seed sempre gera o mesmo resultado.
    /// </summary>
    [CreateAssetMenu(menuName = "Backcountry Bullet/Caatinga Seca (vegetação)", fileName = "CaatingaSeca")]
    public class CaatingaSecaConfig : ScriptableObject
    {
        [Serializable]
        public class Especie
        {
            public string nome;
            public List<GameObject> prefabs = new List<GameObject>();
            [Min(0f), Tooltip("Plantas (ou colônias) por hectare onde a mata é cheia")]
            public float porHectare = 10f;
            [Min(0f), Tooltip("Espaço mínimo até qualquer outra planta já colocada (m)")]
            public float espaco = 1.5f;
            public Vector2 escala = new Vector2(0.8f, 1.2f);
            [Range(0f, 1f), Tooltip("Quanto a planta obedece às manchas: 0 = espalhada, 1 = só no miolo das manchas")]
            public float agrupamento = 0.6f;
            [Tooltip("Plantas por colônia (1 e 1 = isolada)")]
            public Vector2Int colonia = new Vector2Int(1, 1);
            [Min(0f)] public float raioDaColonia = 2f;
            [Tooltip("Nasce em volta das pedras (macambira, coroa-de-frade). A densidade passa a ser por pedra")]
            public bool pertoDePedra;
            [Range(0f, 12f), Tooltip("Inclinação aleatória (graus)")]
            public float inclinacao = 4f;
            [Range(0f, 1f), Tooltip("Quanto acompanha a ladeira: 0 = em pé (árvores), 1 = deitada no chão (galho caído, cacto rasteiro)")]
            public float acompanhaOChao;
            [Range(0f, 1f), Tooltip("Densidade máxima nas áreas onde havia casas")]
            public float nasAreasLiberadas = 0.3f;
        }

        [Header("Distribuição")]
        public int seed = 1938;
        [Range(0f, 2f), Tooltip("Multiplica todas as espécies de uma vez")]
        public float densidadeGeral = 1f;
        [Min(1f), Tooltip("Tamanho das manchas de mata (m)")]
        public float tamanhoDasManchas = 34f;
        [Range(0f, 1f), Tooltip("Maior = mais clareira entre as manchas")]
        public float clareiras = 0.42f;
        public List<Especie> especies = new List<Especie>();

        [Header("Distância da estrada (m, a partir do eixo)")]
        [Tooltip("Sem nenhuma planta até aqui")]
        public float estradaLivre = 5f;
        [Tooltip("Árvores e cactos com colisor só a partir daqui")]
        public float estradaLivreParaTroncos = 7f;
        [Range(0f, 1f), Tooltip("Densidade na beira da estrada")]
        public float densidadeNaBeira = 0.18f;
        [Tooltip("A partir daqui a mata é cheia")]
        public float mataCheia = 38f;
        [Tooltip("Depois daqui não nasce nada (o jogador não chega lá)")]
        public float alcanceMaximo = 95f;

        [Header("Áreas livres (m)")]
        [Tooltip("Em volta de toda a casa, para não tapar a entrada")]
        public float folgaDasCasas = 4f;
        [Tooltip("Em volta de personagens, pontos de retorno e portas")]
        public float folgaDosPontos = 4.5f;
        [Tooltip("Meia-largura da rota dos inimigos até a estrada")]
        public float folgaDasRotas = 2f;
        [Tooltip("Folga extra até qualquer outro colisor")]
        public float folgaDosColisores = 0.5f;
        [Range(5f, 45f)] public float inclinacaoMaxima = 28f;
        [Tooltip("Nomes (começo) dos objetos que contam como pedra")]
        public List<string> nomesDePedra = new List<string> { "Rocha", "Lajedo", "Pedra", "Bloco", "Rock", "Inselberg" };
        [Tooltip("Centro (X, Z) e raio das áreas onde casas foram removidas: recebem plantas ralas e solo aparente")]
        public List<Vector3> areasLiberadas = new List<Vector3>();

        [Header("Capim seco (detalhe do terreno)")]
        public GameObject capim;
        [Range(0, 16), Tooltip("Tufos por célula no miolo das manchas")]
        public int capimPorCelula = 3;
        [Range(0f, 1f)] public float capimNasAreasLiberadas = 0.45f;

        [Header("Otimização (vale ao recriar as malhas)")]
        [Tooltip("Distância (m) em que a planta grande troca para LOD1, LOD2 e some")]
        public Vector3 lodGrande = new Vector3(16f, 40f, 170f);
        public Vector3 lodArbusto = new Vector3(10f, 26f, 110f);
        [Tooltip("Distância (m) em que as plantas pequenas somem")]
        public float cortePequena = 45f;
        [Tooltip("Sombras das plantas grandes: 0 = nenhuma, 1 = só LOD0, 2 = LOD0 e LOD1")]
        [Range(0, 2)] public int sombraGrande = 2;
        [Range(0, 2)] public int sombraArbusto = 1;
        [Tooltip("Campo de visão usado para converter distância em tamanho de tela")]
        public float campoDeVisao = 40f;
    }
}
