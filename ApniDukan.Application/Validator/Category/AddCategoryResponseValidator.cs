using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApniDukan.Domain.DTOs.Category;
using FluentValidation;

namespace ApniDukan.Application.Validator.Category
{
    public class AddCategoryResponseValidator : AbstractValidator<AddCategoryResponse>
    {
        public AddCategoryResponseValidator()
        {
            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("Category name is required.")
                .MaximumLength(100).WithMessage("Category name cannot exceed 100 characters.");
            RuleFor(x => x.Description)
                .MaximumLength(500).WithMessage("Description cannot exceed 500 characters.");
        }
    }
}
