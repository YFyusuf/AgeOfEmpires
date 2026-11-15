
using UnityEngine;

public class ProductionWarningUI : MonoBehaviour
{
    public static ProductionWarningUI Instance { get; private set; }

    [Header("Warning Settings")]
    [SerializeField] private float displayDuration = 3f;

    private string warningMessage;
    private float hideTime;

    private GUIStyle warningStyle;

    private void Awake()
    {
        Instance = this;
    }

    public void ShowWarning(string message)
    {
        warningMessage = message;
        hideTime = Time.time + displayDuration;
    }

    
private void OnGUI()
{
    if (string.IsNullOrEmpty(warningMessage) ||
        Time.time >= hideTime)
        return;

    float scale = Screen.height / 1080f;

    GUI.matrix = Matrix4x4.TRS(
        Vector3.zero,
        Quaternion.identity,
        new Vector3(scale, scale, 1f)
    );

    float virtualWidth = Screen.width / scale;

    Rect backgroundRect = new Rect(
        (virtualWidth - 750f) / 2f,
        220f,
        750f,
        90f
    );

    GUI.DrawTexture(
        backgroundRect,
        Texture2D.whiteTexture,
        ScaleMode.StretchToFill,
        true,
        0f,
        new Color(0.65f, 0.12f, 0.12f, 0.95f),
        0f,
        15f
    );

    warningStyle = new GUIStyle(GUI.skin.label)
{
    fontSize = 34,
    fontStyle = FontStyle.Bold,
    alignment = TextAnchor.MiddleCenter,
    wordWrap = false
};

warningStyle.normal.textColor = Color.white;

    GUI.Label(
        backgroundRect,
        warningMessage,
        warningStyle
    );

    GUI.matrix = Matrix4x4.identity;
}


    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}
