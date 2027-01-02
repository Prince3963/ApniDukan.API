using System.Net;
using System.Security.Claims;
using ApniDukan.Application.IServices;
using ApniDukan.Application.RepoInterface;
using ApniDukan.Application.HttpResponse;
using ApniDukan.Domain.DTOs.Category;
using ApniDukan.Domain.ENUMs;
using ApniDukan.Domain.Models;
using FluentValidation;
using Microsoft.AspNetCore.Http;

namespace ApniDukan.Application.Services
{
    public class CategoryService : ICategoryService
    {
        private readonly IGenericRepo<Category> categoryRepo;
        private readonly IGenericRepo<Shop> shopRepo;
        private readonly IValidator<AddCategoryRequest> categoryValidator;
        private readonly IHttpContextAccessor httpContextAccessor;

        public CategoryService(
            IGenericRepo<Category> categoryRepo,
            IValidator<AddCategoryRequest> categoryValidator,
            IGenericRepo<Shop> shopRepo,
            IHttpContextAccessor httpContextAccessor)
        {
            this.categoryRepo = categoryRepo;
            this.categoryValidator = categoryValidator;
            this.shopRepo = shopRepo;
            this.httpContextAccessor = httpContextAccessor;
        }

        public async Task<HttpResponse<CategoryResponse>> AddCategory(AddCategoryRequest categoryRequest, CancellationToken cancellationToken)
        {
            try
            {
                // 1. Validate request
                var validateRequest = await categoryValidator.ValidateAsync(categoryRequest, cancellationToken);
                if (!validateRequest.IsValid)
                {
                    var errorMessage = string.Join(", ", validateRequest.Errors.Select(e => e.ErrorMessage));
                    return HttpResponse<CategoryResponse>.FailureResponse(errorMessage, (int)HttpStatusCode.BadRequest);
                }

                // 2. Read userId and role from JWT claims
                var user = httpContextAccessor.HttpContext?.User;
                if (user?.Identity?.IsAuthenticated != true ||
                    !int.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId) ||
                    userId <= 0)
                {
                    return HttpResponse<CategoryResponse>.FailureResponse(
                        "Unauthorized. Invalid or missing user identity.",
                        (int)HttpStatusCode.Unauthorized);
                }

                var isAdmin = user.IsInRole(nameof(UserRole.Admin));

                // 3. Load Shop (Admin specifies ShopId; ShopOwner resolves from JWT UserId)
                Shop? shop;
                if (isAdmin)
                {
                    if (!categoryRequest.ShopId.HasValue)
                    {
                        return HttpResponse<CategoryResponse>.FailureResponse(
                            "ShopId is required for Admin requests.",
                            (int)HttpStatusCode.BadRequest);
                    }

                    shop = await shopRepo.GetAsync(
                        s => !s.IsDeleted && s.Id == categoryRequest.ShopId.Value,
                        cancellationToken);
                }
                else
                {
                    shop = await shopRepo.GetAsync(
                        s => !s.IsDeleted && s.ShopOwnerId == userId,
                        cancellationToken);
                }

                if (shop == null)
                {
                    return HttpResponse<CategoryResponse>.FailureResponse("Shop Not found", (int)HttpStatusCode.NotFound);
                }

                // 5. Create category
                var category = new Category
                {
                    Name = categoryRequest.Name,
                    Description = categoryRequest.Description,
                    ShopId = shop.Id
                };

                await categoryRepo.AddAsync(category, cancellationToken);

                // 6. Prepare response
                return HttpResponse<CategoryResponse>.SuccessResponse(
                    MapToResponse(category),
                    "Category Added Successfully",
                    (int)HttpStatusCode.Created);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in Add Category: {ex.Message}");
                return HttpResponse<CategoryResponse>.FailureResponse("An unexpected error occurred. Please try again later.", (int)HttpStatusCode.InternalServerError);
            }
        }

