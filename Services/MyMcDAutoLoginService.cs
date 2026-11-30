using Microsoft.Extensions.Hosting;

namespace MyMcDShifts.Services;

public sealed class MyMcDAutoLoginService : IHostedService
{
    private readonly MyMcDSessionService _session;
    private readonly IConfiguration _configuration;
    private readonly IHostApplicationLifetime _applicationLifetime;
    private readonly ILogger<MyMcDAutoLoginService> _logger;
    private Task? _loginTask;

    public MyMcDAutoLoginService(
        MyMcDSessionService session,
        IConfiguration configuration,
        IHostApplicationLifetime applicationLifetime,
        ILogger<MyMcDAutoLoginService> logger)
    {
        _session = session;
        _configuration = configuration;
        _applicationLifetime = applicationLifetime;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var restaurantId = _configuration.GetValue<int>("RestaurantId", 400);

        // Do not block Kestrel startup while Chromium is downloaded on first run.
        // The local page can display the current preparation/login status meanwhile.
        _loginTask = StartLoginAsync(restaurantId, _applicationLifetime.ApplicationStopping);
        return Task.CompletedTask;
    }

    private async Task StartLoginAsync(int restaurantId, CancellationToken cancellationToken)
    {
        try
        {
            await _session.StartLoginFlowAsync(restaurantId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal application shutdown.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Nepodařilo se spustit přihlášení MyMcD.");
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_loginTask is null)
            return;

        try
        {
            await _loginTask.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Shutdown requested.
        }
    }
}
