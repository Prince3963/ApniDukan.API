using ApniDukan.Application.ServiceResponse;
using ApniDukan.Domain.DTOs.Auth;

namespace ApniDukan.Application.IServices
{
    public interface IAuthService
    {
        Task<ServiceResponse<AdminRegisterResponse>> RegisterAdmin(AdminRegisterRequest request, CancellationToken cancellationToken = default);
        Task<ServiceResponse<AdminLoginResponse>> LoginAdmin(AdminLoginRequest request, CancellationToken cancellationToken = default);
        Task<ServiceResponse<ShopOwnerRegisterResponse>> RegisterShopOwners(ShopOwnerRegisterRequest request, CancellationToken cancellationToken = default);
        Task<ServiceResponse<UserRegisterResponse>> RegisterUser(UserRegisterRequest request, CancellationToken cancellationToken = default);
        Task<ServiceResponse<LoginResponse>> Login(LoginRequest request, CancellationToken cancellationToken = default);
    }
}
