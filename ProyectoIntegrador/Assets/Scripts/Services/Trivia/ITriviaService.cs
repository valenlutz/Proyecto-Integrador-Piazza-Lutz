using System.Threading;
using System.Threading.Tasks;

namespace IncrementalExplosions.Services
{
    /// <summary>
    /// Provides multiple-choice trivia questions scaled to the current round difficulty and language.
    /// </summary>
    public interface ITriviaService
    {
        bool HandlesTranslation { get; }
        Task<TriviaQuestion> GetQuestionAsync(int difficulty, string languageCode, CancellationToken ct = default);
    }
}
