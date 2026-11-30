using System;
using System.Security;

namespace IncrementalExplosions.Infrastructure
{
    /// <summary>
    /// Shared exception classifier for detecting when Unity native <see cref="UnityEngine.PlayerPrefs"/>
    /// bindings are unavailable (e.g., headless Mono test runners).
    /// </summary>
    internal static class UnityNativeFallbackGuard
    {
        public static bool IsUnityUnavailable(Exception ex)
        {
            return ex is SecurityException
                || ex is MethodAccessException
                || ex is MissingMethodException
                || ex is TypeInitializationException
                || ex is EntryPointNotFoundException;
        }
    }
}
