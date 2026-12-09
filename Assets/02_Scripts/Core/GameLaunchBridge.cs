using UnityEngine;

namespace FindTheLover.Core
{
    public enum MenuLaunchMode
    {
        None = 0,
        NewSurvival = 1,
        ContinueSave = 2
    }

    /// <summary>
    /// Logic Layer: Lightweight cross-scene launch intent bridge connecting MenuGame.unity (Scene 0)
    /// to SampleScene.unity (Scene 1) without DontDestroyOnLoad object duplication.
    /// </summary>
    public static class GameLaunchBridge
    {
        public static MenuLaunchMode PendingMode { get; private set; } = MenuLaunchMode.None;
        public static int PendingWorldSeed { get; private set; } = 20261119;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            PendingMode = MenuLaunchMode.None;
            PendingWorldSeed = 20261119;
        }

        public static void RequestNewSurvival(int worldSeed)
        {
            PendingMode = MenuLaunchMode.NewSurvival;
            PendingWorldSeed = worldSeed > 0 ? worldSeed : 20261119;
        }

        public static void RequestContinueSave()
        {
            PendingMode = MenuLaunchMode.ContinueSave;
        }

        public static bool TryConsumeIntent(out MenuLaunchMode mode, out int worldSeed)
        {
            mode = PendingMode;
            worldSeed = PendingWorldSeed;
            PendingMode = MenuLaunchMode.None;
            return mode != MenuLaunchMode.None;
        }
    }
}
