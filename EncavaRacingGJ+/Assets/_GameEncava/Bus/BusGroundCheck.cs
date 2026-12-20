using UnityEngine;

/// <summary>
/// Sistema de detección de contacto con el suelo mediante raycasts en las ruedas del autobús.
/// Calcula el estado de contacto, la normal promedio de la superficie, el ángulo de pendiente
/// y el cabeceo del terreno entre ejes delantero y trasero.
/// </summary>
public class BusGroundCheck : MonoBehaviour
{
    [Header("Ruedas (puntos de contacto con el suelo)")]
    [Tooltip("Puntos de origen en cada rueda (delanteras y traseras; mínimo 2 requeridas).")]
    [SerializeField] Transform[] probes;

    [Header("Detección")]
    [Tooltip("Máscara de capas considerada como superficie transitable.")]
    [SerializeField] LayerMask groundMask = ~0;

    [Tooltip("Distancia por encima de la rueda desde donde se dispara el raycast hacia abajo.")]
    [SerializeField] float startHeight = 0.5f;

    [Tooltip("Distancia por debajo de la rueda que aún se considera contacto con el suelo.")]
    [SerializeField] float reach = 0.25f;

    [Tooltip("Ángulo de pendiente máximo admisible para considerar el suelo como transitable.")]
    [SerializeField] float maxSlopeAngle = 45f;

    [Tooltip("Número mínimo de ruedas que deben estar en contacto para considerarse en suelo.")]
    [SerializeField, Range(1, 4)] int minWheelsGrounded = 2;

    [Tooltip("Tiempo de gracia en segundos tras perder contacto para tolerar baches sin despegar de inmediato.")]
    [SerializeField] float groundedGrace = 0.1f;

    [Header("Estabilidad de la normal")]
    [Tooltip("Ángulo máximo (grados) entre las normales de dos ruedas para considerarlas parte de la misma superficie. " +
             "Descarta taludes, bordillos o paredes donde solo apoya una rueda.")]
    [SerializeField] float sameSurfaceAngle = 18f;

    [Tooltip("Velocidad de suavizado de la normal del suelo (1/s). Mayor = reacción más rápida; menor = más estable.")]
    [SerializeField] float normalSmoothing = 12f;

    [Tooltip("Velocidad de suavizado del cabeceo del terreno (1/s).")]
    [SerializeField] float pitchSmoothing = 10f;

    bool[] wheelHit;
    Vector3[] hitNormals;
    Vector3[] hitPoints;
    bool[] hitFront;
    float graceTimer;

    /// <summary>Indica si el vehículo se considera actualmente apoyado sobre el suelo.</summary>
    public bool IsGrounded { get; private set; }

    /// <summary>Normal promedio de las superficies donde hacen contacto las ruedas.</summary>
    public Vector3 Normal { get; private set; } = Vector3.up;

    /// <summary>Ángulo de inclinación del terreno en grados con respecto a la vertical.</summary>
    public float SlopeAngle { get; private set; }

    /// <summary>Cantidad de ruedas actualmente en contacto físico con el suelo.</summary>
    public int GroundedWheels { get; private set; }

    /// <summary>Ángulo de cabeceo del terreno en grados formado entre los ejes delantero y trasero (+ = morro arriba).</summary>
    public float GroundPitch { get; private set; }

    void Awake()
    {
        if (probes == null || probes.Length == 0)
        {
            Debug.LogError("BusGroundCheck: asigna al menos 2 puntos de rueda en 'Probes'.", this);
            probes = new Transform[0];
        }
        wheelHit = new bool[probes.Length];
        hitNormals = new Vector3[probes.Length];
        hitPoints = new Vector3[probes.Length];
        hitFront = new bool[probes.Length];
    }

