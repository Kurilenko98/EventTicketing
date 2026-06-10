namespace EventTicketing.Application.Common.Models;

/// <summary>
/// Represents a paginated subset of a larger collection, including navigation
/// metadata.
/// </summary>
/// <typeparam name="T">The type of items in the list.</typeparam>
public class PaginatedList<T>
{
    /// <summary>
    /// The items for the current page.
    /// </summary>
    public List<T> Items { get; }

    /// <summary>
    /// The current 1-based page number.
    /// </summary>
    public int PageNumber { get; }

    /// <summary>
    /// The total number of pages available.
    /// </summary>
    public int TotalPages { get; }

    /// <summary>
    /// The total number of items across all pages.
    /// </summary>
    public int TotalCount { get; }

    /// <summary>
    /// Initializes a new instance of <see cref="PaginatedList{T}"/> with the
    /// items and pagination metadata.
    /// </summary>
    /// <param name="items">The items for the current page.</param>
    /// <param name="count">Total count of all items.</param>
    /// <param name="pageNumber">Current 1-based page number.</param>
    /// <param name="pageSize">Number of items per page.</param>
    public PaginatedList(List<T> items, int count, int pageNumber, int pageSize)
    {
        PageNumber = pageNumber;
        TotalPages = (int)Math.Ceiling(count / (double)pageSize);
        TotalCount = count;
        Items = items;
    }

    /// <summary>
    /// Indicates whether there is a previous page.
    /// </summary>
    public bool HasPreviousPage => PageNumber > 1;

    /// <summary>
    /// Indicates whether there is a next page.
    /// </summary>
    public bool HasNextPage => PageNumber < TotalPages;
}