namespace MotoMaintenanceTracker.ViewModels
{
    public class ServiceRecordFilters
    {
        public string? Search { get; set; }
        public int? MotorcycleId { get; set; }
        public int? ServiceCategoryId { get; set; }
        public DateOnly? FromDate { get; set; }
        public DateOnly? ToDate { get; set; }
    }
}
