
using Fusion;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(UnitMovement))]
public sealed class NetworkUnitMovement : NetworkBehaviour
{
    private UnitMovement movement;

    private void Awake()
    {
        movement = GetComponent<UnitMovement>();
    }

    public void RequestMove(Vector3 destination)
    {
        if (Object == null ||
            !Object.IsValid ||
            !Object.HasInputAuthority)
        {
            return;
        }

        // Host kendi birimini doğrudan hareket ettirebilir.
        if (Object.HasStateAuthority)
        {
            ApplyMove(destination);
            return;
        }

        // Client hareket isteğini Host'a gönderir.
        RPC_RequestMove(destination);
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    private void RPC_RequestMove(Vector3 destination)
    {
        ApplyMove(destination);
    }

    private void ApplyMove(Vector3 destination)
    {
        if (!Object.HasStateAuthority || movement == null)
            return;

        // Host hedefin geçerli bir NavMesh noktası olduğunu doğrular.
        if (!NavMesh.SamplePosition(
                destination,
                out NavMeshHit hit,
                1.5f,
                NavMesh.AllAreas))
        {
            Debug.LogWarning("Invalid network move destination.");
            return;
        }

        movement.MoveTo(hit.position);
    }
}
