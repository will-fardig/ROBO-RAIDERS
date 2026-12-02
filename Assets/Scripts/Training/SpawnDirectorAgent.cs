using System.Collections.Generic;
using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using Unity.MLAgents.Sensors;


// The spawn director agent.
// wave manager asks this wher, what , what formation, and how many to spawn
// Without a trained model, Heuristic() picks randomly so it still works

public class SpawnDirectorAgent : Agent
{
    [Header("References (found automatically if empty)")]
    [SerializeField] private EnemySpawnDirector director;
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private TrainingManager trainingManager;
    [SerializeField] private GameStats stats;
    [SerializeField] private Spaceman spaceman;

    [Header("Reward: difficulty target")]
    [Tooltip("How much of his starting health the player should have lost by the final wave. 0.9 = nearly dead at the end.")]
    [Range(0.1f, 1f)]
    [SerializeField] private float targetDepletion = 0.9f;
    [Tooltip("Waves in a full run. Keep this the same as TrainingManager's Max Waves Per Episode.")]
    [SerializeField] private int wavesPerRun = 15;

    [Header("Reward: amounts")]
    [Tooltip("Per wave: +1 x this when the player lost exactly the target health that wave, 0 when he lost none, down to -1 x this when far over.")]
    [SerializeField] private float waveRewardScale = 0.2f;
    [SerializeField] private float survivedRunBonus = 1f;
    [SerializeField] private float deathPenalty = -1f;
    [SerializeField] private float waveTimeoutPenalty = -0.5f;
    [Tooltip("Picked a point but nothing could spawn there (blocked spots, enemy cap).")]
    [SerializeField] private float failedSpawnPenalty = -0.01f;
    [Tooltip("How far over the target a wave can go before it scores 0. Bigger = more forgiving.")]
    [SerializeField] private float targetTolerance = 0.15f;
    [Tooltip("Small bonus for every wave the player survives, so longer runs always score higher.")]
    [SerializeField] private float waveSurvivedBonus = 0.05f;

    [Header("Observation scaling")]
    [SerializeField] private int waveNormalizer = 20;
    [SerializeField] private float playerMaxSpeed = 7f;
    [Header("Live (read only)")]
    [SerializeField] private int totalDecisions = 0;

    
    public const int ExtraObservations = 10;

   
    private const int PointBranch = 0, TypeBranch = 1, FormationBranch = 2, SizeBranch = 3;

    private bool pending;          // a spawn decision has been requested and not used yet
    private int pendingMax;        // most enemies the WaveManager has room for right now
    private bool configOk;
    private float targetPerWave = 0.05f;
    private Vector2 lastPlayerPos;
    private Vector2 playerVelocity;
    private bool hasLastPos;
    private bool endQueued;
    private TrainingManager.EndReason queuedReason;

    // --- Setup ---
    public override void Initialize()
    {
        if (director == null) director = FindFirstObjectByType<EnemySpawnDirector>();
        if (waveManager == null) waveManager = FindFirstObjectByType<WaveManager>();
        if (trainingManager == null) trainingManager = FindFirstObjectByType<TrainingManager>();
        if (stats == null) stats = FindFirstObjectByType<GameStats>();
        if (spaceman == null) spaceman = FindFirstObjectByType<Spaceman>();

        if (stats != null) stats.WaveRecorded += OnWaveRecorded;
        if (trainingManager != null)
        {
            trainingManager.EpisodeEnded += OnTrainingEpisodeEnded;
            trainingManager.EpisodeStarted += OnTrainingEpisodeStarted;
        }
    }

    protected override void OnDisable()
    {
        if (stats != null) stats.WaveRecorded -= OnWaveRecorded;
        if (trainingManager != null)
        {
            trainingManager.EpisodeEnded -= OnTrainingEpisodeEnded;
            trainingManager.EpisodeStarted -= OnTrainingEpisodeStarted;
        }
        base.OnDisable();
    }

