
using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PlayerStamina : MonoBehaviour
{
    [Header("Stamina Settings")]
    [SerializeField, Min(1f)]
    private float maxStamina = 100f;

    [SerializeField, Min(0f)]
    private float drainPerSecond = 20f;

    [SerializeField, Min(0f)]
    private float regenPerSecond = 15f;

    [SerializeField, Min(0f)]
    private float regenDelay = 1f;

    [Header("Exhaustion")]
    [SerializeField, Range(0f, 1f)]
    private float exhaustedRecoverFraction = 0.25f;

    [Header("UI References")]
    [SerializeField]
    private Image staminaBar;

    [SerializeField]
    private TMP_Text staminaText;

    public float Current { get; private set; }

    public float Max => maxStamina;

    public float Fill =>
        maxStamina > 0f ? Current / maxStamina : 0f;

    public bool IsSprinting { get; private set; }

    public bool IsExhausted { get; private set; }

    public bool CanSprint =>
        !IsExhausted && Current > 0f;

    public event Action<float> Changed;

    private bool sprintRequested;
    private float regenTimer;
    private float lastFill = -1f;

    private void Awake()
    {
        maxStamina = Mathf.Max(1f, maxStamina);
        Current = maxStamina;

        UpdateUI();
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        IsSprinting = sprintRequested && CanSprint;

        if (IsSprinting)
        {
            Current = Mathf.Max(
                0f,
                Current - drainPerSecond * dt
            );

            regenTimer = regenDelay;

            if (Current <= 0f)
            {
                IsExhausted = true;
                IsSprinting = false;
            }
        }
        else
        {
            if (regenTimer > 0f)
            {
                regenTimer -= dt;
            }
            else if (Current < maxStamina)
            {
                Current = Mathf.Min(
                    maxStamina,
                    Current + regenPerSecond * dt
                );
            }
        }

        if (IsExhausted &&
            Current >= maxStamina * exhaustedRecoverFraction)
        {
            IsExhausted = false;
        }

        UpdateUI();
    }

    public void SetSprintRequested(bool value)
    {
        sprintRequested = value;
    }

    public void Spend(float amount)
    {
        Current = Mathf.Max(0f, Current - amount);
        regenTimer = regenDelay;

        if (Current <= 0f)
        {
            IsExhausted = true;
            IsSprinting = false;
        }

        UpdateUI();
    }

    private void UpdateUI()
    {
        float fill = Fill;

        if (staminaBar != null)
        {
            staminaBar.fillAmount = fill;
        }

        if (staminaText != null)
        {
            staminaText.text =
                Mathf.CeilToInt(Current) + " / " +
                Mathf.CeilToInt(maxStamina);
        }

        if (!Mathf.Approximately(fill, lastFill))
        {
            lastFill = fill;
            Changed?.Invoke(fill);
        }
    }

    private void OnDisable()
    {
        sprintRequested = false;
        IsSprinting = false;
    }
}
