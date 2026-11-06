
using UnityEngine;
using UnityEngine.UI;

public class AudioSettingsController : MonoBehaviour
{
    [SerializeField] private Slider masterVolumeSlider;

    private void Start()
    {
        float savedVolume = PlayerPrefs.GetFloat("MasterVolume", 1f);

        AudioListener.volume = savedVolume;
        masterVolumeSlider.SetValueWithoutNotify(savedVolume);

        masterVolumeSlider.onValueChanged.AddListener(SetMasterVolume);
    }

    private void SetMasterVolume(float volume)
    {
        AudioListener.volume = volume;

        PlayerPrefs.SetFloat("MasterVolume", volume);
        PlayerPrefs.Save();
    }
}
