using Framework.Core;
using UnityEngine;

public class RunResetter : MonoBehaviour
{
    [SerializeField] BusMotor bus;
    [SerializeField] FareBoard fareBoard;
    [SerializeField] CityRouteManager cityRouteManager;
    [SerializeField] RoadStreamer roadStreamer;
    [SerializeField] PerkService perkService;
    [SerializeField] SplineSpawnSelector splineSpawner;
    [SerializeField] Vector3 startPosition = Vector3.zero;

    void Awake()
    {
        if (bus == null) bus = FindFirstObjectByType<BusMotor>();
        if (fareBoard == null) fareBoard = FindFirstObjectByType<FareBoard>();
        if (cityRouteManager == null) cityRouteManager = FindFirstObjectByType<CityRouteManager>();
        if (roadStreamer == null) roadStreamer = FindFirstObjectByType<RoadStreamer>();
        if (perkService == null) perkService = FindFirstObjectByType<PerkService>();
        if (splineSpawner == null) splineSpawner = FindFirstObjectByType<SplineSpawnSelector>();
    }

    void OnEnable()  => EventBus.Subscribe<GameStateChanged>(OnStateChanged);
    void OnDisable() => EventBus.Unsubscribe<GameStateChanged>(OnStateChanged);

    void OnStateChanged(GameStateChanged e)
    {
        if (e.Current != GameState.Playing) return;

        // Solo reiniciar la run cuando se inicia de verdad (desde Menu/Shop/GameOver).
        // Reanudar desde Pausa o desde la selección de perks NO debe resetear nada.
        if (e.Previous == GameState.Paused || e.Previous == GameState.PerkSelection) return;

        ResetRun();
    }

    public void ResetRun()
    {
        if (bus != null)
        {
            Vector3 spawnPos = startPosition;
            Quaternion spawnRot = Quaternion.identity;
            if (splineSpawner != null && splineSpawner.TryGetRandomSpawnPose(out Vector3 splinePos, out Quaternion splineRot))
            {
                spawnPos = splinePos;
                spawnRot = splineRot;
            }

            var rb = bus.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = spawnPos;
                rb.rotation = spawnRot;
            }
            else
            {
                bus.transform.position = spawnPos;
                bus.transform.rotation = spawnRot;
            }
            Physics.SyncTransforms();
            // Limpiar estado interno del bus
            bus.ResetRuntimeState();
        }

        if (fareBoard != null) fareBoard.ClearAll();
        if (cityRouteManager != null) cityRouteManager.InitCityRoutes();
        if (roadStreamer != null) roadStreamer.InitRoad();
        if (perkService != null) perkService.ResetRunPerks();
    }
    
}

