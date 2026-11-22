
using UnityEngine;
using UnityEngine.InputSystem;

public class PauseMenuController : MonoBehaviour
{
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject pauseSettingsPanel;

    private bool isPaused = false;

    private void Update()
    {
        if (Keyboard.current == null)
            return;

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            // ESC first cancels building placement / spawn-point selection (handled in their LateUpdate).
            if (!isPaused && ((RTSBuildingController.Instance != null && RTSBuildingController.Instance.IsBuildModeActive) ||
                (SpawnLocationSelectionController.Instance != null && SpawnLocationSelectionController.Instance.IsSelectingLocation)))
                return;
            if (!isPaused)
            {
                PauseGame();
            }
            else if (pauseSettingsPanel.activeSelf)
            {
                CloseSettings();
            }
            else
            {
                ResumeGame();
            }
        }
    }

    public void PauseGame()
    {
        isPaused = true;
        pausePanel.SetActive(true);
        pauseSettingsPanel.SetActive(false);
        Time.timeScale = 0f;
    }

    public void ResumeGame()
    {
        isPaused = false;
        pausePanel.SetActive(false);
        pauseSettingsPanel.SetActive(false);
        Time.timeScale = 1f;
    }

    public void OpenSettings()
    {
        pausePanel.SetActive(false);
        pauseSettingsPanel.SetActive(true);
    }

    public void CloseSettings()
    {
        pauseSettingsPanel.SetActive(false);
        pausePanel.SetActive(true);
    }

    public void ReturnToMainMenu()
    {
        MatchExit.ReturnToMainMenu(); // also shuts the Fusion session down
    }

    private void OnDestroy()
    {
        Time.timeScale = 1f;
    }
}
