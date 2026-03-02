using System.ComponentModel.DataAnnotations;

namespace AIECMSApi.DTOs.Requests.Academic
{
    public class ScheduleRequest
    {
        public required long TeacherId {get; set; } 
       
        public bool IsActive { get; set; } 
    }

    public class ClassDateTime
    {
        public ClassDateTime() { }
        public long RoomId { get; set; }
        
        public long? SubTeacherId { get; set; }
        public required DateTime ClassDate { get; set; }
        public required TimeSpan StartTime { get; set; }
        public required TimeSpan EndTime { get; set; }
    }
    public class CreateScheduleRequest : ScheduleRequest
    {
        [Required]
        public required List<ClassDateTime> ClassDates { get; set; } 
        public CreateScheduleRequest(List<ClassDateTime> classDates)
        {
            ClassDates = classDates;
        }

        
    }
    public class UpdateScheduleRequest : ScheduleRequest

    {
        public long SubTeacherId { get; set; }
        public DateTime ClassDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public long RoomId { get; set; }
    }
}