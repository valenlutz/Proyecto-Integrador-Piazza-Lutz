using System.Threading;
using System.Threading.Tasks;

namespace IncrementalExplosions.Services
{
    /// <summary>
    /// Testable asynchronous HTTP client abstraction used by external API services.
    /// </summary>
    public interface IHttpClient
    {
        Task<HttpResponse> GetAsync(string url, float timeoutSeconds, CancellationToken ct = default);

        Task<HttpResponse> PostJsonAsync(string url, string jsonBody, float timeoutSeconds, CancellationToken ct = default);
    }
}
