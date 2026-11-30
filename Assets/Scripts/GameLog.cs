using UnityEngine;

//for turning off debug logs during training
//too many logs made trianing slow
public static class GameLog
{
    // TrainingManager turns this off while training
    public static bool Verbose = true;

    public static void Log(string message)
    {
        if (Verbose) Debug.Log(message);
    }

    public static void Log(string message, Object context)
    {
        if (Verbose) Debug.Log(message, context);
    }
}
