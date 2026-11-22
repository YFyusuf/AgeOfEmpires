using System.Collections.Generic;
using Fusion;
using UnityEngine;

public enum GameSound { BowShot, SwordHit, ChopWood, MineStone, MineGold, GatherFood }

// Local-only gameplay sound effects. A sound is heard only if the local player can see where it
// happens (fog of war + camera view), so audio never leaks hidden enemy activity.
// Clips are loaded from Resources/Sfx/<folder>; each play picks a random clip and pitch.
public sealed class GameAudio : MonoBehaviour
{
    private readonly struct Spec
    {
        public readonly string Folder;
        public readonly float Volume, PitchMin, PitchMax, MinInterval;
        public readonly int MaxVoices;
        public Spec(string folder, float volume, float pitchMin, float pitchMax, float minInterval, int maxVoices)
        { Folder = folder; Volume = volume; PitchMin = pitchMin; PitchMax = pitchMax; MinInterval = minInterval; MaxVoices = maxVoices; }
    }

    private static readonly Dictionary<GameSound, Spec> Specs = new()
    {
        { GameSound.BowShot, new Spec("Bow", 0.55f, 0.92f, 1.08f, 0.05f, 4) },
        { GameSound.SwordHit, new Spec("Sword", 0.5f, 0.9f, 1.1f, 0.06f, 4) },
        { GameSound.ChopWood, new Spec("Wood", 0.55f, 0.9f, 1.1f, 0.1f, 3) },
        { GameSound.MineStone, new Spec("Mining", 0.5f, 0.9f, 1.05f, 0.1f, 3) },
        { GameSound.MineGold, new Spec("Mining", 0.45f, 1.15f, 1.3f, 0.1f, 3) },
        { GameSound.GatherFood, new Spec("Food", 0.6f, 0.9f, 1.1f, 0.12f, 2) },
    };

    private const int PoolSize = 24;
    private const float ViewMargin = 0.15f;

    private static GameAudio instance;
    private readonly Dictionary<string, AudioClip[]> clips = new();
    private readonly Dictionary<GameSound, float> lastPlayed = new();
    private readonly AudioSource[] pool = new AudioSource[PoolSize];
    private readonly GameSound[] poolSound = new GameSound[PoolSize];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (instance != null) return;
        GameObject host = new GameObject("GameAudio");
        DontDestroyOnLoad(host);
        host.AddComponent<GameAudio>();
        host.AddComponent<MusicDirector>();
    }

    private void Awake()
    {
        instance = this;
        for (int i = 0; i < PoolSize; i++)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f; // RTS camera: 2D with stereo pan, volume from camera distance
            pool[i] = source;
        }
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    public static void PlayGather(ResourceType type, Vector3 position, GameObject source)
    {
        GameSound sound = type switch
        {
            ResourceType.Wood => GameSound.ChopWood,
            ResourceType.Stone => GameSound.MineStone,
            ResourceType.Gold => GameSound.MineGold,
            _ => GameSound.GatherFood,
        };
        Play(sound, position, source);
    }

    public static void Play(GameSound sound, Vector3 position, GameObject source)
    {
        if ((sound == GameSound.BowShot || sound == GameSound.SwordHit) && IsLocallyOwned(source))
            MusicDirector.ReportCombat(); // our own units are fighting
        if (instance != null) instance.TryPlay(sound, position, source);
    }

    private static bool IsLocallyOwned(GameObject source)
    {
        NetworkObject owner = source != null ? source.GetComponentInParent<NetworkObject>() : null;
        return owner != null && owner.IsValid && owner.HasInputAuthority;
    }

    private void TryPlay(GameSound sound, Vector3 position, GameObject source)
    {
        Spec spec = Specs[sound];
        if (lastPlayed.TryGetValue(sound, out float last) && Time.unscaledTime - last < spec.MinInterval) return;
        if (!IsVisibleToLocalPlayer(position, source)) return;
        Camera view = Camera.main;
        Vector3 viewport = view != null ? view.WorldToViewportPoint(position) : new Vector3(0.5f, 0.5f, 1f);
        if (viewport.z <= 0f || viewport.x < -ViewMargin || viewport.x > 1f + ViewMargin ||
            viewport.y < -ViewMargin || viewport.y > 1f + ViewMargin)
            return;

        AudioClip[] options = Clips(spec.Folder);
        if (options.Length == 0) return;
        int voices = 0, free = -1;
        for (int i = 0; i < PoolSize; i++)
        {
            if (!pool[i].isPlaying) { if (free < 0) free = i; continue; }
            if (poolSound[i] == sound) voices++;
        }
        if (free < 0 || voices >= spec.MaxVoices) return;

        float distance = view != null ? Vector3.Distance(view.transform.position, position) : 0f;
        AudioSource voice = pool[free];
        poolSound[free] = sound;
        voice.clip = options[Random.Range(0, options.Length)];
        voice.volume = spec.Volume * Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(140f, 25f, distance));
        voice.pitch = Random.Range(spec.PitchMin, spec.PitchMax);
        voice.panStereo = Mathf.Clamp((viewport.x - 0.5f) * 1.2f, -0.8f, 0.8f);
        voice.Play();
        lastPlayed[sound] = Time.unscaledTime;
    }

    // Uses the local player's fog grid by position, so sounds from hidden-but-visible spots
    // (e.g. archers garrisoned inside a tower) are still heard.
    private static bool IsVisibleToLocalPlayer(Vector3 position, GameObject source)
    {
        NetworkObject networked = source != null ? source.GetComponentInParent<NetworkObject>() : null;
        if (networked == null || !networked.IsValid || networked.Runner == null) return true; // offline scene
        NetworkRunner runner = networked.Runner;
        return RTSFogOfWar.CanSee(runner, runner.LocalPlayer, position);
    }

    private AudioClip[] Clips(string folder)
    {
        if (!clips.TryGetValue(folder, out AudioClip[] loaded))
        {
            loaded = UnityEngine.Resources.LoadAll<AudioClip>("Sfx/" + folder);
            if (loaded.Length == 0) Debug.LogWarning($"No sound clips found in Resources/Sfx/{folder}.");
            clips[folder] = loaded;
        }
        return loaded;
    }
}
