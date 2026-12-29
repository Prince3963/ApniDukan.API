using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ApniDukan.Domain.DTOs.Category
{
    public class CategoryResponse
    {
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
    }
}
