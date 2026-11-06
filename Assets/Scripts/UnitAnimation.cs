
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(Animator))]
public class UnitAnimation : MonoBehaviour
{
    private NavMeshAgent agent;
    private Animator animator;

    private static readonly int IsWalking =
        Animator.StringToHash("IsWalking");

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponent<Animator>();
    }

    private void Update()
    {
        bool isWalking =
            agent.isOnNavMesh &&
            agent.velocity.sqrMagnitude > 0.01f;

        animator.SetBool(IsWalking, isWalking);
    }
}
