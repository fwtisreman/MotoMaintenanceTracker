namespace MotoMaintenanceTracker.Models
{
    // A domain entity that belongs to a single signed-in account.
    public abstract class OwnedEntity : BaseEntity
    {
        public string? OwnerId { get; set; }
    }
}
