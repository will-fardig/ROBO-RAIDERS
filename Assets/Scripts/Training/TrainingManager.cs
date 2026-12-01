using System;
using UnityEngine;
using Random = UnityEngine.Random;


[DefaultExecutionOrder(-100)]
public class TrainingManager : MonoBehaviour
{
    public enum EndReason { PlayerDied, MaxWaves, Timeout, Manual }

    [Header("Mode")]
    [Tooltip("ON = training environment. OFF = normal game (this script does nothing).")]
    [SerializeField] private bool trainingMode = false;
    [Tooltip("Show the GameLog info messages in normal play.")]
    [SerializeField] private bool verboseLogs = true;
    [Tooltip("Show them while training too (slow, only for debugging).")]
    [SerializeField] private bool logsWhileTraining = false;
    [Tooltip("One console line when each episode starts and ends. Cheap, and handy for checking resets work.")]
    [SerializeField] private bool logEpisodes = true;
    [Tooltip("ON: reset by itself when an episode ends. Turn OFF once an ML-Agents Agent " +
             "handles episodes (it will call ResetEpisode() from OnEpisodeBegin).")]
    [SerializeField] private bool autoReset = true;

    [Header("References (found automatically if empty)")]
    [SerializeField] private Spaceman spaceman;
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private EnemySpawnDirector director;
    [SerializeField] private GameStats stats;

    [Header("Episode")]
    [SerializeField] private int maxWavesPerEpisode = 15;        // 0 = no limit
    [SerializeField] private float maxEpisodeSeconds = 1800f;    // game-time seconds, 0 = no limit
    [Tooltip("Break between waves while training. -1 = use the WaveConfig's breaks.")]
    [SerializeField] private float trainingIntermission = 0.5f;
    [Tooltip("Give the bot full ammo after every wave. The bot never buys ammo, so without this " +
             "it runs dry after a few waves and the run stalls.")]
    [SerializeField] private bool refillAmmoEachWave = true;

    [Header("Bot Skill Randomization")]
    [SerializeField] private bool randomizeBot = true;
    // x = weakest bot, y = strongest bot
    [SerializeField] private Vector2 fleeRange = new Vector2(2.5f, 5f);
    [SerializeField] private Vector2 shootRange = new Vector2(5f, 10f);
    [SerializeField] private Vector2 shotsPerSecond = new Vector2(2f, 6f);
    [SerializeField] private Vector2 speedScale = new Vector2(0.7f, 1.1f);
    [Tooltip("Aim wobble in degrees. x = weakest bot (big wobble), y = strongest bot (small wobble).")]
    [SerializeField] private Vector2 aimError = new Vector2(15f, 0f);
    [Tooltip("How much each stat can drift away from the bot's overall skill, so bots differ in more than one way.")]
    [Range(0f, 0.5f)]
    [SerializeField] private float statNoise = 0.15f;

    [Header("Bot Weapons")]
    [Tooltip("Sometimes give the bot a better gun, like a player who bought one.")]
    [SerializeField] private bool randomizeWeapon = true;
    [Tooltip("Chance a run starts with just the pistol.")]
    [Range(0f, 1f)]
    [SerializeField] private float startWithPistolChance = 0.4f;
    [Tooltip("Chance after each wave that a bot still on the pistol upgrades.")]
    [Range(0f, 1f)]
    [SerializeField] private float upgradeChancePerWave = 0.15f;
    [SerializeField] private Spaceman.WeaponLoadout[] botWeapons =
    {
        new Spaceman.WeaponLoadout { name = "SMG",     damage = 3,  fireRate = 0.08f, magSize = 30, reserve = 180, reloadTime = 2.0f, pellets = 1, spread = 8f,  pierce = 0, bulletSpeed = 10f, automatic = true },
        new Spaceman.WeaponLoadout { name = "Shotgun", damage = 4,  fireRate = 0.7f,  magSize = 6,  reserve = 36,  reloadTime = 2.5f, pellets = 6, spread = 30f, pierce = 0, bulletSpeed = 9f,  automatic = false },
        new Spaceman.WeaponLoadout { name = "Rifle",   damage = 8,  fireRate = 0.25f, magSize = 20, reserve = 120, reloadTime = 2.2f, pellets = 1, spread = 2f,  pierce = 1, bulletSpeed = 14f, automatic = true },
        new Spaceman.WeaponLoadout { name = "Wonder Gun", damage = 12, fireRate = 0.12f, magSize = 40, reserve = 240, reloadTime = 2.0f, pellets = 1, spread = 4f, pierce = 2, bulletSpeed = 14f, automatic = true },
    };
    private bool botHasPistol = true;

