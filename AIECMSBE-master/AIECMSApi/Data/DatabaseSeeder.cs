using AIECMSApi.Models;
using Microsoft.AspNetCore.Identity;

namespace AIECMSApi.Data
{
    public class DatabaseSeeder
    {
        private readonly ApplicationDbContext _context;
        private readonly RoleManager<Role> _roleManager;
        private readonly UserManager<User> _userManager;
        private readonly ILogger<DatabaseSeeder> _logger;
        private readonly IConfiguration _configuration;

        public DatabaseSeeder(
            ApplicationDbContext context,
            RoleManager<Role> roleManager,
            UserManager<User> userManager,
            ILogger<DatabaseSeeder> logger,
            IConfiguration configuration)
        {
            _context = context;
            _roleManager = roleManager;
            _userManager = userManager;
            _logger = logger;
            _configuration = configuration;
        }

        public async Task SeedAsync()
        {
            try
            {
                _logger.LogInformation("Starting database seeding...");

                // Ensure database is created
                await _context.Database.EnsureCreatedAsync();

                // Seed roles
                await SeedRolesAsync();

                // Seed admin user if not exists
                await SeedAdminUserAsync();

                _logger.LogInformation("Database seeding completed successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while seeding the database.");
                throw;
            }
        }

        private async Task SeedRolesAsync()
        {
            var roles = new[]
            {
                nameof(RoleIds.Admin),
                nameof(RoleIds.Academic),
                nameof(RoleIds.Teacher),
                nameof(RoleIds.Student), 
                nameof(RoleIds.Parent)
            };

            foreach (var roleName in roles)
            {
                if (!await _roleManager.RoleExistsAsync(roleName))
                {
                    var role = new Role(roleName);
                    var result = await _roleManager.CreateAsync(role);
                    
                    if (result.Succeeded)
                    {
                        _logger.LogInformation("Created role: {RoleName}", roleName);
                    }
                    else
                    {
                        _logger.LogError("Failed to create role {RoleName}: {Errors}", 
                            roleName, string.Join(", ", result.Errors.Select(e => e.Description)));
                    }
                }
                else
                {
                    _logger.LogInformation("Role {RoleName} already exists", roleName);
                }
            }
        }

        private async Task SeedAdminUserAsync()
        {
            var adminAccount = _configuration.GetSection("DefaultAccount");
            var adminEmail = Environment.GetEnvironmentVariable("AdminEmail") ?? adminAccount["AdminEmail"];
            var adminUsername = Environment.GetEnvironmentVariable("AdminUsername") ?? adminAccount["AdminUsername"];
            var adminPassword = Environment.GetEnvironmentVariable("AdminPassword") ?? adminAccount["AdminPassword"];
            if (string.IsNullOrEmpty(adminEmail) || string.IsNullOrEmpty(adminUsername) || string.IsNullOrEmpty(adminPassword))
            {
                _logger.LogWarning("Admin is not set in environment variables. Skipping admin user creation.");
                return;
            }
            var adminUser = await _userManager.FindByEmailAsync(adminEmail);

            if (adminUser == null)
            {
                var admin = new AcademicManager
                {
                    UserName = adminUsername,
                    Email = adminEmail,
                    FullName = "System Administrator",
                    EmailConfirmed = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                var result = await _userManager.CreateAsync(admin, adminPassword);
                if (result.Succeeded)
                {
                    await _userManager.AddToRoleAsync(admin, nameof(RoleIds.Admin));
                    admin.LockoutEnabled = false;
                    await _userManager.UpdateAsync(admin);
                    _logger.LogInformation("Created admin user: {Email}", adminEmail);
                }
                else
                {
                    _logger.LogError("Failed to create admin user: {Errors}", 
                        string.Join(", ", result.Errors.Select(e => e.Description)));
                }
            }
            else
            {
                _logger.LogInformation("Admin user already exists: {Email}", adminEmail);
            }
        }
    }
} 