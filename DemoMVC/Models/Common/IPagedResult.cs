namespace DemoMVC.Models.Common;

public interface IPagedResult
{
    int CurrentPage { get; }
    int PageSize { get; }
    int TotalItems { get; }
    int TotalPages { get; }
    bool HasPrevious { get; }
    bool HasNext { get; }
    string SearchTerm { get; }
}
