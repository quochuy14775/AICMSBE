using AIECMSApi.Data;
using AIECMSApi.Models.Enums;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace AIECMSApi.Services
{
    /// <summary>
    /// One-time service to initialize status for all existing schedules and courses
    /// </summary>
    public class StatusInitializationService : IHostedService
    {
        private readonly IServiceScopeFactory _serviceScopeFactory;
        private readonly ILogger<StatusInitializationService> _logger;

        public StatusInitializationService(
            IServiceScopeFactory serviceScopeFactory,
            ILogger<StatusInitializationService> logger)
        {
            _serviceScopeFactory = serviceScopeFactory;
            _logger = logger;
        }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            // Run initialization after a short delay to ensure database is ready
            _ = Task.Run(async () =>
            {
                await Task.Delay(TimeSpan.FromSeconds(15), cancellationToken);
                await InitializeAllStatuses();
            }, cancellationToken);
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        private async Task InitializeAllStatuses()
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            try
            {
                var currentDateTime = DateTime.UtcNow.AddHours(7); // UTC+7 for local timezone
                
                _logger.LogInformation("Starting status initialization for all schedules and courses at {DateTime}", currentDateTime);

                using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);

                try
                {
                    // === INITIALIZE ALL SCHEDULE STATUSES ===
                    
                    // Update to NotYet status - schedules that haven't started yet
                    var scheduleNotYetCount = await dbContext.Database.ExecuteSqlRawAsync(@"
                        UPDATE s SET 
                            Status = {0}, 
                            UpdatedAt = {1}
                        FROM Schedules s
                        WHERE CAST(CAST(s.ClassDate AS DATE) AS DATETIME) + CAST(s.StartTime AS DATETIME) - CAST('00:00:00' AS DATETIME) > {1}
                        AND s.IsDeleted = 0",
                        (int)ScheduleStatus.NotYet,
                        currentDateTime);

                    // Update to Started status - schedules currently in progress
                    var scheduleStartedCount = await dbContext.Database.ExecuteSqlRawAsync(@"
                        UPDATE s SET 
                            Status = {0}, 
                            UpdatedAt = {1}
                        FROM Schedules s
                        WHERE CAST(CAST(s.ClassDate AS DATE) AS DATETIME) + CAST(s.StartTime AS DATETIME) - CAST('00:00:00' AS DATETIME) <= {1}
                        AND CAST(CAST(s.ClassDate AS DATE) AS DATETIME) + CAST(s.EndTime AS DATETIME) - CAST('00:00:00' AS DATETIME) > {1}
                        AND s.IsDeleted = 0",
                        (int)ScheduleStatus.Started,
                        currentDateTime);

                    // Update to Ended status - schedules that have finished
                    var scheduleEndedCount = await dbContext.Database.ExecuteSqlRawAsync(@"
                        UPDATE s SET 
                            Status = {0}, 
                            UpdatedAt = {1}
                        FROM Schedules s
                        WHERE CAST(CAST(s.ClassDate AS DATE) AS DATETIME) + CAST(s.EndTime AS DATETIME) - CAST('00:00:00' AS DATETIME) <= {1}
                        AND s.IsDeleted = 0",
                        (int)ScheduleStatus.Ended,
                        currentDateTime);

                    // === INITIALIZE ALL COURSE STATUSES ===
                    
                    // Update to NotYet status - courses that haven't started yet
                    var courseNotYetCount = await dbContext.Database.ExecuteSqlRawAsync(@"
                        UPDATE c SET 
                            Status = {0}, 
                            UpdatedAt = {1}
                        FROM Courses c
                        WHERE c.StartDate > {1}
                        AND c.IsDeleted = 0",
                        (int)CourseStatus.NotYet,
                        currentDateTime);

                    // Update to Started status - courses currently in progress
                    var courseStartedCount = await dbContext.Database.ExecuteSqlRawAsync(@"
                        UPDATE c SET 
                            Status = {0}, 
                            UpdatedAt = {1}
                        FROM Courses c
                        WHERE c.StartDate <= {1}
                        AND c.EndDate > {1}
                        AND c.IsDeleted = 0",
                        (int)CourseStatus.Started,
                        currentDateTime);

                    // Update to Ended status - courses that have finished
                    var courseEndedCount = await dbContext.Database.ExecuteSqlRawAsync(@"
                        UPDATE c SET 
                            Status = {0}, 
                            UpdatedAt = {1}
                        FROM Courses c
                        WHERE c.EndDate <= {1}
                        AND c.IsDeleted = 0",
                        (int)CourseStatus.Ended,
                        currentDateTime);

                    await transaction.CommitAsync();

                    _logger.LogInformation(
                        "Status initialization completed successfully at {DateTime}. " +
                        "Schedules - NotYet: {ScheduleNotYet}, Started: {ScheduleStarted}, Ended: {ScheduleEnded}. " +
                        "Courses - NotYet: {CourseNotYet}, Started: {CourseStarted}, Ended: {CourseEnded}",
                        currentDateTime, 
                        scheduleNotYetCount, scheduleStartedCount, scheduleEndedCount,
                        courseNotYetCount, courseStartedCount, courseEndedCount);
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    _logger.LogError(ex, "Failed to initialize statuses, transaction rolled back");
                    throw;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to initialize all statuses");
            }
        }
    }
}
