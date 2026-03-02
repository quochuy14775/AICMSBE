using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;

namespace AIECMSApi.Hubs
{
    public class NameIdentifierUserIdProvider : IUserIdProvider
    {
        public string GetUserId(HubConnectionContext connection)
        {
            // This should match the claim type used in your JWT for user id
            return connection.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        }
    }
} 