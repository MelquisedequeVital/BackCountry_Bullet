using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Botões Manhã, Tarde e Noite no Inspector do objeto "Iluminacao" da Caatinga.
/// Fora do Play, o botão troca a cena e define o padrão do jogo; no Play, vale como a escolha do menu do jogo.
/// </summary>
[CustomEditor(typeof(IluminacaoDoJogo))]
public class IluminacaoDoJogoEditor : Editor
{
    public override void OnInspectorGUI()
    {
        var iluminacao = (IluminacaoDoJogo)target;
        EditorGUILayout.LabelField("Padrão do jogo", iluminacao.padrao.ToString(), EditorStyles.boldLabel);

        using (new EditorGUILayout.HorizontalScope())
        {
            Botao(iluminacao, "Manhã", IluminacaoDoJogo.Periodo.Manha);
            Botao(iluminacao, "Tarde", IluminacaoDoJogo.Periodo.Tarde);
            Botao(iluminacao, "Noite", IluminacaoDoJogo.Periodo.Noite);
        }
        EditorGUILayout.HelpBox("Fora do Play, o botão também define o padrão do jogo. Salve a cena (Ctrl+S) depois de trocar.", MessageType.None);

        EditorGUILayout.Space();
        DrawDefaultInspector();
    }

    private static void Botao(IluminacaoDoJogo iluminacao, string texto, IluminacaoDoJogo.Periodo periodo)
    {
        if (!GUILayout.Button(texto, GUILayout.Height(32f))) return;

        if (EditorApplication.isPlaying)
        {
            IluminacaoDoJogo.Escolhido = periodo;
            return;
        }

        Undo.RecordObject(iluminacao, "Iluminação");
        iluminacao.padrao = periodo;
        iluminacao.Aplicar(periodo);
        EditorUtility.SetDirty(iluminacao);
        EditorSceneManager.MarkSceneDirty(iluminacao.gameObject.scene);
        AssetDatabase.SaveAssets(); // o céu, o pós-processamento e a fachada ficam em arquivos do projeto
    }
}
