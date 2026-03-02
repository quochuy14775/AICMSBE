using AIECMSApi.DTOs.Responses.Academic;
using AIECMSApi.Models;
using AIECMSApi.Repositories;
using System.Security.Cryptography;
using System.Text;

namespace AIECMSApi.Services
{
    public class AttendanceCodeService : IAttendanceCodeService
    {
        private readonly IRepository<Schedule> _scheduleRepository;
        private readonly IRepository<Teacher> _teacherRepository;
        private readonly IConfiguration _configuration;
        private readonly ILogger<AttendanceCodeService> _logger;

        // Secret key for HMAC signing - should be stored in configuration
        private readonly string _secretKey;
        private readonly string _activateKey;
        private const int ACTIVATION_KEY_VALID_MINUTES = 6000; // 1 hour
        private const int QR_CODE_VALID_MINUTES = 5; // 5 minutes as per requirement

        public AttendanceCodeService(
            IRepository<Schedule> scheduleRepository,
            IRepository<Teacher> teacherRepository,
            IConfiguration configuration,
            ILogger<AttendanceCodeService> logger)
        {
            _scheduleRepository = scheduleRepository;
            _teacherRepository = teacherRepository;
            _configuration = configuration;
            _logger = logger;

            // Get secret key from configuration or use default
            _secretKey = Environment.GetEnvironmentVariable("AttendanceCodeSecretKey") ?? _configuration["AttendanceCode:SecretKey"] ?? "AIECMS_Attendance_Secret_Key_2024";
            _activateKey = Environment.GetEnvironmentVariable("AttendanceCodeActivateKey") ?? _configuration["AttendanceCode:SecretKey"] ?? "AIECMS_Attendance_Secret_Key_2024";
        }

        public async Task<ActivationKeyResponse> GenerateActivationKeyAsync()
        {
            try
            {
                var now = DateTime.UtcNow;
                // Ensure now is rounded to minute for consistency
                now = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, DateTimeKind.Utc);

                var epochStart = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                var minutesSinceEpoch = (long)(now - epochStart).TotalMinutes;

                // FIX: Dùng minutesSinceEpoch gốc để tính expiresAt
                var expiresAt = now.AddMinutes(ACTIVATION_KEY_VALID_MINUTES);

                // Chỉ dùng limitedMinutes cho timestamp part
                var limitedMinutes = minutesSinceEpoch % 65536; // 2^16 = 65536
                var timestampPart = limitedMinutes.ToString("X4").ToUpper(); // luôn đúng 4 ký tự

                var randomComponent = Guid.NewGuid().ToString("N").Substring(0, 4).ToUpper();
                var activationKey = $"{timestampPart}{randomComponent}"; // 8 chars

                // Validation data vẫn dùng limitedMinutes nhưng store cả minutesSinceEpoch gốc
                var validationData = $"{limitedMinutes}|{minutesSinceEpoch}|{expiresAt:yyyyMMddHHmm}|{randomComponent}";
                var signature = GenerateHMACSignature(validationData);
                var signaturePart = signature.Substring(0, 8).ToUpper(); // 8 chars

                var finalKey = $"{activationKey}{signaturePart}"; // 16 chars

                _logger.LogInformation("Generated activation key: {Key}", finalKey);
                _logger.LogInformation("Key breakdown - Original minutes: {OriginalMinutes}, Limited minutes: {LimitedMinutes}, Timestamp: {Timestamp}, Random: {Random}, Signature: {Signature}",
                    minutesSinceEpoch, limitedMinutes, timestampPart, randomComponent, signaturePart);
                _logger.LogInformation("Generation time: {GenerationTime}, Expires at: {ExpiresAt}", now, expiresAt);

                return new ActivationKeyResponse
                {
                    ActivationKey = finalKey,
                    ExpiresAt = expiresAt,
                    ValidForMinutes = ACTIVATION_KEY_VALID_MINUTES
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating activation key");
                throw;
            }
        }

