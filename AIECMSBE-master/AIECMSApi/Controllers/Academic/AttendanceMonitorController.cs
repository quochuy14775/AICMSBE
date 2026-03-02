using AIECMSApi.DTOs.Requests.Academic;
using AIECMSApi.DTOs.Responses.Academic;
using AIECMSApi.Models;
using AIECMSApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AIECMSApi.Controllers.Academic
{
    [Route("api/[controller]")]
    [ApiController]
    public class AttendanceMonitorController : ControllerBase
    {
        private readonly IAttendanceCodeService _attendanceCodeService;
        private readonly ILogger<AttendanceMonitorController> _logger;

        public AttendanceMonitorController(
            IAttendanceCodeService attendanceCodeService,
            ILogger<AttendanceMonitorController> logger)
        {
            _attendanceCodeService = attendanceCodeService;
            _logger = logger;
        }

        /// <summary>
        /// Generate activation key for Academic users to access the monitor screen
        /// </summary>
        [HttpPost("generate-activation-key")]
        [Authorize(Roles = nameof(RoleIds.Academic))]
        public async Task<ActionResult<ActivationKeyResponse>> GenerateActivationKey()
        {
            try
            {
                var response = await _attendanceCodeService.GenerateActivationKeyAsync();
                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating activation key");
                return StatusCode(500, new { error = "Failed to generate activation key" });
            }
        }

        /// <summary>
        /// Validate activation key for monitor screen access
        /// </summary>
        [HttpPost("validate-activation-key")]
        public async Task<ActionResult<object>> ValidateActivationKey([FromBody] ValidateActivationKeyRequest request)
        {
            try
            {
                var isValid = await _attendanceCodeService.ValidateActivationKeyAsync(request.ActivationKey);

                return Ok(new
                {
                    isValid,
                    message = isValid ? "Activation key is valid" : "Invalid or expired activation key"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating activation key");
                return StatusCode(500, new { error = "Failed to validate activation key" });
            }
        }
    }
}