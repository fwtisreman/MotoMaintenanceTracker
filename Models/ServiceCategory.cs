using System.ComponentModel.DataAnnotations;

namespace MotoMaintenanceTracker.Models
{
    public class ServiceCategory
    {
        public const int NameMaxLength = 50;

        public int Id { get; set; }

        [Required]
        [StringLength(NameMaxLength)]
        public string Name { get; set; } = string.Empty;
    }
}
