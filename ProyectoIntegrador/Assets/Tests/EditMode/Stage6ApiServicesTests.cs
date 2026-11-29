using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using IncrementalExplosions.Model;
using IncrementalExplosions.Presenters;
using IncrementalExplosions.ViewContracts;
using IncrementalExplosions.Services;
using NUnit.Framework;
using UnityEngine;

namespace IncrementalExplosions.Tests
{
    [TestFixture]
    public class Stage6ApiServicesTests
    {
        private sealed class MockHttpClient : IHttpClient
        {
            public Func<string, float, CancellationToken, Task<HttpResponse>> OnGetAsync { get; set; }
            public Func<string, string, float, CancellationToken, Task<HttpResponse>> OnPostJsonAsync { get; set; }
            public int GetCallCount { get; private set; }
            public int PostCallCount { get; private set; }
            public List<string> RequestedGetUrls { get; } = new List<string>();
            public List<string> PostedUrls { get; } = new List<string>();
            public List<string> PostedBodies { get; } = new List<string>();

            public Task<HttpResponse> GetAsync(string url, float timeoutSeconds, CancellationToken ct = default)
            {
                GetCallCount++;
                RequestedGetUrls.Add(url);
                if (OnGetAsync != null)
                {
                    return OnGetAsync(url, timeoutSeconds, ct);
                }

                return Task.FromResult(new HttpResponse
                {
                    IsSuccess = false,
                    StatusCode = 500,
                    Error = "No mock GET handler configured."
                });
            }

            public Task<HttpResponse> PostJsonAsync(string url, string jsonBody, float timeoutSeconds, CancellationToken ct = default)
            {
                PostCallCount++;
                PostedUrls.Add(url);
                PostedBodies.Add(jsonBody);
                if (OnPostJsonAsync != null)
                {
                    return OnPostJsonAsync(url, jsonBody, timeoutSeconds, ct);
                }

                return Task.FromResult(new HttpResponse
                {
                    IsSuccess = false,
                    StatusCode = 500,
                    Error = "No mock POST handler configured."
                });
            }
        }

        private sealed class InMemoryTranslationCache : ITranslationCache
        {
            private readonly Dictionary<string, string> _store = new Dictionary<string, string>(StringComparer.Ordinal);

            public int SetCalls { get; private set; }

            public bool TryGet(string key, out string value)
            {
                if (string.IsNullOrEmpty(key))
                {
                    value = null;
                    return false;
                }

                return _store.TryGetValue(key, out value);
            }

            public void Set(string key, string value)
            {
                if (!string.IsNullOrEmpty(key))
                {
                    SetCalls++;
                    _store[key] = value;
                }
            }
        }

        private sealed class TrackingMenuView : IMenuView
        {
            public List<bool> LoadingSequence { get; } = new List<bool>();
            public string LastLanguage { get; private set; }
            public string LastNewGameText { get; private set; }
            public int UpdateTextsCalls { get; private set; }
            public string LastStatusMessage { get; private set; }
            public bool LastStatusIsWarning { get; private set; }
            public int OpenDropdownCalls { get; private set; }
            public List<string> LastEnabledLanguages { get; private set; }

            public event Action OnNewGameClicked;
            public event Action OnContinueClicked;
            public event Action OnLanguageDropdownRequested;
            public event Action<string> OnLanguageChanged;
            public event Action<float> OnMusicVolumeChanged { add { } remove { } }
            public event Action<float> OnSfxVolumeChanged { add { } remove { } }

            public void Show() { }
            public void Hide() { }
            public void SetContinueEnabled(bool enabled) { }
            public void SetAudioVolumes(float musicVolume, float sfxVolume) { }

            public void SetLanguageLoading(bool isLoading)
            {
                LoadingSequence.Add(isLoading);
            }

            public void SetLanguageStatusMessage(string message, bool isWarning = false)
            {
                LastStatusMessage = message;
                LastStatusIsWarning = isWarning;
            }

            public void OpenLanguageDropdown(IReadOnlyCollection<string> enabledLanguages)
            {
                OpenDropdownCalls++;
                LastEnabledLanguages = enabledLanguages != null ? new List<string>(enabledLanguages) : null;
            }

            public void UpdateTexts(Func<string, string> translate, string currentLanguage)
            {
                UpdateTextsCalls++;
                LastLanguage = currentLanguage;
                LastNewGameText = translate("menu.new_game");
            }

            public void TriggerNewGame() => OnNewGameClicked?.Invoke();
            public void TriggerContinue() => OnContinueClicked?.Invoke();
            public void TriggerDropdownRequest() => OnLanguageDropdownRequested?.Invoke();
            public void TriggerLanguage(string lang) => OnLanguageChanged?.Invoke(lang);
        }

        private sealed class DelayedMockTranslationService : ITranslationService
        {
            private readonly TaskCompletionSource<bool> _gate;
            private readonly bool _shouldThrow;
            private readonly TaskCompletionSource<bool> _availabilityGate;
            private readonly bool _availabilityResult;

            public string CurrentLanguage { get; private set; } = SupportedLanguages.Spanish;
            public int SetLanguageCalls { get; private set; }

            public event Action OnLanguageChanged;

            public DelayedMockTranslationService(
                TaskCompletionSource<bool> gate,
                bool shouldThrow = false,
                TaskCompletionSource<bool> availabilityGate = null,
                bool availabilityResult = true)
            {
                _gate = gate;
                _shouldThrow = shouldThrow;
                _availabilityGate = availabilityGate;
                _availabilityResult = availabilityResult;
            }

            public async Task<bool> CheckApiAvailabilityAsync(CancellationToken ct = default)
            {
                if (_availabilityGate != null)
                {
                    return await _availabilityGate.Task;
                }

                return _availabilityResult;
            }

            public async Task SetLanguageAsync(string languageCode, CancellationToken ct = default)
            {
                SetLanguageCalls++;
                await _gate.Task;
                if (_shouldThrow)
                {
                    throw new InvalidOperationException("Simulated translation failure");
                }

                CurrentLanguage = SupportedLanguages.NormalizeLanguageCode(languageCode);
                OnLanguageChanged?.Invoke();
            }

