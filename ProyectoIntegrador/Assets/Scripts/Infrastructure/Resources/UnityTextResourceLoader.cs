using IncrementalExplosions.Services;
using UnityEngine;

namespace IncrementalExplosions.Infrastructure
{
    public sealed class UnityTextResourceLoader : ITextResourceLoader
    {
        public string LoadText(string resourcePath)
        {
            if (string.IsNullOrWhiteSpace(resourcePath))
            {
                return null;
            }

            TextAsset asset = Resources.Load<TextAsset>(resourcePath);
            return asset != null ? asset.text : null;
        }
    }
}
