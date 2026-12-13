using UnityEngine;

public class SettingsPanelToggle : MonoBehaviour
{
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject menuPanel;

    public void OpenSettings()
    {
        if (settingsPanel != null)
            settingsPanel.SetActive(true);
            menuPanel.SetActive(false);
    }

    public void CloseSettings()
    {
        if (settingsPanel != null)
            settingsPanel.SetActive(false);
            menuPanel.SetActive(true);
    }
}