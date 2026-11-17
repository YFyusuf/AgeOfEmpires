
using UnityEngine;

public class ArrowProjectile : MonoBehaviour
{
    [SerializeField] private float speed = 15f;

    private UnitHealth target;
    private int damage;
    private bool visualOnly;

    public void Initialize(UnitHealth newTarget, int newDamage, bool onlyVisual = false)
    {
        target = newTarget;
        visualOnly = onlyVisual;
        damage = newDamage;

        Destroy(gameObject, 5f);
    }

    private void Update()
    {
        if (target == null)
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
