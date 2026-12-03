using DemoMVC.Models.Common;

namespace DemoMVC.Services;

public interface IPaginationService
{
    Task<PagedResult<T>> GetPagedDataAsync<T>(
        IOrderedQueryable<T> orderedQuery,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
