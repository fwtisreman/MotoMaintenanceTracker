namespace MotoMaintenanceTracker.ViewModels
{
    public record PageInfo(int Number, int TotalPages, int TotalCount);

    public record PagedList<T>(IReadOnlyList<T> Items, PageInfo Page);
}