            public string GetText(string key) => $"[{CurrentLanguage}] {key}";

            public Task<string[]> TranslateTextsAsync(
                IReadOnlyList<string> texts,
                string sourceLanguage,
                string targetLanguage,
                CancellationToken ct = default)
            {
                if (texts == null || texts.Count == 0)
                {
                    return Task.FromResult(Array.Empty<string>());
                }

                var result = new string[texts.Count];
                for (int i = 0; i < texts.Count; i++)
                {
                    result[i] = $"[{targetLanguage}] {texts[i]}";
                }

                return Task.FromResult(result);
            }
        }

        private sealed class MockPauseView : IPauseView
        {
            public bool IsVisible { get; private set; }
            public int UpdateTextsCalls { get; private set; }
            public string LastPauseTitle { get; private set; }

            public event Action OnResumeClicked;
            public event Action OnRestartClicked;
            public event Action OnMainMenuClicked;
            public event Action OnTutorialClicked { add { } remove { } }
            public event Action<float> OnMusicVolumeChanged { add { } remove { } }
            public event Action<float> OnSfxVolumeChanged { add { } remove { } }

            public void Show() => IsVisible = true;
            public void Hide() => IsVisible = false;
            public void SetAudioVolumes(float musicVolume, float sfxVolume) { }

            public void UpdateTexts(Func<string, string> translate)
            {
                UpdateTextsCalls++;
                LastPauseTitle = translate("pause.title");
            }

            public void ClickResume() => OnResumeClicked?.Invoke();
            public void ClickRestart() => OnRestartClicked?.Invoke();
            public void ClickMainMenu() => OnMainMenuClicked?.Invoke();
        }

        private sealed class PauseTestGameView : IGameView
        {
            public event Action OnPauseClicked;

            public void Show() { }
            public void Hide() { }
            public void RenderBoard(IReadOnlyBoard board, IReadOnlyPlayerState player) { }
            public void UpdateHud(int round, float timeRemaining, int balance, int roundEarnings, int totalDamageDealt) { }
            public void ShowExplosionEffect(IReadOnlyList<GridPos> cells, bool isCritical) { }
            public void ShowImmolatorDetonationEffect(IReadOnlyList<GridPos> cells) { }
            public void ShowCoinCollectedEffect(GridPos position, int value) { }
            public void ShowDamagePopup(GridPos position, int damage, bool isCritical) { }
            public void ShowNewEnemyPopup(EnemyType enemyType, string enemyName, string description, float durationSeconds) { }
            public void UpdateTexts(Func<string, string> translate) { }

            public void ClickPause() => OnPauseClicked?.Invoke();
        }

        private sealed class UnwiredTriviaFallback : ITriviaService
        {
            public bool HandlesTranslation => false;

            public Task<TriviaQuestion> GetQuestionAsync(int difficulty, string languageCode, CancellationToken ct = default)
            {
                return Task.FromResult(new TriviaQuestion
                {
                    Question = "Raw English fallback question?",
                    Options = new[] { "Opt A", "Opt B", "Opt C", "Opt D" },
                    CorrectIndex = 1,
                    Difficulty = difficulty,
                    IsFromFallback = true
                });
            }
        }

        [Test]
        public void GameConfig_DefaultValuesAndRuntimeConfiguration_MatchContract()
        {
            GameConfig config = GameConfig.CreateRuntimeDefault();

            Assert.AreEqual(string.Empty, config.GeminiProxyUrl);
            Assert.AreEqual(5f, config.TriviaTimeoutSeconds, 0.001f);
            Assert.AreEqual(3f, config.TranslationTimeoutSeconds, 0.001f);
            Assert.AreEqual(GameConfig.DefaultMyMemoryBaseUrl, config.TranslationApiBaseUrl);
            Assert.IsFalse(config.SimulateOffline);

            config.ConfigureForRuntime(
                proxyUrl: "https://wonka-proxy.example.workers.dev",
                triviaTimeout: 7f,
                theme: "Wonka",
                translationBaseUrl: "https://custom.mymemory.test/get",
                translationTimeout: 4f,
                offline: true);

            Assert.AreEqual("https://wonka-proxy.example.workers.dev", config.GeminiProxyUrl);
            Assert.AreEqual(7f, config.TriviaTimeoutSeconds, 0.001f);
            Assert.AreEqual("Wonka", config.TriviaTheme);
            Assert.AreEqual("https://custom.mymemory.test/get", config.TranslationApiBaseUrl);
            Assert.AreEqual(4f, config.TranslationTimeoutSeconds, 0.001f);
            Assert.IsTrue(config.SimulateOffline);
        }

        [Test]
        public void GeminiTriviaService_ValidPayload_ReturnsQuestionWithIsFromFallbackFalse()
        {
            var http = new MockHttpClient
            {
                OnPostJsonAsync = (url, body, timeout, ct) => Task.FromResult(new HttpResponse
                {
                    IsSuccess = true,
                    StatusCode = 200,
                    Body = "{\"question\":\"Which candy never loses its flavor?\",\"options\":[\"Everlasting Gobstopper\",\"Fizzing Whizzbee\",\"Hair Toffee\",\"Cavity Caramel\"],\"correctIndex\":0,\"difficulty\":14}"
                })
            };

            var service = new GeminiTriviaService(
                proxyUrl: "https://wonka-proxy.example.workers.dev",
                httpClient: http,
                timeoutSeconds: 5f);

            TriviaQuestion question = service.GetQuestionAsync(14, "en").GetAwaiter().GetResult();

            Assert.AreEqual(1, http.PostCallCount);
            Assert.AreEqual("https://wonka-proxy.example.workers.dev", http.PostedUrls[0]);
            Assert.IsTrue(http.PostedBodies[0].Contains("\"difficulty\":14"));
            Assert.IsTrue(http.PostedBodies[0].Contains("\"language\":\"en\""));

            Assert.IsNotNull(question);
            Assert.AreEqual("Which candy never loses its flavor?", question.Question);
            Assert.AreEqual(4, question.Options.Length);
            Assert.AreEqual("Everlasting Gobstopper", question.Options[0]);
            Assert.AreEqual(0, question.CorrectIndex);
            Assert.AreEqual(14, question.Difficulty);
            Assert.IsFalse(question.IsFromFallback);
        }

