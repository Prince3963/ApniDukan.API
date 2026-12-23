using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApniDukan.Domain.ENUMs;

namespace ApniDukan.Domain.DTOs.Category
{
    public class CategoryFilterRequest
    {  
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }
}
