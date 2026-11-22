using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Inspector personalizado para <see cref="SplineRoadBuilder"/>.
/// Añade botones grandes para hornear y limpiar la malla.
/// </summary>
[CustomEditor(typeof(SplineRoadBuilder))]
public class SplineRoadBuilderEditor : Editor
{
    
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        var builder = (SplineRoadBuilder)target;

        EditorGUILayout.Space(8f);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Bake Road", GUILayout.Height(32f)))
            {
                Undo.RegisterCompleteObjectUndo(builder.gameObject, "Bake Road");
                builder.Bake();
                EditorUtility.SetDirty(builder);
            }

            if (GUILayout.Button("Clear", GUILayout.Height(32f), GUILayout.Width(80f)))
            {
                Undo.RegisterCompleteObjectUndo(builder.gameObject, "Clear Road");
                builder.Clear();
                EditorUtility.SetDirty(builder);
            }
        }

        EditorGUILayout.HelpBox(
            "Bake Road genera asfalto, bordillos, puente y barandillas desde el Spline.\n" +
            "Si editas el Spline, vuelve a hornear.\n\n" +
            "Materiales: 0 = asfalto, 1 = estructura/concreto, 2 = metal (barandillas), 3 = pilares.\n" +
            "Barandillas: Railing At Curb Edge / Railing Distance From Asphalt controlan la separación lateral.",
            MessageType.Info);

        DrawRailingRange(builder);
        DrawSeamTools(builder);
    }

    /// <summary>
    /// Muestra un slider 0-1 para limitar la barandilla a un tramo del spline.
    /// Es más cómodo que escribir distancias en metros a mano.
    /// </summary>
    void DrawRailingRange(SplineRoadBuilder builder)
    {
        float length = builder.GetLength();
        if (length <= 0f) return;

        serializedObject.Update();

        var railingsProp = serializedObject.FindProperty("generateRailings");
        if (railingsProp == null || !railingsProp.boolValue) return;

        var startProp = serializedObject.FindProperty("railingStartDistance");
        var endProp = serializedObject.FindProperty("railingEndDistance");
        if (startProp == null || endProp == null) return;

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Rango de barandilla", EditorStyles.boldLabel);

        float start01 = Mathf.Clamp01(startProp.floatValue / length);
        float end01 = endProp.floatValue > startProp.floatValue
            ? Mathf.Clamp01(endProp.floatValue / length)
            : 1f;

        EditorGUI.BeginChangeCheck();
        EditorGUILayout.MinMaxSlider("Inicio / Fin", ref start01, ref end01, 0f, 1f);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(builder, "Railing Range");
            startProp.floatValue = start01 * length;
            endProp.floatValue = end01 * length;
            serializedObject.ApplyModifiedProperties();
        }

        EditorGUILayout.LabelField(
            $"Desde {start01 * length:F1} m hasta {end01 * length:F1} m  (longitud total {length:F1} m)",
            EditorStyles.miniLabel);

        EditorGUILayout.HelpBox(
            "Mueve los dos tiradores para que la barandilla cubra solo el tramo del puente.\n" +
            "0 = inicio del spline, 1 = final. Si quieres la barandilla en todo el spline, deja el rango completo.",
            MessageType.None);
    }

    void DrawSeamTools(SplineRoadBuilder builder)
    {
        serializedObject.Update();

        var neighborProp = serializedObject.FindProperty("neighbor");
        var myStartProp = serializedObject.FindProperty("matchMyStart");
        var otherStartProp = serializedObject.FindProperty("matchNeighborStart");

        if (neighborProp == null || myStartProp == null || otherStartProp == null) return;

        var neighbor = neighborProp.objectReferenceValue as SplineRoadBuilder;
        if (neighbor == null)
        {
            EditorGUILayout.HelpBox(
                "Asigna el SplineRoadBuilder vecino en 'Empalme (editor)' para comparar o empalmar.",
                MessageType.None);
            return;
        }

        EditorGUILayout.Space(6f);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Check Seam", GUILayout.Height(28f)))
            {
                CheckSeam(builder, neighbor, myStartProp.boolValue, otherStartProp.boolValue);
            }

            if (GUILayout.Button("Match Endpoint", GUILayout.Height(28f)))
            {
                bool copy = EditorUtility.DisplayDialog(
                    "Match Endpoint",
                    "¿Copiar también ancho, bordillo, puente y peralte del vecino?",
                    "Sí, copiar todo",
                    "No, solo posición");

                var undoObjects = new List<Object> { builder, neighbor };
                if (builder.SplineContainer != null) undoObjects.Add(builder.SplineContainer);
                if (neighbor.SplineContainer != null) undoObjects.Add(neighbor.SplineContainer);

                Undo.RegisterCompleteObjectUndo(undoObjects.ToArray(), "Match Endpoint");

                if (copy) builder.CopySurfaceSettingsFrom(neighbor);

                if (builder.MatchEndpointTo(neighbor, myStartProp.boolValue, otherStartProp.boolValue))
                {
                    builder.Bake();
                    neighbor.Bake();

                    EditorUtility.SetDirty(builder);
                    EditorUtility.SetDirty(neighbor);
                    if (builder.SplineContainer != null) EditorUtility.SetDirty(builder.SplineContainer);
                    if (neighbor.SplineContainer != null) EditorUtility.SetDirty(neighbor.SplineContainer);
                }
            }
        }

        EditorGUILayout.HelpBox(
            "Check Seam compara posición, Y, tangente, up, anchos, bordillo, puente y bank fade.\n" +
            "Match Endpoint pega este extremo al del vecino y re-bakea los dos.",
            MessageType.None);
    }

    static bool Report(string label, float value, float tolerance, string unit)
    {
        bool ok = value <= tolerance;
        string line = $"{label}: {value:F3} {unit} (tolerancia {tolerance})";

        if (ok) Debug.Log("OK  " + line);
        else    Debug.LogWarning("DIF " + line);

        return ok;
    }
    static void CheckSeam(SplineRoadBuilder a, SplineRoadBuilder b, bool aStart, bool bStart)
    {
        if (a.SplineContainer == null || b.SplineContainer == null ||
            a.SplineIndex < 0 || a.SplineIndex >= a.SplineContainer.Splines.Count ||
            b.SplineIndex < 0 || b.SplineIndex >= b.SplineContainer.Splines.Count)
        {
            Debug.LogWarning("Check Seam: algún builder no tiene SplineContainer o el spline no es válido.");
            return;
        }

        var splineA = a.SplineContainer.Splines[a.SplineIndex];
        var splineB = b.SplineContainer.Splines[b.SplineIndex];

        if (splineA.Closed || splineB.Closed)
        {
            Debug.LogWarning(
                "Check Seam: uno de los splines está cerrado (Closed). " +
                "Un spline cerrado no tiene extremos (t = 0 y t = 1 son el mismo knot); " +
                "ábrelo antes de comprobar el empalme.");
            return;
        }

        var ea = a.GetEndInfo(aStart);
        var eb = b.GetEndInfo(bStart);

        if (ea.tangent.sqrMagnitude < 0.0001f || eb.tangent.sqrMagnitude < 0.0001f)
        {
            Debug.LogWarning("Check Seam: algún builder no tiene SplineContainer o el spline no es válido.");
            return;
        }

        // Mismo extremo (inicio-inicio o final-final): las dos vías avanzan en
        // sentidos opuestos, así que la tangente debe estar a 180°, no a 0°.
        bool sameEnd = aStart == bStart;
        float expectedTangent = sameEnd ? 180f : 0f;

        Debug.Log(
            $"Check Seam: mi {(aStart ? "inicio" : "final")} con su {(bStart ? "inicio" : "final")} " +
            $"-> tangente esperada {expectedTangent:F0}°.");

        bool ok = true;

        ok &= Report("Distancia entre extremos", Vector3.Distance(ea.position, eb.position), 0.01f, "m");
        ok &= Report("Diferencia en Y", Mathf.Abs(ea.position.y - eb.position.y), 0.01f, "m");

        float tangentRaw = Vector3.Angle(ea.tangent, eb.tangent);
        float tangentDiff = Mathf.Abs(tangentRaw - expectedTangent);
        ok &= Report(
            $"Ángulo de tangente (crudo {tangentRaw:F1}°, esperado {expectedTangent:F0}°)",
            tangentDiff, 1f, "°");

        ok &= Report("Ángulo de up", Vector3.Angle(ea.up, eb.up), 1f, "°");

        // Bordes: al empalmar el mismo extremo el sentido de avance se invierte,
        // así que el borde izquierdo de una vía coincide con el derecho de la otra.
        Vector3 bLeft  = sameEnd ? eb.rightEdge : eb.leftEdge;
        Vector3 bRight = sameEnd ? eb.leftEdge  : eb.rightEdge;

        ok &= Report("Borde izquierdo", Vector3.Distance(ea.leftEdge, bLeft), 0.02f, "m");
        ok &= Report("Borde derecho", Vector3.Distance(ea.rightEdge, bRight), 0.02f, "m");

        ok &= Report("Road Width", Mathf.Abs(ea.roadWidth - eb.roadWidth), 0.001f, "m");
        ok &= Report("Curb Width", Mathf.Abs(ea.curbWidth - eb.curbWidth), 0.001f, "m");
        ok &= Report("Curb Height", Mathf.Abs(ea.curbHeight - eb.curbHeight), 0.001f, "m");
        ok &= Report("Bridge Depth", Mathf.Abs(ea.bridgeDepth - eb.bridgeDepth), 0.001f, "m");
    
        if (ea.bridge != eb.bridge)
        {
            Debug.LogWarning($"DIF Generate Bridge: {ea.bridge} vs {eb.bridge}");
            ok = false;
        }

        if (!ea.bankFade || !eb.bankFade)
        {
            string extra = sameEnd
                ? " Además, al empalmar el mismo extremo el peralte de una vía se refleja en la otra."
                : "";
            Debug.LogWarning(
                "DIF Bank Fade: activalo en los dos extremos o el peralte no casará " +
                "(la inclinación del asfalto no será 0 en el empalme)." + extra);
            ok = false;
        }

        if (Mathf.Abs(ea.bankFactor - eb.bankFactor) > 0.001f)
        {
            Debug.LogWarning(
                $"DIF Bank Factor: {ea.bankFactor:F3} vs {eb.bankFactor:F3} " +
                "(con Bank Fade activo solo afecta al centro del tramo)");
        }

        Debug.Log(ok 
        ? "<b>Seam OK</b>: los dos extremos coinciden."
        : "<b>Seam con diferencias</b>: revisa las lineas DIF");
    }
}
