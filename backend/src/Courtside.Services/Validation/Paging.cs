namespace Courtside.Services.Validation;

internal static class Paging
{
    /// <summary>Brings page and pageSize into range. The upper page limit keeps (page - 1) * pageSize inside an int.</summary>
    public static (int Page, int PageSize) Clamp(int page, int pageSize, int maxPageSize) =>
        (Math.Clamp(page, 1, int.MaxValue / maxPageSize), Math.Clamp(pageSize, 1, maxPageSize));
}
