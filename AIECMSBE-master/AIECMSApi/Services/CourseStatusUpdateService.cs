using AIECMSApi.Data;
using AIECMSApi.Models.Enums;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace AIECMSApi.Services
{
    public class CourseStatusUpdateService : BackgroundService
    {
        private readonly IServiceScopeFactory _serviceScopeFactory;
        private readonly ILogger<CourseStatusUpdateService> _logger;
        private readonly TimeSpan _updateInterval = TimeSpan.FromMinutes(30); // Update every 30 minutes for courses

        public CourseStatusUpdateService(
            IServiceScopeFactory serviceScopeFactory,
            ILogger<CourseStatusUpdateService> logger)
        {
            _serviceScopeFactory = serviceScopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Initial delay to avoid startup conflicts
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await UpdateCourseStatuses();
                    await Task.Delay(_updateInterval, stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error occurred while updating course statuses");
                    // Wait longer if there's an error to prevent rapid retries
                    await Task.Delay(TimeSpan.FromMinutes(10), stoppingToken);
                }
            }
        }

        private async Task UpdateCourseStatuses()
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            try
            {
                var currentDateTime = DateTime.UtcNow.AddHours(7);

                // Use optimized raw SQL with proper isolation level for maximum performance and safety
                using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);

                try
                {
                    // Update to NotYet status - courses that haven't started yet
                    var notYetCount = await dbContext.Database.ExecuteSqlRawAsync(@"
                        UPDATE c SET 
                            Status = {0}, 
                            UpdatedAt = {1}
                        FROM Courses c WITH (UPDLOCK, READPAST)
                        WHERE c.Status != {0}
                        AND c.StartDate > {1}
                        AND c.IsDeleted = 0",
                        (int)CourseStatus.NotYet,
                        currentDateTime);

                    // Update to Started status - courses currently in progress
                    var startedCount = await dbContext.Database.ExecuteSqlRawAsync(@"
                        UPDATE c SET 
                            Status = {0}, 
                            UpdatedAt = {1}
                        FROM Courses c WITH (UPDLOCK, READPAST)
                        WHERE c.Status != {0}
                        AND c.StartDate <= {1}
                        AND c.EndDate > {1}
                        AND c.IsDeleted = 0",
                        (int)CourseStatus.Started,
                        currentDateTime);

                    // Update to Ended status - courses that have finished
                    var endedCount = await dbContext.Database.ExecuteSqlRawAsync(@"
                        UPDATE c SET 
                            Status = {0}, 
                            UpdatedAt = {1}
                        FROM Courses c WITH (UPDLOCK, READPAST)
                        WHERE c.Status != {0}
                        AND c.EndDate <= {1}
                        AND c.IsDeleted = 0",
                        (int)CourseStatus.Ended,
                        currentDateTime);

                    await transaction.CommitAsync();

                    if (notYetCount > 0 || startedCount > 0 || endedCount > 0)
                    {
                        _logger.LogInformation("Course statuses updated successfully at {DateTime}. NotYet: {NotYet}, Started: {Started}, Ended: {Ended}", 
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
                _logger.LogError(ex, "Failed to update course statuses");
                throw;
            }
        }
    }
}
