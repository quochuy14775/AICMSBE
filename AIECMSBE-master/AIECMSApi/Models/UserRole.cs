using Microsoft.AspNetCore.Identity;

namespace AIECMSApi.Models
{
    public class UserRole : IdentityUserRole<long>
    {
        //public override long UserId { get; set; }

        public virtual User User { get; set; }

        //public override long RoleId { get; set; }

        public virtual Role Role { get; set; }
    }
}
