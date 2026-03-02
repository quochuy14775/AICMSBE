using AIECMSApi.Models;

namespace AIECMSApi.DTOs.Responses.Academic
{
    public class RoomResponse
    {
        public long Id { get; set; }
        public string Name { get; set; }
        public int Capacity { get; set; }
        public bool IsActive { get; set; }
        public string? AttendanceCode { get; set; }

        public RoomResponse(Room room)
        {
            Id = room.Id;
            Name = room.Name;
            Capacity = room.Capacity;
            IsActive = room.IsActive;
            AttendanceCode = room.AttendanceCode;
        }
    }

    public class RoomDetailResponse
    {
        public long Id { get; set; }
        public string Name { get; set; }
        public string Location { get; set; }
        public int Capacity { get; set; }
        public string Description { get; set; }
        public bool IsDeleted { get; set; }
        public bool IsActive { get; set; }
        public string? AttendanceCode { get; set; }

        public RoomDetailResponse(Room room)
        {
            Id = room.Id;
            Name = room.Name;
            Location = room.Location;
            Capacity = room.Capacity;
            Description = room.Description;
            IsDeleted = room.IsDeleted;
            IsActive = room.IsActive;
            AttendanceCode = room.AttendanceCode;
        }
    }
}
