namespace MotoMaintenanceTracker.Services
{
    public interface IReminderService
    {
        Task GenerateAsync(string userId, DateTime now, CancellationToken cancellationToken);
    }
}
