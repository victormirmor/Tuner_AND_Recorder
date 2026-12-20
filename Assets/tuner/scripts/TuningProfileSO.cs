using System;
using UnityEngine;

[CreateAssetMenu(fileName = "TuningProfile", menuName = "Tuner/Tuning Profile", order = 1)]
public class TuningProfileSO : ScriptableObject
{
    public enum InstrumentCategory
    {
        Chromatic,
        Bass,
        Guitar,
        Ukulele,
        Custom
    }

    [Serializable]
    public struct StringSpec
    {
        [Tooltip("Etiqueta corta opcional (si se deja vacía, se formatea desde MIDI)")]
        public string overrideLabel;

        [Tooltip("Nota MIDI de la cuerda al aire (Ej: E1=28, A1=33, D2=38, G2=43)")]
        [Range(20, 96)]
        public int midiNote;

        public float GetTargetFrequency(float a4Reference = 440f)
        {
            return a4Reference * Mathf.Pow(2f, (midiNote - 69f) / 12f);
        }
    }

    [Header("Identidad")]
    public string profileName = "Standard 4-String";
    public InstrumentCategory category = InstrumentCategory.Bass;

    [Header("Rango de Detección (Hz)")]
    [Min(10f)] public float minFrequency = 30f;
    [Min(50f)] public float maxFrequency = 500f;

    [Header("Cuerdas (orden visual en barra)")]
    public StringSpec[] strings = Array.Empty<StringSpec>();

    [Header("Tolerancia")]
    [Range(1f, 25f)] public float inTuneToleranceCents = 3f;

    public string GetStringLabel(int index, NotationToggleController notation)
    {
        if (strings == null || index < 0 || index >= strings.Length)
            return string.Empty;

        StringSpec spec = strings[index];
        if (!string.IsNullOrWhiteSpace(spec.overrideLabel))
            return spec.overrideLabel;

        return notation != null
            ? notation.FormatMidiNote(spec.midiNote)
            : spec.midiNote.ToString();
    }

    public int FindClosestStringIndex(float frequency, float a4Reference = 440f, float maxDistanceCents = 60f)
    {
        if (strings == null || strings.Length == 0 || frequency <= 0f)
            return -1;

        float detectedMidiFloat = 69f + 12f * Mathf.Log(frequency / a4Reference, 2f);
        int bestIndex = -1;
        float bestAbsCents = float.MaxValue;

        for (int i = 0; i < strings.Length; i++)
        {
            float targetMidi = strings[i].midiNote;
            float diffCents = Mathf.Abs((detectedMidiFloat - targetMidi) * 100f);

            if (diffCents < bestAbsCents)
            {
                bestAbsCents = diffCents;
                bestIndex = i;
            }
        }

        return bestAbsCents <= maxDistanceCents ? bestIndex : -1;
    }

    public float GetCentsFromString(int stringIndex, float frequency, float a4Reference = 440f)
    {
        if (strings == null || stringIndex < 0 || stringIndex >= strings.Length || frequency <= 0f)
            return 0f;

        float targetFreq = strings[stringIndex].GetTargetFrequency(a4Reference);
        return 1200f * Mathf.Log(frequency / targetFreq, 2f);
    }
}