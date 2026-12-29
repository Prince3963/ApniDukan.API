using ApniDukan.API.Filters;
using ApniDukan.Application.IServices;
using ApniDukan.Domain.DTOs.Category;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.VisualBasic;

namespace ApniDukan.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CategoryController : ControllerBase
    {
        private readonly ICategoryService categoryService;
       
        public CategoryController(ICategoryService categoryService)
        {
            this.categoryService = categoryService;
        }

        [Authorize(Roles = "ShopOwner,Admin")]
        [HttpPost("AddCategory")]
        public async Task<IActionResult> AddCategory([FromBody] AddCategoryRequest request, CancellationToken cancellationToken)
        {
            var result = await categoryService.AddCategory(request, cancellationToken);
            return StatusCode(result.StatusCode, result);
        }

        [Authorize(Roles = "ShopOwner,Customer,Admin")]
        [HttpGet("GetAllCategory")]
        [Debounce(300)]
        public async Task<IActionResult> GetAllCategory([FromQuery] int? shopId, CancellationToken cancellationToken)
        {
            var result = await categoryService.GetAllCategory(shopId, cancellationToken);
            return StatusCode(result.StatusCode, result);
        }
    }
}