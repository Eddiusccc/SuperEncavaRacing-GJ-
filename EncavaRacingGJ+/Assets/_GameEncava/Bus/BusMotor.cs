using Framework.Core;
using Framework.Input;
using UnityEngine;

/// <summary>
/// Evento que se publica cuando la velocidad del autobús cambia.
/// </summary>
public readonly struct BusSpeedChanged
{
    /// <summary>La velocidad actual del autobús.</summary>
    public readonly float Speed;
    /// <summary>La velocidad máxima actual del autobús.</summary>
    public readonly float Max;
    /// <summary>
    /// Constructor para <see cref="BusSpeedChanged"/>.
    /// </summary>
    /// <param name="speed">Velocidad actual.</param>
    /// <param name="max">Velocidad máxima.</param>
    public BusSpeedChanged(float speed, float max) { Speed = speed; Max = max; }
}

/// <summary>
/// Evento que se publica cuando el autobús colisiona significativamente.
/// </summary>
public readonly struct BusCrashed
{
    /// <summary>La magnitud del impacto de la colisión en m/s.</summary>
    public readonly float Impact;      // m/s de la colisión
    /// <summary>
    /// Constructor para <see cref="BusCrashed"/>.
    /// </summary>
    /// <param name="impact">Magnitud del impacto.</param>
    public BusCrashed(float impact) => Impact = impact;
}

