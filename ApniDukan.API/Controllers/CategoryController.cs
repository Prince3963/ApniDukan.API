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
            if (result.Success != true)
            {
                return StatusCode(result.StatusCode, result);
            }
            return Ok(result);
        }
    }
}
