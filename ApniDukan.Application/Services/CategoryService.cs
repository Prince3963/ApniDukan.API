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
using ApniDukan.Application.ServiceResponse;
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

        public async Task<ServiceResponse<AddCategoryResponse>> AddCategory(AddCategoryRequest categoryRequest, CancellationToken cancellationToken)
        {
            // 1. Validate request
            var validateRequest = await categoryValidator.ValidateAsync(categoryRequest, cancellationToken);
            if (!validateRequest.IsValid)
            {
                var errorMessage = string.Join(", ", validateRequest.Errors.Select(e => e.ErrorMessage));
                return ServiceResponse<AddCategoryResponse>.FailureResponse(errorMessage, (int)HttpStatusCode.BadRequest);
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
                return ServiceResponse<AddCategoryResponse>.FailureResponse("You are not an authorized Shop Owner please check your credentials", (int)HttpStatusCode.Forbidden);
            }

            if (shop == null)
            {
                return ServiceResponse<AddCategoryResponse>.FailureResponse("Shop Not found", (int)HttpStatusCode.NotFound);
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
            var response = new AddCategoryResponse
            {
                Name = category.Name,
                Description = category.Description
            };

            return ServiceResponse<AddCategoryResponse>.SuccessResponse(response, "Category Added Successfully", (int)HttpStatusCode.Created);
        }
    }
}
