using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

// Zombies-style rounds: break -> spawn the round -> clear it -> break -> ...
public class WaveManager : MonoBehaviour
{
    public enum State { Idle, Intermission, Spawning, Clearing }

    [Header("Setup")]
    [SerializeField] private WaveConfig config;
    [SerializeField] private EnemySpawnDirector director;
    [SerializeField] private SpawnDirectorAgent spawnAgent;

    [Header("Start")]
    [SerializeField] private float firstIntermission = 3f;
    [Tooltip("Treat the runners already placed in the scene as wave 1. TrainingManager turns this off.")]
    [SerializeField] private bool adoptSceneEnemiesAsWave1 = true;
    [SerializeField] private bool enemiesHuntPlayer = true;

    [Header("Safety")]
    [Tooltip("A wave that runs longer than this (seconds) is ended and its leftover enemies removed, " +
             "so an enemy stuck behind a wall can't freeze the game. 0 = no limit.")]
    [SerializeField] private float maxWaveSeconds = 180f;

    [Header("Live (read only)")]
    [SerializeField] private State state = State.Idle;
    [SerializeField] private int currentWave = 0;
    [SerializeField] private int leftToSpawn = 0;
    [SerializeField] private int aliveCount = 0;
    [SerializeField] private WaveParams currentParams;

    // --- Events (GameStats, TrainingManager and later the RL agents listen to these) ---
    public event Action<int, WaveParams> WaveStarted;   // wave number, its settings
    public event Action<int, bool> WaveEnded;           // wave number, true if it timed out

    public State CurrentState => state;
    public int CurrentWave => currentWave;
    public int EnemiesRemaining => leftToSpawn + alive.Count;
    public int LeftToSpawn => leftToSpawn;
    public int AliveCount => alive.Count;
    public WaveParams CurrentParams => currentParams;
    public float IntermissionTimeLeft => state == State.Intermission ? Mathf.Max(0f, timer) : 0f;
    public float WaveElapsed => (state == State.Spawning || state == State.Clearing) ? Time.time - waveStartTime : 0f;

    // Training settings (set by TrainingManager)
    public bool AdoptSceneEnemiesAsWave1 { get => adoptSceneEnemiesAsWave1; set => adoptSceneEnemiesAsWave1 = value; }
    // >= 0: use this break length instead of the config's (short breaks = faster training)
    public float IntermissionOverride { get; set; } = -1f;

    private readonly HashSet<GameObject> alive = new HashSet<GameObject>();
    private float timer;
    private float waveStartTime;

    [Header("Big enemies")]
    [Tooltip("Which entry in the Spawn Director's Enemy Prefabs list is the big enemy.")]
    [SerializeField] private int bigEnemyType = 1;
    private int bigQuota, bigSpawned, lastChosenType;
    [SerializeField] private int dartType = 2;                        // NEW
    [Range(0,1)] [SerializeField] private float dartChance = 0.2f;    // NEW

    [Tooltip("Darts never come in groups bigger than this.")]
    [SerializeField] private int dartMaxGroup = 1;

    public int MaxGroupFor(int type, int size)
    {
        if (type == dartType) return Mathf.Min(size, dartMaxGroup);
        if (type == bigEnemyType) return Mathf.Min(size, Mathf.Max(1, bigQuota - bigSpawned));
        return size;
    }

    private void Awake()
    {
        if (director == null) director = FindFirstObjectByType<EnemySpawnDirector>();
    }

    private void OnEnable()
    {
        EnemyHealth.Died += OnEnemyDied;
        if (director != null) director.EnemySpawned += OnEnemySpawned;
    }

    private void OnDisable()
    {
        EnemyHealth.Died -= OnEnemyDied;
        if (director != null) director.EnemySpawned -= OnEnemySpawned;
    }

    private void Start()
    {
        if (config == null) { Debug.LogError("WaveManager has no WaveConfig!", this); enabled = false; return; }
        if (director != null)
        {
            director.TestMode = false;
            director.useBudget = false;
        }

        if (adoptSceneEnemiesAsWave1 && AdoptSceneEnemies()) return;
        BeginIntermission(BreakLength(firstIntermission));
    }

    private void Update()
    {
        alive.RemoveWhere(e => e == null);  // anything destroyed some other way
        aliveCount = alive.Count;

        switch (state)
        {
            case State.Intermission:
                timer -= Time.deltaTime;
                if (timer <= 0f) StartWave(currentWave + 1);
                break;

            case State.Spawning:
                if (WaveTimedOut()) { TimeOutWave(); break; }
                timer -= Time.deltaTime;
                if (timer <= 0f) timer = TrySpawnGroup() ? currentParams.spawnInterval : 0.25f;
                if (leftToSpawn <= 0) state = State.Clearing;
                break;

            case State.Clearing:
                if (WaveTimedOut()) { TimeOutWave(); break; }
                if (alive.Count == 0) EndWave(false);
                break;
        }
    }

    // --- Round flow ---
    private float BreakLength(float normal) => IntermissionOverride >= 0f ? IntermissionOverride : normal;

