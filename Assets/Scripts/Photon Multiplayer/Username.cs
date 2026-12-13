
using UnityEngine;
using TMPro;
using Photon.Pun;

public class Username : MonoBehaviour
{
    public TMP_InputField inputField;
    public GameObject UsernamePage;
    public TextMeshProUGUI MyUsername;

    void Start()
    {
        // Limit username to 8 characters
        inputField.characterLimit = 8;

        string savedUsername = PlayerPrefs.GetString("Username", "");

        if (string.IsNullOrEmpty(savedUsername))
        {
            MyUsername.text = "Username";
            UsernamePage.SetActive(true);
            inputField.text = "";
        }
        else
        {
            PhotonNetwork.NickName = savedUsername;
            MyUsername.text = savedUsername;

            inputField.text = savedUsername;

            UsernamePage.SetActive(false);
        }
    }

    public void OpenUsernamePage()
    {
        inputField.characterLimit = 8;

        // Show saved username inside input field
        inputField.text = PlayerPrefs.GetString("Username", "");

        UsernamePage.SetActive(true);
    }

    public void CloseUsernamePage()
    {
        UsernamePage.SetActive(false);
    }

    public void SaveUsername()
    {
        string username = inputField.text.Trim();

        if (string.IsNullOrEmpty(username))
            return;

        // Ensure maximum 8 characters
        if (username.Length > 8)
            username = username.Substring(0, 8);

        PhotonNetwork.NickName = username;

        PlayerPrefs.SetString("Username", username);
        PlayerPrefs.Save();

        MyUsername.text = username;

        CloseUsernamePage();
    }
}
