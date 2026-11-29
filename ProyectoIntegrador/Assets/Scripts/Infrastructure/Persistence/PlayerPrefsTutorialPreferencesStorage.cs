using System;
using System.Collections.Generic;
using System.Security;
using IncrementalExplosions.Services;
using UnityEngine;

namespace IncrementalExplosions.Infrastructure
{
    /// <summary>
    /// Persistent <see cref="ITutorialPreferencesStorage"/> backed by <see cref="PlayerPrefs"/>
    /// with an in-memory fallback for headless Mono EditMode tests.
    /// </summary>
    public class PlayerPrefsTutorialPreferencesStorage : ITutorialPreferencesStorage
    {
        public const string SkipTutorialKey = "IE_WONKA_SKIP_TUTORIAL_V1";

        private static bool _unityNativeUnavailable;
        private readonly Dictionary<string, int> _headlessPrefs = new Dictionary<string, int>(StringComparer.Ordinal);

        public bool LoadSkipTutorialOnNewGame()
        {
            if (_unityNativeUnavailable)
            {
                return _headlessPrefs.TryGetValue(SkipTutorialKey, out int val) && val != 0;
            }

            try
            {
                return PlayerPrefs.GetInt(SkipTutorialKey, 0) != 0;
            }
            catch (Exception ex) when (IsUnityUnavailable(ex))
            {
                _unityNativeUnavailable = true;
                return _headlessPrefs.TryGetValue(SkipTutorialKey, out int val) && val != 0;
            }
        }

        public void SaveSkipTutorialOnNewGame(bool skip)
        {
            int stored = skip ? 1 : 0;
            if (_unityNativeUnavailable)
            {
                _headlessPrefs[SkipTutorialKey] = stored;
                return;
            }

            try
            {
                PlayerPrefs.SetInt(SkipTutorialKey, stored);
                PlayerPrefs.Save();
            }
            catch (Exception ex) when (IsUnityUnavailable(ex))
            {
                _unityNativeUnavailable = true;
                _headlessPrefs[SkipTutorialKey] = stored;
            }
        }

        private static bool IsUnityUnavailable(Exception ex)
        {
            return ex is SecurityException
                || ex is MethodAccessException
                || ex is MissingMethodException
                || ex is TypeInitializationException
                || ex is EntryPointNotFoundException;
        }
    }
}
