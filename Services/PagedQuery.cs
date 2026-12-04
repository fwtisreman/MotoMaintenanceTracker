using Microsoft.EntityFrameworkCore;
using MotoMaintenanceTracker.ViewModels;

namespace MotoMaintenanceTracker.Services
{
    internal static class PagedQuery
    {
        private const int PageSize = 10;

        public static async Task<PagedList<T>> LoadAsync<T>(IOrderedQueryable<T> query, int? page)
        {
            var totalCount = await query.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
            var pageNumber = Math.Clamp(page ?? 1, 1, totalPages);
            var items = await query.Skip((pageNumber - 1) * PageSize).Take(PageSize).ToListAsync();

            return new PagedList<T>(items, new PageInfo(pageNumber, totalPages, totalCount));
        }
    }
}
