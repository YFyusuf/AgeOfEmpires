
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class UnitAnimation : MonoBehaviour
{
    [SerializeField] private Animator targetAnimator;

    private NavMeshAgent agent;

    private static readonly int IsWalking =
        Animator.StringToHash("IsWalking");

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();

        if (targetAnimator == null)
            targetAnimator = GetComponent<Animator>();
    }

    private void Update()
    {
        if (targetAnimator == null)
            return;

        bool isWalking =
            agent.isOnNavMesh &&
            agent.velocity.sqrMagnitude > 0.01f;

        targetAnimator.SetBool(IsWalking, isWalking);
    }
}
