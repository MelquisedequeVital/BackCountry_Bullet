using UnityEditor;
using UnityEngine;

/// <summary>Permite arrastar os cantos do LimiteDaCidade na aba Scene (só no Editor).</summary>
[CustomEditor(typeof(LimiteDaCidade))]
public class LimiteDaCidadeEditor : Editor
{
    private const float AlturaDasAlcas = 24f;

    void OnSceneGUI()
    {
        var limite = (LimiteDaCidade)target;
        Transform t = limite.transform;

        for (int i = 0; i < limite.pontos.Count; i++)
        {
            Vector3 mundo = t.TransformPoint(new Vector3(limite.pontos[i].x, AlturaDasAlcas, limite.pontos[i].y));
            Handles.Label(mundo + Vector3.up * 2f, i.ToString());

            EditorGUI.BeginChangeCheck();
            Vector3 novo = Handles.PositionHandle(mundo, Quaternion.identity);
            if (!EditorGUI.EndChangeCheck()) continue;

            Undo.RecordObject(limite, "Mover canto do limite");
            Vector3 local = t.InverseTransformPoint(novo);
            limite.pontos[i] = new Vector2(local.x, local.z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(limite);
        }
    }
}
