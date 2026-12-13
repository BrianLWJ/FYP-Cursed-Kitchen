
using UnityEngine;
using UnityEngine.SceneManagement;

public class DevNextScene : MonoBehaviour
{
    [Header("Scene Settings")]
    [SerializeField] private string nextSceneName;

    [Header("Input")]
    [SerializeField] private KeyCode nextSceneKey = KeyCode.F8;

    [Header("Settings")]
    [SerializeField] private bool enableDevShortcut = true;

    private void Update()
    {
        if (!enableDevShortcut)
            return;

        if (Input.GetKeyDown(nextSceneKey))
        {
            LoadNextScene();
        }
    }

    public void LoadNextScene()
    {
        if (string.IsNullOrEmpty(nextSceneName))
        {
            Debug.LogWarning("[DevNextScene] No next scene assigned!");
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            Debug.LogError(
                $"[DevNextScene] Scene '{nextSceneName}' is not in Build Settings!");
            return;
        }

        Debug.Log($"[DevNextScene] Loading scene: {nextSceneName}");

        SceneManager.LoadScene(nextSceneName);
    }
}
