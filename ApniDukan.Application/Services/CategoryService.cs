using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.Tasks;
using ApniDukan.Application.IServices;
using ApniDukan.Application.RepoInterface;
using ApniDukan.Application.ServiceResponse;
using ApniDukan.Domain.DTOs.Category;
using ApniDukan.Domain.Models;
using FluentValidation;

namespace ApniDukan.Application.Services
{
    public class CategoryService : ICategoryService
    {
        private readonly IGenericRepo<Category> categoryRepo;
        private readonly IGenericRepo<Shop> shopRepo;
        private readonly IValidator<AddCategoryRequest> categoryValidator;

        public CategoryService(IGenericRepo<Category> categoryRepo, IValidator<AddCategoryRequest> categoryValidator, IGenericRepo<Shop> shopRepo)
        {
            this.categoryRepo = categoryRepo;
            this.categoryValidator = categoryValidator;
            this.shopRepo = shopRepo;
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

            // 2.Validate ShopId is Exist or not
            var IsShopExist = await shopRepo.GetByIdAsync(categoryRequest.ShopId, cancellationToken);
            if (IsShopExist.Id == null)
            {
                return ServiceResponse<AddCategoryResponse>.FailureResponse("Shop not found", (int)HttpStatusCode.NotFound);
            }

            // 3. Create category
            var category = new Category
            {
                Name = categoryRequest.Name,
                Description = categoryRequest.Description,
                ShopId = IsShopExist.Id
            };

            await categoryRepo.AddAsync(category, cancellationToken);

            // 4. Prepare response
            var response = new AddCategoryResponse
            {
                Name = category.Name,
                Description = category.Description
            };

            return ServiceResponse<AddCategoryResponse>.SuccessResponse(response, "Category Added Successfully", (int)HttpStatusCode.Created);
        }
    }
}