/// <summary>
/// Componente que gestiona el movimiento físico y las interacciones del autobús.
/// Requiere un Rigidbody en el mismo GameObject.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class BusMotor : MonoBehaviour
{
    [Header("Configuración")]
    [SerializeField] BusConfig config;
    [SerializeField] InputReader input;
    [SerializeField] BusGroundCheck ground;

    [Header("Contacto con el suelo")]
    [Tooltip("Anula la fricción de los colliders del bus contra el terreno. Este controlador ya gestiona la velocidad; " +
             "dejar la fricción por defecto de Unity hace que el box collider frene el autobús como si arrastrara.")]
    [SerializeField] bool useFrictionlessContact = true;

    static PhysicsMaterial frictionlessMaterial;

    /// <summary>Indica si el autobús está tocando el suelo.</summary>
    public bool IsGrounded => ground.IsGrounded;
    /// <summary>El ángulo de inclinación del terreno bajo el autobús (en grados).
    /// Positivo si el morro está hacia arriba, negativo si está hacia abajo.</summary>
    public float GroundPitch => ground.GroundPitch;    // grados: + = morro hacia arriba
    Rigidbody rb;
    float speed;            // REAL, a lo largo del chasis: + adelante, - reversa
    float lateral;          // REAL, deslizamiento lateral
    float steerAngle;       // grados de las ruedas delanteras
    float lastSpeed;
    float boostTimer, boostCooldown, invulnTimer, lastPublished;

    /// <summary>Las estadísticas actuales del autobús, obtenidas de <see cref="BusStats"/>.</summary>
    public BusStats Stats { get; } = new();
    /// <summary>Velocidad del autobús hacia adelante (a lo largo de su eje Z local).</summary>
    public float ForwardSpeed => speed;
    /// <summary>Velocidad de deslizamiento lateral del autobús (a lo largo de su eje X local).</summary>
    public float LateralSpeed => lateral;
    /// <summary>Ángulo de dirección actual de las ruedas delanteras (en grados).</summary>
    public float SteerAngle => steerAngle;
    /// <summary>Ángulo de guiñada (yaw) del autobús en el eje Y (rotación horizontal).</summary>
    public float YawAngle => Mathf.DeltaAngle(0f, rb.rotation.eulerAngles.y);
    /// <summary>Rotación del cuerpo del autobús en el eje X (balanceo).</summary>
    public float BodyRoll { get; private set; }
    /// <summary>Rotación del cuerpo del autobús en el eje Z (cabeceo).</summary>
    public float BodyPitch { get; private set; }
    /// <summary>Indica si el autobús está actualmente en modo boost.</summary>
    public bool IsBoosting => boostTimer > 0f;
    /// <summary>Indica si el autobús se está moviendo en reversa.</summary>
    public bool IsReversing => speed < -0.1f;
    /// <summary>Configuración actual del autobús.</summary>
    public BusConfig Config => config;

    /// <summary>
    /// Método llamado cuando el script se carga o el Inspector restablece un valor.
    /// Asigna automáticamente el componente <see cref="BusGroundCheck"/> si existe.
    /// </summary>
    void Reset() => ground = GetComponent<BusGroundCheck>();

    /// <summary>
    /// Se llama cuando el script se carga.
    /// Inicializa el Rigidbody y configura sus restricciones físicas y modo de detección de colisiones.
    /// </summary>
    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        // Solo congelamos X y Z: el bus puede girar en Y (rumbo) y la física resuelve los choques
        rb.constraints = RigidbodyConstraints.FreezeRotationZ;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        // Baja el centro de masas para subir rampas más suave y con menos tendencia a engancharse
        rb.centerOfMass = new Vector3(0f, -0.4f, 0f);

        if (useFrictionlessContact) ApplyFrictionlessContact();
    }

    /// <summary>
    /// Asigna un material sin fricción a todos los colliders del bus. Sin esto, el contacto
    /// del box collider con la carretera aplica la fricción por defecto de Unity (0.6) y
    /// frena el vehículo aunque el motor siga empujando.
    /// </summary>
    void ApplyFrictionlessContact()
    {
        if (frictionlessMaterial == null)
        {
            frictionlessMaterial = new PhysicsMaterial("BusFrictionless")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounciness = 0f,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            frictionlessMaterial.hideFlags = HideFlags.DontSave;
        }

        foreach (var col in GetComponentsInChildren<Collider>(true))
        {
            if (!col.isTrigger) col.sharedMaterial = frictionlessMaterial;
        }
    }

    /// <summary>
    /// Se suscribe al evento de entrada de "Dash" cuando el componente se habilita.
    /// </summary>
    void OnEnable()  => input.DashPressed += TryBoost;
    /// <summary>
    /// Se desuscribe del evento de entrada de "Dash" cuando el componente se deshabilita.
    /// </summary>
    void OnDisable() => input.DashPressed -= TryBoost;

    /// <summary>
    /// Intenta activar el boost del autobús si no está activo y el cooldown ha terminado.
    /// </summary>
    void TryBoost()
    {
        if (IsBoosting || boostCooldown > 0f) return;
        boostTimer = config.boostDuration;
        float cdMod = Stats.Get(StatType.BoostCooldown, 1f);
        boostCooldown = config.boostCooldown / Mathf.Max(cdMod, 0.1f);
        AudioManager.Instance?.PlaySFXAtPoint("Nitro", transform.position);
    }

    /// <summary>
    /// Se llama en un intervalo de tiempo fijo para actualizaciones de física.
    /// Esta función es el corazón del sistema de movimiento del autobús, gestionando:
    /// <list type="number">
    ///     <item>La lectura de la velocidad y el deslizamiento real del Rigidbody.</item>
    ///     <item>La aplicación del motor, freno y agarre de las ruedas, solo cuando el autobús está en el suelo.</item>
    ///     <item>El cálculo del ángulo de dirección y la aplicación del giro del chasis.</item>
    ///     <item>La aplicación final de la velocidad lineal al Rigidbody.</item>
    ///     <item>El cálculo de los datos para la inclinación visual del cuerpo (balanceo y cabeceo).</item>
    ///     <item>La publicación de eventos de cambio de velocidad.</item>
    /// </list>
    /// </summary>
    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        ground.Refresh();
        boostTimer -= dt; boostCooldown -= dt; invulnTimer -= dt;
        bool grounded = ground.IsGrounded;

        // ----- 0) Leer la realidad: la física ya aplicó choques, paredes, etc. -----
        // Calcula la velocidad hacia adelante (speed) y el deslizamiento lateral (lateral)
        // del autobús basándose en la velocidad lineal del Rigidbody y su orientación actual.
        Vector3 vel = rb.linearVelocity;
        Vector3 planar = new Vector3(vel.x, 0f, vel.z);
        Vector3 fwd = rb.rotation * Vector3.forward; fwd.y = 0f; fwd.Normalize();
        Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);        // derecha del bus

        speed = Vector3.Dot(planar, fwd);
        lateral = Vector3.Dot(planar, right);

        float normalMax = Stats.Get(StatType.MaxSpeed, config.maxSpeed);
        float max = IsBoosting ? Stats.Get(StatType.BoostSpeed, config.boostSpeed) : normalMax;
        AudioManager.Instance?.UpdateBusEngine(Mathf.Abs(speed) / Mathf.Max(max, 1f), transform.position);

        // ----- 1) Motor, freno y agarre: solo con las ruedas en el suelo -----
        // Aplica la aceleración, el freno y corrige el deslizamiento lateral
        // si el autobús está en el suelo, utilizando las entradas del jugador
        // y las estadísticas del autobús.
        if (grounded)
        {
            float ratio = Mathf.Clamp01(Mathf.Max(speed, 0f) / max);
            float accel = Stats.Get(StatType.Acceleration, config.acceleration)
                          * config.accelerationBySpeed.Evaluate(ratio);

            float throttle = 0f;
            if (input.MoveFromGamepad)
            {
                // En mando: A acelera, B frena/reversa. El stick Y no afecta la velocidad.
                if (input.IsAccelerating) throttle = 1f;
                else if (input.IsBraking) throttle = -1f;
            }
            else
            {
                // En teclado: W acelera, S frena/reversa (eje Y de Move).
                throttle = input.Move.y;
            }
            float brakeDecel = config.brakeDeceleration * Stats.Get(StatType.BrakeForce, 1f);
            if (speed > max)
                speed = Mathf.MoveTowards(speed, max, config.coastDeceleration * 2f * dt);
            else if (throttle > 0.1f)
                speed = Mathf.MoveTowards(speed, max, (speed < 0f ? brakeDecel : accel) * dt);
            else if (throttle < -0.1f)
                speed = speed > 0.5f
                    ? Mathf.MoveTowards(speed, 0f, brakeDecel * dt)
                    : Mathf.MoveTowards(speed, -config.reverseSpeed, config.reverseAcceleration * dt);
            else
                speed = Mathf.MoveTowards(speed, 0f, config.coastDeceleration * dt);

            // El agarre elimina el deslizamiento lateral
            float grip = config.gripAcceleration * Stats.Get(StatType.Handling, 1f);
            lateral = Mathf.MoveTowards(lateral, 0f, grip * dt);
        }

        // ----- 2) Dirección: ángulo de ruedas -> giro del chasis -----
        // Calcula el ángulo de dirección de las ruedas delanteras y lo utiliza
        // para determinar la velocidad angular deseada del Rigidbody (guiñada).
        float angleLimit = Mathf.Lerp(config.maxSteerAngle, config.maxSteerAngleAtTopSpeed,
                                    Mathf.Clamp01(Mathf.Abs(speed) / normalMax));
        angleLimit *= Stats.Get(StatType.Handling, 1f);

        float steerInput = input.Move.x;
        float angleRate = Mathf.Abs(steerInput) > 0.05f ? config.steerAngleRate : config.steerReturnRate;
        steerAngle = Mathf.MoveTowards(steerAngle, steerInput * angleLimit, angleRate * dt);

        // Modelo de bicicleta (rad/s). En reversa el giro se invierte solo
        float targetYaw = grounded
            ? speed / config.wheelBase * Mathf.Tan(steerAngle * Mathf.Deg2Rad)
            : rb.angularVelocity.y;

        Vector3 av = rb.angularVelocity;
        av.y = Mathf.MoveTowards(av.y, targetYaw, config.yawResponse * dt);   // los choques pueden perturbarlo
        // En el suelo el pitch/roll los controla la alineación con el terreno; dejar que
        // la física los mueva produce rebotes y cabeceos indeseados.
        if (grounded) { av.x = 0f; av.z = 0f; }
        rb.angularVelocity = av;

        // ----- 3) Aplicar: UNA sola escritura de velocidad -----
        // Combina la velocidad hacia adelante, lateral y vertical para establecer
        // la velocidad lineal final del Rigidbody. Si está en el suelo, ajusta
        // la velocidad vertical para seguir la superficie.
        Vector3 newPlanar = fwd * speed + right * lateral;
        Vector3 v = new Vector3(newPlanar.x, vel.y, newPlanar.z);   // en el aire: gravedad normal
        if (grounded)
        {
            Vector3 n = ground.Normal;
            v.y = (-n.x * v.x - n.z * v.z) / n.y;                   // sigue rampas

            // La gravedad tira del bus hacia abajo por la pendiente y el motor tenía que
            // recuperar esa velocidad cada frame. En cuestas eso limita la velocidad punta.
            // Se cancela solo la componente tangencial; la normal sigue manteniendo el
            // contacto con el suelo.
            v -= Vector3.ProjectOnPlane(Physics.gravity, n) * dt;

            // Alinear el cuerpo físico con la pendiente mediante la rotación mínima
            // (swing) que lleva el "up" actual hasta la normal. Así se conserva el yaw
            // y se evitan los artefactos de descomponer la rotación en ángulos Euler.
            Quaternion swing = Quaternion.FromToRotation(rb.rotation * Vector3.up, n);
            float tilt = Quaternion.Angle(Quaternion.identity, swing);
            if (tilt > config.maxTerrainTilt && tilt > 0.001f)
                swing = Quaternion.Slerp(Quaternion.identity, swing, config.maxTerrainTilt / tilt);

            Quaternion targetSlope = swing * rb.rotation;

            // Suavizado independiente del framerate + límite de velocidad angular.
            float alignSpeed = config.terrainAlignSpeed > 0f ? config.terrainAlignSpeed : 10f;
            float blend = 1f - Mathf.Exp(-alignSpeed * dt);
            Quaternion newRotation = Quaternion.Slerp(rb.rotation, targetSlope, blend);
            if (config.maxTerrainAlignRate > 0f)
                newRotation = Quaternion.RotateTowards(rb.rotation, newRotation, config.maxTerrainAlignRate * dt);
            rb.rotation = newRotation;
        }
        rb.linearVelocity = v;

        // ----- 4) Datos para el cuerpo visual -----
        // Calcula el balanceo (roll) y cabeceo (pitch) del cuerpo del autobús
        // para fines visuales, basándose en la aceleración lateral y longitudinal.
        float lateralAccel = speed * rb.angularVelocity.y;           // v·ω
        float longAccel = (speed - lastSpeed) / dt;
        lastSpeed = speed;
        float smooth = 1f - Mathf.Exp(-6f * dt);
        BodyRoll  = Mathf.Lerp(BodyRoll,  -lateralAccel * config.rollPerAccel,  smooth);
        BodyPitch = Mathf.Lerp(BodyPitch, -longAccel * config.pitchPerAccel, smooth);

        float shown = Mathf.Abs(speed);
        if (Mathf.Abs(shown - lastPublished) > 0.25f)
        {
            lastPublished = shown;
            EventBus.Publish(new BusSpeedChanged(shown, normalMax));
        }

        // ----- 5) Auto-righting: enderezar el bus si queda volcado y detenido -----
        float tiltAngle = Vector3.Angle(transform.up, Vector3.up);
        if (tiltAngle > config.rightingAngleThreshold && Mathf.Abs(speed) < config.rightingMaxSpeed)
        {
            // Solo enderezar si hay suelo "debajo" del bus (hacia su eje down local)
            if (Physics.Raycast(transform.position, -transform.up, out RaycastHit _, config.rightingMaxGroundDistance, ~0))
            {
                float yaw = rb.rotation.eulerAngles.y;
                Quaternion target = Quaternion.Euler(0f, yaw, 0f);
                rb.rotation = Quaternion.RotateTowards(rb.rotation, target, config.rightingSpeed * dt);
                rb.angularVelocity = Vector3.zero;
            }
        }
    }

    /// <summary>
    /// Se llama cuando este collider/rigidbody ha comenzado a tocar otro Rigidbody/Collider.
    /// Gestiona los impactos del autobús y publica el evento <see cref="BusCrashed"/> si el impacto supera un umbral.
    /// </summary>
    /// <param name="c">Información sobre la colisión.</param>
    void OnCollisionEnter(Collision c)
    {
        if (invulnTimer > 0f || c.contactCount == 0) return;

        // Es suelo (aunque sea una pendiente fuerte) si la normal del contacto es
        // parecida a la normal del terreno bajo las ruedas.
        Vector3 contactNormal = c.GetContact(0).normal;
        Vector3 surfaceNormal = ground.IsGrounded ? ground.Normal : Vector3.up;
        if (Vector3.Angle(contactNormal, surfaceNormal) < 35f) return;

        float impact = c.relativeVelocity.magnitude;
        float threshold = config.crashImpactThreshold * Stats.Get(StatType.Armor, 1f);
        if (impact < threshold) return;

        invulnTimer = config.invulnerability;
        EventBus.Publish(new BusCrashed(impact));
        AudioManager.Instance?.PlaySFXAtPoint("BusCrash", c.GetContact(0).point);
    }

    /// <summary>
    /// Resetea todo el estado de runtime del bus (boost, cooldown, steer, velocidad, timers).
    /// Llamar desde RunResetter al iniciar nueva partida.
    /// </summary>
    public void ResetRuntimeState()
    {
        boostTimer = 0f;
        boostCooldown = 0f;
        invulnTimer = 0f;
        steerAngle = 0f;
        speed = 0f;
        lateral = 0f;
        lastSpeed = 0f;
        lastPublished = 0f;
        BodyRoll = 0f;
        BodyPitch = 0f;
    }
}