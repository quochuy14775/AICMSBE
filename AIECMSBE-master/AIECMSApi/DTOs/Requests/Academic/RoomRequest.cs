using System.ComponentModel.DataAnnotations;

namespace AIECMSApi.DTOs.Requests.Academic
{
    public class RoomRequest
    {
        [Required]
        [StringLength(100)]
        public required string Name { get; set; }

        [StringLength(100)]
        public required string Location { get; set; }

        [Required]
        public required int Capacity { get; set; }

        [StringLength(500)]
        public required string Description { get; set; }

        public bool IsActive { get; set; }
        [StringLength(50)]
        public string? AttendanceCode { get; set; }
    }
}
