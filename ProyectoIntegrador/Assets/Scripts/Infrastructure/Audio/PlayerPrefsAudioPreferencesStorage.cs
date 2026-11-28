using System;
using System.Collections.Generic;
using System.Security;
using IncrementalExplosions.Services;
using UnityEngine;

namespace IncrementalExplosions.Infrastructure
{
    /// <summary>
    /// Persistent <see cref="IAudioPreferencesStorage"/> backed by <see cref="PlayerPrefs"/>
    /// (IndexedDB in Unity WebGL builds), using keys independent of run save data and an
    /// in-memory fallback for headless Mono EditMode tests.
    /// </summary>
    public class PlayerPrefsAudioPreferencesStorage : IAudioPreferencesStorage
    {
        public const string MusicVolumeKey = "IE_WONKA_MUSIC_VOL_V1";
        public const string SfxVolumeKey = "IE_WONKA_SFX_VOL_V1";

        private static bool _unityNativeUnavailable;
        private readonly Dictionary<string, float> _headlessPrefs = new Dictionary<string, float>(StringComparer.Ordinal);

        public float LoadMusicVolume(float defaultVolume = 0.65f)
        {
            return ReadFloat(MusicVolumeKey, Clamp01(defaultVolume));
        }

        public float LoadSfxVolume(float defaultVolume = 0.85f)
        {
            return ReadFloat(SfxVolumeKey, Clamp01(defaultVolume));
        }

        public void SaveMusicVolume(float volume)
        {
            WriteFloat(MusicVolumeKey, Clamp01(volume));
        }

        public void SaveSfxVolume(float volume)
        {
            WriteFloat(SfxVolumeKey, Clamp01(volume));
        }

        private void WriteFloat(string key, float value)
        {
            if (_unityNativeUnavailable)
            {
                _headlessPrefs[key] = value;
                return;
            }

            try
            {
                PlayerPrefs.SetFloat(key, value);
                PlayerPrefs.Save();
            }
            catch (Exception ex) when (IsUnityUnavailable(ex))
            {
                _unityNativeUnavailable = true;
                _headlessPrefs[key] = value;
            }
        }

        private float ReadFloat(string key, float clampedDefault)
        {
            if (_unityNativeUnavailable)
            {
                return _headlessPrefs.TryGetValue(key, out float val) ? Clamp01(val) : clampedDefault;
            }

            try
            {
                return PlayerPrefs.HasKey(key)
                    ? Clamp01(PlayerPrefs.GetFloat(key, clampedDefault))
                    : clampedDefault;
            }
            catch (Exception ex) when (IsUnityUnavailable(ex))
            {
                _unityNativeUnavailable = true;
                return _headlessPrefs.TryGetValue(key, out float val) ? Clamp01(val) : clampedDefault;
            }
        }

        private static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value < 0f)
            {
                return 0f;
            }

            return value > 1f ? 1f : value;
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
