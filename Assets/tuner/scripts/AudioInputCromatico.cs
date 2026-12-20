using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class AudioInputCromatico : MonoBehaviour
{
    private enum AudioCaptureBackend
    {
        DesktopOrEditorMic,
        AndroidPermissionGatedMic,
        UnsupportedWebGL
    }

    [Header("Servicios")]
    [SerializeField] private AndroidMicPermissionService androidPermissionService;
    [SerializeField] private NotationToggleController notationController;
    [SerializeField] private A4ReferenceController a4Controller;

    [Header("Audio")]
    [SerializeField] private int deviceIndex = 0;
    [SerializeField] private int sampleRate = 44100;
    [SerializeField] private int sampleWindow = 4096;
    [SerializeField] private float noiseThreshold = 0.01f;
    [SerializeField] private float minFrequency = 30f;
    [SerializeField] private float maxFrequency = 1000f;

    [Header("Estabilidad de Lectura")]
    [SerializeField] private float noteHoldTime = 0.25f;
    [SerializeField] private int requiredStableReads = 3;
    [SerializeField] private float inTuneToleranceCents = 3f;

    [Header("Sensibilidad de Cents (Slider)")]
    [SerializeField] private Slider centsSensitivitySlider;
    [Range(0f, 1f)]
    [SerializeField] private float centsSensitivity = 0.35f; // 0 = rápido, 1 = tarda más / más suave

    [Header("Referencia (Fallback)")]
    [Range(420f, 450f)]
    [SerializeField] private float fallbackA4Reference = 440f;

    [Header("UI")]
    [SerializeField] private TMP_Text noteText;
    [SerializeField] private TMP_Text flatCentsText;   // Recuadro "-" (nota baja / falta)
    [SerializeField] private TMP_Text sharpCentsText;  // Recuadro "+" (nota alta / sobra)

    private AudioCaptureBackend captureBackend;
    private Func<bool> readSamplesFunc;

    private string micDevice;
    private AudioClip micClip;
    private float[] samples;
    private bool isMicStarted;

    private int lastNearestMidi = -1;
    private string candidateNoteKey = "";
    private int candidateCount = 0;
    private float lastValidTime = -999f;

    private float smoothedCents = 0f;
    private bool hasSmoothedCents = false;
    private float nextCentsUiUpdateTime = 0f;

    private float CurrentA4 => a4Controller != null ? a4Controller.A4Reference : fallbackA4Reference;

    private void Awake()
    {
        samples = new float[sampleWindow];
        ConfigurePlatformAudioInput();
    }

    private void OnEnable()
    {
        if (captureBackend == AudioCaptureBackend.AndroidPermissionGatedMic && androidPermissionService != null)
        {
            androidPermissionService.OnPermissionGranted += HandleAndroidPermissionGranted;
            androidPermissionService.OnPermissionDenied += HandleAndroidPermissionDenied;
        }

        if (notationController != null)
        {
            notationController.OnNotationChanged += HandleNotationChanged;
        }

        if (a4Controller != null)
        {
            a4Controller.OnA4Changed += HandleA4Changed;
        }

        if (centsSensitivitySlider != null)
        {
            centsSensitivitySlider.minValue = 0f;
            centsSensitivitySlider.maxValue = 1f;
            centsSensitivitySlider.SetValueWithoutNotify(centsSensitivity);
            centsSensitivitySlider.onValueChanged.AddListener(SetCentsSensitivity);
        }
    }

    private void OnDisable()
    {
        if (androidPermissionService != null)
        {
            androidPermissionService.OnPermissionGranted -= HandleAndroidPermissionGranted;
            androidPermissionService.OnPermissionDenied -= HandleAndroidPermissionDenied;
        }

        if (notationController != null)
        {
            notationController.OnNotationChanged -= HandleNotationChanged;
        }

        if (a4Controller != null)
        {
            a4Controller.OnA4Changed -= HandleA4Changed;
        }

        if (centsSensitivitySlider != null)
        {
            centsSensitivitySlider.onValueChanged.RemoveListener(SetCentsSensitivity);
        }
    }

    private void Start()
    {
        ShowIdleUI();

        switch (captureBackend)
        {
            case AudioCaptureBackend.DesktopOrEditorMic:
                StartMicrophoneStream();
                break;

            case AudioCaptureBackend.AndroidPermissionGatedMic:
                if (androidPermissionService != null)
                {
                    if (androidPermissionService.HasMicrophonePermission())
                        StartMicrophoneStream();
                    else
                        androidPermissionService.RequestMicrophonePermission();
                }
                else
                {
                    StartMicrophoneStream();
                }
                break;

            case AudioCaptureBackend.UnsupportedWebGL:
                Debug.LogWarning("[AudioInputCromatico] Captura de micrófono no soportada en WebGL.");
                break;
        }
    }

    private void ConfigurePlatformAudioInput()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        captureBackend = AudioCaptureBackend.UnsupportedWebGL;
        readSamplesFunc = ReadSamplesUnsupported;
#elif UNITY_ANDROID && !UNITY_EDITOR
        captureBackend = AudioCaptureBackend.AndroidPermissionGatedMic;
        readSamplesFunc = ReadSamplesStandardMicrophone;
#else
        captureBackend = AudioCaptureBackend.DesktopOrEditorMic;
        readSamplesFunc = ReadSamplesStandardMicrophone;
#endif
    }

    private void HandleAndroidPermissionGranted()
    {
        StartMicrophoneStream();
    }

    private void HandleAndroidPermissionDenied()
    {
        isMicStarted = false;
        lastNearestMidi = -1;
        hasSmoothedCents = false;
        ShowIdleUI();
    }

    private void HandleNotationChanged(bool _)
    {
        if (lastNearestMidi >= 0)
        {
            SetTextIfChanged(noteText, FormatMidi(lastNearestMidi));
        }
    }

    private void HandleA4Changed(float _)
    {
        hasSmoothedCents = false;
        nextCentsUiUpdateTime = 0f;
        candidateNoteKey = "";
        candidateCount = 0;
    }

    private void StartMicrophoneStream()
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        if (isMicStarted) return;

        if (Microphone.devices == null || Microphone.devices.Length == 0)
        {
            Debug.LogWarning("[AudioInputCromatico] No hay micrófonos disponibles.");
            return;
        }

        int clampedIndex = Mathf.Clamp(deviceIndex, 0, Microphone.devices.Length - 1);
        micDevice = Microphone.devices[clampedIndex];
        micClip = Microphone.Start(micDevice, true, 1, sampleRate);
        isMicStarted = micClip != null;
