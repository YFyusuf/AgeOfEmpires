using System.Collections;
using System.Collections.Generic;
using Fusion;
using UnityEngine;

// Catapult Tower: once built, hurls a boulder at the nearest visible enemy in range every few seconds.
// The boulder hits everything hostile around the impact point; buildings take extra (siege) damage.
// Host decides and applies damage; every peer only plays the throw (arm swing + flying boulder).
[RequireComponent(typeof(UnitTeam))]
[RequireComponent(typeof(UnitHealth))]
public sealed class SiegeEngine : NetworkBehaviour
{
    [SerializeField, Min(1f)] private float range = 28f;
    [SerializeField, Min(0f)] private float minimumRange = 4f;
    [SerializeField, Min(1)] private int damage = 40;
    [SerializeField, Min(1f)] private float structureMultiplier = 2f;
    [SerializeField, Min(0.5f)] private float splashRadius = 3f;
    [SerializeField, Min(0.5f)] private float cooldown = 4.5f;
    [SerializeField, Min(1f)] private float boulderSpeed = 20f;
    [SerializeField] private Transform turret; // turns towards the target (yaw only)
    [SerializeField] private Transform arm;
    [SerializeField] private Transform launchPoint;

    private Building building;
    private UnitHealth health;
    private UnitTeam team;
    private float nextShot;
    private float swingStarted = -10f;
    private Quaternion armRest;
    private Quaternion turretGoal = Quaternion.identity;

    public float Range => range;

    private void Awake()
    {
        building = GetComponent<Building>();
        health = GetComponent<UnitHealth>();
        team = GetComponent<UnitTeam>();
        if (arm != null) armRest = arm.localRotation;
    }

    public override void Spawned() => nextShot = Time.time + cooldown;

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority || Time.time < nextShot) return;
        if ((building != null && !building.isBuilt) || health.CurrentHealth <= 0) return;
        nextShot = Time.time + 0.5f; // rescan quickly while idle
        UnitHealth target = CombatTargeting.FindNearestEnemy(gameObject, transform.position, range,
            candidate => CombatGeometry.DistanceTo(transform.position, candidate) >= minimumRange);
        if (target == null) return;

        Vector3 from = LaunchPosition;
        Vector3 impact = CombatGeometry.ApproachPoint(transform.position, target);
        if (!target.IsStructure) impact = target.transform.position;
        float flight = Mathf.Clamp(Vector3.Distance(from, impact) / boulderSpeed, 0.6f, 2.2f) + 0.35f;
        nextShot = Time.time + cooldown;
        RPC_Throw(from, impact, flight);
        StartCoroutine(ApplyImpact(impact, flight));
    }

    private Vector3 LaunchPosition => launchPoint != null ? launchPoint.position : transform.position + Vector3.up * 4f;

    private IEnumerator ApplyImpact(Vector3 impact, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (Object == null || !Object.IsValid) yield break;
        List<UnitHealth> hits = new();
        foreach (UnitHealth candidate in FindObjectsByType<UnitHealth>(FindObjectsSortMode.None))
        {
            if (candidate == null || candidate.CurrentHealth <= 0 || candidate.GetComponent<UnitHealth>() != candidate ||
                GarrisonRegistry.IsSheltered(candidate) || !team.IsEnemy(candidate.GetComponent<UnitTeam>())) continue;
            if (CombatGeometry.DistanceTo(impact, candidate) <= splashRadius) hits.Add(candidate);
        }
        foreach (UnitHealth hit in hits)
            if (hit != null) hit.TakeDamage(hit.IsStructure ? Mathf.RoundToInt(damage * structureMultiplier) : damage);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_Throw(Vector3 from, Vector3 impact, float flight)
    {
        swingStarted = Time.time;
        Vector3 direction = impact - transform.position; direction.y = 0f;
        if (direction.sqrMagnitude > 0.01f) turretGoal = Quaternion.LookRotation(direction);
        bool visible = RTSFogOfWar.LocallyVisible(gameObject) || RTSFogOfWar.CanSee(Runner, Runner.LocalPlayer, impact);
        if (visible) BoulderProjectile.Launch(from, impact, flight, gameObject);
    }

    // Arm: fast forward swing, slow return (purely visual, every peer).
    private void LateUpdate()
    {
        if (turret != null) turret.rotation = Quaternion.RotateTowards(turret.rotation, turretGoal, 240f * Time.deltaTime);
        if (arm == null) return;
        float t = Time.time - swingStarted;
        float angle = t < 0.25f ? Mathf.Lerp(0f, 95f, t / 0.25f) : t < 1.6f ? Mathf.Lerp(95f, 0f, (t - 0.25f) / 1.35f) : 0f;
        arm.localRotation = armRest * Quaternion.Euler(-angle, 0f, 0f);
    }
}
