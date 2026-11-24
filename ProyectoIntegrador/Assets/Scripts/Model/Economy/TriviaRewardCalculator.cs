using UnityEngine;

namespace IncrementalExplosions.Model
{
    public class TriviaRewardCalculator
    {
        public const int ZeroEarningsCorrectBonus = 25;
        public const int ZeroEarningsWrongPenalty = -30;

        public int ApplyChoice(int roundEarnings, bool participated, bool isCorrect)
        {
            if (!participated)
            {
                return Mathf.Max(0, roundEarnings);
            }

            if (roundEarnings <= 0)
            {
                return isCorrect ? ZeroEarningsCorrectBonus : ZeroEarningsWrongPenalty;
            }

            return isCorrect ? roundEarnings * 2 : roundEarnings / 2;
        }
    }
}
