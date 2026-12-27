using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.Tasks;
using ApniDukan.Application.IServices;
using ApniDukan.Application.RepoInterface;
using ApniDukan.Application.HttpResponse;
using ApniDukan.Domain.DTOs.Category;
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

        public CategoryService(IGenericRepo<Category> categoryRepo, IValidator<AddCategoryRequest> categoryValidator, IGenericRepo<Shop> shopRepo, IHttpContextAccessor httpContextAccessor)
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

                // 2. Read userId from the token
                var user = httpContextAccessor.HttpContext.User;
                var isAdmin = user?.IsInRole("Admin") == true;
                int.TryParse(user?.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId);

                // 3. load Shop
                var shop = await shopRepo.GetByIdAsync(categoryRequest.ShopId, cancellationToken);

                // 4. Shop-owner check role
                if (!isAdmin && (shop == null || shop.ShopOwnerId != userId))
                {
                    return HttpResponse<CategoryResponse>.FailureResponse("You are not an authorized Shop Owner please check your credentials", (int)HttpStatusCode.Forbidden);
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
                var response = new CategoryResponse
                {
                    Name = category.Name,
                    Description = category.Description
                };

                return HttpResponse<CategoryResponse>.SuccessResponse(response, "Category Added Successfully", (int)HttpStatusCode.Created);
            }
            catch(Exception ex)
            {
                Console.WriteLine($"Error in Add Category: {ex.Message}");
                return HttpResponse<CategoryResponse>.FailureResponse("An unexpected error occurred. Please try again later.", (int)HttpStatusCode.InternalServerError);
            }
        }

        public async Task<HttpResponse<List<CategoryResponse>>> GetCategory(CancellationToken cancellationToken)
        {
            try
            {
                var categories = await categoryRepo.GetAllAsync(cancellationToken);
                var response = categories
                    .Where(c => !c.IsDeleted)
                    .Select(c => new CategoryResponse
                    {
                        Name = c.Name,
                        Description = c.Description
                    })
                    .ToList();
                return HttpResponse<List<CategoryResponse>>.SuccessResponse(response, "Category Retrieved Successfully", (int)HttpStatusCode.OK);
            }
            catch(Exception ex)
            {
                Console.WriteLine($"Error in Get Category: {ex.Message}");
                return HttpResponse<List<CategoryResponse>>.FailureResponse("An unexpected error occurred. Please try again later.", (int)HttpStatusCode.InternalServerError);
            }
        }
    }
}
