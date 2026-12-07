using System.ComponentModel.DataAnnotations;

namespace MotoMaintenanceTracker.Models
{
    public class ServiceCategory : BaseEntity
    {
        public const int NameMaxLength = 50;

        [Required]
        [StringLength(NameMaxLength)]
        public string Name { get; set; } = string.Empty;
    }
}
