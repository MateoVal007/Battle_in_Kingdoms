using System.Collections.Generic;
using Kingdoms.Menu;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Universal pooled SFX + looping Level Music (BGM) player for Menu & Levels 1, 2 & 3.
/// Supports persistent Master/Music/SFX volume sliders (PlayerPrefs) and selective StopSfx()
/// (so Dragon roars/wings cut off cleanly the instant the boss dies!).
/// </summary>
public sealed class BattleSoundManager : MonoBehaviour
{
    const string PrefMaster = "BIK_Vol_Master";
    const string PrefMusic  = "BIK_Vol_Music";
    const string PrefSfx    = "BIK_Vol_Sfx";

    static BattleSoundManager instance;
    static bool prefsLoaded;
    static float masterVolume = 1.0f;
    static float musicVolume  = 0.78f;
    static float sfxVolume    = 0.90f;

    public static float MasterVolume
    {
        get { EnsurePrefs(); return masterVolume; }
        set { EnsurePrefs(); masterVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(PrefMaster, masterVolume); PlayerPrefs.Save(); }
    }

    public static float MusicVolume
    {
        get { EnsurePrefs(); return musicVolume; }
        set { EnsurePrefs(); musicVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(PrefMusic, musicVolume); PlayerPrefs.Save(); }
    }

    public static float SfxVolume
    {
        get { EnsurePrefs(); return sfxVolume; }
        set { EnsurePrefs(); sfxVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(PrefSfx, sfxVolume); PlayerPrefs.Save(); }
    }

