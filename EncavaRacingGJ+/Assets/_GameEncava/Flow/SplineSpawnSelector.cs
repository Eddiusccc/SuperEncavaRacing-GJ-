using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Splines;

/// <summary>
/// Selecciona una posición y rotación aleatoria sobre una lista configurada de splines
/// para spawnear el autobús al inicio de cada run.
/// </summary>
public class SplineSpawnSelector : MonoBehaviour
{
    [Serializable]
    public class SpawnSplineEntry
    {
        [Tooltip("SplineRoadBuilder de la vía (si se asigna, se usa su SplineContainer y SplineIndex).")]
        public SplineRoadBuilder roadBuilder;

        [Tooltip("Alternativa si no usas SplineRoadBuilder: SplineContainer directo.")]
        public SplineContainer splineContainer;

        [Tooltip("Índice del spline dentro del SplineContainer (solo si no hay SplineRoadBuilder).")]
        public int splineIndex = 0;

        [Tooltip("Peso relativo para elegir esta vía frente a las demás.")]
        [Min(0.01f)]
        public float weight = 1f;

        [Tooltip("Rango normalizado (0..1) del spline donde puede aparecer el bus. Evita 0 y 1 si hay cruces.")]
        public Vector2 tRange = new Vector2(0.05f, 0.95f);

        [Tooltip("Si está activo, el bus puede aparecer mirando en cualquiera de los dos sentidos de la vía.")]
        public bool allowReverseDirection = false;

        public bool TryResolve(out SplineContainer container, out int index)
        {
            if (roadBuilder != null && roadBuilder.SplineContainer != null)
            {
                container = roadBuilder.SplineContainer;
                index = roadBuilder.SplineIndex;
            }
            else
            {
                container = splineContainer;
                index = splineIndex;
            }

            return container != null && index >= 0 && index < container.Splines.Count;
        }
    }

    [Header("Splines Permitidas")]
    [Tooltip("Lista de splines donde puede aparecer el autobús al iniciar la run.")]
    [SerializeField] List<SpawnSplineEntry> spawnSplines = new();

    [Header("Ajuste de Posición")]
    [Tooltip("Altura sobre la superficie de la carretera (o sobre el spline si no hay raycast) para evitar que las ruedas atraviesen el suelo.")]
    [SerializeField] float heightOffset = 0.6f;

    [Tooltip("Desplazamiento lateral máximo aleatorio desde el centro del carril (0 = siempre centrado).")]
    [SerializeField] float maxLateralOffset = 0f;

    [Tooltip("Si está activo, proyecta un raycast hacia abajo para apoyar el bus exactamente sobre la malla de la carretera.")]
    [SerializeField] bool snapToGround = true;

    [SerializeField] LayerMask groundMask = ~0;

    [Tooltip("Si está activo, inclina el bus según la pendiente del spline. Si está desactivado, solo usa la rotación horizontal (yaw).")]
    [SerializeField] bool alignPitchToSpline = false;

    [Header("Seguridad de Spawn")]
    [Tooltip("Distancia mínima respecto a cualquier BusStop para no aparecer justo encima de una parada.")]
    [SerializeField] float minDistanceFromStops = 12f;

    [Tooltip("Intentos máximos para encontrar una posición válida lejos de paradas.")]
    [SerializeField] int maxAttempts = 12;

    BusStop[] cachedStops;

    void Awake()
    {
        cachedStops = FindObjectsByType<BusStop>(FindObjectsSortMode.None);
    }

    /// <summary>
    /// Calcula una posición y rotación aleatoria válida sobre las splines configuradas.
    /// </summary>
    public bool TryGetRandomSpawnPose(out Vector3 position, out Quaternion rotation)
    {
        position = Vector3.zero;
        rotation = Quaternion.identity;

        var validEntries = CollectValidEntries(out float totalWeight);
        if (validEntries.Count == 0 || totalWeight <= 0f)
            return false;

        if (cachedStops == null || cachedStops.Length == 0)
            cachedStops = FindObjectsByType<BusStop>(FindObjectsSortMode.None);

        Vector3 fallbackPos = Vector3.zero;
        Quaternion fallbackRot = Quaternion.identity;
        bool hasFallback = false;

        int attempts = Mathf.Max(1, maxAttempts);
        for (int attempt = 0; attempt < attempts; attempt++)
        {
            SpawnSplineEntry entry = PickWeightedEntry(validEntries, totalWeight);
            if (!EvaluateEntryRandomPose(entry, out Vector3 candidatePos, out Quaternion candidateRot))
                continue;

            if (!hasFallback)
            {
                fallbackPos = candidatePos;
                fallbackRot = candidateRot;
                hasFallback = true;
            }

            if (IsFarEnoughFromStops(candidatePos))
            {
                position = candidatePos;
                rotation = candidateRot;
                return true;
            }
        }

        if (hasFallback)
        {
            position = fallbackPos;
            rotation = fallbackRot;
            return true;
        }

        return false;
    }

