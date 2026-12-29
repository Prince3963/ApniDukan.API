using ApniDukan.Application.HttpResponse;
using ApniDukan.Domain.DTOs.Category;

namespace ApniDukan.Application.IServices
{
    public interface ICategoryService
    {
        Task<HttpResponse<CategoryResponse>> AddCategory(AddCategoryRequest categoryRequest, CancellationToken cancellationToken);

        Task<HttpResponse<List<CategoryResponse>>> GetAllCategory(int? shopId, CancellationToken cancellationToken);
    }
}
