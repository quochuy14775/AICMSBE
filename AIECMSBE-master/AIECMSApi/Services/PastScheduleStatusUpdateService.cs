using AIECMSApi.Data;
using AIECMSApi.Models.Enums;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace AIECMSApi.Services
{
    /// <summary>
    /// Background service to update status for past schedules that may have been missed
    /// Runs daily to ensure all historical schedules have correct status
    /// </summary>
    public class PastScheduleStatusUpdateService : BackgroundService
    {
        private readonly IServiceScopeFactory _serviceScopeFactory;
        private readonly ILogger<PastScheduleStatusUpdateService> _logger;
        private readonly TimeSpan _updateInterval = TimeSpan.FromDays(1); // Update every 24 hours

        public PastScheduleStatusUpdateService(
            IServiceScopeFactory serviceScopeFactory,
            ILogger<PastScheduleStatusUpdateService> logger)
        {
            _serviceScopeFactory = serviceScopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Initial delay to avoid startup conflicts and let other services initialize first
            await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await UpdatePastScheduleStatuses();
                    await Task.Delay(_updateInterval, stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error occurred while updating past schedule statuses");
                    // Wait longer if there's an error to prevent rapid retries
                    await Task.Delay(TimeSpan.FromHours(6), stoppingToken);
                }
            }
        }

        private async Task UpdatePastScheduleStatuses()
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            try
            {
                var currentDateTime = DateTime.UtcNow.AddHours(7); // UTC+7 for local timezone
                var yesterdayDate = currentDateTime.Date.AddDays(-1); // Yesterday's date
                
                _logger.LogInformation("Starting past schedule status update for schedules before {Date} at {DateTime}", 
                    currentDateTime.Date, currentDateTime);

                // Use optimized raw SQL with proper isolation level for maximum performance and safety
                using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);

                try
                {
                    // Update to NotYet status - past schedules that haven't started yet (edge case but possible)
                    var notYetCount = await dbContext.Database.ExecuteSqlRawAsync(@"
                        UPDATE s SET 
                            Status = {0}, 
                            UpdatedAt = {1}
                        FROM Schedules s WITH (UPDLOCK, READPAST)
                        WHERE s.ClassDate < {2}
                        AND s.Status != {0}
                        AND CAST(CAST(s.ClassDate AS DATE) AS DATETIME) + CAST(s.StartTime AS DATETIME) - CAST('00:00:00' AS DATETIME) > {1}
                        AND s.IsDeleted = 0",
                        (int)ScheduleStatus.NotYet,
                        currentDateTime,
                        currentDateTime.Date);

                    // Update to Started status - past schedules that were in progress but never updated
                    var startedCount = await dbContext.Database.ExecuteSqlRawAsync(@"
                        UPDATE s SET 
                            Status = {0}, 
                            UpdatedAt = {1}
                        FROM Schedules s WITH (UPDLOCK, READPAST)
                        WHERE s.ClassDate < {2}
                        AND s.Status != {0}
                        AND CAST(CAST(s.ClassDate AS DATE) AS DATETIME) + CAST(s.StartTime AS DATETIME) - CAST('00:00:00' AS DATETIME) <= {1}
                        AND CAST(CAST(s.ClassDate AS DATE) AS DATETIME) + CAST(s.EndTime AS DATETIME) - CAST('00:00:00' AS DATETIME) > {1}
                        AND s.IsDeleted = 0",
                        (int)ScheduleStatus.Started,
                        currentDateTime,
                        currentDateTime.Date);

                    // Update to Ended status - past schedules that have finished (most common case)
                    var endedCount = await dbContext.Database.ExecuteSqlRawAsync(@"
                        UPDATE s SET 
                            Status = {0}, 
                            UpdatedAt = {1}
                        FROM Schedules s WITH (UPDLOCK, READPAST)
                        WHERE s.ClassDate < {2}
                        AND s.Status != {0}
                        AND CAST(CAST(s.ClassDate AS DATE) AS DATETIME) + CAST(s.EndTime AS DATETIME) - CAST('00:00:00' AS DATETIME) <= {1}
                        AND s.IsDeleted = 0",
                        (int)ScheduleStatus.Ended,
                        currentDateTime,
                        currentDateTime.Date);

                    await transaction.CommitAsync();

                    if (notYetCount > 0 || startedCount > 0 || endedCount > 0)
                    {
                        _logger.LogInformation(
                            "Past schedule statuses updated successfully at {DateTime}. " +
                            "NotYet: {NotYet}, Started: {Started}, Ended: {Ended}. " +
                            "Total updated: {Total}",
                            currentDateTime, notYetCount, startedCount, endedCount,
                            notYetCount + startedCount + endedCount);
                    }
                    else
                    {
                        _logger.LogDebug("No past schedule status updates needed at {DateTime}", currentDateTime);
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
                _logger.LogError(ex, "Failed to update past schedule statuses");
                throw;
            }
        }
    }
}
