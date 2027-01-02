using System;
using ApniDukan.Domain.Models;

namespace ApniDukan.Application.IServices
{
    public interface IJwtTokenGenerator
    {
        (string Token, DateTime ExpiresAt) GenerateToken(User user);
        string GenerateRefreshToken();
        string HashToken(string token);
    }
}