#endif
    }

    private void Update()
    {
        if (!isMicStarted || readSamplesFunc == null) return;
        if (!readSamplesFunc()) return;

        float rms = CalculateRMS(samples);
        float freq = rms >= noiseThreshold ? DetectPitchAutocorrelation(samples, micClip.frequency) : 0f;

        if (freq >= minFrequency && freq <= maxFrequency)
        {
            float midiFloat = 69f + 12f * Mathf.Log(freq / CurrentA4, 2f);
            int nearestMidi = Mathf.RoundToInt(midiFloat);
            float rawCents = (midiFloat - nearestMidi) * 100f;

            float smoothingFactor = GetCentsSmoothingFactor();
            smoothedCents = !hasSmoothedCents
                ? rawCents
                : Mathf.Lerp(smoothedCents, rawCents, smoothingFactor);
            hasSmoothedCents = true;

            lastValidTime = Time.unscaledTime;

            string key = nearestMidi.ToString();
            if (key == candidateNoteKey)
            {
                candidateCount++;
            }
            else
            {
                candidateNoteKey = key;
                candidateCount = 1;
            }

            if (candidateCount >= Mathf.Max(1, requiredStableReads))
            {
                lastNearestMidi = nearestMidi;
                SetTextIfChanged(noteText, FormatMidi(lastNearestMidi));
            }

            if (lastNearestMidi >= 0 && Time.unscaledTime >= nextCentsUiUpdateTime)
            {
                nextCentsUiUpdateTime = Time.unscaledTime + GetCentsUpdateInterval();
                UpdateCentsUI(smoothedCents);
            }
        }
        else
        {
            candidateNoteKey = "";
            candidateCount = 0;

            if (Time.unscaledTime - lastValidTime >= noteHoldTime)
            {
                lastNearestMidi = -1;
                hasSmoothedCents = false;
                nextCentsUiUpdateTime = 0f;
                ShowIdleUI();
            }
        }
    }

    private bool ReadSamplesStandardMicrophone()
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        if (micClip == null || string.IsNullOrEmpty(micDevice)) return false;
        if (!Microphone.IsRecording(micDevice)) return false;

        int clipSamples = micClip.samples;
        int micPos = Microphone.GetPosition(micDevice);
        if (micPos < 0 || clipSamples < sampleWindow) return false;

        int startPos = micPos - sampleWindow;
        if (startPos < 0) startPos += clipSamples;

        micClip.GetData(samples, startPos);
        return true;
