
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(UnitHealth))]
public class UnitHealthBar : MonoBehaviour
{
    [SerializeField] private Image fillImage;

    private UnitHealth unitHealth;
    private RectTransform fillRect;
    private RectTransform backgroundRect;

    private void Awake()
    {
        unitHealth = GetComponent<UnitHealth>();

        if (fillImage != null)
        {
            fillRect = fillImage.rectTransform;
            backgroundRect = fillRect.parent as RectTransform;
        }
    }

    private void OnEnable()
    {
        unitHealth.OnHealthChanged += UpdateHealthBar;
    }

    private void Start()
    {
        UpdateHealthBar(
            unitHealth.CurrentHealth,
            unitHealth.MaxHealth
        );
    }

    private void OnDisable()
    {
        unitHealth.OnHealthChanged -= UpdateHealthBar;
    }

    private void UpdateHealthBar(int current, int maximum)
    {
        if (fillRect == null || backgroundRect == null)
            return;

        float healthPercent = Mathf.Clamp01(
            (float)current / maximum
        );

        // Keep the left edge fixed.
        fillRect.anchorMin = new Vector2(0f, 0.5f);
        fillRect.anchorMax = new Vector2(0f, 0.5f);
        fillRect.pivot = new Vector2(0f, 0.5f);

        fillRect.anchoredPosition = Vector2.zero;

        // Change only the width.
        fillRect.SetSizeWithCurrentAnchors(
            RectTransform.Axis.Horizontal,
            backgroundRect.rect.width * healthPercent
        );

        fillRect.SetSizeWithCurrentAnchors(
            RectTransform.Axis.Vertical,
            backgroundRect.rect.height
        );

        if (healthPercent > 0.6f)
            fillImage.color = Color.green;
        else if (healthPercent > 0.3f)
            fillImage.color = Color.yellow;
        else
            fillImage.color = Color.red;
    }
}