        [Test]
        public void GeminiTriviaService_ThrowsCleanlyOnErrorsTimeoutsInvalidPayloadsAndOffline()
        {
            // Empty proxy URL
            var emptyUrlService = new GeminiTriviaService("", new MockHttpClient());
            Assert.Throws<InvalidOperationException>(() =>
                emptyUrlService.GetQuestionAsync(5, "es").GetAwaiter().GetResult());

            // Offline mode
            var offlineHttp = new MockHttpClient();
            var offlineService = new GeminiTriviaService(
                "https://wonka-proxy.example.workers.dev",
                offlineHttp,
                isOfflineProvider: () => true);
            Assert.Throws<InvalidOperationException>(() =>
                offlineService.GetQuestionAsync(5, "es").GetAwaiter().GetResult());
            Assert.AreEqual(0, offlineHttp.PostCallCount);

            // HTTP 500
            var http500 = new MockHttpClient
            {
                OnPostJsonAsync = (_, __, ___, ____) => Task.FromResult(new HttpResponse
                {
                    IsSuccess = false,
                    StatusCode = 500,
                    Error = "Internal Server Error"
                })
            };
            var service500 = new GeminiTriviaService("https://wonka-proxy.example.workers.dev", http500);
            Assert.Throws<InvalidOperationException>(() =>
                service500.GetQuestionAsync(5, "es").GetAwaiter().GetResult());

            // Timeout
            var timeoutHttp = new MockHttpClient
            {
                OnPostJsonAsync = (_, __, ___, ____) => Task.FromResult(new HttpResponse
                {
                    IsSuccess = false,
                    IsTimeout = true,
                    Error = "Timeout"
                })
            };
            var timeoutService = new GeminiTriviaService("https://wonka-proxy.example.workers.dev", timeoutHttp);
            Assert.Throws<TimeoutException>(() =>
                timeoutService.GetQuestionAsync(5, "es").GetAwaiter().GetResult());

            // Malformed JSON / wrong option count / out-of-range correctIndex
            string[] invalidPayloads =
            {
                "{not-valid-json",
                "{\"question\":\"Incomplete\",\"options\":[\"A\",\"B\",\"C\"],\"correctIndex\":0}",
                "{\"question\":\"Bad Index\",\"options\":[\"A\",\"B\",\"C\",\"D\"],\"correctIndex\":4}",
                "{\"question\":\"Neg Index\",\"options\":[\"A\",\"B\",\"C\",\"D\"],\"correctIndex\":-1}"
            };

            foreach (string payload in invalidPayloads)
            {
                var badHttp = new MockHttpClient
                {
                    OnPostJsonAsync = (_, __, ___, ____) => Task.FromResult(new HttpResponse
                    {
                        IsSuccess = true,
                        StatusCode = 200,
                        Body = payload
                    })
                };
                var badService = new GeminiTriviaService("https://wonka-proxy.example.workers.dev", badHttp);
                Assert.Throws<FormatException>(() =>
                    badService.GetQuestionAsync(5, "es").GetAwaiter().GetResult());
            }
        }

        [Test]
        public void FallbackTriviaService_UsesGeminiWhenOnlineAndFallsBackTransparentlyOnFailure()
        {
            string triviaJson = LoadResourceDataJson("trivia_bank.json");
            var localBank = new LocalJsonTriviaService(triviaJson, new System.Random(11));

            bool simulateOffline = false;
            bool returnValid = true;
            var mockHttp = new MockHttpClient
            {
                OnPostJsonAsync = (_, __, ___, ____) =>
                {
                    if (!returnValid)
                    {
                        return Task.FromResult(new HttpResponse
                        {
                            IsSuccess = false,
                            StatusCode = 503,
                            Error = "Service Unavailable"
                        });
                    }

                    return Task.FromResult(new HttpResponse
                    {
                        IsSuccess = true,
                        StatusCode = 200,
                        Body = "{\"question\":\"AI Wonka Q\",\"options\":[\"O1\",\"O2\",\"O3\",\"O4\"],\"correctIndex\":2,\"difficulty\":10}"
                    });
                }
            };

            var gemini = new GeminiTriviaService(
                "https://wonka-proxy.example.workers.dev",
                mockHttp,
                isOfflineProvider: () => simulateOffline);
            var fallbackService = new FallbackTriviaService(gemini, localBank);

            // Online + valid -> uses Gemini (IsFromFallback == false)
            TriviaQuestion onlineQ = fallbackService.GetQuestionAsync(10, "es").GetAwaiter().GetResult();
            Assert.IsFalse(onlineQ.IsFromFallback);
            Assert.AreEqual("AI Wonka Q", onlineQ.Question);
            Assert.AreEqual(2, onlineQ.CorrectIndex);

            // HTTP error -> falls back transparently to LocalJsonTriviaService
            returnValid = false;
            TriviaQuestion httpFallbackQ = fallbackService.GetQuestionAsync(10, "es").GetAwaiter().GetResult();
            Assert.IsNotNull(httpFallbackQ);
            Assert.IsTrue(httpFallbackQ.IsFromFallback);
            Assert.AreEqual(4, httpFallbackQ.Options.Length);

            // Simulated offline -> falls back without hitting HTTP
            int callsBeforeOffline = mockHttp.PostCallCount;
            simulateOffline = true;
            TriviaQuestion offlineQ = fallbackService.GetQuestionAsync(20, "en").GetAwaiter().GetResult();
            Assert.AreEqual(callsBeforeOffline, mockHttp.PostCallCount);
            Assert.IsNotNull(offlineQ);
            Assert.IsTrue(offlineQ.IsFromFallback);
        }

