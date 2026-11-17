
using UnityEngine;
using Fusion;

public class ArrowProjectile : MonoBehaviour
{
    [SerializeField] private float speed = 15f;

    private UnitHealth target;
    private int damage;
    private bool visualOnly;
    private GameObject observer;
    private NetworkRunner sourceRunner;
    private PlayerRef sourceOwner;

    public void Initialize(UnitHealth newTarget, int newDamage, bool onlyVisual = false, GameObject shooter = null)
    {
        target = newTarget;
        visualOnly = onlyVisual;
        observer = shooter;
        NetworkObject source = shooter != null ? shooter.GetComponent<NetworkObject>() : null;
        if (source != null && source.IsValid) { sourceRunner = source.Runner; sourceOwner = source.InputAuthority; }
        damage = newDamage;

        Destroy(gameObject, 5f);
    }

    private void Update()
    {
        if (target == null || (sourceRunner != null && !RTSFogOfWar.CanSee(sourceRunner, sourceOwner, target.transform.position)) ||
            (observer != null && !RTSFogOfWar.CanSee(observer, target.gameObject)) ||
            (visualOnly && !RTSFogOfWar.LocallyVisible(target.gameObject)))
        {
            Destroy(gameObject);
            return;
        }

        Vector3 targetPosition = target.transform.position + Vector3.up;

        Vector3 direction = targetPosition - transform.position;

        if (direction.sqrMagnitude < 0.09f)
        {
            if (!visualOnly) target.TakeDamage(damage);
            Destroy(gameObject);
            return;
        }

        transform.rotation = Quaternion.LookRotation(direction);

        transform.position = Vector3.MoveTowards(
            transform.position,
            targetPosition,
            speed * Time.deltaTime
        );
    }
}
