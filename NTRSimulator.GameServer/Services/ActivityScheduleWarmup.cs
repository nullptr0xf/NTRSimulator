using Microsoft.Extensions.Hosting;
using Serilog;

namespace NTRSimulator.GameServer.Services
{
    /// <summary>
    /// Builds the activity schedule once at startup so that <c>activity.json</c> is
    /// created on first run and the table can be validated from the log before a
    /// client ever connects.
    /// </summary>
    public sealed class ActivityScheduleWarmup(ActivityScheduleService schedule) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            try
            {
                schedule.Build();
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Activity schedule warmup failed");
            }

            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
