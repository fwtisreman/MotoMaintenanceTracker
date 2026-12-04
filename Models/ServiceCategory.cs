using System.ComponentModel.DataAnnotations;

namespace MotoMaintenanceTracker.Models
{
    public class ServiceCategory
    {
        public int Id { get; set; }

        [Required]
        [StringLength(50)]
        public string Name { get; set; } = string.Empty;
    }
}