        [Test]
        public void ApiTranslationService_ChunksMyMemory_ValidatesPlaceholders_CachesAndSupportsAll10Languages()
        {
            string i18nJson = LoadResourceDataJson("i18n_fallback.json");
            var localCatalog = new LocalTranslationService(i18nJson);
            var cache = new InMemoryTranslationCache();

            var http = new MockHttpClient
            {
                OnGetAsync = (url, timeout, ct) =>
                {
                    string query = ExtractQueryParam(url, "q");
                    string langPair = ExtractQueryParam(url, "langpair");
                    string targetLang = langPair.Substring(langPair.IndexOf('|') + 1);

                    Assert.LessOrEqual(query.Length, ApiTranslationService.MaxChunkChars);

                    string[] lines = query.Split('\n');
                    var translatedLines = new string[lines.Length];
                    for (int i = 0; i < lines.Length; i++)
                    {
                        // Simulate MyMemory corrupting placeholder {0} specifically on BALANCE: {0} ₩
                        if (lines[i].StartsWith("BALANCE:", StringComparison.Ordinal))
                        {
                            translatedLines[i] = $"[{targetLang}] CORRUPTED NO PLACEHOLDER";
                        }
                        else
                        {
                            translatedLines[i] = $"[{targetLang}] {lines[i]}";
                        }
                    }

                    string body = BuildMyMemoryJson(string.Join("\n", translatedLines));
                    return Task.FromResult(new HttpResponse
                    {
                        IsSuccess = true,
                        StatusCode = 200,
                        Body = body
                    });
                }
            };

            var apiService = new ApiTranslationService(localCatalog, http, cache);

            // Switch to German ("de"): batches <= 420 chars/request, rejects corrupted placeholder
            apiService.SetLanguageAsync("de").GetAwaiter().GetResult();
            int callsAfterFirstDe = http.GetCallCount;
            Assert.Greater(callsAfterFirstDe, 1);
            Assert.AreEqual("de", apiService.CurrentLanguage);
            Assert.AreEqual("[de] NEW GAME", apiService.GetText("menu.new_game"));

            // Corrupted hud.balance line must fall back cleanly to intact {0} template
            string safeBalance = apiService.GetText("hud.balance");
            Assert.IsTrue(safeBalance.Contains("{0}"));
            Assert.DoesNotThrow(() => string.Format(safeBalance, 250));

            // Spanish ("es") uses local Spanish directly (0 HTTP calls)
            apiService.SetLanguageAsync("es").GetAwaiter().GetResult();
            Assert.AreEqual(callsAfterFirstDe, http.GetCallCount);
            Assert.AreEqual("NUEVA PARTIDA", apiService.GetText("menu.new_game"));

            // Second switch to "de" hits memory cache (0 HTTP calls)
            apiService.SetLanguageAsync("de").GetAwaiter().GetResult();
            Assert.AreEqual(callsAfterFirstDe, http.GetCallCount);
            Assert.AreEqual("[de] NEW GAME", apiService.GetText("menu.new_game"));

            // Fresh ApiTranslationService hits persistent ITranslationCache with 0 HTTP calls
            var failingHttp = new MockHttpClient();
            var freshApiService = new ApiTranslationService(localCatalog, failingHttp, cache);
            freshApiService.SetLanguageAsync("de").GetAwaiter().GetResult();
            Assert.AreEqual(0, failingHttp.GetCallCount);
            Assert.AreEqual("[de] NEW GAME", freshApiService.GetText("menu.new_game"));

            // All 10 supported language codes succeed
            Assert.AreEqual(10, SupportedLanguages.All.Count);
            foreach (LanguageOption option in SupportedLanguages.All)
            {
                apiService.SetLanguageAsync(option.Code).GetAwaiter().GetResult();
                Assert.AreEqual(option.Code, apiService.CurrentLanguage);
                string text = apiService.GetText("menu.new_game");
                Assert.IsFalse(string.IsNullOrWhiteSpace(text));
                Assert.AreNotEqual("menu.new_game", text);
            }
        }

        [Test]
        public void FallbackTranslationService_UsesApiOnlineAndFallsBackCleanlyWhenOfflineOrFailing()
        {
            string i18nJson = LoadResourceDataJson("i18n_fallback.json");
            var localFallback = new LocalTranslationService(i18nJson);
            var cache = new InMemoryTranslationCache();

            bool simulateOffline = false;
            bool forceTimeout = false;
            var mockHttp = new MockHttpClient
            {
                OnGetAsync = (url, timeout, ct) =>
                {
                    if (forceTimeout)
                    {
                        return Task.FromResult(new HttpResponse
                        {
                            IsSuccess = false,
                            IsTimeout = true,
                            Error = "Request timed out"
                        });
                    }

                    string query = ExtractQueryParam(url, "q");
                    string langPair = ExtractQueryParam(url, "langpair");
                    string targetLang = langPair.Substring(langPair.IndexOf('|') + 1);
                    string[] lines = query.Split('\n');
                    for (int i = 0; i < lines.Length; i++)
                    {
                        lines[i] = $"[{targetLang}] {lines[i]}";
                    }

                    return Task.FromResult(new HttpResponse
                    {
                        IsSuccess = true,
                        StatusCode = 200,
                        Body = BuildMyMemoryJson(string.Join("\n", lines))
                    });
                }
            };

            var apiPrimary = new ApiTranslationService(
                localFallback,
                mockHttp,
                cache,
                isOfflineProvider: () => simulateOffline);
            var service = new FallbackTranslationService(apiPrimary, localFallback);

            int eventsFired = 0;
            service.OnLanguageChanged += () => eventsFired++;

            // Online API translation for ja / pt
            service.SetLanguageAsync("ja").GetAwaiter().GetResult();
            Assert.IsFalse(service.IsUsingFallback);
            Assert.AreEqual("ja", service.CurrentLanguage);
            Assert.AreEqual("[ja] NEW GAME", service.GetText("menu.new_game"));

            service.SetLanguageAsync("pt").GetAwaiter().GetResult();
            Assert.IsFalse(service.IsUsingFallback);
            Assert.AreEqual("[pt] NEW GAME", service.GetText("menu.new_game"));

            // Timeout on uncached language "ko" falls back to local catalog without throwing
            forceTimeout = true;
            service.SetLanguageAsync("ko").GetAwaiter().GetResult();
            Assert.IsTrue(service.IsUsingFallback);
            Assert.AreEqual("ko", service.CurrentLanguage);
            Assert.AreEqual("NEW GAME", service.GetText("menu.new_game"));

            // Offline mode on uncached "ru" falls back cleanly without HTTP calls
            int httpCallsBeforeOffline = mockHttp.GetCallCount;
            forceTimeout = false;
            simulateOffline = true;
            service.SetLanguageAsync("ru").GetAwaiter().GetResult();
            Assert.AreEqual(httpCallsBeforeOffline, mockHttp.GetCallCount);
            Assert.IsTrue(service.IsUsingFallback);
            Assert.AreEqual("NEW GAME", service.GetText("menu.new_game"));

            // Switching to Spanish returns Spanish offline
            service.SetLanguageAsync("es").GetAwaiter().GetResult();
            Assert.AreEqual("NUEVA PARTIDA", service.GetText("menu.new_game"));
            Assert.GreaterOrEqual(eventsFired, 5);
        }