    private void Start()
    {
        
        configOk = CheckBehaviorParameters();
        UpdateTarget();
    }

   
    private bool CheckBehaviorParameters()
    {
        if (director == null || waveManager == null || spaceman == null)
        {
            Debug.LogError("[SpawnAgent] Can't find the EnemySpawnDirector, WaveManager or Spaceman.", this);
            return false;
        }

        BehaviorParameters bp = GetComponent<BehaviorParameters>();
        int obs = 3 + 3 * director.PointCount + ExtraObservations;
        int[] branches = { director.PointChoiceCount, 2, director.FormationCount, director.MaxGroupSize };

        bool ok = bp.BrainParameters.VectorObservationSize == obs;
        int[] actual = bp.BrainParameters.ActionSpec.BranchSizes;
        ok &= actual != null && actual.Length == branches.Length;
        if (ok) for (int i = 0; i < branches.Length; i++) ok &= actual[i] == branches[i];

        if (!ok)
        {
            Debug.LogError("[SpawnAgent] Behavior Parameters don't match this scene. Set them to:\n" +
                           $"  Vector Observation > Space Size = {obs}\n" +
                           $"  Actions > Discrete Branches = 4, sizes {branches[0]}, {branches[1]}, {branches[2]}, {branches[3]}\n" +
                           "  Continuous Actions = 0", this);
        }
        return ok;
    }

    // Called by the WaveManager
  
    public bool RequestSpawn(int maxCount)
    {
        if (!configOk || pending || maxCount <= 0) return false;
        pending = true;
        pendingMax = maxCount;
        RequestDecision();
        return true;
    }

    // Episodes 
    public override void OnEpisodeBegin()
    {
        pending = false;
    }

    private void OnTrainingEpisodeStarted()
    {
        pending = false;
        hasLastPos = false;
        UpdateTarget();
    }

    private void OnTrainingEpisodeEnded(TrainingManager.EndReason reason)
    {
      
        endQueued = true;
        queuedReason = reason;
    }

    private void LateUpdate()
    {
        if (!endQueued) return;
        endQueued = false;

        switch (queuedReason)
        {
            case TrainingManager.EndReason.PlayerDied:
                AddReward(deathPenalty);
                EndEpisode();
                break;
            case TrainingManager.EndReason.MaxWaves:
                AddReward(survivedRunBonus);
                EndEpisode();
                break;
            default:
                EpisodeInterrupted();   // time limit
                break;
        }
    }

    // health player should lose this wave
    private void UpdateTarget()
    {
        if (spaceman == null || spaceman.MaxLives <= 0) return;
        float startFraction = Mathf.Clamp01((float)spaceman.Lives / spaceman.MaxLives);
        targetPerWave = Mathf.Max(0.005f, targetDepletion * startFraction / Mathf.Max(1, wavesPerRun));
    }

    // Rewards
    private void OnWaveRecorded(GameStats.WaveRecord rec)
    {
        // 1 when he lost exactly the target, 0 when he lost nothing, negative when far over
        float lost = rec.healthLostFraction;
        float r = lost <= targetPerWave
            ? lost / targetPerWave
            : 1f - (lost - targetPerWave) / targetTolerance;
        AddReward(Mathf.Clamp01(r) * waveRewardScale);

        if (!rec.playerDied) AddReward(waveSurvivedBonus);
        if (rec.timedOut) AddReward(waveTimeoutPenalty);
    }

    // Observations
    private void FixedUpdate()
    {
        if (spaceman == null) return;
        Vector2 pos = spaceman.transform.position;
        if (hasLastPos)
        {
            Vector2 v = (pos - lastPlayerPos) / Time.fixedDeltaTime;
            playerVelocity = v.magnitude > playerMaxSpeed * 3f ? Vector2.zero : v;   // ignore reset teleports
        }
        lastPlayerPos = pos;
        hasLastPos = true;
    }

