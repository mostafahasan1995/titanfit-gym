using Gym.Api.Updates;
using Gym.Infrastructure.Services;
using Microsoft.Extensions.Options;

namespace Gym.Api.Messages;

/// <summary>
/// The messages in the background: every few seconds the automatic messages that are due go into the queue and the queue is
/// sent (<see cref="SmsRuleService"/>, <see cref="SmsQueue"/>). Nothing else waits for it. Turned off with
/// <c>Messages:WorkerEnabled = false</c> (tests); while an update is tried it rests, like every other write.
/// </summary>
internal sealed class SmsWorker(IServiceScopeFactory scopes, IOptions<SmsOptions> options, UpdateHold hold, ILogger<SmsWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.WorkerEnabled)
        {
            return;
        }

        try
        {
            await Task.Delay(options.Value.StartupDelay, stoppingToken);
            using var timer = new PeriodicTimer(options.Value.Interval);
            do
            {
                if (!hold.IsHeld())
                {
                    await RunAsync(stoppingToken);
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    private async Task RunAsync(CancellationToken stoppingToken)
    {
        await TryAsync("automatic messages", services => services.GetRequiredService<SmsRuleService>().RunDueAsync(stoppingToken));
        await TryAsync("queue", services => services.GetRequiredService<SmsQueue>().RunAsync(stoppingToken));
    }

    private async Task TryAsync(string what, Func<IServiceProvider, Task> run)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await run(scope.ServiceProvider);
        }
#pragma warning disable CA1031 // The worker must keep running after any error; it is logged (the calls never pass an address on).
        catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
        {
            logger.LogError(ex, "The messages ({What}) failed; the next run tries again.", what);
        }
    }
}
