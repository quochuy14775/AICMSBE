namespace AIECMSApi.DTOs.Requests.Academic
{
    public class LessonScheduleRequest
    {
        public long ScheduleId { get; set; }
        public List<long> LessonIds { get; set; } 
    }
    
    public class RemoveLessonRequest
    {
        public int ScheduleId { get; set; }
        public int LessonId { get; set; }
    }
}

