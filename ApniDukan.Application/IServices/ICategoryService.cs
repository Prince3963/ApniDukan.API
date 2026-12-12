using ApniDukan.Application.ServiceResponse;
using ApniDukan.Domain.DTOs.Category;

namespace ApniDukan.Application.IServices
{
    public interface ICategoryService
    {
        Task<ServiceResponse<AddCategoryResponse>> AddCategory(AddCategoryRequest categoryRequest, CancellationToken cancellationToken);
    }
}
