using AIECMSApi.DTOs.Requests.Academic;
using AIECMSApi.Helpers;
using AIECMSApi.Models;
using AIECMSApi.Models.Enums;
using AIECMSApi.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Scaffolding;

namespace AIECMSApi.Extensions
{
    public static class ScheduleExtensions
    {
        
        public static async Task<(bool Success, string? Value)> CheckCreateScheduleRuleAsync(
            this CreateScheduleRequest model,
            IRepository<Schedule> scheduleRepository,
            long? courseId)
        {
            // Kiểm tra ClassDate trùng nhau và trùng Start và End time
            var classDateGroups = model.ClassDates.GroupBy(x => x.ClassDate);
            foreach (var group in classDateGroups)
            {
                if (group.Count() > 1)
                {
                    var timeRanges = group.Select(x => new { x.StartTime, x.EndTime }).ToList();
                    for (int i = 0; i < timeRanges.Count; i++)
                    {
                        for (int j = i + 1; j < timeRanges.Count; j++)
                        {
                            if (timeRanges[i].StartTime == timeRanges[j].StartTime && timeRanges[i].EndTime == timeRanges[j].EndTime)
                            {
                                return (false, $"Duplicate class times on {group.Key:yyyy-MM-dd} with the same start and end times.");
                            }
                        }
                    }
                }
            }

            // Query các lịch đã tạo của course này và kiểm tra trùng lịch
            if (courseId.HasValue)
            {
                var existingSchedules = await scheduleRepository.Query()
                    .Where(s => s.CourseId == courseId.Value && !s.IsDeleted)
                    .ToListAsync();

                foreach (var newClassDate in model.ClassDates)
                {
                    var conflict = existingSchedules.Any(s =>
                        s.ClassDate.Date == newClassDate.ClassDate.Date &&
                        s.StartTime == newClassDate.StartTime &&
                        s.EndTime == newClassDate.EndTime
                    );
                    if (conflict)
                    {
                        return (false, $"Schedule conflict: The course already has a schedule on {newClassDate.ClassDate:yyyy-MM-dd} from {newClassDate.StartTime} to {newClassDate.EndTime}.");
                    }
                }
            }

            return (true, null);
        }

        public static List<Schedule> GetSchedule(this CreateScheduleRequest model)
        {
            
            var schedules = new List<Schedule>();
            foreach (var classDate in model.ClassDates)
            {
                var schedule = new Schedule
                {
                    RoomId = classDate.RoomId,
                    TeacherId = model.TeacherId,
                    SubTeacherId = classDate.SubTeacherId,
                    IsActive = model.IsActive,
                    ClassDate = classDate.ClassDate,
                    StartTime = classDate.StartTime,
                    EndTime = classDate.EndTime,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };
                
                // Set initial status based on calculated status
                schedule.Status = StatusHelper.GetInitialScheduleStatus(schedule.ClassDate, schedule.StartTime, schedule.EndTime);
                schedules.Add(schedule);
            }
            return schedules;
        }

        public static void ToEntity(this UpdateScheduleRequest model, Schedule entity)
        {
            entity.SubTeacherId = model.SubTeacherId;
            entity.ClassDate = model.ClassDate;
            entity.RoomId = model.RoomId;
            entity.StartTime = model.StartTime;
            entity.EndTime = model.EndTime;
            entity.IsActive = model.IsActive;
            entity.UpdatedAt = DateTime.UtcNow;
        }

        public static async Task<(bool Success, string? Value)> CheckBusinessRuleAsync(
            long scheduleId,
            IRepository<Schedule> scheduleRepository)
        {
            var schedule = await scheduleRepository.Query()
                .FirstOrDefaultAsync(s => s.Id == scheduleId && !s.IsDeleted);
            if (schedule == null)
            {
                return (false, "Schedule not found.");
            }

            // Check if schedule is currently in progress using real-time calculation
            var realTimeStatus = StatusHelper.CalculateScheduleStatus(schedule);
            if (realTimeStatus == ScheduleStatus.Started)
            {
                return (false, "This schedule is currently ongoing and cannot be updated or deleted.");
            }
            
            // Also check if schedule has already ended
            if (realTimeStatus == ScheduleStatus.Ended)
            {
                return (false, "This schedule has already ended and cannot be updated or deleted.");
            }
            
            return (true, null);
        }
    }
}