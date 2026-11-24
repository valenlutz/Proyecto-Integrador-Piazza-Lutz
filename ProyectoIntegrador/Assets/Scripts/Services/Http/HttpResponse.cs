namespace IncrementalExplosions.Services
{
    /// <summary>
    /// Normalized HTTP response returned by <see cref="IHttpClient"/>.
    /// </summary>
    public class HttpResponse
    {
        public bool IsSuccess;
        public long StatusCode;
        public string Body;
        public string Error;
        public bool IsTimeout;
    }
}
