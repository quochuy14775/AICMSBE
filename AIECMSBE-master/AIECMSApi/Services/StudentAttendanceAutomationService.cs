using AIECMSApi.Data;
using AIECMSApi.Models;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace AIECMSApi.Services
{
    public class StudentAttendanceAutomationService : BackgroundService
    {
        private readonly IServiceScopeFactory _serviceScopeFactory;
        private readonly ILogger<StudentAttendanceAutomationService> _logger;
        private readonly TimeSpan _currentDayUpdateInterval = TimeSpan.FromMinutes(1); // Update every 1 minute for current day
        private readonly TimeSpan _historicalUpdateInterval = TimeSpan.FromDays(1); // Update every 1 day for historical data
        private DateTime _lastHistoricalUpdate = DateTime.MinValue;

        public StudentAttendanceAutomationService(
            IServiceScopeFactory serviceScopeFactory,
            ILogger<StudentAttendanceAutomationService> logger)
        {
            _serviceScopeFactory = serviceScopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Initial delay to avoid startup conflicts
            await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var currentDateTime = DateTime.UtcNow.AddHours(7);
                    
                    // Always check current day schedules (every 1 minute)
                    await ProcessCurrentDayAbsentStudents(currentDateTime);

                    // Check if we need to process historical data (every 24 hours)
                    if (currentDateTime.Date > _lastHistoricalUpdate.Date)
                    {
                        await ProcessHistoricalAbsentStudents(currentDateTime);
                        _lastHistoricalUpdate = currentDateTime;
                    }

                    await Task.Delay(_currentDayUpdateInterval, stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error occurred while processing student attendance automation");
                    // Wait longer if there's an error to prevent rapid retries
                    await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
                }
            }
        }

        private async Task ProcessCurrentDayAbsentStudents(DateTime currentDateTime)
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            try
            {
                var currentDate = currentDateTime.Date;

                // Use optimized raw SQL with proper isolation level for maximum performance and safety
                using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);

                try
                {
                    // Find schedules for current day that have ended but don't have student attendance records
                    // We need to get all enrolled students for schedules that have ended
                    var absentStudentsCount = await dbContext.Database.ExecuteSqlRawAsync(@"
                        INSERT INTO StudentAttendances (StudentId, ScheduleId, AttendanceTime, IsPresent, VerificationMethod, CreatedAt)
                        SELECT 
                            e.StudentId,
                            s.Id,
                            CAST(CAST(s.ClassDate AS DATE) AS DATETIME) + CAST(s.EndTime AS DATETIME) - CAST('00:00:00' AS DATETIME),
                            0,
                            'Auto-Absent',
                            {0}
                        FROM Schedules s WITH (READPAST)
                        INNER JOIN Enrollments e ON e.CourseId = s.CourseId
                        WHERE s.ClassDate = {1}
                        AND CAST(CAST(s.ClassDate AS DATE) AS DATETIME) + CAST(s.EndTime AS DATETIME) - CAST('00:00:00' AS DATETIME) < {0}
                        AND s.IsDeleted = 0
                        AND s.IsActive = 1
                        AND e.IsActive = 1
                        AND NOT EXISTS (
                            SELECT 1 
                            FROM StudentAttendances sa 
                            WHERE sa.ScheduleId = s.Id AND sa.StudentId = e.StudentId
                        )",
                        currentDateTime,
                        currentDate);

                    await transaction.CommitAsync();

                    if (absentStudentsCount > 0)
                    {
                        _logger.LogInformation("Created absent student attendance records for current day at {DateTime}. Students: {StudentCount}", 
                            currentDateTime, absentStudentsCount);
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
                _logger.LogError(ex, "Failed to process current day absent students");
                throw;
            }
        }

        private async Task ProcessHistoricalAbsentStudents(DateTime currentDateTime)
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            try
            {
                var yesterdayDate = currentDateTime.Date.AddDays(-1);
                var startDate = yesterdayDate.AddDays(-30); // Process last 30 days to catch any missed records

                // Use optimized raw SQL with proper isolation level for maximum performance and safety
                using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);

                try
                {
                    // Find historical schedules that have ended but don't have student attendance records
                    var historicalAbsentStudentsCount = await dbContext.Database.ExecuteSqlRawAsync(@"
                        INSERT INTO StudentAttendances (StudentId, ScheduleId, AttendanceTime, IsPresent, VerificationMethod, CreatedAt)
                        SELECT 
                            e.StudentId,
                            s.Id,
                            CAST(CAST(s.ClassDate AS DATE) AS DATETIME) + CAST(s.EndTime AS DATETIME) - CAST('00:00:00' AS DATETIME),
                            0,
                            'Auto-Absent',
                            {0}
                        FROM Schedules s WITH (READPAST)
                        INNER JOIN Enrollments e ON e.CourseId = s.CourseId
                        WHERE s.ClassDate >= {1}
                        AND s.ClassDate <= {2}
                        AND CAST(CAST(s.ClassDate AS DATE) AS DATETIME) + CAST(s.EndTime AS DATETIME) - CAST('00:00:00' AS DATETIME) < {0}
                        AND s.IsDeleted = 0
                        AND s.IsActive = 1
                        AND e.IsActive = 1
                        AND NOT EXISTS (
                            SELECT 1 
                            FROM StudentAttendances sa 
                            WHERE sa.ScheduleId = s.Id AND sa.StudentId = e.StudentId
                        )",
                        currentDateTime,
                        startDate,
                        yesterdayDate);

                    await transaction.CommitAsync();

                    if (historicalAbsentStudentsCount > 0)
                    {
                        _logger.LogInformation("Created absent student attendance records for historical data at {DateTime}. Students: {StudentCount}", 
                            currentDateTime, historicalAbsentStudentsCount);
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
                _logger.LogError(ex, "Failed to process historical absent students");
                throw;
            }
        }
    }
}
