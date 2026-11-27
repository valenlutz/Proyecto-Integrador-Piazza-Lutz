using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace IncrementalExplosions.Services
{
    /// <summary>
    /// WebGL-safe <see cref="IHttpClient"/> built on <see cref="UnityWebRequest"/>.
    /// Never blocks the Unity main thread; completes via <see cref="AsyncOperation.completed"/>.
    /// </summary>
    public class UnityHttpClient : IHttpClient
    {
        public Task<HttpResponse> GetAsync(string url, float timeoutSeconds, CancellationToken ct = default)
        {
            if (ct.IsCancellationRequested)
            {
                return Task.FromCanceled<HttpResponse>(ct);
            }

            if (string.IsNullOrWhiteSpace(url))
            {
                return Task.FromResult(new HttpResponse
                {
                    IsSuccess = false,
                    StatusCode = 0,
                    Body = string.Empty,
                    Error = "URL is empty.",
                    IsTimeout = false
                });
            }

            UnityWebRequest request = UnityWebRequest.Get(url);
            request.timeout = Mathf.Max(1, Mathf.CeilToInt(timeoutSeconds));
            return SendAsync(request, ct);
        }

        public Task<HttpResponse> PostJsonAsync(
            string url,
            string jsonBody,
            float timeoutSeconds,
            CancellationToken ct = default)
        {
            if (ct.IsCancellationRequested)
            {
                return Task.FromCanceled<HttpResponse>(ct);
            }

            if (string.IsNullOrWhiteSpace(url))
            {
                return Task.FromResult(new HttpResponse
                {
                    IsSuccess = false,
                    StatusCode = 0,
                    Body = string.Empty,
                    Error = "URL is empty.",
                    IsTimeout = false
                });
            }

            byte[] payload = Encoding.UTF8.GetBytes(jsonBody ?? string.Empty);
            var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(payload),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = Mathf.Max(1, Mathf.CeilToInt(timeoutSeconds))
            };
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Accept", "application/json");

            return SendAsync(request, ct);
        }

        private static Task<HttpResponse> SendAsync(UnityWebRequest request, CancellationToken ct)
        {
            var tcs = new TaskCompletionSource<HttpResponse>();
            CancellationTokenRegistration ctReg = default;

            UnityWebRequestAsyncOperation operation;
            try
            {
                operation = request.SendWebRequest();
            }
            catch (Exception ex)
            {
                request.Dispose();
                tcs.TrySetResult(new HttpResponse
                {
                    IsSuccess = false,
                    StatusCode = 0,
                    Body = string.Empty,
                    Error = ex.Message,
                    IsTimeout = false
                });
                return tcs.Task;
            }

            if (ct.CanBeCanceled)
            {
                ctReg = ct.Register(() =>
                {
                    try
                    {
                        request.Abort();
                    }
                    catch (Exception)
                    {
                        // Request may already be completed or disposed.
                    }
                });
            }

            Action<AsyncOperation> onCompleted = null;
            onCompleted = _ =>
            {
                try
                {
                    ctReg.Dispose();

                    if (ct.IsCancellationRequested)
                    {
                        tcs.TrySetCanceled(ct);
                        return;
                    }

                    bool isSuccess = request.result == UnityWebRequest.Result.Success
                        && request.responseCode >= 200
                        && request.responseCode < 300;
                    string error = request.error ?? string.Empty;
                    bool isTimeout = !isSuccess && IsTimeoutError(error);
                    string body = request.downloadHandler != null ? request.downloadHandler.text : string.Empty;

                    tcs.TrySetResult(new HttpResponse
                    {
                        IsSuccess = isSuccess,
                        StatusCode = request.responseCode,
                        Body = body ?? string.Empty,
                        Error = error,
                        IsTimeout = isTimeout
                    });
                }
                catch (Exception ex)
                {
                    tcs.TrySetResult(new HttpResponse
                    {
                        IsSuccess = false,
                        StatusCode = 0,
                        Body = string.Empty,
                        Error = ex.Message,
                        IsTimeout = false
                    });
                }
                finally
                {
                    request.Dispose();
                }
            };

            if (operation.isDone)
            {
                onCompleted(operation);
            }
            else
            {
                operation.completed += onCompleted;
            }

            return tcs.Task;
        }

        private static bool IsTimeoutError(string error)
        {
            if (string.IsNullOrEmpty(error))
            {
                return false;
            }

            return error.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0
                || error.IndexOf("timed out", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
