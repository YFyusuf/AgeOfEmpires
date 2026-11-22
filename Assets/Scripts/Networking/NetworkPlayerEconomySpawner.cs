
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public sealed class NetworkPlayerEconomySpawner : MonoBehaviour
{
    [Header("Network Prefab")]
    [SerializeField]
    private NetworkObject economyPrefab;

    private NetworkRunner runner;

    private readonly Dictionary<PlayerRef, NetworkObject>
        playerEconomies = new();

    private void Update()
    {
        if (runner == null)
            runner = GetComponent<NetworkRunner>();

        if (runner == null ||
            !runner.IsRunning ||
            !runner.IsServer ||
            economyPrefab == null)
        {
            return;
        }

        foreach (PlayerRef player in MatchPlayers.All(runner))
        {
            if (playerEconomies.TryGetValue(
                    player,
                    out NetworkObject existing) &&
                existing != null &&
                existing.IsValid)
            {
                continue;
            }

            NetworkObject economy = runner.Spawn(
                economyPrefab,
                Vector3.zero,
                Quaternion.identity,
                player
            );

            if (economy == null)
            {
                Debug.LogError(
                    $"Economy spawn failed for {player}."
                );
                continue;
            }

            playerEconomies[player] = economy;

            Debug.Log(
                $"Network economy created for {player}."
            );
        }
    }
}
