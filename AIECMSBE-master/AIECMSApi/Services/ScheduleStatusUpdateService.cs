using AIECMSApi.Data;
using AIECMSApi.Models.Enums;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace AIECMSApi.Services
{
    public class ScheduleStatusUpdateService : BackgroundService
    {
        private readonly IServiceScopeFactory _serviceScopeFactory;
        private readonly ILogger<ScheduleStatusUpdateService> _logger;
        private readonly TimeSpan _updateInterval = TimeSpan.FromSeconds(30); // Update every 30 seconds for high accuracy

        public ScheduleStatusUpdateService(
            IServiceScopeFactory serviceScopeFactory,
            ILogger<ScheduleStatusUpdateService> logger)
        {
            _serviceScopeFactory = serviceScopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Initial delay to avoid startup conflicts
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await UpdateScheduleStatuses();
                    await Task.Delay(_updateInterval, stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error occurred while updating schedule statuses");
                    // Wait longer if there's an error to prevent rapid retries
                    await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
                }
            }
        }

        private async Task UpdateScheduleStatuses()
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            try
            {
                var currentDateTime = DateTime.UtcNow.AddHours(7);
                var currentDate = currentDateTime.Date;
                var tomorrowDate = currentDate.AddDays(1);

                // Use optimized raw SQL with proper isolation level for maximum performance and safety
                using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);

                try
                {
                    // Update schedules for today and tomorrow only to minimize lock time
                    // Update to NotYet status - schedules that haven't started yet
                    var notYetCount = await dbContext.Database.ExecuteSqlRawAsync(@"
                        UPDATE s SET 
                            Status = {0}, 
                            UpdatedAt = {1}
                        FROM Schedules s WITH (UPDLOCK, READPAST)
                        WHERE s.ClassDate >= {2} 
                        AND s.ClassDate <= {3}
                        AND s.Status != {0}
                        AND CAST(CAST(s.ClassDate AS DATE) AS DATETIME) + CAST(s.StartTime AS DATETIME) - CAST('00:00:00' AS DATETIME) > {1}
                        AND s.IsDeleted = 0",
                        (int)ScheduleStatus.NotYet,
                        currentDateTime,
                        currentDate,
                        tomorrowDate);

                    // Update to Started status - schedules currently in progress
                    var startedCount = await dbContext.Database.ExecuteSqlRawAsync(@"
                        UPDATE s SET 
                            Status = {0}, 
                            UpdatedAt = {1}
                        FROM Schedules s WITH (UPDLOCK, READPAST)
                        WHERE s.ClassDate >= {2} 
                        AND s.ClassDate <= {3}
                        AND s.Status != {0}
                        AND CAST(CAST(s.ClassDate AS DATE) AS DATETIME) + CAST(s.StartTime AS DATETIME) - CAST('00:00:00' AS DATETIME) <= {1}
                        AND CAST(CAST(s.ClassDate AS DATE) AS DATETIME) + CAST(s.EndTime AS DATETIME) - CAST('00:00:00' AS DATETIME) > {1}
                        AND s.IsDeleted = 0",
                        (int)ScheduleStatus.Started,
                        currentDateTime,
                        currentDate,
                        tomorrowDate);

                    // Update to Ended status - schedules that have finished
                    var endedCount = await dbContext.Database.ExecuteSqlRawAsync(@"
                        UPDATE s SET 
                            Status = {0}, 
                            UpdatedAt = {1}
                        FROM Schedules s WITH (UPDLOCK, READPAST)
                        WHERE s.ClassDate >= {2} 
                        AND s.ClassDate <= {3}
                        AND s.Status != {0}
                        AND CAST(CAST(s.ClassDate AS DATE) AS DATETIME) + CAST(s.EndTime AS DATETIME) - CAST('00:00:00' AS DATETIME) <= {1}
                        AND s.IsDeleted = 0",
                        (int)ScheduleStatus.Ended,
                        currentDateTime,
                        currentDate,
                        tomorrowDate);

                    await transaction.CommitAsync();

                    if (notYetCount > 0 || startedCount > 0 || endedCount > 0)
                    {
                        _logger.LogInformation("Schedule statuses updated successfully at {DateTime}. NotYet: {NotYet}, Started: {Started}, Ended: {Ended}", 
                            currentDateTime, notYetCount, startedCount, endedCount);
                    }
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to update schedule statuses");
                throw;
            }
        }
    }
}
