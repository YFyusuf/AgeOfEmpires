
using UnityEngine;
using System.Collections;

public class SwordAttackAnimation : MonoBehaviour
{
    [SerializeField] private Transform upperArm;
    [SerializeField] private float swingAngle = 65f;
    [SerializeField] private float swingDuration = 0.5f;

    private float currentAngle;
    private bool isSwinging;

    public void PlayAttack()
    {
        if (isSwinging)
            return;
        StartCoroutine(Swing());
        GameAudio.Play(GameSound.SwordHit, transform.position, gameObject);
    }

    private IEnumerator Swing()
    {
        isSwinging = true;

        float elapsed = 0f;

        while (elapsed < swingDuration)
        {
            elapsed += Time.deltaTime;

            float progress =
                Mathf.Clamp01(elapsed / swingDuration);

            currentAngle =
                Mathf.Sin(progress * Mathf.PI) * swingAngle;

            yield return null;
        }

        currentAngle = 0f;
        isSwinging = false;
    }

    private void LateUpdate()
    {
        if (upperArm == null)
            return;

        upperArm.localRotation *=
            Quaternion.Euler(0f, 0f, currentAngle);
    }
}
