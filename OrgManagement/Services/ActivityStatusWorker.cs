using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace OrgManagement.Services
{
    public class ActivityStatusWorker : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<ActivityStatusWorker> _logger;

        public ActivityStatusWorker(
            IServiceScopeFactory scopeFactory,
            ILogger<ActivityStatusWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(
            CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();

                    var statusService = scope.ServiceProvider
                        .GetRequiredService<ActivityStatusService>();

                    await statusService.UpdateStatusesAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex,
                        "Failed to update activity statuses.");
                }

                await Task.Delay(
                    TimeSpan.FromSeconds(30),
                    stoppingToken);
            }
        }
    }
}