        [Test]
        public void MenuPresenter_ManagesLoadingStatePreventsOverlapAndSupportsAll10Languages()
        {
            // Verify SetLanguageLoading(true -> false) around async SetLanguageAsync + overlap guard
            var gate = new TaskCompletionSource<bool>();
            var delayedService = new DelayedMockTranslationService(gate);
            var trackingView = new TrackingMenuView();
            var presenter = new MenuPresenter(trackingView, delayedService, () => { });

            presenter.Show();
            trackingView.LoadingSequence.Clear();

            Task firstSwitch = presenter.SwitchLanguageAsync("ja");
            Assert.AreEqual(1, delayedService.SetLanguageCalls);
            CollectionAssert.AreEqual(new[] { true }, trackingView.LoadingSequence);

            // Overlapping switch is ignored while first is still awaiting
            Task overlappingSwitch = presenter.SwitchLanguageAsync("ko");
            Assert.IsTrue(overlappingSwitch.IsCompleted);
            Assert.AreEqual(1, delayedService.SetLanguageCalls);

            gate.SetResult(true);
            firstSwitch.GetAwaiter().GetResult();

            CollectionAssert.AreEqual(new[] { true, false }, trackingView.LoadingSequence);
            Assert.AreEqual("ja", trackingView.LastLanguage);
            presenter.Dispose();

            // Verify finally resets loading state even when SetLanguageAsync throws
            var failGate = new TaskCompletionSource<bool>();
            var failingService = new DelayedMockTranslationService(failGate, shouldThrow: true);
            var failView = new TrackingMenuView();
            var failPresenter = new MenuPresenter(failView, failingService, () => { });

            Task failingTask = failPresenter.SwitchLanguageAsync("fr");
            failGate.SetResult(true);
            Assert.Throws<InvalidOperationException>(() => failingTask.GetAwaiter().GetResult());
            CollectionAssert.AreEqual(new[] { true, false }, failView.LoadingSequence);
            failPresenter.Dispose();

            // Verify all 10 supported languages through FallbackTranslationService
            string i18nJson = LoadResourceDataJson("i18n_fallback.json");
            var localFallback = new LocalTranslationService(i18nJson);
            var mockHttp = new MockHttpClient
            {
                OnGetAsync = (url, timeout, ct) =>
                {
                    string query = ExtractQueryParam(url, "q");
                    string langPair = ExtractQueryParam(url, "langpair");
                    string targetLang = langPair.Substring(langPair.IndexOf('|') + 1);
                    string[] lines = query.Split('\n');
                    for (int i = 0; i < lines.Length; i++)
                    {
                        lines[i] = $"[{targetLang}] {lines[i]}";
                    }

                    return Task.FromResult(new HttpResponse
                    {
                        IsSuccess = true,
                        StatusCode = 200,
                        Body = BuildMyMemoryJson(string.Join("\n", lines))
                    });
                }
            };

            var fallbackTranslation = new FallbackTranslationService(
                new ApiTranslationService(localFallback, mockHttp, new InMemoryTranslationCache()),
                localFallback);
            var allLangView = new TrackingMenuView();
            var allLangPresenter = new MenuPresenter(allLangView, fallbackTranslation, () => { });

            foreach (LanguageOption option in SupportedLanguages.All)
            {
                allLangView.LoadingSequence.Clear();
                allLangPresenter.SwitchLanguageAsync(option.Code).GetAwaiter().GetResult();
                CollectionAssert.AreEqual(new[] { true, false }, allLangView.LoadingSequence);
                Assert.AreEqual(option.Code, allLangView.LastLanguage);
                Assert.IsFalse(string.IsNullOrWhiteSpace(allLangView.LastNewGameText));
            }

            allLangPresenter.Dispose();
        }

