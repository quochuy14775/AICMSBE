using Microsoft.AspNetCore.Identity;

namespace AIECMSApi.Models
{
    public class Role : IdentityRole<long>
    {
        public Role(string roleName) : base(roleName)
        {
        }
        public Role() : base()
        {
        }
        public virtual ICollection<UserRole> Users { get; set; } = new List<UserRole>();
    }
}
