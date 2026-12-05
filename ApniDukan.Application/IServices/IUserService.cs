using ApniDukan.Application.ServiceResponse;
using ApniDukan.Domain.DTOs.User;

namespace ApniDukan.Application.IServices
{
    public interface IUserService
    {
        Task<ServiceResponse<List<UserResponse>>> GetAllUsers(CancellationToken cancellationToken = default);
    }
}
