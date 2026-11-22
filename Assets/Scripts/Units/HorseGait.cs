using UnityEngine;

// Procedural horse animation for Cavalry: legs swing and the body bobs while the unit moves.
// Speed is measured from the transform, so Host and Client replicas animate the same way.
public sealed class HorseGait : MonoBehaviour
{
    [SerializeField] private Transform[] frontLegs = new Transform[0];
    [SerializeField] private Transform[] backLegs = new Transform[0];
    [SerializeField] private Transform body;
    [SerializeField] private Transform head;
    [SerializeField, Min(0.1f)] private float strideAngle = 32f;
    [SerializeField, Min(0.1f)] private float cycleSpeed = 2.2f;

    private Vector3 previous;
    private float phase;
    private float speed;
    private Vector3 bodyRest;
    private Quaternion headRest;

    private void Awake()
    {
        previous = transform.position;
        if (body != null) bodyRest = body.localPosition;
        if (head != null) headRest = head.localRotation;
    }

    private void Update()
    {
        Vector3 delta = transform.position - previous; delta.y = 0f;
        previous = transform.position;
        float measured = Time.deltaTime > 0f ? delta.magnitude / Time.deltaTime : 0f;
        speed = Mathf.Lerp(speed, measured, 1f - Mathf.Exp(-10f * Time.deltaTime));
        float moving = Mathf.Clamp01(speed / 2f);
        phase += speed * cycleSpeed * Time.deltaTime;
        float swing = Mathf.Sin(phase) * strideAngle * moving;
        for (int i = 0; i < frontLegs.Length; i++)
            if (frontLegs[i] != null) frontLegs[i].localRotation = Quaternion.Euler(i % 2 == 0 ? swing : -swing, 0f, 0f);
        for (int i = 0; i < backLegs.Length; i++)
            if (backLegs[i] != null) backLegs[i].localRotation = Quaternion.Euler(i % 2 == 0 ? -swing : swing, 0f, 0f);
        if (body != null) body.localPosition = bodyRest + Vector3.up * (Mathf.Abs(Mathf.Sin(phase)) * 0.06f * moving);
        if (head != null) head.localRotation = headRest * Quaternion.Euler(Mathf.Sin(phase * 2f) * 6f * moving, 0f, 0f);
    }
}
