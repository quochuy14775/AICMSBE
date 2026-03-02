using AIECMSApi.DTOs.Requests.Users;
using AIECMSApi.DTOs.Responses;
using AIECMSApi.DTOs.Responses.Users;
using AIECMSApi.Extensions;
using AIECMSApi.Models;
using AIECMSApi.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

namespace AIECMSApi.Controllers.Accounts
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class UserController : Controller
    {
        private readonly UserManager<User> _userManager;
        private readonly IRepository<Role> _roleRepository;
        private readonly IRepository<Curriculum> _curriculumRepository;
        private readonly IRepository<FaceData> _faceDataRepository;
        private readonly IConfiguration _configuration;

        public UserController(UserManager<User> userManager, IRepository<Role> roleRepository, IRepository<FaceData> faceDataRepository, IRepository<Curriculum> curriculumRepository, IConfiguration configuration)
        {
            _userManager = userManager;
            _roleRepository = roleRepository;
            _curriculumRepository = curriculumRepository;
            _faceDataRepository = faceDataRepository;
            _configuration = configuration;
        }

        [Authorize(Roles = $"{nameof(RoleIds.Admin)},{nameof(RoleIds.Academic)}")]
        [HttpGet]
        public async Task<IActionResult> Get(ODataQueryOptions<User> queryOptions, string role = "")
        {
            var currentUserRoles = User.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value).ToList();
            var isAdmin = currentUserRoles.Contains(nameof(RoleIds.Admin));
            var isAcademic = currentUserRoles.Contains(nameof(RoleIds.Academic));

            var queryable = _userManager.Users
                .Include(u => u.UserRoles)
                .Where(u => !u.LockoutEnabled) // Exclude locked out users
                .AsQueryable();

            // If Academic user, filter to only show Teacher and Student users
            if (isAcademic && !isAdmin)
            {
                var teacherStudentRoleIds = new[] { RoleIds.Teacher, RoleIds.Student };
                queryable = queryable.Where(u => u.UserRoles.Any(ur => teacherStudentRoleIds.Contains(ur.RoleId)));
            }

            // Filter by role if specified
            if (!string.IsNullOrEmpty(role))
            {
                var loweredRole = role.ToLower();
                var matchingRoleIds = await _roleRepository.Query()
                    .Where(r => r.Name.ToLower().Contains(loweredRole))
                    .Select(r => r.Id)
                    .ToListAsync();

                // If Academic user, ensure they can only filter by Teacher and Student roles
                if (isAcademic && !isAdmin)
                {
                    var teacherStudentRoleIds = new[] { RoleIds.Teacher, RoleIds.Student };
                    matchingRoleIds = matchingRoleIds.Where(id => teacherStudentRoleIds.Contains(id)).ToList();
                }

                if (!matchingRoleIds.Any())
                {
                    return Ok(new ODataResponse<UserResponse> { Count = 0, Value = new List<UserResponse>() });
                }
                queryable = queryable.Where(u => u.UserRoles.Any(ur => matchingRoleIds.Contains(ur.RoleId)))
                                     .AsQueryable();
            }

            var (count, usersQuery) = queryable.AppendQueryOptions(queryOptions);
            if (usersQuery == null)
            {
                return BadRequest("Invalid query options.");
            }
            var users = usersQuery.ToList();

            var userResponses = new List<UserResponse>();
            var roleIds = users
                .Select(u => u.UserRoles.FirstOrDefault()?.RoleId)
                .Where(id => id.HasValue)
                .Select(id => id.Value)
                .Distinct();

            var roles = await _roleRepository.Query()
                .Where(r => roleIds.Contains(r.Id))
                .ToDictionaryAsync(r => r.Id, r => r.Name);

            foreach (var user in users)
            {
                var roleId = user.UserRoles.FirstOrDefault()?.RoleId;
                if (roleId == null)
                {
                    userResponses.Add(new UserResponse(user));
                    continue;
                }
                var roleName = roles.GetValueOrDefault(roleId.Value, "");
                userResponses.Add(new UserResponse(user, roleName));
            }

            var response = new ODataResponse<UserResponse>
            {
                Count = count,
                Value = userResponses
            };

            return Ok(response);
        }

        [Authorize(Roles = $"{nameof(RoleIds.Admin)},{nameof(RoleIds.Academic)}")]
        [HttpGet("{id}")]
        public async Task<IActionResult> Get(long id)
        {
            var currentUserRoles = User.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value).ToList();
            var isAdmin = currentUserRoles.Contains(nameof(RoleIds.Admin));
            var isAcademic = currentUserRoles.Contains(nameof(RoleIds.Academic));

            var user = await _userManager.FindByIdAsync(id.ToString());
            if (user == null || user.LockoutEnabled) return NotFound(); // Exclude locked out users

            // Check if Academic user is trying to access non-Teacher/Student user
            if (isAcademic && !isAdmin)
            {
                var userRoleId = user.UserRoles.FirstOrDefault()?.RoleId;
                if (userRoleId == null || (userRoleId != RoleIds.Teacher && userRoleId != RoleIds.Student))
                {
                    return Forbid();
                }
            }

            var roles = await _userManager.GetRolesAsync(user);
            var role = roles.FirstOrDefault() ?? "";

            return Ok(new UserResponse(user, role));
        }

        [Authorize(Roles = $"{nameof(RoleIds.Admin)},{nameof(RoleIds.Academic)}")]
        [HttpPost]
        public async Task<IActionResult> Post([FromBody] UserRequest model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var currentUserRoles = User.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value).ToList();
            var isAdmin = currentUserRoles.Contains(nameof(RoleIds.Admin));
            var isAcademic = currentUserRoles.Contains(nameof(RoleIds.Academic));

            // Check if Academic user is trying to create non-Teacher/Student user
            if (isAcademic && !isAdmin)
            {
                if (model.RoleId != RoleIds.Teacher && model.RoleId != RoleIds.Student && model.RoleId != RoleIds.Parent)
                {
                    return BadRequest("Academic users can only create Teacher, Student and Parent accounts.");
                }
            }

            var check = await model.CheckUserRuleAsync(_userManager);
            if (!check.Success)
                return BadRequest(check.Value);

            var user = model.GetUser();
            
            // Use provided password or generate a temporary password
            var password = !string.IsNullOrEmpty(model.Password) 
                ? model.Password 
                : Guid.NewGuid().ToString("N").Substring(0, 8);

            var result = await _userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                return BadRequest(new ErrorResponse { Errors = result.Errors.Select(e => e.Description) });
            }

            // Assign role based on RoleId
            string roleName = GetRoleNameById(model.RoleId);
            if (!string.IsNullOrEmpty(roleName))
            {
                await _userManager.AddToRoleAsync(user, roleName);
            }

            // Activate user
            user.LockoutEnabled = false;
            await _userManager.UpdateAsync(user);

            var roles = await _userManager.GetRolesAsync(user);
            var userRole = roles.FirstOrDefault() ?? "";

            return CreatedAtAction(nameof(Get), new { id = user.Id }, new UserResponse(user, userRole));
        }

        [Authorize(Roles = $"{nameof(RoleIds.Admin)},{nameof(RoleIds.Academic)}")]
        [HttpPut("{id}")]
        public async Task<IActionResult> Put(long id, [FromBody] UserRequest model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var currentUserRoles = User.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value).ToList();
            var isAdmin = currentUserRoles.Contains(nameof(RoleIds.Admin));
            var isAcademic = currentUserRoles.Contains(nameof(RoleIds.Academic));

            var user = await _userManager.FindByIdAsync(id.ToString());
            if (user == null)
                return NotFound();

            // Check if Academic user is trying to modify non-Teacher/Student user
            if (isAcademic && !isAdmin)
            {
                var userRoleId = _roleRepository.Query()
                    .Where(r => r.Users.Any(u => u.UserId == user.Id))
                    .Select(r => r.Id)
                    .FirstOrDefault();
                if (userRoleId == null || (userRoleId != RoleIds.Teacher && userRoleId != RoleIds.Student && userRoleId != RoleIds.Parent))
                {
                    return Forbid();
                }

                // Check if Academic user is trying to change role to non-Teacher/Student
                if (model.RoleId != RoleIds.Teacher && model.RoleId != RoleIds.Student && userRoleId != RoleIds.Parent)
                {
                    return BadRequest("Academic users can only assign Teacher and Student roles.");
                }
            }

            var check = await model.CheckUserRuleAsync(_userManager, id);
            if (!check.Success)
                return BadRequest(check.Value);

            model.ToEntity(user);
            var result = await _userManager.UpdateAsync(user);
            
            if (!result.Succeeded)
            {
                return BadRequest(new ErrorResponse { Errors = result.Errors.Select(e => e.Description) });
            }

            // Handle password change if provided
            if (!string.IsNullOrEmpty(model.Password))
            {
                // Generate a password reset token
                var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);
                
                // Reset the password using the token
                var passwordResult = await _userManager.ResetPasswordAsync(user, resetToken, model.Password);
                
                if (!passwordResult.Succeeded)
                {
                    return BadRequest(new ErrorResponse { Errors = passwordResult.Errors.Select(e => e.Description) });
                }
            }

            // Update role if changed
            var currentRoles = await _userManager.GetRolesAsync(user);
            var currentRole = currentRoles.FirstOrDefault();
            var newRoleName = GetRoleNameById(model.RoleId);
            
            if (!string.IsNullOrEmpty(newRoleName) && currentRole != newRoleName)
            {
                if (currentRole != null)
                {
                    await _userManager.RemoveFromRoleAsync(user, currentRole);
                }
                await _userManager.AddToRoleAsync(user, newRoleName);
            }

            return NoContent();
        }

        private string GetRoleNameById(long roleId)
        {
            return roleId switch
            {
                1L => nameof(RoleIds.Admin),
                2L => nameof(RoleIds.Academic),
                3L => nameof(RoleIds.Teacher),
                4L => nameof(RoleIds.Student),
                5L => nameof(RoleIds.Parent),
                _ => ""
            };
        }

        [Authorize(Roles = $"{nameof(RoleIds.Admin)},{nameof(RoleIds.Academic)}")]
        [HttpPut("delete")]
        public async Task<IActionResult> Delete([FromBody] List<long> ids)
        {
            var currentUserRoles = User.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value).ToList();
            var isAdmin = currentUserRoles.Contains(nameof(RoleIds.Admin));
            var isAcademic = currentUserRoles.Contains(nameof(RoleIds.Academic));

            var deletedUsers = new List<User>();
            
            foreach (var id in ids)
            {
                var user = await _userManager.FindByIdAsync(id.ToString());
                if (user != null && !user.LockoutEnabled) // Only process users that are not already locked out
                {
                    // Check if Academic user is trying to delete non-Teacher/Student user
                    if (isAcademic && !isAdmin)
                    {
                        var role = _userManager.GetRolesAsync(user).Result.FirstOrDefault();
                        if (role == null || (role != nameof(RoleIds.Teacher) && role != nameof(RoleIds.Student)))
                        {
                            return Forbid();
                        }
                    }
                    deletedUsers.Add(user);
                }
            }

            if (!deletedUsers.Any())
                return NotFound();

            foreach (var user in deletedUsers)
            {
                // Set lockout instead of deleting
                user.LockoutEnabled = true;
                user.LockoutEnd = DateTimeOffset.UtcNow.AddYears(100); // Lock for 100 years (effectively permanent)
                user.IsActive = false; // Also set IsActive to false
                await _userManager.UpdateAsync(user);
            }

            return NoContent();
        }

        [Authorize(Roles = $"{nameof(RoleIds.Admin)},{nameof(RoleIds.Academic)}")]
        [HttpPut("disable")]
        public async Task<IActionResult> Disable([FromBody] List<long> ids)
        {
            var currentUserRoles = User.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value).ToList();
            var isAdmin = currentUserRoles.Contains(nameof(RoleIds.Admin));
            var isAcademic = currentUserRoles.Contains(nameof(RoleIds.Academic));

            var disabledUsers = new List<User>();
            
            foreach (var id in ids)
            {
                var user = await _userManager.FindByIdAsync(id.ToString());
                if (user == null){
                    return NotFound(new ErrorResponse { Errors = new[] { $"User with ID {id} not found." } });
                }
                var role = _userManager.GetRolesAsync(user).Result.FirstOrDefault();
                if (user != null && user.IsActive && !user.LockoutEnabled) // Only process active users that are not locked out
                {
                    // Check if Academic user is trying to disable non-Teacher/Student user
                    if (isAcademic && !isAdmin)
                    {
                        if (role != nameof(RoleIds.Teacher) && role != nameof(RoleIds.Student))
                        {
                            return Forbid();
                        }
                    }
                    user.IsActive = false;
                    disabledUsers.Add(user);
                }
            }

            if (!disabledUsers.Any())
                return NotFound();

            foreach (var user in disabledUsers)
            {
                await _userManager.UpdateAsync(user);
            }

            return NoContent();
        }

        [Authorize(Roles = $"{nameof(RoleIds.Admin)},{nameof(RoleIds.Academic)}")]
        [HttpPut("enable")]
        public async Task<IActionResult> Enable([FromBody] List<long> ids)
        {
            var currentUserRoles = User.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value).ToList();
            var isAdmin = currentUserRoles.Contains(nameof(RoleIds.Admin));
            var isAcademic = currentUserRoles.Contains(nameof(RoleIds.Academic));

            var enabledUsers = new List<User>();
            
            foreach (var id in ids)
            {
                var user = await _userManager.FindByIdAsync(id.ToString());
                if (user == null)
                {
                    return NotFound(new ErrorResponse { Errors = new[] { $"User with ID {id} not found." } });
                }
                var role = _userManager.GetRolesAsync(user).Result.FirstOrDefault();
                if (user != null && !user.IsActive && !user.LockoutEnabled)
                {
                    // Check if Academic user is trying to enable non-Teacher/Student user
                    if (isAcademic && !isAdmin)
                    {
                        var userRoleId = user.UserRoles.FirstOrDefault()?.RoleId;
                        if (role != nameof(RoleIds.Teacher) && role != nameof(RoleIds.Student))
                        {
                            return Forbid();
                        }
                    }
                    user.IsActive = true;
                    enabledUsers.Add(user);
                }
            }

            if (!enabledUsers.Any())
                return NotFound();

            foreach (var user in enabledUsers)
            {
                await _userManager.UpdateAsync(user);
            }

            return NoContent();
        }

        [HttpGet("info")]
        [Authorize]
        [ProducesResponseType(typeof(UserInfoResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetUserInfo()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return NotFound("User not found");
            }

            var user = await _userManager.FindByIdAsync(userId);

            if (user == null)
            {
                return NotFound("User not found");
            }

            var userInfo = new UserInfoResponse
            {
                Id = user.Id.ToString(),
                FullName = user.FullName ?? "",
                PhoneNumber = user.PhoneNumber ?? "",
                Email = user.Email ?? "",
                AvatarUrl = "" // Add avatar URL if you have avatar functionality
            };

            return Ok(userInfo);
        }

        [HttpPut("update")]
        [Authorize]
        [ProducesResponseType(typeof(UpdateUserResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> UpdateUserInfo([FromBody] UpdateUserRequest model)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return NotFound("User not found");
            }

            var user = await _userManager.FindByIdAsync(userId);

            if (user == null)
            {
                return NotFound(new ErrorResponse { Errors = new[] { "User not found" } });
            }

            // Update user properties
            user.FullName = model.FullName ?? user.FullName;
            user.PhoneNumber = model.PhoneNumber ?? user.PhoneNumber;
            user.UpdatedAt = DateTime.UtcNow;

            var result = await _userManager.UpdateAsync(user);

            if (result.Succeeded)
            {
                return Ok(new UpdateUserResponse { Message = "User information updated successfully" });
            }

            return BadRequest(new ErrorResponse { Errors = result.Errors.Select(e => e.Description) });
        }

        [Authorize(Roles = nameof(RoleIds.Academic))]
        [HttpPost("register-face")]
        public async Task<IActionResult> RegisterFace([FromBody] FaceRegistrationRequest request)
        {
            try
            {
                // Validate user
                var user = await _userManager.FindByIdAsync(request.UserId.ToString());
                if (user == null)
                    return NotFound(new { error = true, message = "User not found" });

                // Validate request
                if (request.Images == null || request.Images.Length != 5)
                    return BadRequest(new { error = true, message = "Exactly 5 images required (angles 1-5)" });

                // Check if all angles are present
                var angles = request.Images.Select(img => img.Angle).ToHashSet();
                var expectedAngles = new HashSet<int> { 1, 2, 3, 4, 5 };
                if (!angles.SetEquals(expectedAngles))
                    return BadRequest(new { error = true, message = "All 5 angles (1-5) must be provided exactly once" });

                // Check if user already has face data
                using var scope = HttpContext.RequestServices.CreateScope();

                //var existingFaceData = await db.FaceData.FirstOrDefaultAsync(f => f.UserId == user.Id);
                var existingFaceData = await _faceDataRepository.Query()
                    .FirstOrDefaultAsync(f => f.UserId == user.Id);
                //if (existingFaceData != null)
                //{
                //    return BadRequest(new { error = true, message = "User already has registered face data" });
                //}

                // Prepare AI request payload
                var aiRequest = new
                {
                    user_id = request.UserId,
                    images = request.Images.Select(img => new
                    {
                        angle = img.Angle,
                        image_base64 = img.ImageBase64
                    }).ToArray()
                };

                // Call AI register endpoint
                var aiUrl = $"{Environment.GetEnvironmentVariable("AIEndpoint") ?? _configuration.GetValue(typeof(string), "AIEndpoint")}/api/face/register";
                var aiToken = Environment.GetEnvironmentVariable("AIToken") ?? _configuration.GetValue<string>("AIToken");
                using var httpClient = new HttpClient();
                httpClient.Timeout = TimeSpan.FromMinutes(2); // Increase timeout for AI processing
                httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", aiToken);
                var jsonPayload = JsonSerializer.Serialize(aiRequest);
                var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

                var response = await httpClient.PostAsync(aiUrl, content);

                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    return StatusCode((int)response.StatusCode, new
                    {
                        error = true,
                        message = "AI service error",
                        details = errorContent
                    });
                }

                var aiResponseJson = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(aiResponseJson);
                var root = doc.RootElement;

                // Check AI processing success
                if (!root.TryGetProperty("success", out var successProp) || !successProp.GetBoolean())
                {
                    var aiMessage = root.TryGetProperty("message", out var msgProp) ? msgProp.GetString() : "AI processing failed";
                    return BadRequest(new
                    {
                        error = true,
                        message = aiMessage,
                        processed_images = root.TryGetProperty("processed_images", out var processedProp) ?
                            processedProp.ToString() : null
                    });
                }

                // Extract combined embedding (primary embedding for database)
                if (!root.TryGetProperty("combined_embedding", out var combinedEmbeddingProp))
                {
                    return BadRequest(new { error = true, message = "AI failed to generate combined embedding" });
                }

                var combinedEmbedding = JsonSerializer.Serialize(combinedEmbeddingProp.EnumerateArray().Select(x => x.GetSingle()).ToArray());
                var embeddingConfidence = root.TryGetProperty("embedding_confidence", out var confProp) ? confProp.GetSingle() : 0f;

                // Convert base64 images to byte arrays for storage
                byte[] ToBytes(string base64) => Convert.FromBase64String(base64);

                byte[]? imgFrontal = null, imgLeft = null, imgRight = null, imgUp = null, imgDown = null;

                foreach (var img in request.Images)
                {
                    var imgBytes = ToBytes(img.ImageBase64);

                    switch (img.Angle)
                    {
                        case 1: // Frontal
                            imgFrontal = imgBytes;
                            break;
                        case 2: // Left
                            imgLeft = imgBytes;
                            break;
                        case 3: // Right
                            imgRight = imgBytes;
                            break;
                        case 4: // Up
                            imgUp = imgBytes;
                            break;
                        case 5: // Down
                            imgDown = imgBytes;
                            break;
                    }
                }
                if (existingFaceData != null)
                {
                    // Update existing face data
                    existingFaceData.ImageFrontal = imgFrontal;
                    existingFaceData.ImageLeft = imgLeft;
                    existingFaceData.ImageRight = imgRight;
                    existingFaceData.ImageUp = imgUp;
                    existingFaceData.ImageDown = imgDown;
                    existingFaceData.EmbeddingFrontal = combinedEmbedding; // Update embedding
                    existingFaceData.UpdatedAt = DateTime.UtcNow;
                    _faceDataRepository.SaveChanges();
                    //db.FaceData.Update(existingFaceData);
                    //await db.SaveChangesAsync();
                    return Ok(new
                    {
                        success = true,
                        message = "Face data updated successfully",
                        user_id = request.UserId,
                        embedding_confidence = embeddingConfidence,
                        processed_images_count = request.Images.Length,
                        created_at = existingFaceData.CreatedAt
                    });
                }
                // Create and save face data
                var faceData = new Models.FaceData
                {
                    UserId = user.Id,
                    //User = user,
                    ImageFrontal = imgFrontal,
                    ImageLeft = imgLeft,
                    ImageRight = imgRight,
                    ImageUp = imgUp,
                    ImageDown = imgDown,
                    EmbeddingFrontal = combinedEmbedding, // Store combined embedding as JSON string
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                // Save to database
                _faceDataRepository.Add(faceData);
                _faceDataRepository.SaveChanges();
                //db.FaceData.Add(faceData);
                //await db.SaveChangesAsync();

                // Prepare success response
                var successResponse = new
                {
                    success = true,
                    message = "Face registered successfully",
                    user_id = request.UserId,
                    embedding_confidence = embeddingConfidence,
                    processed_images_count = request.Images.Length,
                    created_at = faceData.CreatedAt
                };

                return Ok(successResponse);
            }
            catch (HttpRequestException ex)
            {
                return StatusCode(503, new
                {
                    error = true,
                    message = "AI service unavailable",
                    details = ex.Message
                });
            }
            catch (TaskCanceledException ex)
            {
                return StatusCode(408, new
                {
                    error = true,
                    message = "AI service timeout",
                    details = ex.Message
                });
            }
            catch (JsonException ex)
            {
                return StatusCode(500, new
                {
                    error = true,
                    message = "Invalid AI response format",
                    details = ex.Message
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    error = true,
                    message = "Internal server error",
                    details = ex.Message
                });
            }
        }

        [Authorize(Roles = nameof(RoleIds.Academic))]
        [HttpGet("students")]
        public async Task<IActionResult> GetStudents(ODataQueryOptions<User> queryOptions)
        {
            var queryable = _userManager.Users
                .Include(u => u.UserRoles)
                .Where(u => u.UserRoles.Any(ur => ur.RoleId == RoleIds.Student) && !u.LockoutEnabled) // Exclude locked out users
                .AsQueryable();

            var (count, usersQuery) = queryable.AppendQueryOptions(queryOptions);
            if (usersQuery == null)
            {
                return BadRequest("Invalid query options.");
            }
            var users = usersQuery.ToList();

            var userResponses = new List<UserResponse>();
            foreach (var user in users)
            {
                var userResponse = new UserResponse(user, "Student");
                if (user is Student student)
                {
                    userResponse.EnrollmentDate = student.EnrollmentDate;
                    userResponse.CurriculumId = student.CurriculumId;
                    userResponse.CurriculumName = _curriculumRepository.Query()
                        .Where(c => c.Id == student.CurriculumId)
                        .Select(c => c.Name)
                        .FirstOrDefault();
                }
                userResponses.Add(userResponse);
            }

            var response = new ODataResponse<UserResponse>
            {
                Count = count,
                Value = userResponses
            };

            return Ok(response);
        }

        [Authorize(Roles = nameof(RoleIds.Academic) + "," + nameof(RoleIds.Admin))]
        [HttpGet("teachers")]
        public async Task<IActionResult> GetTeachers(ODataQueryOptions<User> queryOptions)
        {
            var queryable = _userManager.Users
                .Include(u => u.UserRoles)
                .Where(u => u.UserRoles.Any(ur => ur.RoleId == RoleIds.Teacher) && !u.LockoutEnabled) // Exclude locked out users
                .AsQueryable();

            var (count, usersQuery) = queryable.AppendQueryOptions(queryOptions);
            if (usersQuery == null)
            {
                return BadRequest("Invalid query options.");
            }
            var users = usersQuery.ToList();

            var userResponses = new List<UserResponse>();
            foreach (var user in users)
            {
                userResponses.Add(new UserResponse(user, "Teacher"));
            }

            var response = new ODataResponse<UserResponse>
            {
                Count = count,
                Value = userResponses
            };

            return Ok(response);
        }

        [Authorize(Roles = nameof(RoleIds.Academic))]
        [HttpGet("parents")]
        public async Task<IActionResult> GetParents(ODataQueryOptions<User> queryOptions)
        {
            var queryable = _userManager.Users
                .Include(u => u.UserRoles)
                .Where(u => u.UserRoles.Any(ur => ur.RoleId == RoleIds.Parent) && !u.LockoutEnabled) // Exclude locked out users
                .AsQueryable();

            var (count, usersQuery) = queryable.AppendQueryOptions(queryOptions);
            if (usersQuery == null)
            {
                return BadRequest("Invalid query options.");
            }
            var users = usersQuery.ToList();

            var userResponses = new List<UserResponse>();
            foreach (var user in users)
            {
                userResponses.Add(new UserResponse(user, "Parent"));
            }

            var response = new ODataResponse<UserResponse>
            {
                Count = count,
                Value = userResponses
            };

            return Ok(response);
        }

        [Authorize(Roles = $"{nameof(RoleIds.Admin)},{nameof(RoleIds.Academic)}")]
        [HttpGet("generate-username")]
        public async Task<IActionResult> GenerateUsername([FromQuery] string fullName, [FromQuery] string role = "student")
        {
            if (string.IsNullOrWhiteSpace(fullName))
            {
                return BadRequest(new { error = "Full name is required" });
            }

            try
            {
                var generatedUsername = await GenerateUsernameFromFullName(fullName, role.ToLower());
                return Ok(new { username = generatedUsername });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = ex.Message });
            }
        }

        private async Task<string> GenerateUsernameFromFullName(string fullName, string role = "student")
        {
            // Split full name into words and remove empty entries
            var nameParts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            
            if (nameParts.Length == 0)
            {
                throw new ArgumentException("Invalid full name");
            }

            // Determine role suffix
            string roleSuffix = role.ToLower() switch
            {
                "teacher" => "te",
                "parent" => "pa",
                "student" => "st",
                _ => "st" // Default to student
            };

            // Generate the base username pattern
            string baseUsername;
            
            if (nameParts.Length == 1)
            {
                // Single name: just use the name + role suffix
                // Example: "Quan" -> "quantest1"
                baseUsername = nameParts[0].ToLower() + roleSuffix;
            }
            else if (nameParts.Length == 2)
            {
                // Two names: last name + first char of first name + role suffix
                // Example: "Van Phong" -> "phongvst"
                baseUsername = nameParts[1].ToLower() + nameParts[0][0].ToString().ToLower() + roleSuffix;
            }
            else
            {
                // Three or more names: last name + first chars of all previous names + role suffix
                // Example: "Le Van Phong" -> "phonglvst"
                var lastName = nameParts[nameParts.Length - 1].ToLower();
                
                // Get first characters of all names except the last one
                var firstChars = "";
                for (int i = 0; i < nameParts.Length - 1; i++)
                {
                    firstChars += nameParts[i][0].ToString().ToLower();
                }
                
                baseUsername = lastName + firstChars + roleSuffix;
            }

            // Remove any non-alphanumeric characters
            baseUsername = System.Text.RegularExpressions.Regex.Replace(baseUsername, @"[^a-zA-Z0-9]", "");

            // Find existing usernames with this base pattern and get them to client for processing
            var existingUsernames = await _userManager.Users
                .Where(u => u.UserName.StartsWith(baseUsername))
                .Select(u => u.UserName)
                .ToListAsync();

            // Filter on client side to only include usernames with numeric suffixes
            var validUsernames = existingUsernames
                .Where(username => username.Length > baseUsername.Length)
                .Where(username => {
                    var suffix = username.Substring(baseUsername.Length);
                    return !string.IsNullOrEmpty(suffix) && suffix.All(char.IsDigit);
                })
                .ToList();

            // If no existing usernames with numeric suffix, return baseUsername + "1"
            if (!validUsernames.Any())
            {
                return baseUsername + "1";
            }

            // Extract numeric suffixes and find the maximum
            var maxNumber = 0;
            foreach (var username in validUsernames)
            {
                var suffix = username.Substring(baseUsername.Length);
                if (int.TryParse(suffix, out int number))
                {
                    maxNumber = Math.Max(maxNumber, number);
                }
            }

            // Return the next available number
            return baseUsername + (maxNumber + 1);
        }
    }
}
