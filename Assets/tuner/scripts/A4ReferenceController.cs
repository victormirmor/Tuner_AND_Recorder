using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class A4ReferenceController : MonoBehaviour
{
    [Header("Referencias UI")]
    [SerializeField] private TMP_Dropdown a4Dropdown;
    [SerializeField] private TMP_Text fixedA4Label;       // Solo la etiqueta fija "A4=" (opcional)
    [SerializeField] private TMP_Text changeNoticeText;    // Aviso temporal: "A4 cambiado a 432HZ"

    [Header("Aviso Temporal")]
    [SerializeField] private float changeNoticeDuration = 5f;

    [Header("Referencia A4 (Hz)")]
    [Range(420f, 450f)]
    [SerializeField] private float a4Reference = 440f;

    [SerializeField] private int minHz = 420;
    [SerializeField] private int maxHz = 450;

    [Header("Persistencia")]
    [SerializeField] private bool persistInPlayerPrefs = true;
    [SerializeField] private string playerPrefsKey = "Tuner_A4Reference";

    public float A4Reference => a4Reference;
    public event Action<float> OnA4Changed;

    private void Awake()
    {
        minHz = Mathf.Clamp(minHz, 300, 600);
        maxHz = Mathf.Max(minHz, Mathf.Clamp(maxHz, 300, 600));

        if (persistInPlayerPrefs && PlayerPrefs.HasKey(playerPrefsKey))
        {
            a4Reference = Mathf.Clamp(PlayerPrefs.GetFloat(playerPrefsKey, a4Reference), minHz, maxHz);
        }
        else
        {
            a4Reference = Mathf.Clamp(a4Reference, minHz, maxHz);
        }

        if (a4Dropdown != null)
        {
            ConfigureDropdownOptions();
        }
    }

    private void OnEnable()
    {
        if (a4Dropdown != null)
        {
            a4Dropdown.onValueChanged.AddListener(HandleDropdownChanged);
        }

        RefreshFixedLabel();
        ClearChangeNotice();
    }

    private void OnDisable()
    {
        CancelInvoke(nameof(ClearChangeNotice));

        if (a4Dropdown != null)
        {
            a4Dropdown.onValueChanged.RemoveListener(HandleDropdownChanged);
        }
    }

    private void OnDestroy()
    {
        CancelInvoke(nameof(ClearChangeNotice));
    }

    public void SetA4Reference(float hz)
    {
        float clamped = Mathf.Clamp(hz, minHz, maxHz);
        bool changed = !Mathf.Approximately(clamped, a4Reference);

        a4Reference = clamped;

        if (persistInPlayerPrefs)
        {
            PlayerPrefs.SetFloat(playerPrefsKey, a4Reference);
            PlayerPrefs.Save();
        }

        if (a4Dropdown != null && a4Dropdown.options.Count > 0)
        {
            int matchIndex = FindClosestOptionIndex(a4Reference);
            a4Dropdown.SetValueWithoutNotify(matchIndex);
            a4Dropdown.RefreshShownValue();
        }

        RefreshFixedLabel();

        if (changed)
        {
            ShowChangeNotice(a4Reference);
            OnA4Changed?.Invoke(a4Reference);
        }
    }

    private void HandleDropdownChanged(int optionIndex)
    {
        if (a4Dropdown == null || optionIndex < 0 || optionIndex >= a4Dropdown.options.Count)
            return;

        float parsedHz = ParseHzFromOption(a4Dropdown.options[optionIndex].text);
        SetA4Reference(parsedHz);
    }

    private void ConfigureDropdownOptions()
    {
        if (a4Dropdown.options.Count == 0)
        {
            var options = new List<string>(maxHz - minHz + 1);
            for (int hz = minHz; hz <= maxHz; hz++)
            {
                options.Add($"{hz} Hz");
            }
            a4Dropdown.AddOptions(options);
        }

        int matchIndex = FindClosestOptionIndex(a4Reference);
        a4Dropdown.SetValueWithoutNotify(matchIndex);
        a4Dropdown.RefreshShownValue();
        a4Reference = ParseHzFromOption(a4Dropdown.options[matchIndex].text);
    }

    private void RefreshFixedLabel()
    {
        if (fixedA4Label == null) return;
        if (a4Dropdown != null && fixedA4Label == a4Dropdown.captionText) return;

        if (fixedA4Label.text != "A4=")
        {
            fixedA4Label.text = "A4=";
        }
    }

    private void ShowChangeNotice(float hz)
    {
        if (changeNoticeText == null) return;

        changeNoticeText.text = $"A4 cambiado a {Mathf.RoundToInt(hz)}HZ";
        CancelInvoke(nameof(ClearChangeNotice));
        Invoke(nameof(ClearChangeNotice), Mathf.Max(0.1f, changeNoticeDuration));
    }

    private void ClearChangeNotice()
    {
        if (changeNoticeText != null)
        {
            changeNoticeText.text = string.Empty;
        }
    }

    private float ParseHzFromOption(string optionText)
    {
        string digits = "";
        for (int i = 0; i < optionText.Length; i++)
        {
            if (char.IsDigit(optionText[i]))
                digits += optionText[i];
        }

        return float.TryParse(digits, out float value) ? value : 440f;
    }

    private int FindClosestOptionIndex(float targetHz)
    {
        int bestIndex = 0;
        float bestDiff = float.MaxValue;

        for (int i = 0; i < a4Dropdown.options.Count; i++)
        {
            float optionHz = ParseHzFromOption(a4Dropdown.options[i].text);
            float diff = Mathf.Abs(optionHz - targetHz);
            if (diff < bestDiff)
            {
                bestDiff = diff;
                bestIndex = i;
            }
        }

        return bestIndex;
    }
}