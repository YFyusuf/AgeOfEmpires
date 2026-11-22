using System.Collections.Generic;
using UnityEngine;

// Background music with two states. Calm plays normally; battle music fades in when the local
// player is in combat (own units attacking, or own units/buildings losing health) and fades back
// to calm after a quiet period. Clips come from Resources/Music/Calm and Resources/Music/Battle.
public sealed class MusicDirector : MonoBehaviour
{
    private const float MusicVolume = 0.35f;
    private const float FadeSeconds = 2.5f;
    private const float CombatHoldSeconds = 12f;
    private const float PollInterval = 0.5f;

    private static float lastCombatTime = float.NegativeInfinity;

    private AudioSource calm;
    private AudioSource battle;
    private Dictionary<UnitHealth, int> knownHealth = new();
    private Dictionary<UnitHealth, int> nextHealth = new();
    private float nextPoll;

    public static void ReportCombat() => lastCombatTime = Time.unscaledTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => lastCombatTime = float.NegativeInfinity;

    private void Awake()
    {
        calm = CreateSource("Music/Calm");
        battle = CreateSource("Music/Battle");
        if (calm.clip != null) calm.Play();
    }

    private AudioSource CreateSource(string folder)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = 0f;
        AudioClip[] clips = UnityEngine.Resources.LoadAll<AudioClip>(folder);
        if (clips.Length > 0) source.clip = clips[Random.Range(0, clips.Length)];
        else Debug.LogWarning($"No music found in Resources/{folder}.");
        return source;
    }

    private void Update()
    {
        if (Time.unscaledTime >= nextPoll)
        {
            nextPoll = Time.unscaledTime + PollInterval;
            DetectDamageToOwnedEntities();
        }

        bool fighting = battle.clip != null && Time.unscaledTime - lastCombatTime < CombatHoldSeconds;
        Fade(calm, fighting ? 0f : MusicVolume, restart: false);
        Fade(battle, fighting ? MusicVolume : 0f, restart: true);
    }

    // Calm resumes where it paused; battle starts from the top each time a fight begins.
    private static void Fade(AudioSource source, float target, bool restart)
    {
        if (source.clip == null) return;
        source.volume = Mathf.MoveTowards(source.volume, target, MusicVolume / FadeSeconds * Time.unscaledDeltaTime);
        if (target > 0f && !source.isPlaying)
        {
            if (restart) source.Play(); else source.UnPause();
            if (!source.isPlaying) source.Play();
        }
        else if (target == 0f && source.volume <= 0f && source.isPlaying)
        {
            if (restart) source.Stop(); else source.Pause();
        }
    }

    private void DetectDamageToOwnedEntities()
    {
        nextHealth.Clear();
        foreach (FogEntity entity in FogEntity.Instances)
        {
            if (entity == null || !entity.IsValid || !entity.NetworkObject.HasInputAuthority) continue;
            if (!entity.TryGetComponent(out UnitHealth health)) continue;
            int current = health.CurrentHealth;
            if (knownHealth.TryGetValue(health, out int previous) && current < previous) ReportCombat();
            nextHealth[health] = current;
        }
        (knownHealth, nextHealth) = (nextHealth, knownHealth);
    }
}
