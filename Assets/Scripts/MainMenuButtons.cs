using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuButtons : MonoBehaviour
{
    // Load the Main Menu scene
    public void Lobby()
    {
        SceneManager.LoadScene("Lobby");
    }

    public void MainMenu()
    {
        SceneManager.LoadScene("Main Menu");
    }

    // Quit the game
    public void QuitGame()
    {
        Application.Quit();

        // Works in the Unity Editor for testing
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}