        public async Task<HttpResponse<List<CategoryResponse>>> GetAllCategory(int? shopId, CancellationToken cancellationToken)
        {
            try
            {
                var user = httpContextAccessor.HttpContext?.User;
                if (user?.Identity?.IsAuthenticated != true ||
                    !int.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId) ||
                    userId <= 0)
                {
                    return HttpResponse<List<CategoryResponse>>.FailureResponse(
                        "Unauthorized. Invalid or missing user identity.",
                        (int)HttpStatusCode.Unauthorized);
                }

                if (user.IsInRole(nameof(UserRole.Admin)))
                {
                    return await GetCategoriesForAdminAsync(shopId, cancellationToken);
                }

                if (user.IsInRole(nameof(UserRole.ShopOwner)))
                {
                    return await GetCategoriesForShopOwnerAsync(userId, shopId, cancellationToken);
                }

                if (user.IsInRole(nameof(UserRole.Customer)))
                {
                    return await GetCategoriesForCustomerAsync(shopId, cancellationToken);
                }

                return HttpResponse<List<CategoryResponse>>.FailureResponse(
                    "Access denied. User role is not authorized.",
                    (int)HttpStatusCode.Forbidden);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in GetAllCategory: {ex.Message}");
                return HttpResponse<List<CategoryResponse>>.FailureResponse(
                    "An unexpected error occurred. Please try again later.",
                    (int)HttpStatusCode.InternalServerError);
            }
        }

        private async Task<HttpResponse<List<CategoryResponse>>> GetCategoriesForAdminAsync(int? shopId, CancellationToken cancellationToken)
        {
            if (!shopId.HasValue)
            {
                var allCategories = await categoryRepo.GetAllByConditionAsync(c => !c.IsDeleted, cancellationToken);
                return BuildCategoryListResponse(allCategories);
            }

            return await GetCategoriesByValidatedShopIdAsync(shopId.Value, cancellationToken);
        }

        private async Task<HttpResponse<List<CategoryResponse>>> GetCategoriesForShopOwnerAsync(int userId, int? shopId, CancellationToken cancellationToken)
        {
            if (shopId.HasValue)
            {
                return HttpResponse<List<CategoryResponse>>.FailureResponse(
                    "ShopId parameter is not allowed for ShopOwner requests. Categories are resolved from your shop ownership.",
                    (int)HttpStatusCode.Forbidden);
            }

            var ownerShops = await shopRepo.GetAllByConditionAsync(
                s => !s.IsDeleted && s.ShopOwnerId == userId,
                cancellationToken);

            if (ownerShops.Count == 0)
            {
                return HttpResponse<List<CategoryResponse>>.FailureResponse(
                    "No shop found for the logged-in ShopOwner.",
                    (int)HttpStatusCode.NotFound);
            }

            var ownerShopIds = ownerShops.Select(s => s.Id).ToList();
            var categories = await categoryRepo.GetAllByConditionAsync(
                c => !c.IsDeleted && ownerShopIds.Contains(c.ShopId),
                cancellationToken);

            return BuildCategoryListResponse(categories);
        }

        private async Task<HttpResponse<List<CategoryResponse>>> GetCategoriesForCustomerAsync(int? shopId, CancellationToken cancellationToken)
        {
            if (!shopId.HasValue)
            {
                return HttpResponse<List<CategoryResponse>>.FailureResponse(
                    "A valid ShopId is required for Customer requests.",
                    (int)HttpStatusCode.BadRequest);
            }

            return await GetCategoriesByValidatedShopIdAsync(shopId.Value, cancellationToken);
        }

        private async Task<HttpResponse<List<CategoryResponse>>> GetCategoriesByValidatedShopIdAsync(int shopId, CancellationToken cancellationToken)
        {
            if (shopId <= 0)
            {
                return HttpResponse<List<CategoryResponse>>.FailureResponse(
                    "ShopId must be a positive integer.",
                    (int)HttpStatusCode.BadRequest);
            }

            var shop = await shopRepo.GetByIdAsync(shopId, cancellationToken);
            if (shop == null)
            {
                return HttpResponse<List<CategoryResponse>>.FailureResponse(
                    "Shop not found.",
                    (int)HttpStatusCode.NotFound);
            }

            var categories = await categoryRepo.GetAllByConditionAsync(
                c => !c.IsDeleted && c.ShopId == shop.Id,
                cancellationToken);

            return BuildCategoryListResponse(categories);
        }

        private static HttpResponse<List<CategoryResponse>> BuildCategoryListResponse(IReadOnlyList<Category> categories)
        {
            var response = categories.Select(MapToResponse).ToList();
            return HttpResponse<List<CategoryResponse>>.SuccessResponse(
                response,
                "Categories retrieved successfully.",
                (int)HttpStatusCode.OK);
        }

        private static CategoryResponse MapToResponse(Category category) => new()
        {
            Name = category.Name,
            Description = category.Description,
        };
    }
}
