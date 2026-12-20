using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class NotationToggleController : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private Button toggleButton;
    [SerializeField] private TMP_Text buttonLabelText;

    [Header("Estado Inicial")]
    [SerializeField] private bool useLatinNotation = false;

    [Header("Persistencia (Opcional)")]
    [SerializeField] private bool persistInPlayerPrefs = true;
    [SerializeField] private string playerPrefsKey = "Tuner_UseLatinNotation";

    private static readonly string[] NotesSharp =
        { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };

    private static readonly string[] NotesLatin =
        { "Do", "Do#", "Re", "Re#", "Mi", "Fa", "Fa#", "Sol", "Sol#", "La", "La#", "Si" };

    public bool UseLatinNotation => useLatinNotation;
    public event Action<bool> OnNotationChanged;

    private void Awake()
    {
        if (persistInPlayerPrefs && PlayerPrefs.HasKey(playerPrefsKey))
        {
            useLatinNotation = PlayerPrefs.GetInt(playerPrefsKey, useLatinNotation ? 1 : 0) != 0;
        }
    }

    private void OnEnable()
    {
        if (toggleButton != null)
        {
            toggleButton.onClick.AddListener(ToggleNotation);
        }
        RefreshLabel();
    }

    private void OnDisable()
    {
        if (toggleButton != null)
        {
            toggleButton.onClick.RemoveListener(ToggleNotation);
        }
    }

    public void ToggleNotation()
    {
        SetLatinNotation(!useLatinNotation);
    }

    public void SetLatinNotation(bool latin)
    {
        if (useLatinNotation == latin)
        {
            RefreshLabel();
            return;
        }

        useLatinNotation = latin;

        if (persistInPlayerPrefs)
        {
            PlayerPrefs.SetInt(playerPrefsKey, useLatinNotation ? 1 : 0);
            PlayerPrefs.Save();
        }

        RefreshLabel();
        OnNotationChanged?.Invoke(useLatinNotation);
    }

    public string FormatMidiNote(int midiNote)
    {
        int noteIndex = ((midiNote % 12) + 12) % 12;
        int octave = (midiNote / 12) - 1;
        string[] table = useLatinNotation ? NotesLatin : NotesSharp;
        return $"{table[noteIndex]}{octave}";
    }

    private void RefreshLabel()
    {
        if (buttonLabelText == null) return;
        string nextLabel = useLatinNotation ? "LA-\nA" : "A-\nLA";
        if (buttonLabelText.text != nextLabel)
        {
            buttonLabelText.text = nextLabel;
        }
    }
}