    public override void CollectObservations(VectorSensor sensor)
    {
        if (!configOk)
        {
           
            return;
        }

        // Budget, enemies alive, player health, per point: can spawn / enemies near / distance to player
        foreach (float f in director.GetInfo()) sensor.AddObservation(f);

        WaveParams p = waveManager.CurrentParams;
        sensor.AddObservation(Mathf.Clamp01(waveManager.CurrentWave / (float)Mathf.Max(1, waveNormalizer)));
        sensor.AddObservation(p != null && p.enemyCount > 0 ? Mathf.Clamp01(waveManager.LeftToSpawn / (float)p.enemyCount) : 0f);
        sensor.AddObservation(p != null && p.maxAlive > 0 ? Mathf.Clamp01(waveManager.AliveCount / (float)p.maxAlive) : 0f);
        sensor.AddObservation(director.MaxGroupSize > 0 ? Mathf.Clamp01(pendingMax / (float)director.MaxGroupSize) : 0f);

        // How the fight is going right now
        sensor.AddObservation(stats != null ? Mathf.Clamp01(stats.RecentDamageRate * 20f) : 0f);
        sensor.AddObservation(stats != null ? Mathf.Clamp01(stats.RecentKillRate / 2f) : 0f);

        // Player's ammo and movement
        int ammoMax = spaceman.prime_wpn_mag_max + spaceman.prime_wpn_reserve_max;
        int ammo = spaceman.prime_wpn_mag + spaceman.prime_wpn_reserve;
        sensor.AddObservation(ammoMax > 0 ? Mathf.Clamp01(ammo / (float)ammoMax) : 0f);
        sensor.AddObservation(spaceman.IsReloading ? 1f : 0f);
        sensor.AddObservation(Mathf.Clamp(playerVelocity.x / playerMaxSpeed, -1f, 1f));
        sensor.AddObservation(Mathf.Clamp(playerVelocity.y / playerMaxSpeed, -1f, 1f));
    }

    // Blocks choices that can't work right now
    public override void WriteDiscreteActionMask(IDiscreteActionMask actionMask)
    {
        if (!configOk) return;

       
        bool[] points = director.GetPointMask();
        for (int i = 0; i < points.Length; i++)
            if (!points[i]) actionMask.SetActionEnabled(PointBranch, i, false);

        // Group sizes bigger than the WaveManager has room for
        int max = Mathf.Clamp(pendingMax, 1, director.MaxGroupSize);
        for (int s = max; s < director.MaxGroupSize; s++)
            actionMask.SetActionEnabled(SizeBranch, s, false);
    }

    // Actions
    public override void OnActionReceived(ActionBuffers actions)
    {
        if (!pending) return;
        pending = false;
        totalDecisions++;
        if (totalDecisions % 1000 == 0) Debug.Log($"[SpawnAgent] {totalDecisions} decisions");
        if (waveManager.CurrentState != WaveManager.State.Spawning) return;   // wave ended or reset meanwhile

        ActionSegment<int> d = actions.DiscreteActions;
        int point = d[PointBranch];
        if (point == director.WaitAction) return;   // chose to hold off this time

        int type = waveManager.ChooseEnemyType(d[TypeBranch]);
        int formation = d[FormationBranch];
        int sizeIndex = Mathf.Min(d[SizeBranch], pendingMax - 1);   // index 0 = 1 enemy
        sizeIndex = waveManager.MaxGroupFor(type, sizeIndex + 1) - 1;   // darts alone, bigs within quota

        int spawned = director.ExecuteAction(point, type, formation, sizeIndex);
        if (spawned == 0) AddReward(failedSpawnPenalty);
        waveManager.ReportAgentSpawn(spawned);
        //GameLog.Log($"[SpawnAgent] AI spawned {spawned} of type {type}");
    }

    // Random choices for running without trained model
    public override void Heuristic(in ActionBuffers actionsOut)
    {
        ActionSegment<int> d = actionsOut.DiscreteActions;

        bool[] points = director.GetPointMask();
        List<int> valid = new List<int>();
        for (int i = 0; i < points.Length - 1; i++) if (points[i]) valid.Add(i);
        d[PointBranch] = valid.Count > 0 ? valid[Random.Range(0, valid.Count)] : director.WaitAction;

        d[TypeBranch] = Random.Range(0, Mathf.Max(1, director.EnemyTypeCount));

        WaveParams p = waveManager.CurrentParams;
        int lo = p != null ? p.groupSizeMin : 1;
        int hi = p != null ? p.groupSizeMax : 3;
        int count = Mathf.Clamp(Random.Range(lo, hi + 1), 1, Mathf.Max(1, pendingMax));
        d[SizeBranch] = count - 1;
        d[FormationBranch] = count == 1 ? 0 : Random.Range(1, director.FormationCount);
    }
}