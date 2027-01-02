namespace ApniDukan.Domain.DTOs.Category
{
    public class AddCategoryRequest
    {
        public string Name { get; set; }
        public string? Description { get; set; }
        public int? ShopId { get; set; }
    }
}