        [Test]
        public void ApiTranslationService_CheckApiAvailabilityAsync_ProbesServerAndHandlesOfflineTimeoutAndErrors()
        {
            string i18nJson = LoadResourceDataJson("i18n_fallback.json");
            var localCatalog = new LocalTranslationService(i18nJson);
            Assert.IsFalse(localCatalog.CheckApiAvailabilityAsync().GetAwaiter().GetResult());

            float? lastProbeTimeout = null;
            bool offline = true;
            var mockHttp = new MockHttpClient
            {
                OnGetAsync = (url, timeout, ct) =>
                {
                    lastProbeTimeout = timeout;
                    return Task.FromResult(new HttpResponse
                    {
                        IsSuccess = true,
                        StatusCode = 200,
                        Body = BuildMyMemoryJson("ok")
                    });
                }
            };

            var api = new ApiTranslationService(
                localCatalog,
                mockHttp,
                new InMemoryTranslationCache(),
                timeoutSeconds: 8f,
                isOfflineProvider: () => offline);

            // Offline skips HTTP completely
            Assert.IsFalse(api.CheckApiAvailabilityAsync().GetAwaiter().GetResult());
            Assert.AreEqual(0, mockHttp.GetCallCount);

            // Online valid 200 returns true with capped probe timeout <= 2s
            offline = false;
            Assert.IsTrue(api.CheckApiAvailabilityAsync().GetAwaiter().GetResult());
            Assert.AreEqual(1, mockHttp.GetCallCount);
            Assert.IsTrue(lastProbeTimeout.HasValue && lastProbeTimeout.Value <= ApiTranslationService.DefaultAvailabilityProbeTimeoutSeconds + 0.001f);

            // Timeout returns false
            mockHttp.OnGetAsync = (url, timeout, ct) => Task.FromResult(new HttpResponse { IsTimeout = true, Error = "Timeout" });
            Assert.IsFalse(api.CheckApiAvailabilityAsync().GetAwaiter().GetResult());

            // HTTP 500 returns false
            mockHttp.OnGetAsync = (url, timeout, ct) => Task.FromResult(new HttpResponse { IsSuccess = false, StatusCode = 500, Error = "Server error" });
            Assert.IsFalse(api.CheckApiAvailabilityAsync().GetAwaiter().GetResult());

            // MyMemory responseStatus != 200 returns false
            mockHttp.OnGetAsync = (url, timeout, ct) => Task.FromResult(new HttpResponse
            {
                IsSuccess = true,
                StatusCode = 200,
                Body = "{\"responseData\":{\"translatedText\":\"\"},\"responseStatus\":429}"
            });
            Assert.IsFalse(api.CheckApiAvailabilityAsync().GetAwaiter().GetResult());

            // FallbackTranslationService delegates to primary and handles null/exception safely
            mockHttp.OnGetAsync = (url, timeout, ct) => Task.FromResult(new HttpResponse
            {
                IsSuccess = true,
                StatusCode = 200,
                Body = BuildMyMemoryJson("ok")
            });
            var fallbackWithPrimary = new FallbackTranslationService(api, localCatalog);
            Assert.IsTrue(fallbackWithPrimary.CheckApiAvailabilityAsync().GetAwaiter().GetResult());

            var fallbackWithoutPrimary = new FallbackTranslationService(null, localCatalog);
            Assert.IsFalse(fallbackWithoutPrimary.CheckApiAvailabilityAsync().GetAwaiter().GetResult());
        }

        [Test]
        public void MenuPresenter_RequestLanguageDropdownAsync_EnablesAllOnlineBlocksRemoteOfflineAndRespectsHideCancellation()
        {
            string i18nJson = LoadResourceDataJson("i18n_fallback.json");
            var localCatalog = new LocalTranslationService(i18nJson);
            bool offline = false;

            var mockHttp = new MockHttpClient
            {
                OnGetAsync = (url, timeout, ct) => Task.FromResult(new HttpResponse
                {
                    IsSuccess = true,
                    StatusCode = 200,
                    Body = BuildMyMemoryJson("ok")
                })
            };

            var apiTranslation = new ApiTranslationService(
                localCatalog,
                mockHttp,
                new InMemoryTranslationCache(),
                isOfflineProvider: () => offline);
            var fallbackTranslation = new FallbackTranslationService(apiTranslation, localCatalog);

            var view = new TrackingMenuView();
            var presenter = new MenuPresenter(view, fallbackTranslation, () => { });
            presenter.Show();
            view.LoadingSequence.Clear();

            // Online: enables all 10 languages, no warning banner
            presenter.RequestLanguageDropdownAsync().GetAwaiter().GetResult();
            Assert.AreEqual(1, view.OpenDropdownCalls);
            Assert.AreEqual(SupportedLanguages.All.Count, view.LastEnabledLanguages.Count);
            Assert.IsNull(view.LastStatusMessage);
            Assert.IsFalse(view.LastStatusIsWarning);
            CollectionAssert.AreEqual(new[] { true, false }, view.LoadingSequence);

            // Offline: only local languages ("es", "en") and warning banner
            offline = true;
            view.LoadingSequence.Clear();
            presenter.RequestLanguageDropdownAsync().GetAwaiter().GetResult();
            Assert.AreEqual(2, view.OpenDropdownCalls);
            CollectionAssert.AreEquivalent(new[] { SupportedLanguages.Spanish, SupportedLanguages.English }, view.LastEnabledLanguages);
            Assert.IsTrue(view.LastStatusIsWarning);
            Assert.AreEqual(fallbackTranslation.GetText("menu.offline_languages_only"), view.LastStatusMessage);
            CollectionAssert.AreEqual(new[] { true, false }, view.LoadingSequence);
            presenter.Dispose();

            // Cancellation via Hide() while probe is pending suppresses dropdown open
            var probeGate = new TaskCompletionSource<bool>();
            var delayedService = new DelayedMockTranslationService(new TaskCompletionSource<bool>(), availabilityGate: probeGate);
            var cancelView = new TrackingMenuView();
            var cancelPresenter = new MenuPresenter(cancelView, delayedService, () => { });
            cancelPresenter.Show();
            cancelView.LoadingSequence.Clear();

            Task pendingRequest = cancelPresenter.RequestLanguageDropdownAsync();
            cancelPresenter.Hide();
            probeGate.SetResult(true);
            pendingRequest.GetAwaiter().GetResult();

            Assert.AreEqual(0, cancelView.OpenDropdownCalls);
            CollectionAssert.AreEqual(new[] { true, false }, cancelView.LoadingSequence);
            Assert.IsNull(cancelView.LastStatusMessage);
            cancelPresenter.Dispose();
        }

