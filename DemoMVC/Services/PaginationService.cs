
using Microsoft.EntityFrameworkCore;
using DemoMVC.Models.Common;

namespace DemoMVC.Services
{
    public class PaginationService : IPaginationService
    {
        private const int DefaultPageSize = 10;
        private const int MaximumPageSize = 100;

        public async Task<PagedResult<T>>
            GetPagedDataAsync<T>(
                IOrderedQueryable<T> orderedQuery,
                int page,
                int pageSize,
                CancellationToken cancellationToken = default)
        {
            page = Math.Max(1, page);
            pageSize = pageSize <= 0
                ? DefaultPageSize
                : Math.Min(pageSize, MaximumPageSize);

            var totalItems = await orderedQuery.CountAsync(cancellationToken);
            var totalPages = (int)Math.Ceiling((double)totalItems / pageSize);
            page = totalPages == 0 ? 1 : Math.Min(page, totalPages);

            var items = await orderedQuery
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            return new PagedResult<T>
            {
                Items = items,
                CurrentPage = page,
                PageSize = pageSize,
                TotalItems = totalItems
            };
        }
    }
}
