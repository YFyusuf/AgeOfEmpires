
using Fusion;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class UnitAnimation : MonoBehaviour
{
    [SerializeField] private Animator targetAnimator;

    private NavMeshAgent agent;
    private NetworkObject networkObject;

    private Vector3 previousPosition;

    private static readonly int IsWalking =
        Animator.StringToHash("IsWalking");

    private const float WalkingSpeedThreshold = 0.1f;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        networkObject = GetComponent<NetworkObject>();

        if (targetAnimator == null)
            targetAnimator = GetComponent<Animator>();

        previousPosition = transform.position;
    }

    private void OnEnable()
    {
        previousPosition = transform.position;
    }

    private void Update()
    {
        if (targetAnimator == null)
            return;

        bool isWalking;

        // Network Worker'in Client tarafindaki kopyasi
        if (networkObject != null &&
            networkObject.IsValid &&
            !networkObject.HasStateAuthority)
        {
            Vector3 displacement =
                transform.position - previousPosition;

            displacement.y = 0f;

            float speed = Time.deltaTime > 0f
                ? displacement.magnitude / Time.deltaTime
                : 0f;

            isWalking = speed > WalkingSpeedThreshold;
        }
        else
        {
            // Host ve normal (offline) birimler
            isWalking =
                agent.isOnNavMesh &&
                agent.velocity.sqrMagnitude >
                WalkingSpeedThreshold * WalkingSpeedThreshold;
        }

        targetAnimator.SetBool(IsWalking, isWalking);

        previousPosition = transform.position;
    }
}
