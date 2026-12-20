using System;
using System.Collections;
using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

public class AndroidMicPermissionService : MonoBehaviour
{
    [Header("Configuración de Reintentos")]
    [SerializeField] private float pollInterval = 0.25f;
    [SerializeField] private float requestTimeout = 20f;
    [SerializeField] private int maxSettingsPrompts = 1;

    public event Action OnPermissionGranted;
    public event Action OnPermissionDenied;
    public event Action OnPermissionRationaleNeeded;

    public bool IsChecking { get; private set; }

    private Coroutine checkRoutine;
    private int deniedCount;
    private bool waitingForExternalResult;

    public bool HasMicrophonePermission()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        return Permission.HasUserAuthorizedPermission(Permission.Microphone);
#else
        return true;
#endif
    }

    public void RequestMicrophonePermission()
    {
        if (HasMicrophonePermission())
        {
            NotifyGranted();
            return;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        if (checkRoutine != null)
        {
            StopCoroutine(checkRoutine);
        }

        checkRoutine = StartCoroutine(RequestPermissionRoutine());
#else
        NotifyGranted();
#endif
    }

    public void OpenAppSettings()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var intent = new AndroidJavaObject("android.content.Intent", "android.settings.APPLICATION_DETAILS_SETTINGS"))
            using (var uriClass = new AndroidJavaClass("android.net.Uri"))
            {
                string packageName = activity.Call<string>("getPackageName");
                AndroidJavaObject uri = uriClass.CallStatic<AndroidJavaObject>("fromParts", "package", packageName, null);
                intent.Call<AndroidJavaObject>("setData", uri);
                waitingForExternalResult = true;
                activity.Call("startActivity", intent);
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[AndroidMicPermissionService] No se pudo abrir Ajustes de la app: {ex.Message}");
        }
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private IEnumerator RequestPermissionRoutine()
    {
        IsChecking = true;

        var callbacks = new PermissionCallbacks();
        bool callbackGranted = false;
        bool callbackDenied = false;
        bool callbackDontAskAgain = false;

        callbacks.PermissionGranted += _ => callbackGranted = true;
        callbacks.PermissionDenied += _ => callbackDenied = true;
        callbacks.PermissionDeniedAndDontAskAgain += _ => callbackDontAskAgain = true;

        Permission.RequestUserPermission(Permission.Microphone, callbacks);

        float elapsed = 0f;
        while (!callbackGranted && !callbackDenied && !callbackDontAskAgain && elapsed < requestTimeout)
        {
            if (Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                callbackGranted = true;
                break;
            }

            elapsed += pollInterval;
            yield return new WaitForSecondsRealtime(pollInterval);
        }

        IsChecking = false;
        checkRoutine = null;

        if (callbackGranted || Permission.HasUserAuthorizedPermission(Permission.Microphone))
        {
            deniedCount = 0;
            NotifyGranted();
            yield break;
        }

        deniedCount++;

        if (callbackDontAskAgain || deniedCount > maxSettingsPrompts)
        {
            OnPermissionRationaleNeeded?.Invoke();
        }
        else
        {
            OnPermissionDenied?.Invoke();
        }
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus || !waitingForExternalResult) return;
        waitingForExternalResult = false;

        if (HasMicrophonePermission())
        {
            deniedCount = 0;
            NotifyGranted();
        }
        else
        {
            OnPermissionDenied?.Invoke();
        }
    }
#endif

    private void NotifyGranted()
    {
        OnPermissionGranted?.Invoke();
    }

    private void OnDestroy()
    {
        if (checkRoutine != null)
        {
            StopCoroutine(checkRoutine);
            checkRoutine = null;
        }
    }
}