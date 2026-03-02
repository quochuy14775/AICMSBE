namespace AIECMSApi.DTOs.Responses.Teachers
{
    public class FilterOptionsResponse
    {
        public List<CourseOption> Courses { get; set; } = new();
        public List<RoomOption> Rooms { get; set; } = new();
    }

    public class CourseOption
    {
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public class RoomOption
    {
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }
}