    [Header("Live (read only)")]
    [SerializeField] private int episodeCount = 0;
    [SerializeField] private float botSkill = 0.5f;
    [SerializeField] private bool episodeRunning = false;

    public bool IsTraining => trainingMode;
    public int EpisodeCount => episodeCount;
    public float BotSkill => botSkill;               // 0 = weakest, 1 = strongest (handy for logging / evaluation)
    public bool EpisodeRunning => episodeRunning;
    public float EpisodeTime => episodeRunning ? Time.time - episodeStartTime : 0f;
    public EndReason LastEndReason { get; private set; }

    public event Action EpisodeStarted;
    public event Action<EndReason> EpisodeEnded;

    private float episodeStartTime;
    private bool resetQueued;
    private float deadTimer;

    private void Awake()
    {
        if (spaceman == null) spaceman = FindFirstObjectByType<Spaceman>();
        if (waveManager == null) waveManager = FindFirstObjectByType<WaveManager>();
        if (director == null) director = FindFirstObjectByType<EnemySpawnDirector>();
        if (stats == null) stats = FindFirstObjectByType<GameStats>();

        GameLog.Verbose = trainingMode ? logsWhileTraining : verboseLogs;
        if (!trainingMode) return;

        if (spaceman != null)
        {
            spaceman.reloadSceneOnDeath = false;
            spaceman.autoMode = true;
        }
        if (waveManager != null)
        {
            waveManager.AdoptSceneEnemiesAsWave1 = false;
            waveManager.IntermissionOverride = trainingIntermission;
        }
    }

    private void OnEnable()
    {
        if (!trainingMode) return;
        if (spaceman != null) spaceman.Died += OnPlayerDied;
        if (waveManager != null) waveManager.WaveEnded += OnWaveEnded;
    }

    private void OnDisable()
    {
        if (spaceman != null) spaceman.Died -= OnPlayerDied;
        if (waveManager != null) waveManager.WaveEnded -= OnWaveEnded;
    }

    private void Start()
    {
        if (!trainingMode) return;

       
        string missing = "";
        if (spaceman == null) missing += " Spaceman";
        if (waveManager == null) missing += " WaveManager";
        if (director == null) missing += " EnemySpawnDirector";
        if (missing.Length > 0)
        {
            Debug.LogError($"[Training] TrainingManager can't find:{missing}. Drag them into its References slots.", this);
            enabled = false;
            return;
        }
        if (!autoReset)
            Debug.LogWarning("[Training] Auto Reset is OFF, so nothing will reset after the player dies " +
                             "until an ML agent calls ResetEpisode(). Turn it ON for now.", this);

        // Start the first episode on the first Update, after every other Start() has run
        // (the Spaceman saves its starting values in its Start).
        resetQueued = true;
        Debug.Log("[Training] Training mode ON. First episode starts next frame.", this);
    }

    private void Update()
    {
        if (!trainingMode) return;

        // Resets happen here instead of inside the death/wave events, so we never
        // teleport the player or destroy enemies in the middle of a physics callback.
        if (resetQueued)
        {
            resetQueued = false;
            ResetEpisode();
            return;
        }

        // Safety net: the player is dead but not resetting
        if (autoReset && spaceman != null && (spaceman.IsDead || spaceman.Lives <= 0))
        {
            deadTimer += Time.deltaTime;
            if (deadTimer > 1f)
            {
                Debug.LogWarning("[Training] Player has been dead for 1s with no reset. Forcing one.", this);
                EndEpisode(EndReason.PlayerDied);
                resetQueued = true;
            }
        }
        else
        {
            deadTimer = 0f;
        }

        if (episodeRunning && maxEpisodeSeconds > 0f && EpisodeTime > maxEpisodeSeconds)
            EndEpisode(EndReason.Timeout);
    }

