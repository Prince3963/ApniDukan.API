using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ApniDukan.Domain.DTOs.Category;
using FluentValidation;
using FluentValidation.Validators;

namespace ApniDukan.Application.Validator.Category
{
    public class AddCategoryRequestValidator : AbstractValidator<AddCategoryRequest>
    {
        public AddCategoryRequestValidator()
        {
            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("Category name is required.")
                .MaximumLength(50).WithMessage("Category name cannot exceed 50 characters.");
            RuleFor(x => x.Description)
                .MaximumLength(250).WithMessage("Description cannot exceed 250 characters.");
            RuleFor(x => x.ShopId)
                .GreaterThan(0).WithMessage("Shop ID must be a positive integer.")
                .When(x => x.ShopId.HasValue);
        }
    }
}
