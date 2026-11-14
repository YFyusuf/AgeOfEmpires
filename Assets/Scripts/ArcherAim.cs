
using UnityEngine;

public class ArcherAim : MonoBehaviour
{
    [SerializeField] private Transform upperArm;
    [SerializeField] private float raiseAngle = 45f;
    [SerializeField] private float raiseSpeed = 5f;

    private float currentAngle;
    private bool isAiming;

    public void SetAiming(bool aiming)
    {
        isAiming = aiming;
    }

    private void LateUpdate()
    {
        if (upperArm == null)
            return;

        float targetAngle = isAiming ? raiseAngle : 0f;

        currentAngle = Mathf.MoveTowards(
            currentAngle,
            targetAngle,
            raiseSpeed * 30f * Time.deltaTime
        );

        // Animator'un o karede verdiği dönüşe ekleme yap
        upperArm.localRotation *= Quaternion.Euler(
            0f, 0f, currentAngle
        );
    }
}
