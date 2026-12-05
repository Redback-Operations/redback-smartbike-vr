using UnityEngine;

// Owns Unity's global log filter (Debug.unityLogger.filterLogType), which affects every
// Debug.Log in the peoject, third-party packages included. Toggle logging only through
// DebugLog.Enabled; setting filterLogType anywhere else will override this flag.
public static class DebugLog
{
    public static bool Enabled
    {
        get => Debug.unityLogger.filterLogType == LogType.Log;
        set => Debug.unityLogger.filterLogType = value ? LogType.Log : LogType.Warning;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init() => Enabled = Debug.isDebugBuild;
}