#else
        return false;
#endif
    }

    private bool ReadSamplesUnsupported() => false;

    private void OnDestroy()
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        if (!string.IsNullOrEmpty(micDevice) && Microphone.IsRecording(micDevice))
        {
            Microphone.End(micDevice);
        }
#endif
    }

    // --- API pública ---

    public void SetCentsSensitivity(float value)
    {
        centsSensitivity = Mathf.Clamp01(value);
    }

    // --- Sensibilidad y UI ---

    private float GetCentsUpdateInterval()
    {
        return Mathf.Lerp(0.02f, 0.30f, centsSensitivity);
    }

    private float GetCentsSmoothingFactor()
    {
        return Mathf.Lerp(0.85f, 0.08f, centsSensitivity);
    }

    private void ShowIdleUI()
    {
        SetTextIfChanged(noteText, "-----");
        SetTextIfChanged(flatCentsText, "-");
        SetTextIfChanged(sharpCentsText, "+");
    }

    private void UpdateCentsUI(float cents)
    {
        int rounded = Mathf.RoundToInt(cents);

        if (Mathf.Abs(cents) <= inTuneToleranceCents)
        {
            SetTextIfChanged(flatCentsText, "-");
            SetTextIfChanged(sharpCentsText, "+");
            return;
        }

        if (cents < 0f)
        {
            SetTextIfChanged(flatCentsText, $"-\n{Mathf.Abs(rounded)}c");
            SetTextIfChanged(sharpCentsText, "+");
        }
        else
        {
            SetTextIfChanged(flatCentsText, "-");
            SetTextIfChanged(sharpCentsText, $"+\n{Mathf.Abs(rounded)}c");
        }
    }

    private string FormatMidi(int midiNote)
    {
        if (notationController != null)
        {
            return notationController.FormatMidiNote(midiNote);
        }

        return midiNote.ToString();
    }

    private void SetTextIfChanged(TMP_Text target, string value)
    {
        if (target != null && target.text != value)
        {
            target.text = value;
        }
    }

    // --- DSP ---

    private float CalculateRMS(float[] buffer)
    {
        float sumSq = 0f;
        for (int i = 0; i < buffer.Length; i++)
        {
            sumSq += buffer[i] * buffer[i];
        }
        return Mathf.Sqrt(sumSq / buffer.Length);
    }

    private float DetectPitchAutocorrelation(float[] buffer, int actualSampleRate)
    {
        int n = buffer.Length;
        int minLag = Mathf.FloorToInt(actualSampleRate / maxFrequency);
        int maxLag = Mathf.Min(Mathf.CeilToInt(actualSampleRate / minFrequency), n / 2);

        float bestCorr = 0f;
        int bestLag = -1;

        for (int lag = minLag; lag <= maxLag; lag++)
        {
            float corr = 0f;
            for (int i = 0; i < n - lag; i++)
            {
                corr += buffer[i] * buffer[i + lag];
            }

            if (corr > bestCorr)
            {
                bestCorr = corr;
                bestLag = lag;
            }
        }

        return bestLag > 0 ? (float)actualSampleRate / bestLag : 0f;
    }
}