        [Test]
        public void GameManager_SetPausedAndStopRound_FreezeSimulationAndClearBoard()
        {
            var gm = new GameManager(rng: new System.Random(77));

            // SetPaused(true) outside an active round keeps IsPaused == false
            gm.SetPaused(true);
            Assert.IsFalse(gm.IsPaused);

            gm.StartRound(1, spawnTestCoins: false, spawnEnemies: true);
            Assert.IsTrue(gm.IsRoundActive);
            Assert.IsFalse(gm.IsPaused);
            Assert.Greater(gm.PendingWaveSpawnCount, 0);

            int stateEvents = 0;
            gm.OnStateChanged += () => stateEvents++;

            gm.SetPaused(true);
            Assert.IsTrue(gm.IsPaused);
            Assert.AreEqual(1, stateEvents);

            float remainingBefore = gm.RoundTimeRemaining;
            float explosionCdBefore = gm.Player.ExplosionCooldownRemaining;
            int pendingBefore = gm.PendingWaveSpawnCount;
            GridPos playerPosBefore = gm.Player.Position;
            GridPos enemyPosBefore = gm.Enemies[0].Position;

            // Tick and TryMovePlayer are frozen while paused
            gm.Tick(2.5f);
            Assert.IsFalse(gm.TryMovePlayer(GridPos.right));
            Assert.AreEqual(remainingBefore, gm.RoundTimeRemaining, 0.0001f);
            Assert.AreEqual(explosionCdBefore, gm.Player.ExplosionCooldownRemaining, 0.0001f);
            Assert.AreEqual(pendingBefore, gm.PendingWaveSpawnCount);
            Assert.AreEqual(playerPosBefore, gm.Player.Position);
            Assert.AreEqual(enemyPosBefore, gm.Enemies[0].Position);

            // Resuming restores normal Tick and movement
            gm.SetPaused(false);
            Assert.IsFalse(gm.IsPaused);
            gm.Tick(0.5f);
            Assert.Less(gm.RoundTimeRemaining, remainingBefore);
            Assert.IsTrue(gm.TryMovePlayer(GridPos.right));

            // StopRound resets state and clears board/enemies/pending spawns
            gm.StopRound();
            Assert.IsFalse(gm.IsRoundActive);
            Assert.IsFalse(gm.IsPaused);
            Assert.AreEqual(0, gm.Enemies.Count);
            Assert.AreEqual(0, gm.ActiveExplosions.Count);
            Assert.AreEqual(0, gm.PendingWaveSpawnCount);
            Assert.IsNull(gm.Board.GetCell(gm.Player.Position).GetEntity<Player>());
        }

        [Test]
        public void PausePresenter_ToggleRestartAndMainMenu_CoordinatePauseFlowAndEvents()
        {
            string i18nJson = LoadResourceDataJson("i18n_fallback.json");
            var translation = new LocalTranslationService(i18nJson);
            var gm = new GameManager(rng: new System.Random(88));
            var gameView = new PauseTestGameView();
            var pauseView = new MockPauseView();

            int restartCalls = 0;
            int mainMenuCalls = 0;
            PausePresenter pausePresenter = null;

            var gamePresenter = new GamePresenter(
                gm,
                gameView,
                translation,
                onPauseRequested: () => pausePresenter.TogglePause());
            var inputPresenter = new InputPresenter(
                gm,
                gamePresenter,
                onPauseRequested: () => pausePresenter.TogglePause());

            pausePresenter = new PausePresenter(
                gm,
                pauseView,
                onRestartRequested: () =>
                {
                    restartCalls++;
                    gm.StartNewGame(spawnEnemies: true);
                },
                onMainMenuRequested: () => mainMenuCalls++,
                translationService: translation);

            // TogglePause ignored when round is inactive
            pausePresenter.TogglePause();
            Assert.IsFalse(gm.IsPaused);
            Assert.IsFalse(pauseView.IsVisible);

            gm.StartRound(2, spawnTestCoins: false, spawnEnemies: true);

            // HUD Pause button pauses and localizes view
            gameView.ClickPause();
            Assert.IsTrue(gm.IsPaused);
            Assert.IsTrue(pausePresenter.IsPaused);
            Assert.IsTrue(pauseView.IsVisible);
            Assert.AreEqual("PAUSA", pauseView.LastPauseTitle);

            // InputPresenter.OnPauseInput (Esc/P) toggles back to resumed
            inputPresenter.OnPauseInput();
            Assert.IsFalse(gm.IsPaused);
            Assert.IsFalse(pauseView.IsVisible);

            // Resume button resumes
            inputPresenter.OnPauseInput();
            Assert.IsTrue(pauseView.IsVisible);
            pauseView.ClickResume();
            Assert.IsFalse(gm.IsPaused);
            Assert.IsFalse(pauseView.IsVisible);

            // Restart button hides modal, unpauses, and resets to Round 1
            pausePresenter.Pause();
            pauseView.ClickRestart();
            Assert.IsFalse(pauseView.IsVisible);
            Assert.IsFalse(gm.IsPaused);
            Assert.AreEqual(1, restartCalls);
            Assert.AreEqual(1, gm.CurrentRound);

            // Main Menu button hides modal, stops round, and invokes onMainMenuRequested
            pausePresenter.Pause();
            pauseView.ClickMainMenu();
            Assert.IsFalse(pauseView.IsVisible);
            Assert.IsFalse(gm.IsRoundActive);
            Assert.IsFalse(gm.IsPaused);
            Assert.AreEqual(1, mainMenuCalls);

            // Dispose unsubscribes cleanly
            pausePresenter.Dispose();
            gamePresenter.Dispose();
            gm.StartRound(1, spawnTestCoins: false, spawnEnemies: false);
            gameView.ClickPause();
            Assert.IsFalse(gm.IsPaused);
        }

