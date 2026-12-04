using System.ComponentModel.DataAnnotations;

namespace MotoMaintenanceTracker.Areas.Admin.ViewModels
{
    public class ServiceCategoryFormViewModel
    {
        [Display(Name = "Category name")]
        [Required(ErrorMessage = "Enter a category name.")]
        [StringLength(50, ErrorMessage = "Use 50 characters or fewer.")]
        [RegularExpression(@"[^\r\n]*\S[^\r\n]*", ErrorMessage = "Enter a category name on one line.")]
        public string Name { get; set; } = string.Empty;
    }
}
