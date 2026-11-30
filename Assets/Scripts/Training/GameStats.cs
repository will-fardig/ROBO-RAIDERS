using System;
using System.Collections.Generic;
using UnityEngine;

// Keeps score of how each wave went for training


public class GameStats : MonoBehaviour
{
    [Serializable]
    public class WaveRecord
    {
        public int wave;
        public float duration;            // seconds from wave start to clear (or timeout / death)
        public int damageTaken;           // player HP lost this wave
        public float healthLostFraction;  // damageTaken / player max HP  (main difficulty signal)
        public int kills;
        public int spawned;
        public int livesAtStart;
        public int livesAtEnd;
        public int scrapAtStart;
        public int scrapAtEnd;
        public bool timedOut;
        public bool playerDied;
    }

    [Header("References (found automatically if empty)")]
    [SerializeField] private Spaceman spaceman;
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private EnemySpawnDirector director;

    [Header("Rolling window")]
    [Tooltip("Seconds of history used for the 'recent' damage and kill rates.")]
    [SerializeField] private float recentWindow = 10f;

   
    [NonSerialized] private WaveRecord current;
    [NonSerialized] private WaveRecord lastWave;

    public WaveRecord Current => current;     // null between waves
    public WaveRecord LastWave => lastWave;   // null until a wave finishes

    // Whole-episode totals
    public int EpisodeDamageTaken { get; private set; }
    public int EpisodeKills { get; private set; }
    public int EpisodeSpawned { get; private set; }
    public int EpisodeWavesCleared { get; private set; }

    // Fires once per finished wave (cleared, timed out, or the player died in it)
    public event Action<WaveRecord> WaveRecorded;

    private readonly Queue<(float time, int amount)> recentDamage = new Queue<(float, int)>();
    private readonly Queue<float> recentKills = new Queue<float>();
    private float waveStartTime;

    // HP lost per second over the last few seconds, as a fraction of max HP
    public float RecentDamageRate
    {
        get
        {
            Trim();
            int sum = 0;
            foreach (var d in recentDamage) sum += d.amount;
            float maxHp = spaceman != null ? Mathf.Max(1, spaceman.MaxLives) : 1f;
            return sum / maxHp / Mathf.Max(0.01f, recentWindow);
        }
    }

    // Kills per second over the last few seconds
    public float RecentKillRate
    {
        get
        {
            Trim();
            return recentKills.Count / Mathf.Max(0.01f, recentWindow);
        }
    }

    private void Awake()
    {
        if (spaceman == null) spaceman = FindFirstObjectByType<Spaceman>();
        if (waveManager == null) waveManager = FindFirstObjectByType<WaveManager>();
        if (director == null) director = FindFirstObjectByType<EnemySpawnDirector>();
    }

    private void OnEnable()
    {
        EnemyHealth.Died += OnEnemyDied;
        if (spaceman != null) { spaceman.Damaged += OnPlayerDamaged; spaceman.Died += OnPlayerDied; }
        if (waveManager != null) { waveManager.WaveStarted += OnWaveStarted; waveManager.WaveEnded += OnWaveEnded; }
        if (director != null) director.EnemySpawned += OnEnemySpawned;
    }

    private void OnDisable()
    {
        EnemyHealth.Died -= OnEnemyDied;
        if (spaceman != null) { spaceman.Damaged -= OnPlayerDamaged; spaceman.Died -= OnPlayerDied; }
        if (waveManager != null) { waveManager.WaveStarted -= OnWaveStarted; waveManager.WaveEnded -= OnWaveEnded; }
        if (director != null) director.EnemySpawned -= OnEnemySpawned;
    }

    // Called by TrainingManager at the start of every episode
    public void ResetEpisode()
    {
        current = null;
        lastWave = null;
        EpisodeDamageTaken = 0;
        EpisodeKills = 0;
        EpisodeSpawned = 0;
        EpisodeWavesCleared = 0;
        recentDamage.Clear();
        recentKills.Clear();
    }

    // --- Listeners ---
    private void OnWaveStarted(int wave, WaveParams p)
    {
        waveStartTime = Time.time;
        current = new WaveRecord
        {
            wave = wave,
            livesAtStart = spaceman != null ? spaceman.Lives : 0,
            scrapAtStart = spaceman != null ? spaceman.Scrap : 0,
            // hand-placed wave 1 enemies don't go through the director
            spawned = (waveManager != null && waveManager.AliveCount > 0) ? waveManager.AliveCount : 0,
        };
    }

    private void OnWaveEnded(int wave, bool timedOut)
    {
        if (current == null) return;
        current.timedOut = timedOut;
        if (!timedOut) EpisodeWavesCleared++;
        FinishWave();
    }

    private void OnPlayerDied()
    {
        if (current == null) return;
        current.playerDied = true;
        FinishWave();
    }

    private void FinishWave()
    {
        current.duration = Time.time - waveStartTime;
        current.livesAtEnd = spaceman != null ? Mathf.Max(0, spaceman.Lives) : 0;
        current.scrapAtEnd = spaceman != null ? spaceman.Scrap : 0;
        float maxHp = spaceman != null ? Mathf.Max(1, spaceman.MaxLives) : 1f;
        current.healthLostFraction = current.damageTaken / maxHp;

        lastWave = current;
        current = null;
        WaveRecorded?.Invoke(lastWave);
    }

    private void OnPlayerDamaged(int amount, Vector3 from)
    {
        EpisodeDamageTaken += amount;
        if (current != null) current.damageTaken += amount;
        recentDamage.Enqueue((Time.time, amount));
    }

    private void OnEnemyDied(GameObject enemy)
    {
        EpisodeKills++;
        if (current != null) current.kills++;
        recentKills.Enqueue(Time.time);
    }

    private void OnEnemySpawned(GameObject enemy)
    {
        EpisodeSpawned++;
        if (current != null) current.spawned++;
    }

    private void Trim()
    {
        float cutoff = Time.time - recentWindow;
        while (recentDamage.Count > 0 && recentDamage.Peek().time < cutoff) recentDamage.Dequeue();
        while (recentKills.Count > 0 && recentKills.Peek() < cutoff) recentKills.Dequeue();
    }
}
