using System;

namespace IncrementalExplosions.Model
{
    /// <summary>
    /// Serializable run progression snapshot persisted between browser sessions.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public int CurrentRound;
        public int Balance;
        public int NextTaxAmount;
        public int RadiusLevel;
        public int TimeLevel;
        public int SpeedLevel;
        public int DamageLevel;
        public int LuckLevel;
        public string LanguageCode;

        public bool IsValid()
        {
            return CurrentRound >= 1
                && CurrentRound <= GameManager.MaxRound
                && RadiusLevel >= 0
                && TimeLevel >= 0
                && SpeedLevel >= 0
                && DamageLevel >= 0
                && LuckLevel >= 0;
        }
    }
}