    /// <summary>
    /// Realiza los raycasts de cada rueda y recalcula normales, pendientes y estado de contacto.
    /// Diseñado para invocarse periódicamente desde el motor en FixedUpdate.
    /// </summary>
    public void Refresh()
    {
        float dt = Time.fixedDeltaTime;
        int hits = 0;
        float length = startHeight + reach;

        // 1) Recoger los impactos y guardar sus datos.
        for (int i = 0; i < probes.Length; i++)
        {
            Vector3 origin = probes[i].position + Vector3.up * startHeight;
            wheelHit[i] = Physics.Raycast(origin, Vector3.down, out RaycastHit hit, length,
                                        groundMask, QueryTriggerInteraction.Ignore);
            if (!wheelHit[i]) continue;

            hitNormals[hits] = hit.normal;
            hitPoints[hits] = hit.point;
            // Determina si la rueda se encuentra por delante o detrás del origen local del vehículo
            hitFront[hits] = transform.InverseTransformPoint(probes[i].position).z > 0f;
            hits++;
        }

        GroundedWheels = hits;

        // 2) Elegir la superficie dominante. Si una o dos ruedas tocan un talud o una
        // pared, sus normales se descartan en lugar de inclinar todo el autobús.
        Vector3 targetNormal = hits > 0 ? GetDominantNormal(hits) : Vector3.up;
        float targetSlope = hits > 0 ? Vector3.Angle(targetNormal, Vector3.up) : 0f;

        // 3) Filtrar la normal en el tiempo. Esto elimina el temblor que produce el
        // terreno poligonal y evita que el Rigidbody cambie de inclinación de golpe.
        if (hits > 0)
        {
            Normal = SmoothNormal(Normal, targetNormal, normalSmoothing, dt);
        }
        else if (!IsGrounded)
        {
            // Sin contacto y fuera del tiempo de gracia: volver suavemente a la vertical.
            Normal = SmoothNormal(Normal, Vector3.up, normalSmoothing, dt);
        }

        SlopeAngle = Vector3.Angle(Normal, Vector3.up);

        // 4) Cabeceo del terreno usando solo las ruedas que pertenecen a la superficie dominante.
        GroundPitch = Mathf.Lerp(GroundPitch, GetGroundPitch(hits, targetNormal),
                                 1f - Mathf.Exp(-Mathf.Max(pitchSmoothing, 0.01f) * dt));

        // Tolerancia: no pierde el suelo por un bache de un instante.
        // Se usa la pendiente objetivo (sin suavizar) para no retrasar la pérdida de suelo.
        bool raw = hits >= minWheelsGrounded && targetSlope <= maxSlopeAngle;
        graceTimer = raw ? groundedGrace : graceTimer - dt;
        IsGrounded = graceTimer > 0f;
    }

    /// <summary>
    /// Devuelve el promedio de las normales que forman el grupo más numeroso de superficies
    /// similares. En caso de empate prefiere la normal más vertical (normalmente el asfalto),
    /// de modo que una rueda apoyada en la ladera no incline el autobús entero.
    /// </summary>
    Vector3 GetDominantNormal(int hits)
    {
        int bestCount = 0;
        float bestUp = -1f;
        Vector3 best = Vector3.up;

        for (int i = 0; i < hits; i++)
        {
            int count = 0;
            Vector3 sum = Vector3.zero;

            for (int j = 0; j < hits; j++)
            {
                if (Vector3.Angle(hitNormals[i], hitNormals[j]) <= sameSurfaceAngle)
                {
                    sum += hitNormals[j];
                    count++;
                }
            }

            Vector3 avg = sum.sqrMagnitude > 0.0001f ? sum.normalized : Vector3.up;
            if (avg.y <= 0f) continue;

            if (count > bestCount || (count == bestCount && avg.y > bestUp))
            {
                bestCount = count;
                bestUp = avg.y;
                best = avg;
            }
        }

        return best;
    }

    /// <summary>
    /// Calcula el cabeceo entre el eje delantero y el trasero usando únicamente los
    /// impactos que pertenecen a la superficie dominante.
    /// </summary>
    float GetGroundPitch(int hits, Vector3 dominantNormal)
    {
        Vector3 frontSum = Vector3.zero, rearSum = Vector3.zero;
        int frontHits = 0, rearHits = 0;

        for (int i = 0; i < hits; i++)
        {
            if (Vector3.Angle(hitNormals[i], dominantNormal) > sameSurfaceAngle) continue;

            if (hitFront[i]) { frontSum += hitPoints[i]; frontHits++; }
            else { rearSum += hitPoints[i]; rearHits++; }
        }

        if (frontHits == 0 || rearHits == 0) return 0f;

        Vector3 d = frontSum / frontHits - rearSum / rearHits;
        float flat = new Vector2(d.x, d.z).magnitude;
        return flat > 0.01f ? Mathf.Atan2(d.y, flat) * Mathf.Rad2Deg : 0f;
    }

    /// <summary>
    /// Interpola una normal de forma independiente del framerate.
    /// </summary>
    static Vector3 SmoothNormal(Vector3 current, Vector3 target, float speed, float dt)
    {
        if (speed <= 0f) return target;
        float t = 1f - Mathf.Exp(-speed * dt);
        Vector3 n = Vector3.Slerp(current, target, t);
        return n.sqrMagnitude > 0.0001f ? n.normalized : Vector3.up;
    }

    void OnDrawGizmosSelected()
    {
        if (probes == null) return;
        float length = startHeight + reach;

        for (int i = 0; i < probes.Length; i++)
        {
            if (probes[i] == null) continue;
            bool hit = Application.isPlaying && wheelHit != null && i < wheelHit.Length && wheelHit[i];
            Gizmos.color = hit ? Color.green : Color.red;

            Vector3 origin = probes[i].position + Vector3.up * startHeight;
            Gizmos.DrawLine(origin, origin + Vector3.down * length);
            Gizmos.DrawWireSphere(probes[i].position, 0.1f);
        }
    }
}