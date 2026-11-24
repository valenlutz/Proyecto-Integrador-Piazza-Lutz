using System;
using UnityEngine;

namespace IncrementalExplosions.Services
{
    /// <summary>
    /// <see cref="PlayerPrefs"/>-backed implementation of <see cref="ITranslationCache"/>
    /// with safe no-op fallback when Unity native calls are unavailable (e.g., headless Mono tests).
    /// </summary>
    public class PlayerPrefsTranslationCache : ITranslationCache
    {
        public bool TryGet(string key, out string value)
        {
            value = null;
            if (string.IsNullOrEmpty(key))
            {
                return false;
            }

            try
            {
                if (!PlayerPrefs.HasKey(key))
                {
                    return false;
                }

                value = PlayerPrefs.GetString(key, string.Empty);
                return !string.IsNullOrEmpty(value);
            }
            catch (Exception)
            {
                value = null;
                return false;
            }
        }

        public void Set(string key, string value)
        {
            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            try
            {
                PlayerPrefs.SetString(key, value ?? string.Empty);
                PlayerPrefs.Save();
            }
            catch (Exception)
            {
                // Safely ignore PlayerPrefs unavailability in headless tests or restricted WebGL storage.
            }
        }
    }
}
