using UnityEngine;

// Plays the background music and sound effects.
// Creates itself when the game starts (no scene setup) and survives scene changes.
// Clips load by name from Assets/Resources/Audio/.
// Volumes come from the settings sliders (PlayerPrefs "MusicVolume" / "SFXVolume").
public class AudioManager : MonoBehaviour
{
    public const string MusicKey = "MusicVolume";
    public const string SfxKey = "SFXVolume";
    private const string Folder = "Audio/";

    [Header("Mix (multiplied by the settings sliders)")]
    [Range(0f, 1f)] public float musicLevel = 0.5f;
    [Range(0f, 1f)] public float hitLevel = 0.6f;
    [Range(0f, 1f)] public float dieLevel = 0.8f;

    [Header("Variation")]
    [Range(0f, 0.2f)] public float pitchJitter = 0.06f;   // random pitch so repeats don't sound robotic
    public float minHitGap = 0.04f;                        // shotgun pellets don't stack 8 hits at once

    private static AudioManager instance;
    private const int SfxVoices = 12;   // how many effects can sound at once

    private AudioSource musicSource;
    private AudioSource[] sfxSources;
    private int nextVoice;

    private AudioClip music;
    private AudioClip[] hitClips;
    private AudioClip dieClip;

    private float musicVolume = 1f;
    private float sfxVolume = 1f;
    private float lastHitTime = -1f;
    private int lastHitIndex = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("AudioManager");
        DontDestroyOnLoad(go);
        go.AddComponent<AudioManager>();
    }

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;

        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.loop = true;
        musicSource.playOnAwake = false;
        musicSource.spatialBlend = 0f;

        sfxSources = new AudioSource[SfxVoices];
        for (int i = 0; i < SfxVoices; i++)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            sfxSources[i] = src;
        }

        music = Load("robo_raiders_maintheme");
        hitClips = new[] { Load("hit_1"), Load("hit_2"), Load("hit_3") };
        dieClip = Load("die_1");

        musicVolume = PlayerPrefs.GetFloat(MusicKey, 1f);
        sfxVolume = PlayerPrefs.GetFloat(SfxKey, 1f);
        ApplyMusicVolume();

        if (music != null)
        {
            musicSource.clip = music;
            musicSource.Play();
        }
    }

    private void OnValidate()
    {
        if (musicSource != null) ApplyMusicVolume();   // hear musicLevel changes live in Play mode
    }

    private static AudioClip Load(string name)
    {
        var clip = Resources.Load<AudioClip>(Folder + name);
        if (clip == null) Debug.LogWarning($"AudioManager: missing clip Resources/{Folder}{name}");
        return clip;
    }

    private void ApplyMusicVolume() => musicSource.volume = musicLevel * musicVolume;

    // ---------- volume (called by SettingsManager) ----------
    public static void SetMusicVolume(float volume)
    {
        if (instance == null) return;
        instance.musicVolume = volume;
        instance.ApplyMusicVolume();
    }

    public static void SetSfxVolume(float volume)
    {
        if (instance == null) return;
        instance.sfxVolume = volume;
    }

    // ---------- sound effects ----------
    public static void PlaySfx(AudioClip clip, float level = 1f)
    {
        if (instance == null || clip == null) return;
        instance.PlayJittered(clip, level);
    }

    public static void PlayEnemyHit()
    {
        if (instance == null) return;
        var a = instance;
        if (Time.unscaledTime - a.lastHitTime < a.minHitGap) return;
        a.lastHitTime = Time.unscaledTime;

        int i = Random.Range(0, a.hitClips.Length);          // random hit_1/2/3...
        if (i == a.lastHitIndex) i = (i + 1) % a.hitClips.Length;   // ...never the same twice in a row
        a.lastHitIndex = i;
        a.PlayJittered(a.hitClips[i], a.hitLevel);
    }

    public static void PlayEnemyDie()
    {
        if (instance == null) return;
        instance.PlayJittered(instance.dieClip, instance.dieLevel);
    }

    private void PlayJittered(AudioClip clip, float level)
    {
        if (clip == null) return;
        // each sound gets its own source so its random pitch doesn't bend the others
        var src = sfxSources[nextVoice];
        nextVoice = (nextVoice + 1) % sfxSources.Length;
        src.clip = clip;
        src.volume = level * sfxVolume;
        src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        src.Play();
    }
}