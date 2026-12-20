using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class AndroidExitButton : MonoBehaviour
{
    public void Quit()
    {
#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#elif UNITY_ANDROID
        try
        {
            using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
            activity.Call<bool>("moveTaskToBack", true);
            return;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"moveTaskToBack falló: {e.Message}");
        }

        Application.Quit();
#else
        Application.Quit();
#endif
    }
}