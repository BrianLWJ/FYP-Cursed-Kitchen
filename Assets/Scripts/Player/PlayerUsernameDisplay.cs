
using UnityEngine;
using Photon.Pun;
using TMPro;
using UnityEngine.UI;

public class PlayerUsernameDisplay : MonoBehaviour
{
    [Header("References")]
    public GameObject canvasName;
    public TextMeshProUGUI name;
    public Image namePanel;

    [Header("Panel Settings")]
    public Color panelColor = new Color(0f, 0f, 0f, 0.6f);

    private PhotonView photonView;

    void Start()
    {
        photonView = GetComponent<PhotonView>();

        if (!photonView.IsMine)
        {
            canvasName.SetActive(true);

            name.text = photonView.Controller.NickName;

            if (namePanel != null)
                namePanel.color = panelColor;
        }
        else
        {
            canvasName.SetActive(false);
        }
    }
}