    // Episode control
    private void OnPlayerDied()
    {
        EndEpisode(EndReason.PlayerDied);
        // Reset even if the episode wasn't marked as running (e.g. the first reset failed)
        if (autoReset) resetQueued = true;
    }

    private void OnWaveEnded(int wave, bool timedOut)
    {
        if (refillAmmoEachWave && spaceman != null && !spaceman.IsDead) spaceman.RefillAmmo();
        if (randomizeWeapon && botHasPistol && spaceman != null && !spaceman.IsDead && botWeapons != null && botWeapons.Length > 0 && Random.value < upgradeChancePerWave) GiveRandomWeapon();
        if (maxWavesPerEpisode > 0 && wave >= maxWavesPerEpisode) EndEpisode(EndReason.MaxWaves);
    }

    // Ends the current run. The ML agent listens to EpisodeEnded to give its final reward.
    public void EndEpisode(EndReason reason)
    {
        if (!episodeRunning) return;   // already ended (e.g. death and max waves on the same frame)
        episodeRunning = false;
        LastEndReason = reason;

        if (logEpisodes)
            Debug.Log($"[Training] Episode {episodeCount} ended ({reason}) at wave {waveManager.CurrentWave}, " +
                      $"bot skill {botSkill:0.00}, {EpisodeTime:0}s");
        EpisodeEnded?.Invoke(reason);

        if (autoReset) resetQueued = true;
    }

 
    [ContextMenu("Force Reset Episode")]
    public void ResetEpisode()
    {
        Step("clear enemies / scrap / bullets", ClearWorld);
        Step("reset player", () => spaceman.ResetPlayer());
        if (randomizeBot) Step("randomize bot", RandomizeBot);
        if (randomizeWeapon) Step("randomize weapon", RandomizeWeapon);
        Step("reset waves", () => waveManager.ResetWaves());
        if (stats != null) Step("reset stats", () => stats.ResetEpisode());

        episodeCount++;
        episodeStartTime = Time.time;
        episodeRunning = true;
        deadTimer = 0f;
        if (logEpisodes) Debug.Log($"[Training] Episode {episodeCount} started, bot skill {botSkill:0.00}");
        EpisodeStarted?.Invoke();
    }

    private void Step(string name, Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            Debug.LogError($"[Training] Reset step '{name}' failed: {e}", this);
        }
    }

    // Removes every enemy, scrap pickup and bullet left from the last run
    private void ClearWorld()
    {
        director.ResetDirector();

        // Also catches enemies the director didn't spawn (e.g. the hand-placed ones)
        foreach (EnemyHealth e in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None)) Remove(e.gameObject);
        foreach (ScrapPickup s in FindObjectsByType<ScrapPickup>(FindObjectsSortMode.None)) Remove(s.gameObject);
        foreach (Bullets_Script b in FindObjectsByType<Bullets_Script>(FindObjectsSortMode.None)) Remove(b.gameObject);
    }

    private static void Remove(GameObject go)
    {
        go.SetActive(false);   // gone right now, so nothing collides with it this frame
        Destroy(go);
    }

    // start of a run, either keep the pistol or get a random gun
    private void RandomizeWeapon()
    {
        botHasPistol = true;
        if (botWeapons == null || botWeapons.Length == 0) return;
        if (Random.value < startWithPistolChance) return;
        GiveRandomWeapon();
    }

    private void GiveRandomWeapon()
    {
        spaceman.EquipLoadout(botWeapons[Random.Range(0, botWeapons.Length)]);
        botHasPistol = false;
    }

    private void RandomizeBot()
    {
        botSkill = Random.value;
        spaceman.SetBotSkill(
            Lerp(fleeRange),
            Lerp(shootRange),
            Lerp(shotsPerSecond),
            Lerp(speedScale),
            Lerp(aimError));
    }

    // Value for this bot's skill, nudged a little at random
    private float Lerp(Vector2 range)
    {
        float t = Mathf.Clamp01(botSkill + Random.Range(-statNoise, statNoise));
        return Mathf.Lerp(range.x, range.y, t);
    }
}