    private void BeginIntermission(float seconds)
    {
        state = State.Intermission;
        timer = seconds;
        GameLog.Log($"[Waves] Break: {seconds:0.#}s until wave {currentWave + 1}");
    }

    private void StartWave(int wave)
    {
        currentWave = wave;
        currentParams = config.Evaluate(wave);
        leftToSpawn = currentParams.enemyCount;
        bigQuota = Mathf.RoundToInt(currentParams.enemyCount * currentParams.bigEnemyShare);
        bigSpawned = 0;
        timer = 0f;  // first group right away
        waveStartTime = Time.time;
        state = State.Spawning;
        GameLog.Log($"[Waves] START {currentParams}");
        WaveStarted?.Invoke(currentWave, currentParams);   // last, after the state is set
    }

    private void EndWave(bool timedOut)
    {
        GameLog.Log(timedOut ? $"[Waves] Wave {currentWave} TIMED OUT" : $"[Waves] Wave {currentWave} CLEARED");
        int finished = currentWave;
        BeginIntermission(BreakLength(currentParams != null ? currentParams.intermission : firstIntermission));
        WaveEnded?.Invoke(finished, timedOut);   
    }

    private bool WaveTimedOut() => maxWaveSeconds > 0f && Time.time - waveStartTime > maxWaveSeconds;

    private void TimeOutWave()
    {
        foreach (GameObject e in alive)
        {
            if (e != null) Destroy(e);
        }
        alive.Clear();
        if (director != null) director.ClearEnemies();
        leftToSpawn = 0;
        EndWave(true);
    }

    // Reset for AI training
    public void ResetWaves()
    {
        alive.Clear();
        aliveCount = 0;
        currentWave = 0;
        leftToSpawn = 0;
        currentParams = null;
        BeginIntermission(BreakLength(firstIntermission));
    }


    public void ReportAgentSpawn(int spawned)
    {
        leftToSpawn -= spawned;
        if (lastChosenType == bigEnemyType) bigSpawned += spawned;
    }

    // Makes sure the wave's share of big enemies shows up, whatever was suggested.
    // Spread out: the chance rises as the wave runs short on big ones.
    public int ChooseEnemyType(int suggested)
    {
        int type = suggested;
        if (director != null && bigEnemyType < director.EnemyTypeCount && suggested != bigEnemyType)
        {
            int bigLeft = bigQuota - bigSpawned;
            if (bigLeft > 0 && Random.value < (float)bigLeft / Mathf.Max(1, leftToSpawn))
                type = bigEnemyType;
        }
        if (type == 0 && dartType < director.EnemyTypeCount && Random.value < dartChance) type = dartType;   
        lastChosenType = type;
        return type;
    }

    // --- Spawning ---
    private bool TrySpawnGroup()
    {
        if (director == null || leftToSpawn <= 0) return false;

        int room = currentParams.maxAlive - alive.Count;
        if (room <= 0) return false;
        if (spawnAgent != null && spawnAgent.isActiveAndEnabled)
        {
            int maxCount = Mathf.Min(leftToSpawn, room, director.MaxGroupSize);
            if (spawnAgent.RequestSpawn(maxCount)) return true;
        }
        int size = Random.Range(currentParams.groupSizeMin, currentParams.groupSizeMax + 1);
        size = Mathf.Min(size, leftToSpawn, room);

        int point = PickSpawnPoint();
        if (point < 0) return false;

        int type = ChooseEnemyType(0);
        size = MaxGroupFor(type, size);

        var formation = size == 1
            ? EnemySpawnDirector.Formation.Single
            : (EnemySpawnDirector.Formation)Random.Range(1, director.FormationCount);

        int spawned = director.SpawnGroup(point, type, formation, size);
        leftToSpawn -= spawned;
        if (type == bigEnemyType) bigSpawned += spawned;
        return spawned > 0;
    }

    private int PickSpawnPoint()
    {
        bool[] valid = director.GetValidPoints();
        List<int> good = new List<int>();
        for (int i = 0; i < valid.Length; i++) if (valid[i]) good.Add(i);
        return good.Count == 0 ? -1 : good[Random.Range(0, good.Count)];
    }

    private void OnEnemySpawned(GameObject enemy)
    {
        alive.Add(enemy);

        EnemyWaveStats stats = new EnemyWaveStats { huntPlayer = enemiesHuntPlayer };
        foreach (IWaveScalable s in enemy.GetComponentsInChildren<IWaveScalable>())
            s.ApplyWaveStats(stats);
    }

    private void OnEnemyDied(GameObject enemy)
    {
        alive.Remove(enemy);
    }

    // The 10 hand-placed runners become wave 1
    private bool AdoptSceneEnemies()
    {
        EnemyHealth[] placed = FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None);
        if (placed.Length == 0) return false;

        currentWave = 1;
        currentParams = config.Evaluate(1);
        currentParams.enemyCount = placed.Length;
        foreach (EnemyHealth e in placed) OnEnemySpawned(e.gameObject);

        waveStartTime = Time.time;
        state = State.Clearing;
        GameLog.Log($"[Waves] START wave 1 with {placed.Length} hand-placed runners");
        WaveStarted?.Invoke(currentWave, currentParams);
        return true;
    }
}
