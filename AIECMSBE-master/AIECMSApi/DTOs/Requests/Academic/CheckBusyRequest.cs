namespace AIECMSApi.DTOs.Requests.Academic;

public class CheckBusyRequest
{
    public DateTime ClassDate { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public long TeacherId { get; set; }
}