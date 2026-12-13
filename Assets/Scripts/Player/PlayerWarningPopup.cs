using Photon.Pun;
using UnityEngine;

[RequireComponent(typeof(PhotonView))]
public class PlayerWarningPopup : MonoBehaviourPun
{
    [Header("Display")]
    [SerializeField] private bool showWarnings = true;

    [SerializeField, Min(0f)]
    private float holdTime = 1.0f;

    [SerializeField, Min(0.1f)]
    private float fadeTime = 1.0f;

    [SerializeField] private Color textColor = Color.yellow;
    [SerializeField] private Color backgroundColor = new Color(0f, 0f, 0f, 0.75f);

    private string message = "";
    private float timer;
    private bool isShowing;

    private bool IsLocalPlayer =>
        !PhotonNetwork.InRoom || photonView.IsMine;

    public void Show(string msg)
    {
        if (!IsLocalPlayer || !showWarnings)
            return;

        message = msg;
        isShowing = true;
        timer = holdTime + fadeTime;
    }

    private void Update()
    {
        if (!isShowing)
            return;

        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            isShowing = false;
            message = "";
        }
    }

    private void OnGUI()
    {
        if (!isShowing || string.IsNullOrEmpty(message) || !IsLocalPlayer)
            return;

        float scale = Mathf.Clamp(Screen.height / 1080f, 0.7f, 2f);

        float width = Mathf.Min(600f * scale, Screen.width - 40f);

        GUIStyle boxStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = Mathf.RoundToInt(26f * scale),
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true,
            padding = new RectOffset(16, 16, 12, 12)
        };


        // Background
        float t = Mathf.Clamp01(timer / fadeTime);
        Color bg = backgroundColor;
        bg.a *= t;
        GUI.color = bg;

        float height = boxStyle.CalcHeight(new GUIContent(message), width);

        Rect rect = new Rect(
            (Screen.width - width) / 2f,
            Screen.height * 0.35f,
            width,
            height);

        GUI.Box(rect, GUIContent.none, boxStyle);

        // Text
        GUIStyle textStyle = new GUIStyle
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = boxStyle.fontSize,
            wordWrap = true,
            normal = { textColor = textColor }
        };

        GUI.color = new Color(textColor.r, textColor.g, textColor.b, t);
        GUI.Label(rect, message, textStyle);

        GUI.color = Color.white;
    }
}
