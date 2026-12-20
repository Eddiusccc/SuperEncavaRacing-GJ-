using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Genera el relleno de un cruce, unión o bifurcación a partir de los extremos
/// de 2 a 4 <see cref="SplineRoadBuilder"/>.
/// </summary>
/// <remarks>
/// El pad se construye en espacio de mundo y su contorno coincide con los bordes
/// del asfalto de cada vía conectada. Tres submallas:
/// 0 = asfalto, 1 = estructura/concreto, 2 = pintura (pasos de cebra).
///
/// Requisitos:
/// - Las vías deben terminar rectas y planas en la boca (usa Bank Fade At Ends).
/// - Todas las bocas al mismo Y (tolerancia ~5 cm).
/// - El GameObject queda en identidad, igual que SplineRoadBuilder.
/// </remarks>
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class SplineJunction : MonoBehaviour
{
    /// <summary>Una vía conectada al cruce y el extremo que aporta.</summary>
    [Serializable]
    public struct Arm
    {
        [Tooltip("Vía que llega al cruce.")]
        public SplineRoadBuilder road;

        [Tooltip("Usa el inicio del spline en vez del final.")]
        public bool useStart;
    }

    /// <summary>Boca ya calculada, con sus dos bordes y su ángulo alrededor del centro.</summary>
    struct Mouth
    {
        public Vector3 center;      // centro del borde de asfalto
        public Vector3 outward;     // del centro del cruce hacia la boca
        public Vector3 a;           // borde del lado de ángulo creciente (hacia la boca siguiente)
        public Vector3 b;           // borde del lado de ángulo decreciente (hacia la boca anterior)
        public float angle;         // ángulo alrededor del centro
        public SplineRoadBuilder.EndInfo info;
    }

    [Header("Brazos (2 a 4)")]
    [Tooltip("Vías que se conectan al cruce. Cada una aporta un extremo.")]
    [SerializeField] Arm[] arms = new Arm[2];

    [Header("Geometría")]
    [Tooltip("Grosor de la losa cuando ninguna vía es puente, en metros.")]
    [SerializeField] float depth = 0.4f;

    [Tooltip("Si algún brazo es puente, usa su Bridge Depth para la losa del cruce.")]
    [SerializeField] bool matchBridgeDepth = true;

    [Tooltip("Ajuste fino vertical del pad, en metros. Úsalo si ves z-fighting.")]
    [SerializeField] float surfaceOffset = 0f;

    [Tooltip("Metros que cubre una repetición de la textura de asfalto. Debe coincidir con Road UV Tile Size.")]
    [SerializeField] float roadUvTileSize = 8f;

    [Tooltip("Metros que cubre una repetición de la textura de estructura.")]
    [SerializeField] float structureUvTileSize = 4f;

    [Tooltip("Genera o actualiza un MeshCollider con la malla del cruce.")]
    [SerializeField] bool generateCollider = true;

    [Header("Materiales")]
    [Tooltip("Asfalto del pad (Element 0).")]
    [SerializeField] Material roadMaterial;

    [Tooltip("Concreto de las paredes y el fondo (Element 1). Si se deja vacío, usa el asfalto.")]
    [SerializeField] Material structureMaterial;

    [Tooltip("Pintura de las cebras (Element 2). Si se deja vacío, usa la estructura.")]
    [SerializeField] Material paintMaterial;

    [Header("Paso de cebra (opcional)")]
    [Tooltip("Genera una cebra en cada boca.")]
    [SerializeField] bool generateCrosswalks = false;

    [Tooltip("Distancia desde la boca hacia el centro donde empieza la cebra, en metros.")]
    [SerializeField] float crosswalkInset = 0.5f;

    [Tooltip("Largo de la cebra en el sentido de la vía, en metros.")]
    [SerializeField] float crosswalkWidth = 2.5f;

    [Tooltip("Ancho de cada franja blanca, en metros.")]
    [SerializeField] float stripeWidth = 0.45f;

    [Tooltip("Separación entre franjas blancas, en metros.")]
    [SerializeField] float stripeGap = 0.45f;

    [Tooltip("Altura de la pintura sobre el asfalto, en metros. Evita z-fighting.")]
    [SerializeField] float paintHeight = 0.01f;

    MeshFilter meshFilter;
    MeshRenderer meshRenderer;
    Mesh mesh;

    void Reset()
    {
        meshFilter = GetComponent<MeshFilter>();
        meshRenderer = GetComponent<MeshRenderer>();
    }

    void OnValidate()
    {
        depth = Mathf.Max(0.01f, depth);
        roadUvTileSize = Mathf.Max(0.25f, roadUvTileSize);
        structureUvTileSize = Mathf.Max(0.25f, structureUvTileSize);
        crosswalkInset = Mathf.Max(0f, crosswalkInset);
        crosswalkWidth = Mathf.Max(0.1f, crosswalkWidth);
        stripeWidth = Mathf.Max(0.05f, stripeWidth);
        stripeGap = Mathf.Max(0.01f, stripeGap);
        paintHeight = Mathf.Max(0f, paintHeight);
    }

    /// <summary>
    /// Recolecta las bocas, calcula el contorno y genera la malla del cruce.
    /// </summary>
    [ContextMenu("Bake Junction")]
    public void Bake()
    {
        if (!TryBuildPad(true, out List<Mouth> mouths, out List<SplineRoadBuilder.EndInfo> infos,
                out List<Vector3> outline, out Vector3 flatCenter, out Vector3 up))
            return;

        // 1) Listas de malla.
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var asphalt = new List<int>();
        var structure = new List<int>();
        var paint = new List<int>();

        // 2) Tapa superior en abanico desde el centro.
        for (int i = 0; i < outline.Count; i++)
        {
            Vector3 a = outline[i];
            Vector3 b = outline[(i + 1) % outline.Count];
            AddTriangle(vertices, normals, uvs, asphalt, flatCenter, a, b, up);
        }

        WarnIfFanFolds(outline, flatCenter, up);

        // 3) Grosor de la losa.
        float padDepth = depth;

        if (matchBridgeDepth)
        {
            foreach (var info in infos)
            {
                if (info.bridge)
                    padDepth = Mathf.Max(padDepth, info.bridgeDepth);
            }
        }

        Vector3 down = -up * padDepth;

        // 4) Paredes laterales solo en las esquinas, no en las bocas.
        for (int i = 0; i < mouths.Count; i++)
        {
            Mouth current = mouths[i];
            Mouth next = mouths[(i + 1) % mouths.Count];
            AddWall(vertices, normals, uvs, structure, current.a, next.b, down, flatCenter, up);
        }

        // 5) Fondo.
        Vector3 bottomCenter = flatCenter + down;

        for (int i = 0; i < outline.Count; i++)
        {
            Vector3 a = outline[i] + down;
            Vector3 b = outline[(i + 1) % outline.Count] + down;
            AddTriangle(vertices, normals, uvs, structure, bottomCenter, a, b, -up);
        }

        // 6) Cebras opcionales.
        if (generateCrosswalks)
        {
            foreach (var mouth in mouths)
                AddCrosswalk(vertices, normals, uvs, paint, mouth, up);
        }

        // 7) Construir el Mesh. Se reutiliza el que ya esté en el MeshFilter
        //    (por ejemplo tras recargar el dominio) para no crear uno nuevo.
        if (meshFilter == null) meshFilter = GetComponent<MeshFilter>();
        if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();

        if (mesh == null)
        {
            Mesh existing = meshFilter.sharedMesh;
            mesh = existing != null && existing.name == "SplineJunction"
                ? existing
                : new Mesh { name = "SplineJunction" };
        }

        mesh.Clear();

        // Por si un cruce acumula muchos vértices (varios brazos con pasos de
        // cebra): 32 bits evita el desbordamiento del búfer de índices.
        mesh.indexFormat = IndexFormat.UInt32;

        mesh.subMeshCount = 3;

        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);

        mesh.SetIndices(asphalt.ToArray(), MeshTopology.Triangles, 0);
        mesh.SetIndices(structure.ToArray(), MeshTopology.Triangles, 1);
        mesh.SetIndices(paint.ToArray(), MeshTopology.Triangles, 2);

        mesh.RecalculateTangents();
        mesh.RecalculateBounds();

        meshFilter.sharedMesh = mesh;

        // 8) Materiales por submalla.
        if (roadMaterial == null)
            Debug.LogWarning("SplineJunction: no hay material de asfalto asignado.", this);

        Material asphaltMat = roadMaterial;
        Material structMat = structureMaterial != null ? structureMaterial : asphaltMat;
        Material paintMat = paintMaterial != null ? paintMaterial : structMat;

        meshRenderer.sharedMaterials = new[] { asphaltMat, structMat, paintMat };

        // 9) Colisión.
        if (generateCollider)
        {
            var col = GetComponent<MeshCollider>();
            if (col == null) col = gameObject.AddComponent<MeshCollider>();
            col.sharedMesh = mesh;
        }

        // 10) La malla está en mundo: el objeto va en identidad.
        transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        transform.localScale = Vector3.one;

        // Igual que SplineRoadBuilder: un padre con escala deformaría la malla,
        // porque los vértices ya están en coordenadas de mundo.
        Transform parent = transform.parent;
        if (parent != null && (parent.lossyScale - Vector3.one).sqrMagnitude > 0.000001f)
        {
            Debug.LogWarning(
                "SplineJunction: el padre tiene escala distinta de 1. " +
                "La malla se genera en espacio de mundo y se deformará.", this);
        }

        Debug.Log(
            $"SplineJunction: generado ({infos.Count} brazos, {outline.Count} vértices, " +
            $"profundidad {padDepth:F1} m, cebras={generateCrosswalks}).", this);
    }

    /// <summary>Borra la malla y el collider generados.</summary>
    [ContextMenu("Clear Junction")]
    public void Clear()
    {
        if (mesh != null) mesh.Clear();
        if (meshFilter != null) meshFilter.sharedMesh = null;

        var col = GetComponent<MeshCollider>();
        if (col != null) col.sharedMesh = null;
    }

    // ---------------------------------------------------------------------
    // Cálculo del pad (lo comparten Bake y el gizmo)
    // ---------------------------------------------------------------------

    /// <summary>
    /// Proyecta un punto al plano del pad (normal <paramref name="up"/> que pasa por
    /// <paramref name="center"/>) y le aplica el ajuste vertical.
    /// </summary>
    static Vector3 Flatten(Vector3 p, Vector3 center, Vector3 up, float offset)
    {
        return p - up * Vector3.Dot(p - center, up) + up * offset;
    }

    /// <summary>
    /// Reúne las bocas, las ordena por ángulo y devuelve el contorno del pad.
    /// Devuelve false (y no genera nada) si falta un brazo o los datos no son válidos.
    /// </summary>
    bool TryBuildPad(bool logWarnings,
                     out List<Mouth> mouths,
                     out List<SplineRoadBuilder.EndInfo> infos,
                     out List<Vector3> outline,
                     out Vector3 flatCenter,
                     out Vector3 up)
    {
        mouths = null;
        outline = null;
        flatCenter = Vector3.zero;
        up = Vector3.up;

        if (!TryGetArms(logWarnings, out infos)) return false;

        // 1) Centro y plano medio del cruce.
        Vector3 center = Vector3.zero;
        Vector3 upSum = Vector3.zero;

        foreach (var info in infos)
        {
            center += info.position;
            upSum += info.up;
        }

        center /= infos.Count;
        up = upSum.sqrMagnitude > 0.0001f ? upSum.normalized : Vector3.up;

        if (logWarnings) WarnIfMismatched(infos, up);

        Vector3 offset = up * surfaceOffset;
        flatCenter = center + offset;

        // 2) Referencia angular para ordenar las bocas.
        Vector3 fwdRef = Vector3.ProjectOnPlane(infos[0].position - center, up);
        if (fwdRef.sqrMagnitude < 0.0001f) fwdRef = Vector3.forward;
        fwdRef.Normalize();

        mouths = new List<Mouth>(infos.Count);

        foreach (var info in infos)
        {
            Vector3 mouthCenter = Flatten(info.position, center, up, surfaceOffset);
            Vector3 outward = Vector3.ProjectOnPlane(mouthCenter - flatCenter, up);

            if (outward.sqrMagnitude < 0.0001f)
            {
                if (logWarnings)
                {
                    Debug.LogWarning(
                        "SplineJunction: una boca coincide con el centro del cruce. Revisa los brazos.",
                        this);
                }
                return false;
            }

            outward.Normalize();

            // Cross(outward, up) apunta hacia el ángulo DECRECIENTE.
            // Por eso el borde con menor proyección sobre él es el del lado
            // de ángulo creciente, que guardamos como 'a'.
            Vector3 lateral = Vector3.Cross(outward, up).normalized;

            Vector3 ea = Flatten(info.leftEdge, center, up, surfaceOffset);
            Vector3 eb = Flatten(info.rightEdge, center, up, surfaceOffset);

            // Deja en 'a' el borde del lado de ángulo creciente.
            if (Vector3.Dot(ea - mouthCenter, lateral) > Vector3.Dot(eb - mouthCenter, lateral))
                (ea, eb) = (eb, ea);

            float angle = Vector3.SignedAngle(fwdRef, outward, up);

            mouths.Add(new Mouth
            {
                center = mouthCenter,
                outward = outward,
                a = ea,
                b = eb,
                angle = angle,
                info = info
            });
        }

        mouths.Sort((x, y) => x.angle.CompareTo(y.angle));

        // 3) Contorno. Se recorre en el sentido del ángulo creciente:
        //    primero el borde "de bajada" (b) y luego el "de subida" (a).
        //    Así el segmento a_i -> b_(i+1) es la esquina entre dos bocas,
        //    y no una diagonal que cruzaría la boca.
        outline = new List<Vector3>(mouths.Count * 2);

        foreach (var mouth in mouths)
        {
            outline.Add(mouth.b);
            outline.Add(mouth.a);
        }

        // Aviso si las bocas no están a la misma altura.
        float minY = float.MaxValue, maxY = float.MinValue;
        foreach (var info in infos)
        {
            minY = Mathf.Min(minY, info.position.y);
            maxY = Mathf.Max(maxY, info.position.y);
        }
        if (maxY - minY > 0.05f)
            Debug.LogWarning($"SplineJunction: las bocas están a distinta altura ({maxY - minY:F2} m). El pad se aplana a la media.", this);

        return true;
    }

    bool TryGetArms(bool logWarnings, out List<SplineRoadBuilder.EndInfo> infos)
    {
        infos = new List<SplineRoadBuilder.EndInfo>();

        if (arms == null || arms.Length < 2)
        {
            if (logWarnings)
                Debug.LogWarning("SplineJunction: necesitas al menos 2 brazos.", this);
            return false;
        }

        for (int i = 0; i < arms.Length; i++)
        {
            var arm = arms[i];

            if (arm.road == null)
            {
                if (logWarnings)
                    Debug.LogWarning($"SplineJunction: el brazo {i} no tiene SplineRoadBuilder.", this);
                return false;
            }

            var info = arm.road.GetEndInfo(arm.useStart);

            if (info.tangent.sqrMagnitude < 0.0001f)
            {
                if (logWarnings)
                {
                    Debug.LogWarning(
                        $"SplineJunction: el brazo {i} no tiene un SplineContainer o spline válido.",
                        this);
                }
                return false;
            }

            infos.Add(info);
        }

        return infos.Count >= 2;
    }

    void WarnIfMismatched(List<SplineRoadBuilder.EndInfo> infos, Vector3 up)
    {
        float minY = float.MaxValue;
        float maxY = float.MinValue;
        int noFade = 0;

        foreach (var info in infos)
        {
            minY = Mathf.Min(minY, info.position.y);
            maxY = Mathf.Max(maxY, info.position.y);

            float upAngle = Vector3.Angle(info.up, up);
            if (upAngle > 2f)
            {
                Debug.LogWarning(
                    $"SplineJunction: un brazo tiene el up girado {upAngle:F1}° respecto a la media. " +
                    "El pad se aplana y el borde puede no coincidir.", this);
            }

            if (!info.bankFade) noFade++;
        }

        if (noFade > 0)
        {
            Debug.LogWarning(
                $"SplineJunction: {noFade} brazo(s) tienen Bank Fade At Ends desactivado. " +
                "El borde del asfalto no quedará plano y el pad no casará.", this);
        }

        if (maxY - minY > 0.05f)
        {
            Debug.LogWarning(
                $"SplineJunction: las bocas están a distinta altura ({maxY - minY:F2} m). " +
                "El pad se aplana a la media; iguala el Y de los splines.", this);
        }
    }

    void WarnIfFanFolds(List<Vector3> outline, Vector3 center, Vector3 up)
    {
        int sign = 0;

        for (int i = 0; i < outline.Count; i++)
        {
            Vector3 a = outline[i] - center;
            Vector3 b = outline[(i + 1) % outline.Count] - center;
            float area = Vector3.Dot(Vector3.Cross(a, b), up);

            if (Mathf.Abs(area) < 0.0001f) continue;

            int currentSign = area > 0f ? 1 : -1;
            if (sign == 0) sign = currentSign;
            else if (currentSign != sign)
            {
                Debug.LogWarning(
                    "SplineJunction: el contorno no es estrellado respecto al centro; " +
                    "el pad puede solaparse. Acerca los brazos o revisa sus ángulos.", this);
                return;
            }
        }
    }

    // ---------------------------------------------------------------------
    // Generación de geometría
    // ---------------------------------------------------------------------

    void AddWall(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs,
                 List<int> indices, Vector3 a, Vector3 b, Vector3 down,
                 Vector3 center, Vector3 up)
    {
        Vector3 edge = b - a;
        if (edge.sqrMagnitude < 0.0001f) return;

        Vector3 outward = Vector3.Cross(up, edge);
        if (outward.sqrMagnitude < 0.0001f) return;
        outward.Normalize();

        // Asegura que la pared mire hacia fuera del polígono.
        if (Vector3.Dot(outward, a - center) < 0f) outward = -outward;

        float uMax = edge.magnitude / structureUvTileSize;
        float vMax = (-down).magnitude / structureUvTileSize;

        AddQuad(vertices, normals, uvs, indices,
            a, b, b + down, a + down, outward,
            new Vector2(0f, 0f), new Vector2(uMax, 0f),
            new Vector2(uMax, vMax), new Vector2(0f, vMax));
    }

    void AddCrosswalk(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs,
                      List<int> indices, Mouth mouth, Vector3 up)
    {
        Vector3 mouthCenter = (mouth.a + mouth.b) * 0.5f;

        Vector3 lateral = mouth.b - mouth.a;
        float width = lateral.magnitude;
        if (width < 0.01f) return;
        lateral /= width;

        // Hacia dentro del cruce.
        Vector3 dir = -mouth.outward;

        float halfWidth = width * 0.5f;
        Vector3 lift = up * paintHeight;

        Vector3 start = mouthCenter + dir * crosswalkInset + lift;
        Vector3 end = start + dir * crosswalkWidth;

        for (float t = -halfWidth + stripeGap * 0.5f;
             t + stripeWidth <= halfWidth;
             t += stripeWidth + stripeGap)
        {
            Vector3 a = start + lateral * t;
            Vector3 b = start + lateral * (t + stripeWidth);
            Vector3 c = end + lateral * (t + stripeWidth);
            Vector3 d = end + lateral * t;

            AddQuad(vertices, normals, uvs, indices, a, b, c, d, up);
        }
    }

    Vector2 Uv(Vector3 p) => new Vector2(p.x / roadUvTileSize, p.z / roadUvTileSize);

    void AddTriangle(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs,
                     List<int> indices, Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
    {
        int i0 = vertices.Count;
        Vector3 cross = Vector3.Cross(b - a, c - a);

        if (Vector3.Dot(cross, normal) >= 0f)
        {
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            uvs.Add(Uv(a)); uvs.Add(Uv(b)); uvs.Add(Uv(c));
        }
        else
        {
            vertices.Add(a); vertices.Add(c); vertices.Add(b);
            uvs.Add(Uv(a)); uvs.Add(Uv(c)); uvs.Add(Uv(b));
        }

        normals.Add(normal); normals.Add(normal); normals.Add(normal);

        indices.Add(i0); indices.Add(i0 + 1); indices.Add(i0 + 2);
    }

    void AddQuad(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs,
                 List<int> indices,
                 Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
    {
        AddQuad(vertices, normals, uvs, indices,
            a, b, c, d, normal,
            Uv(a), Uv(b), Uv(c), Uv(d));
    }

    void AddQuad(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs,
                 List<int> indices,
                 Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal,
                 Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector2 uvD)
    {
        Vector3 faceNormal = Vector3.Cross(b - a, c - a);
        bool flip = Vector3.Dot(faceNormal, normal) < 0f;

        int i0 = vertices.Count;

        if (!flip)
        {
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            uvs.Add(uvA); uvs.Add(uvB); uvs.Add(uvC); uvs.Add(uvD);
        }
        else
        {
            vertices.Add(a); vertices.Add(d); vertices.Add(c); vertices.Add(b);
            uvs.Add(uvA); uvs.Add(uvD); uvs.Add(uvC); uvs.Add(uvB);
        }

        normals.Add(normal); normals.Add(normal); normals.Add(normal); normals.Add(normal);

        indices.Add(i0); indices.Add(i0 + 1); indices.Add(i0 + 2);
        indices.Add(i0); indices.Add(i0 + 2); indices.Add(i0 + 3);
    }

    // ---------------------------------------------------------------------
    // Gizmo: dibuja el contorno real que generaría Bake
    // ---------------------------------------------------------------------

    void OnDrawGizmosSelected()
    {
        if (!TryBuildPad(false, out List<Mouth> mouths, out _, out List<Vector3> outline,
                out Vector3 flatCenter, out _))
            return;

        Gizmos.color = new Color(0.15f, 0.9f, 1f);

        for (int i = 0; i < outline.Count; i++)
            Gizmos.DrawLine(outline[i], outline[(i + 1) % outline.Count]);

        foreach (var mouth in mouths)
        {
            Gizmos.DrawLine(mouth.center, flatCenter);
            Gizmos.DrawSphere(mouth.a, 0.1f);
            Gizmos.DrawSphere(mouth.b, 0.1f);
        }

        Gizmos.color = Color.yellow;
        Gizmos.DrawSphere(flatCenter, 0.2f);
    }
}