    static void EnsurePrefs()
    {
        if (prefsLoaded) return;
        prefsLoaded = true;
        masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMaster, 1.0f));
        musicVolume  = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMusic, 0.78f));
        sfxVolume    = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefSfx, 0.90f));
    }

    AudioSource[] pool;
    BattleSfx[] poolSfx;
    bool[] poolAssigned;
    int poolIndex;
    AudioSource musicSource;
    AudioClip menuMusic, level1Music, level2Music, level3Music;
    float baseMusicVolume = 0.42f;

    readonly Dictionary<BattleSfx, AudioClip> clips = new Dictionary<BattleSfx, AudioClip>();
    readonly Dictionary<BattleSfx, float> lastPlayedAt = new Dictionary<BattleSfx, float>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        instance = null;
        prefsLoaded = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void BootMusicOnLoad()
    {
        EnsurePrefs();
        var mgr = EnsureInstance();
        if (mgr) mgr.ApplyMusicForScene(SceneManager.GetActiveScene().name);
    }

    static BattleSoundManager EnsureInstance()
    {
        if (instance) return instance;
        var go = new GameObject("BattleSoundManager");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<BattleSoundManager>();
        instance.Initialize();
        return instance;
    }

    void Initialize()
    {
        EnsurePrefs();
        const int poolCount = 12;
        pool = new AudioSource[poolCount];
        poolSfx = new BattleSfx[poolCount];
        poolAssigned = new bool[poolCount];
        for (int i = 0; i < poolCount; i++)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f;
            pool[i] = src;
        }

        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = true;
        musicSource.spatialBlend = 0f;
        musicSource.volume = 0f;

        LoadClips();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StopAllSfx();
        ApplyMusicForScene(scene.name);
    }

    void LoadClips()
    {
        clips.Clear();
        var bank = Resources.Load<BattleSoundBank>("BattleSoundBank");
        if (bank)
        {
            if (bank.entries != null)
            {
                foreach (var e in bank.entries)
                    if (e.clip) clips[e.id] = e.clip;
            }
            menuMusic   = bank.menuMusic;
            level1Music = bank.level1Music;
            level2Music = bank.level2Music;
            level3Music = bank.level3Music;
        }
    }

    void ApplyMusicForScene(string sceneName)
    {
        if (!musicSource) return;
        if (!menuMusic && !level1Music && !level2Music && !level3Music) LoadClips();

        AudioClip desired = null;
        float vol = 0.42f;
        string n = sceneName ?? string.Empty;

        if (n.IndexOf("Pueblo", System.StringComparison.OrdinalIgnoreCase) >= 0
            || n.IndexOf("Plataformas3D", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            desired = level1Music;
            vol = 0.42f;
        }
        else if (n.IndexOf("Supervivencia", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            desired = level2Music;
            vol = 0.44f;
        }
        else if (n.IndexOf("ShootEmUp", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            desired = level3Music;
            vol = 0.42f;
        }
        else if (n.IndexOf("Menu", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            desired = menuMusic ? menuMusic : level1Music;
            vol = 0.36f;
        }

        baseMusicVolume = vol;
        if (desired == null)
        {
            musicSource.Stop();
            musicSource.clip = null;
            return;
        }

        if (musicSource.clip != desired)
        {
            musicSource.clip = desired;
            musicSource.volume = 0.02f * MasterVolume * MusicVolume;
            musicSource.Play();
        }
        else if (!musicSource.isPlaying)
        {
            musicSource.Play();
        }
    }

    void Update()
    {
        if (!musicSource || !musicSource.clip) return;
        float pauseScale = BattlePauseMenu.IsPaused ? 0.45f : 1.0f;
        float desiredVol = baseMusicVolume * MasterVolume * MusicVolume * pauseScale;
        musicSource.volume = Mathf.MoveTowards(musicSource.volume, desiredVol, 0.9f * Time.unscaledDeltaTime);
    }

    public static void Play(BattleSfx sfx, float volume = 0.85f, float pitchJitter = 0.05f, float minInterval = 0.045f)
    {
        EnsurePrefs();
        float finalVol = Mathf.Clamp01(volume) * masterVolume * sfxVolume;
        if (finalVol <= 0.001f) return;

        var mgr = EnsureInstance();
        if (!mgr) return;
        if (mgr.clips.Count == 0) mgr.LoadClips();
        if (!mgr.clips.TryGetValue(sfx, out var clip) || !clip) return;

        float now = Time.unscaledTime;
        if (minInterval > 0f && mgr.lastPlayedAt.TryGetValue(sfx, out float prev) && now - prev < minInterval)
            return;
        mgr.lastPlayedAt[sfx] = now;

        // Prefer a free AudioSource first so long SFX don't get cut off unexpectedly
        int slot = -1;
        for (int i = 0; i < mgr.pool.Length; i++)
        {
            int idx = (mgr.poolIndex + i) % mgr.pool.Length;
            if (!mgr.pool[idx].isPlaying) { slot = idx; break; }
        }
        if (slot < 0) slot = mgr.poolIndex;
        mgr.poolIndex = (slot + 1) % mgr.pool.Length;

        var src = mgr.pool[slot];
        src.Stop();
        src.clip = clip;
        src.volume = finalVol;
        src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        src.Play();
        mgr.poolSfx[slot] = sfx;
        mgr.poolAssigned[slot] = true;
    }

    public static void StopSfx(params BattleSfx[] ids)
    {
        if (!instance || instance.pool == null || ids == null || ids.Length == 0) return;
        for (int i = 0; i < instance.pool.Length; i++)
        {
            if (!instance.poolAssigned[i] || !instance.pool[i] || !instance.pool[i].isPlaying) continue;
            for (int j = 0; j < ids.Length; j++)
            {
                if (instance.poolSfx[i] == ids[j])
                {
                    instance.pool[i].Stop();
                    instance.pool[i].clip = null;
                    instance.poolAssigned[i] = false;
                    break;
                }
            }
        }
    }

    public static void StopAllSfx()
    {
        if (!instance || instance.pool == null) return;
        for (int i = 0; i < instance.pool.Length; i++)
        {
            if (!instance.pool[i]) continue;
            instance.pool[i].Stop();
            instance.pool[i].clip = null;
            instance.poolAssigned[i] = false;
        }
    }
}
