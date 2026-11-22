using UnityEditor;
using UnityEngine;

/// <summary>
/// Inspector de <see cref="SplineJunction"/>.
/// Añade los botones de hornear/limpiar y un diagnóstico rápido de los brazos.
/// </summary>
[CustomEditor(typeof(SplineJunction))]
public class SplineJunctionEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        DrawDefaultInspector();

        var junction = (SplineJunction)target;

        EditorGUILayout.Space(8f);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Bake Junction", GUILayout.Height(32f)))
            {
                Undo.RegisterCompleteObjectUndo(junction.gameObject, "Bake Junction");
                junction.Bake();
                EditorUtility.SetDirty(junction);
            }

            if (GUILayout.Button("Clear", GUILayout.Height(32f), GUILayout.Width(80f)))
            {
                Undo.RegisterCompleteObjectUndo(junction.gameObject, "Clear Junction");
                junction.Clear();
                EditorUtility.SetDirty(junction);
            }
        }

        EditorGUILayout.HelpBox(
            "Bake Junction une los extremos de las vías y rellena el cruce con un pad.\n" +
            "Materiales: 0 = asfalto, 1 = estructura/concreto, 2 = pintura (cebras).\n\n" +
            "Antes de hornear:\n" +
            "· Las vías deben terminar rectas en la boca (últimos 3–5 m).\n" +
            "· Activa Bank Fade At Ends en todos los brazos.\n" +
            "· Todas las bocas al mismo Y (tolerancia ~5 cm).\n" +
            "· Recorta cada vía hasta el borde del cruce; no la metas dentro del pad.",
            MessageType.Info);

        DrawDiagnostics();

        serializedObject.ApplyModifiedProperties();
    }

    void DrawDiagnostics()
    {
        var armsProp = serializedObject.FindProperty("arms");
        if (armsProp == null) return;

        int count = armsProp.arraySize;

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Diagnóstico", EditorStyles.boldLabel);

        if (count < 2)
        {
            EditorGUILayout.HelpBox(
                "Necesitas al menos 2 brazos. Añade más en el array 'Arms'.",
                MessageType.Warning);
            return;
        }

        float minY = float.MaxValue;
        float maxY = float.MinValue;
        int missing = 0;
        int noFade = 0;

        for (int i = 0; i < count; i++)
        {
            var armProp = armsProp.GetArrayElementAtIndex(i);
            var roadProp = armProp.FindPropertyRelative("road");
            var startProp = armProp.FindPropertyRelative("useStart");

            var road = roadProp.objectReferenceValue as SplineRoadBuilder;
            if (road == null)
            {
                missing++;
                continue;
            }

            var info = road.GetEndInfo(startProp.boolValue);
            minY = Mathf.Min(minY, info.position.y);
            maxY = Mathf.Max(maxY, info.position.y);

            if (!info.bankFade) noFade++;
        }

        if (missing > 0)
        {
            EditorGUILayout.HelpBox(
                $"Hay {missing} brazo(s) sin SplineRoadBuilder asignado.",
                MessageType.Error);
        }

        if (noFade > 0)
        {
            EditorGUILayout.HelpBox(
                $"Hay {noFade} brazo(s) con Bank Fade At Ends desactivado. " +
                "El borde del asfalto no quedará plano y el pad no casará.",
                MessageType.Warning);
        }

        if (minY < float.MaxValue && maxY - minY > 0.05f)
        {
            EditorGUILayout.HelpBox(
                $"Las bocas están a distinta altura: {maxY - minY:F2} m. " +
                "El pad se aplana a la media; iguala el Y de los splines.",
                MessageType.Warning);
        }
        else if (missing == 0 && noFade == 0)
        {
            EditorGUILayout.HelpBox(
                $"{count} brazos listos y al mismo nivel.",
                MessageType.None);
        }
    }
}
