using System.Text.Json;
using Microsoft.Playwright;

namespace MyMcDShifts.Services;

/// <summary>
/// Opens MyMcD in a visible Chromium window for login. After a successful
/// employees API probe, the visible context is closed and the same persistent
/// profile is reopened headlessly for subsequent API calls.
/// </summary>
public sealed class MyMcDSessionService : IAsyncDisposable
{
    private const string BaseUrl = "https://next.mymcd.eu";
    private const string FloorplanUrl = BaseUrl + "/app/shifts/eshift/floorplan";
    private const string SessionCookieName = "mymcd2_session";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _profileDirectory;
    private readonly SemaphoreSlim _browserInstallGate = new(1, 1);
    private bool _chromiumReady;

    private IPlaywright? _playwright;
    private IBrowserContext? _context;
    private IPage? _page;
    private bool _contextClosed;
    private bool _isAuthenticated;
    private string _loginMessage = "Otevírám přihlášení MyMcD…";
    private CancellationTokenSource? _monitorCts;
    private Task? _monitorTask;

    public MyMcDSessionService()
    {
        _profileDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MyMcDShifts",
            "ChromiumProfile");
    }

    /// <summary>Starts the visible login window and monitors successful login.</summary>
    public async Task StartLoginFlowAsync(int restaurantId, CancellationToken cancellationToken = default)
    {
        // Playwright requires a matching Chromium build. On a clean PC, download it
        // automatically to the standard Playwright cache before opening the login window.
        try
        {
            _loginMessage = "Kontroluji prohlížeč Chromium…";
            await EnsureChromiumInstalledAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _loginMessage = "Nepodařilo se připravit Chromium. Zkontroluj připojení k internetu. " + ex.Message;
            throw;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_isAuthenticated && _context is not null && !_contextClosed)
                return;

            await StartVisibleLoginLockedAsync();
            StartMonitorLocked(restaurantId);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<SessionStatus> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var hasSessionCookie = false;
            if (_context is not null && !_contextClosed)
            {
                var cookies = await _context.CookiesAsync(new[] { BaseUrl });
                hasSessionCookie = cookies.Any(c =>
                    string.Equals(c.Name, SessionCookieName, StringComparison.Ordinal));
            }

            return new SessionStatus(
                _isAuthenticated,
                _loginMessage,
                hasSessionCookie);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<string> GetApiJsonAsync(
        string relativePath,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!_isAuthenticated || _context is null || _contextClosed || _page is null || _page.IsClosed)
            {
                throw new MyMcDAuthenticationException(
                    "Přihlášení do MyMcD ještě není dokončené. Počkej na zobrazení výběru data.");
            }

            var result = await FetchInPageAsync(relativePath);
            var statusCode = result.GetProperty("status").GetInt32();
            var responseBody = result.GetProperty("body").GetString() ?? string.Empty;

            if (statusCode == 401 || statusCode == 403)
            {
                _isAuthenticated = false;
                _loginMessage = "Přihlášení vypršelo. Znovu otevírám MyMcD…";
                await StartVisibleLoginLockedAsync();
                var restaurantId = ExtractRestaurantId(relativePath);
                StartMonitorLocked(restaurantId);
                throw new MyMcDAuthenticationException(
                    "Přihlášení do MyMcD vypršelo. Přihlas se znovu v otevřeném okně.");
            }

            if (statusCode == 400 && responseBody.Contains(
                    "Přístup k údajům restaurace není povolen",
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new MyMcDPermissionException(
                    "Přihlášený účet nemá oprávnění k údajům této restaurace. Zkontroluj ID restaurace.");
            }

            if (statusCode < 200 || statusCode >= 300)
            {
                throw new HttpRequestException(
                    $"MyMcD vrátilo HTTP {statusCode}. {TrimForError(responseBody)}");
            }

            return responseBody;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task StartVisibleLoginLockedAsync()
    {
        await CloseContextLockedAsync();
        await LaunchContextLockedAsync(headless: false);

        _page = _context!.Pages.FirstOrDefault() ?? await _context.NewPageAsync();
        _loginMessage = "Přihlas se v otevřeném okně MyMcD. Po úspěšném přihlášení se okno samo zavře.";

        await _page.GotoAsync(
            FloorplanUrl,
            new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
    }

    private void StartMonitorLocked(int restaurantId)
    {
        _monitorCts?.Cancel();
        _monitorCts?.Dispose();
        _monitorCts = new CancellationTokenSource();
        var token = _monitorCts.Token;
        _monitorTask = Task.Run(() => MonitorLoginAsync(restaurantId, token), token);
    }

    private async Task MonitorLoginAsync(int restaurantId, CancellationToken cancellationToken)
    {
        var date = DateOnly.FromDateTime(DateTime.Today);
        var path = $"/api/eshift/floorplan/{restaurantId}/{date:yyyy-MM-dd}/employees";

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
                await _gate.WaitAsync(cancellationToken);
                try
                {
                    if (_page is null || _page.IsClosed || _context is null || _contextClosed)
                        return;

                    var probe = await FetchInPageAsync(path);
                    var statusCode = probe.GetProperty("status").GetInt32();
                    var body = probe.GetProperty("body").GetString() ?? string.Empty;

                    if (statusCode == 200 && IsEmployeesJson(body))
                    {
                        _loginMessage = "Přihlášení ověřeno. Zavírám MyMcD…";
                        await SwitchToHeadlessLockedAsync();
                        _isAuthenticated = true;
                        _loginMessage = "Přihlášeno.";
                        return;
                    }

                    if (statusCode == 400 && body.Contains(
                            "Přístup k údajům restaurace není povolen",
                            StringComparison.OrdinalIgnoreCase))
                    {
                        _loginMessage = $"Účet nemá přístup k restauraci {restaurantId}. Zkontroluj účet nebo oprávnění.";
                    }
                    else
                    {
                        _loginMessage = "Čekám na dokončení přihlášení do MyMcD…";
                    }
                }
                finally
                {
                    _gate.Release();
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (PlaywrightException)
            {
                // The user may close the login window manually; the next status poll
                // will keep the UI on the waiting/login state instead of crashing the app.
                await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken).ContinueWith(_ => { });
            }
            catch
            {
                await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken).ContinueWith(_ => { });
            }
        }
    }

    private async Task<JsonElement> FetchInPageAsync(string relativePath)
    {
        if (_page is null || _page.IsClosed)
            throw new MyMcDAuthenticationException("Okno MyMcD není dostupné.");

        return await _page.EvaluateAsync<JsonElement>(
            """
            async (path) => {
                const response = await fetch(path, {
                    method: "GET",
                    credentials: "include",
                    headers: { "Accept": "application/json" }
                });
                return {
                    status: response.status,
                    body: await response.text()
                };
            }
            """,
            relativePath);
    }

    private async Task SwitchToHeadlessLockedAsync()
    {
        await CloseContextLockedAsync();
        await LaunchContextLockedAsync(headless: true);

        _page = _context!.Pages.FirstOrDefault() ?? await _context.NewPageAsync();
        await _page.GotoAsync(
            FloorplanUrl,
            new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
    }

    private async Task EnsureChromiumInstalledAsync(CancellationToken cancellationToken)
    {
        await _browserInstallGate.WaitAsync(cancellationToken);
        try
        {
            _playwright ??= await Playwright.CreateAsync();
            if (File.Exists(_playwright.Chromium.ExecutablePath))
            {
                _chromiumReady = true;
                return;
            }

            _loginMessage = "První spuštění: stahuji potřebný prohlížeč Chromium…";
            var exitCode = await Task.Run(
                () => Microsoft.Playwright.Program.Main(new[] { "install", "chromium" }),
                cancellationToken);

            if (exitCode != 0 || !File.Exists(_playwright.Chromium.ExecutablePath))
            {
                throw new InvalidOperationException(
                    "Instalace Chromium se nezdařila. Spusť aplikaci znovu po kontrole internetového připojení.");
            }

            _chromiumReady = true;
            _loginMessage = "Chromium je připravené. Otevírám přihlášení do MyMcD…";
        }
        finally
        {
            _browserInstallGate.Release();
        }
    }

    private async Task LaunchContextLockedAsync(bool headless)
    {
        _playwright ??= await Playwright.CreateAsync();
        if (!_chromiumReady && !File.Exists(_playwright.Chromium.ExecutablePath))
        {
            throw new InvalidOperationException("Prohlížeč Chromium není nainstalovaný.");
        }
        Directory.CreateDirectory(_profileDirectory);

        _context = await _playwright.Chromium.LaunchPersistentContextAsync(
            _profileDirectory,
            new BrowserTypeLaunchPersistentContextOptions
            {
                Headless = headless,
                AcceptDownloads = false
            });

        _contextClosed = false;
        _context.Close += (_, _) =>
        {
            _contextClosed = true;
            _page = null;
        };
    }

    private async Task CloseContextLockedAsync()
    {
        var oldContext = _context;
        _context = null;
        _page = null;
        _contextClosed = true;

        if (oldContext is not null)
        {
            try { await oldContext.CloseAsync(); }
            catch { }
        }
    }

    private static bool IsEmployeesJson(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.TryGetProperty("positionGroups", out var groups)
                   && groups.ValueKind == JsonValueKind.Array;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static int ExtractRestaurantId(string relativePath)
    {
        var parts = relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 5 && int.TryParse(parts[3], out var id) ? id : 400;
    }

    private static string TrimForError(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var compact = value.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return compact.Length <= 300 ? compact : compact[..300] + "...";
    }

    public async ValueTask DisposeAsync()
    {
        _monitorCts?.Cancel();
        await _gate.WaitAsync();
        try
        {
            await CloseContextLockedAsync();
            _playwright?.Dispose();
            _playwright = null;
        }
        finally
        {
            _gate.Release();
            _gate.Dispose();
            _browserInstallGate.Dispose();
            _monitorCts?.Dispose();
        }
    }
}

public sealed record SessionStatus(
    bool IsLoggedIn,
    string Message,
    bool HasSessionCookie);

public sealed class MyMcDAuthenticationException(string message)
    : Exception(message);

public sealed class MyMcDPermissionException(string message)
    : Exception(message);
