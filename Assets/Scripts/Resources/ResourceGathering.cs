using Fusion;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(UnitMovement))]
public class ResourceGathering : MonoBehaviour
{
    public float gatherDistance = 2.5f;
    public float gatherInterval = 1.5f;
    public int gatherAmount = 10;
    private UnitMovement movement;
    private NavMeshAgent agent;
    private NetworkObject networkObject;
    private ResourceNode targetResource;
    private float gatherTimer;
    private float nextApproachCheck;
    private float lastProgressTime;
    private Vector3 lastProgressPosition;
    private bool HasAuthority => networkObject == null || (networkObject.IsValid && networkObject.HasStateAuthority);
    public bool IsGathering => targetResource != null;
    public ResourceNode Target => targetResource;
    private void Awake()
    {
        movement = GetComponent<UnitMovement>();
        agent = GetComponent<NavMeshAgent>();
        networkObject = GetComponent<NetworkObject>();
    }
    public void CancelGathering() { targetResource = null; gatherTimer = 0f; }
    public void GatherResource(ResourceNode resource)
    {
        if (!HasAuthority || resource == null || !resource.CanGather || !RTSFogOfWar.CanSee(gameObject, resource.gameObject)) return;
        GetComponent<AttackTarget>()?.CancelAttack();
        GetComponent<BuildingConstruction>()?.CancelConstruction();
        CancelGathering();
        if (!resource.TryGetApproachPosition(agent, gatherDistance, out Vector3 position))
        {
            Debug.LogWarning($"No reachable gathering edge for {resource.name} from {transform.position}", this);
            return;
        }
        targetResource = resource;
        movement.MoveTo(position, 0.15f);
        lastProgressPosition = transform.position;
        lastProgressTime = Time.time;
        nextApproachCheck = Time.time + 2f;
    }
    public void MoveTo(Vector3 position) { CancelGathering(); movement.MoveTo(position); }
    private void OnDisable() => CancelGathering();
    private void Update()
    {
        if (!HasAuthority || targetResource == null) return;
        if (!targetResource.CanGather) { CancelGathering(); return; }
        if (targetResource.SurfaceDistance(transform.position) > gatherDistance + 0.1f)
        {
            gatherTimer = 0f;
            if ((transform.position - lastProgressPosition).sqrMagnitude > 0.1f)
            { lastProgressPosition = transform.position; lastProgressTime = Time.time; }
            if (Time.time - lastProgressTime > 10f)
            { Debug.LogWarning($"Worker cannot reach {targetResource.name}; gathering cancelled.", this); CancelGathering(); return; }
            if (Time.time >= nextApproachCheck)
            {
                nextApproachCheck = Time.time + 2f;
                if (!targetResource.TryGetApproachPosition(agent, gatherDistance, out Vector3 position))
                { Debug.LogWarning("Gathering edge became unreachable.", this); CancelGathering(); return; }
                movement.MoveTo(position, 0.15f);
            }
            return;
        }
        movement.Stop();
        gatherTimer += Time.deltaTime;
        if (gatherTimer < Mathf.Max(0.1f, gatherInterval)) return;
        gatherTimer = 0f;
        ResourceNode resource = targetResource;
        ResourceType type = resource.resourceType;
        int collected;
        if (networkObject != null)
        {
            NetworkPlayerEconomy economy = NetworkPlayerEconomy.Find(networkObject.Runner, networkObject.InputAuthority);
            collected = resource.Harvest(economy, gatherAmount);
        }
        else
        {
            if (ResourceManager.Instance == null) return;
            collected = resource.Gather(gatherAmount);
            if (collected > 0) ResourceManager.Instance.AddResource(type, collected);
        }
        if (collected > 0)
        {
            // Host-side tick; the RPC lets every player hear it (each filters by their own fog).
            NetworkUnitState state = GetComponent<NetworkUnitState>();
            if (state != null) state.PlayGather(type);
            else GameAudio.PlayGather(type, transform.position, gameObject);
        }
        if (collected == 0)
        { Debug.LogWarning("Harvest rejected: resource exhausted or owner economy unavailable.", this); CancelGathering(); }
        else if (resource == null || resource.amount <= 0) CancelGathering();
    }
}
