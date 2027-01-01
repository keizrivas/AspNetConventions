using AspNetConventions.Core.Abstractions.Contracts;
using AspNetConventions.Http;
using AspNetConventions.Http.Models;
using Microsoft.AspNetCore.Mvc;

namespace AspNetConventions.Tests.Integration;

/// <summary>
/// Stands in for the paged collection type of a third-party library.
/// </summary>
public sealed class PagedList<T>(IReadOnlyList<T> items, int totalCount)
{
    public IReadOnlyList<T> Items { get; } = items;

    public int TotalCount { get; } = totalCount;
}

public sealed record PagedItem(int Id);

public sealed record OtherPagedItem(string Code);

/// <summary>
/// Adapts <see cref="PagedList{T}"/>. The page number and size are left unset unless given.
/// </summary>
public sealed class PagedListAdapter<T>(int? pageNumber = null, int? pageSize = null) : ICollectionResultAdapter
{
    public int ConvertCalls { get; private set; }

    public bool CanHandle(object data) => data is PagedList<T>;

    public ICollectionResult Convert(object data)
    {
        ConvertCalls++;
        var page = (PagedList<T>)data;

        return new CollectionResult<T>(page.Items, page.TotalCount)
        {
            PageNumber = pageNumber,
            PageSize = pageSize,
        };
    }
}

/// <summary>
/// MVC endpoints used by <see cref="CollectionResultAdapterTests"/>.
/// </summary>
[Route("PagedProbe")]
public sealed class PagedProbeController : ControllerBase
{
    [HttpGet("Items")]
    public IActionResult Items() => Ok(PagedData.Items());

    [HttpGet("Direct")]
    public PagedList<PagedItem> Direct() => PagedData.Items();

    [HttpGet("Others")]
    public IActionResult Others() => Ok(PagedData.Others());

    [HttpGet("Empty")]
    public IActionResult EmptyItems() => Ok(PagedData.Empty());

    [HttpGet("Paginate")]
    public ActionResult Paginate() => PagedData.Paginate();

    [HttpGet("Paged")]
    public IActionResult Paged(int page = 1, int pageSize = 20) => Ok(PagedData.Page(page, pageSize));

    [HttpGet("PagedExplicit")]
    public IActionResult PagedExplicit(int page = 1, [FromQuery(Name = "page_size")] int size = 20) =>
        Ok(PagedData.Page(page, size));

    [HttpGet("PagedModel")]
    public IActionResult PagedModel([FromQuery] PageRequest request) =>
        Ok(PagedData.Page(request.Page, request.PageSize));

    [HttpGet("Message")]
    public ActionResult Message() => ApiResults.Ok(PagedData.Items(), "Retrieved.");
}

public sealed class PageRequest
{
    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;
}

public sealed record ExplicitPageRequest(int Page, [FromQuery(Name = "page_size")] int Size);

internal static class PagedData
{
    /// <summary>Gets a page of 60 items, so the ids show which page and size the endpoint used.</summary>
    public static PagedList<PagedItem> Page(int page, int pageSize) =>
        new([.. Enumerable.Range(1, 60).Skip((page - 1) * pageSize).Take(pageSize).Select(id => new PagedItem(id))], 60);

    public static PagedList<PagedItem> Items() => new([new PagedItem(1), new PagedItem(2)], 60);

    public static PagedList<OtherPagedItem> Others() => new([new OtherPagedItem("a")], 7);

    public static PagedList<PagedItem> Empty() => new([], 0);

    public static ApiResult<CollectionResult<PagedItem>> Paginate() =>
        ApiResults.Paginate([new PagedItem(1), new PagedItem(2)], totalRecords: 9, pageNumber: 2, pageSize: 4);
}
