using System;

namespace IncrementalExplosions.Services
{
    /// <summary>
    /// Represents a single multiple-choice trivia question presented between rounds.
    /// </summary>
    [Serializable]
    public class TriviaQuestion
    {
        public string Question;
        public string[] Options;
        public int CorrectIndex;
        public int Difficulty;
        public bool IsFromFallback;
    }
}