        public async Task<bool> ValidateActivationKeyAsync(string activationKey)
        {
            try
            {
                if (string.IsNullOrEmpty(activationKey) || activationKey.Length != 16)
                {
                    _logger.LogWarning("Invalid activation key length: {Length}", activationKey?.Length ?? 0);
                    return false;
                }

                // Extract parts from the 16-character key
                var timestampPart = activationKey.Substring(0, 4);
                var randomComponent = activationKey.Substring(4, 4);
                var signaturePart = activationKey.Substring(8, 8);

                _logger.LogInformation("Validating key: {Key}", activationKey);
                _logger.LogInformation("Key parts - Timestamp: {Timestamp}, Random: {Random}, Signature: {Signature}",
                    timestampPart, randomComponent, signaturePart);

                // Convert timestamp part back to limited minutes since epoch (hexadecimal)
                if (!long.TryParse(timestampPart, System.Globalization.NumberStyles.HexNumber, null, out var limitedMinutes))
                {
                    _logger.LogWarning("Failed to parse timestamp part: {TimestampPart}", timestampPart);
                    return false;
                }

                // Tìm minutesSinceEpoch gốc gần nhất từ limitedMinutes
                var epochStart = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                var currentMinutes = (long)(DateTime.UtcNow - epochStart).TotalMinutes;

                // Tìm cycle gần nhất
                var currentCycle = currentMinutes / 65536;
                var possibleMinutes1 = currentCycle * 65536 + limitedMinutes;
                var possibleMinutes2 = (currentCycle - 1) * 65536 + limitedMinutes;

                // Chọn giá trị gần current time nhất và không vượt quá current time + một khoảng hợp lý
                var minutesSinceEpoch = possibleMinutes1;
                if (Math.Abs(possibleMinutes2 - currentMinutes) < Math.Abs(possibleMinutes1 - currentMinutes))
                {
                    minutesSinceEpoch = possibleMinutes2;
                }

                var generationTime = epochStart.AddMinutes(minutesSinceEpoch);
                var expiresAt = generationTime.AddMinutes(ACTIVATION_KEY_VALID_MINUTES);

                _logger.LogInformation("Parsed data - Limited minutes: {LimitedMinutes}, Reconstructed minutes: {Minutes}, Generation time: {GenerationTime}, Expires at: {ExpiresAt}, Current time: {CurrentTime}",
                    limitedMinutes, minutesSinceEpoch, generationTime, expiresAt, DateTime.UtcNow);

                // Check if expired
                if (DateTime.UtcNow > expiresAt)
                {
                    _logger.LogWarning("Activation key has expired. Generated: {Generated}, Expires: {Expires}, Current: {Current}",
                        generationTime, expiresAt, DateTime.UtcNow);
                    return false;
                }

                // Reconstruct validation data với format mới
                var validationData = $"{limitedMinutes}|{minutesSinceEpoch}|{expiresAt:yyyyMMddHHmm}|{randomComponent}";
                var expectedSignature = GenerateHMACSignature(validationData);
                var expectedSignaturePart = expectedSignature.Substring(0, 8).ToUpper();

                _logger.LogInformation("Reconstructed validation data: {ValidationData}", validationData);
                _logger.LogInformation("Signature comparison - Expected: {Expected}, Provided: {Provided}",
                    expectedSignaturePart, signaturePart);

                // Verify signature (case-insensitive comparison)
                var isValid = string.Equals(signaturePart, expectedSignaturePart, StringComparison.OrdinalIgnoreCase);

                if (!isValid)
                {
                    _logger.LogWarning("Signature mismatch. Expected: {Expected}, Provided: {Provided}",
                        expectedSignaturePart, signaturePart);
                }
                else
                {
                    _logger.LogInformation("Key validation successful!");
                }

                return isValid;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating activation key: {ActivationKey}", activationKey);
                return false;
            }
        }

        private string GenerateHMACSignature(string payload)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_activateKey));
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));

            // Use hexadecimal encoding for consistency and readability
            return Convert.ToHexString(hash).ToLower();
        }

        // New: Validate attendance code against Room's AttendanceCode
        public bool ValidateAttendanceCode(string code, Room room)
        {
            if (room == null || string.IsNullOrEmpty(room.AttendanceCode))
                return false;
            return string.Equals(code, room.AttendanceCode, StringComparison.OrdinalIgnoreCase);
        }

        // Helper to compute HMAC-SHA256 and return hex string
        private string ComputeHMACSHA256Hex(string message, string secret)
        {
            var keyBytes = Encoding.UTF8.GetBytes(secret);
            var messageBytes = Encoding.UTF8.GetBytes(message);
            using var hmac = new HMACSHA256(keyBytes);
            var hash = hmac.ComputeHash(messageBytes);
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }
    }
}