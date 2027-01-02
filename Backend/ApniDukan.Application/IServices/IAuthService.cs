using ApniDukan.Application.HttpResponse;
using ApniDukan.Domain.DTOs.Auth;

namespace ApniDukan.Application.IServices
{
    public interface IAuthService
    {
        Task<HttpResponse<AdminRegisterResponse>> RegisterAdmin(AdminRegisterRequest request, CancellationToken cancellationToken = default);
        Task<HttpResponse<AdminLoginResponse>> LoginAdmin(AdminLoginRequest request, CancellationToken cancellationToken = default);
        Task<HttpResponse<ShopOwnerRegisterResponse>> RegisterShopOwners(ShopOwnerRegisterRequest request, CancellationToken cancellationToken = default);
        Task<HttpResponse<UserRegisterResponse>> RegisterUser(UserRegisterRequest request, CancellationToken cancellationToken = default);
        Task<HttpResponse<LoginResponse>> Login(LoginRequest request, CancellationToken cancellationToken = default);
        Task<HttpResponse<string>> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken = default);
        Task<HttpResponse<string>> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken = default);
        Task<(string RawToken, DateTime ExpiresAt)> IssueRefreshTokenAsync(int userId, CancellationToken cancellationToken = default);
        Task<(HttpResponse<RefreshTokenResponse> Response, string? NewRawRefreshToken, DateTime? NewRefreshExpiresAt)> RefreshTokenAsync(string rawRefreshToken, CancellationToken cancellationToken = default);
        Task<HttpResponse<string>> RevokeRefreshTokenAsync(string rawRefreshToken, CancellationToken cancellationToken = default);
    }
}