    List<SpawnSplineEntry> CollectValidEntries(out float totalWeight)
    {
        var list = new List<SpawnSplineEntry>();
        totalWeight = 0f;

        foreach (var entry in spawnSplines)
        {
            if (entry == null || !entry.TryResolve(out _, out _))
                continue;

            list.Add(entry);
            totalWeight += Mathf.Max(0.01f, entry.weight);
        }

        return list;
    }

    static SpawnSplineEntry PickWeightedEntry(List<SpawnSplineEntry> entries, float totalWeight)
    {
        float roll = UnityEngine.Random.Range(0f, totalWeight);
        float acc = 0f;

        for (int i = 0; i < entries.Count; i++)
        {
            acc += Mathf.Max(0.01f, entries[i].weight);
            if (roll <= acc)
                return entries[i];
        }

        return entries[entries.Count - 1];
    }

    bool EvaluateEntryRandomPose(SpawnSplineEntry entry, out Vector3 position, out Quaternion rotation)
    {
        position = Vector3.zero;
        rotation = Quaternion.identity;

        if (!entry.TryResolve(out SplineContainer container, out int index))
            return false;

        float minT = Mathf.Clamp01(Mathf.Min(entry.tRange.x, entry.tRange.y));
        float maxT = Mathf.Clamp01(Mathf.Max(entry.tRange.x, entry.tRange.y));
        float t = UnityEngine.Random.Range(minT, maxT);

        Vector3 splinePos = container.EvaluatePosition(index, t);
        Vector3 tangent = ((Vector3)container.EvaluateTangent(index, t)).normalized;
        Vector3 up = ((Vector3)container.EvaluateUpVector(index, t)).normalized;

        if (tangent.sqrMagnitude < 0.0001f) tangent = Vector3.forward;
        if (up.sqrMagnitude < 0.0001f) up = Vector3.up;

        if (entry.allowReverseDirection && UnityEngine.Random.value < 0.5f)
            tangent = -tangent;

        Vector3 right = Vector3.Cross(up, tangent).normalized;
        if (right.sqrMagnitude < 0.0001f) right = Vector3.right;

        float lateral = maxLateralOffset > 0f ? UnityEngine.Random.Range(-maxLateralOffset, maxLateralOffset) : 0f;
        Vector3 pos = splinePos + right * lateral;

        if (snapToGround && Physics.Raycast(pos + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 20f, groundMask, QueryTriggerInteraction.Ignore))
        {
            pos = hit.point + Vector3.up * heightOffset;
        }
        else
        {
            pos += up * heightOffset;
        }

        Vector3 forward = alignPitchToSpline ? tangent : Vector3.ProjectOnPlane(tangent, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;

        Vector3 rotUp = alignPitchToSpline ? up : Vector3.up;
        position = pos;
        rotation = Quaternion.LookRotation(forward, rotUp);
        return true;
    }

    bool IsFarEnoughFromStops(Vector3 pos)
    {
        if (minDistanceFromStops <= 0f || cachedStops == null)
            return true;

        float minSqr = minDistanceFromStops * minDistanceFromStops;
        foreach (var stop in cachedStops)
        {
            if (stop == null) continue;
            if ((stop.transform.position - pos).sqrMagnitude < minSqr)
                return false;
        }

        return true;
    }

    void OnDrawGizmosSelected()
    {
        if (spawnSplines == null) return;

        Gizmos.color = new Color(0.2f, 0.9f, 0.4f, 0.9f);
        foreach (var entry in spawnSplines)
        {
            if (entry == null || !entry.TryResolve(out SplineContainer container, out int index))
                continue;

            float minT = Mathf.Clamp01(Mathf.Min(entry.tRange.x, entry.tRange.y));
            float maxT = Mathf.Clamp01(Mathf.Max(entry.tRange.x, entry.tRange.y));

            const int steps = 16;
            Vector3 prev = (Vector3)container.EvaluatePosition(index, minT) + Vector3.up * 0.5f;
            for (int i = 1; i <= steps; i++)
            {
                float t = Mathf.Lerp(minT, maxT, i / (float)steps);
                Vector3 next = (Vector3)container.EvaluatePosition(index, t) + Vector3.up * 0.5f;
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
        }
    }
}