        [Test]
        public void TriviaDynamicTranslation_TranslatesQuestionsAndOptionsIntoAll10Languages_WithNewlineCollapseFallback()
        {
            string triviaJson = LoadResourceDataJson("trivia_bank.json");
            string i18nJson = LoadResourceDataJson("i18n_fallback.json");
            var localCatalog = new LocalTranslationService(i18nJson);
            var cache = new InMemoryTranslationCache();

            // Simulate MyMemory collapsing '\n' into spaces for batched chunks, forcing per-item fallback!
            var collapseHttp = new MockHttpClient
            {
                OnGetAsync = (url, timeout, ct) =>
                {
                    string query = ExtractQueryParam(url, "q");
                    string langPair = ExtractQueryParam(url, "langpair");
                    string targetLang = langPair.Substring(langPair.IndexOf('|') + 1);

                    string responseText;
                    if (query.Contains("\n"))
                    {
                        // Simulate newline-collapsing bug on multi-line queries
                        responseText = $"[{targetLang}] " + query.Replace("\n", " ");
                    }
                    else
                    {
                        responseText = $"[{targetLang}] {query}";
                    }

                    return Task.FromResult(new HttpResponse
                    {
                        IsSuccess = true,
                        StatusCode = 200,
                        Body = BuildMyMemoryJson(responseText)
                    });
                }
            };

            var apiTranslation = new ApiTranslationService(localCatalog, collapseHttp, cache);
            var fallbackTranslation = new FallbackTranslationService(apiTranslation, localCatalog);

            // 1. SetLanguageAsync recovers via single-item GET fallback even when MyMemory collapses '\n'
            fallbackTranslation.SetLanguageAsync("fr").GetAwaiter().GetResult();
            Assert.IsFalse(fallbackTranslation.IsUsingFallback);
            Assert.AreEqual("[fr] NEW GAME", fallbackTranslation.GetText("menu.new_game"));

            // 2. TranslateTextsAsync recovers via single-item GET fallback and caches in _dynamicTextCache
            int callsBeforeDynamic = collapseHttp.GetCallCount;
            var dynamicInput = new[] { "First question?", "Opt 1", "Opt 2", "Opt 3", "Opt 4" };
            string[] translatedBatch = apiTranslation.TranslateTextsAsync(dynamicInput, "en", "fr").GetAwaiter().GetResult();
            Assert.AreEqual(5, translatedBatch.Length);
            Assert.AreEqual("[fr] First question?", translatedBatch[0]);
            Assert.AreEqual("[fr] Opt 4", translatedBatch[4]);
            int callsAfterFirstDynamic = collapseHttp.GetCallCount;
            Assert.Greater(callsAfterFirstDynamic, callsBeforeDynamic);

            // Repeated TranslateTextsAsync hits _dynamicTextCache with 0 new HTTP calls
            string[] cachedBatch = apiTranslation.TranslateTextsAsync(dynamicInput, "en", "fr").GetAwaiter().GetResult();
            Assert.AreEqual("[fr] First question?", cachedBatch[0]);
            Assert.AreEqual(callsAfterFirstDynamic, collapseHttp.GetCallCount);

            // 3. LocalJsonTriviaService + FallbackTriviaService: ES/EN native (0 HTTP), FR/DE/JA translated (no double-translation!)
            var localTrivia = new LocalJsonTriviaService(triviaJson, new System.Random(12), fallbackTranslation);
            var fallbackTrivia = new FallbackTriviaService(
                new GeminiTriviaService("", collapseHttp),
                localTrivia,
                fallbackTranslation);

            int callsBeforeEsEn = collapseHttp.GetCallCount;
            TriviaQuestion esQ = fallbackTrivia.GetQuestionAsync(10, "es").GetAwaiter().GetResult();
            TriviaQuestion enQ = fallbackTrivia.GetQuestionAsync(10, "en").GetAwaiter().GetResult();
            Assert.AreEqual(callsBeforeEsEn, collapseHttp.GetCallCount);
            Assert.IsFalse(esQ.Question.StartsWith("[es]"));
            Assert.IsFalse(enQ.Question.StartsWith("[en]"));

            string[] translatedLangs = { "fr", "de", "ja" };
            foreach (string lang in translatedLangs)
            {
                TriviaQuestion tq = fallbackTrivia.GetQuestionAsync(15, lang).GetAwaiter().GetResult();
                Assert.IsTrue(tq.IsFromFallback);
                Assert.IsTrue(tq.Question.StartsWith($"[{lang}] "), $"Expected [{lang}] prefix on question: {tq.Question}");
                Assert.IsFalse(tq.Question.StartsWith($"[{lang}] [{lang}] "), "Double-translation detected!");
                for (int i = 0; i < 4; i++)
                {
                    Assert.IsTrue(tq.Options[i].StartsWith($"[{lang}] "), $"Expected [{lang}] prefix on option {i}: {tq.Options[i]}");
                }
            }

            // 4. Custom fallback without translator gets translated once by FallbackTriviaService
            var customFallbackService = new FallbackTriviaService(
                new GeminiTriviaService("", collapseHttp),
                new UnwiredTriviaFallback(),
                fallbackTranslation);
            TriviaQuestion customTranslated = customFallbackService.GetQuestionAsync(5, "de").GetAwaiter().GetResult();
            Assert.AreEqual("[de] Raw English fallback question?", customTranslated.Question);
            Assert.AreEqual("[de] Opt A", customTranslated.Options[0]);
            Assert.AreEqual("[de] Opt D", customTranslated.Options[3]);
        }

        private static string ExtractQueryParam(string url, string paramName)
        {
            int queryStart = url.IndexOf('?');
            if (queryStart < 0)
            {
                return string.Empty;
            }

            string[] pairs = url.Substring(queryStart + 1).Split('&');
            string prefix = paramName + "=";
            foreach (string pair in pairs)
            {
                if (pair.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return Uri.UnescapeDataString(pair.Substring(prefix.Length));
                }
            }

            return string.Empty;
        }

        private static string BuildMyMemoryJson(string translatedText)
        {
            var sb = new StringBuilder();
            sb.Append("{\"responseData\":{\"translatedText\":\"");
            for (int i = 0; i < translatedText.Length; i++)
            {
                char c = translatedText[i];
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': break;
                    default: sb.Append(c); break;
                }
            }

            sb.Append("\"},\"responseStatus\":200}");
            return sb.ToString();
        }

        private static string LoadResourceDataJson(string fileName)
        {
            string[] roots =
            {
                Directory.GetCurrentDirectory(),
                AppDomain.CurrentDomain.BaseDirectory
            };

            foreach (string startRoot in roots)
            {
                var dir = new DirectoryInfo(startRoot);
                while (dir != null)
                {
                    string candidate1 = Path.Combine(dir.FullName, "ProyectoIntegrador", "Assets", "Resources", "Data", fileName);
                    if (File.Exists(candidate1))
                    {
                        return File.ReadAllText(candidate1);
                    }

                    string candidate2 = Path.Combine(dir.FullName, "Assets", "Resources", "Data", fileName);
                    if (File.Exists(candidate2))
                    {
                        return File.ReadAllText(candidate2);
                    }

                    dir = dir.Parent;
                }
            }

            throw new FileNotFoundException($"Could not locate Resources/Data/{fileName} from current directory or base directory.");
        }
    }
}
