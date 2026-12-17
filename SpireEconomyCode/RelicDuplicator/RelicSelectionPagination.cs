namespace SpireEconomy.SpireEconomyCode.RelicDuplicator;

public static class RelicSelectionPagination
{
    public const int DefaultPageSize = 8;

    public static int GetPageCount(int itemCount, int pageSize = DefaultPageSize)
    {
        if (pageSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(pageSize));

        return itemCount <= 0 ? 0 : (itemCount + pageSize - 1) / pageSize;
    }

    public static int ClampPageIndex(int pageIndex, int itemCount, int pageSize = DefaultPageSize)
    {
        int pageCount = GetPageCount(itemCount, pageSize);
        return pageCount == 0 ? 0 : Math.Clamp(pageIndex, 0, pageCount - 1);
    }

    public static IReadOnlyList<T> GetPage<T>(
        IReadOnlyList<T> items,
        int pageIndex,
        int pageSize = DefaultPageSize)
    {
        int normalizedPage = ClampPageIndex(pageIndex, items.Count, pageSize);
        int start = normalizedPage * pageSize;
        int count = Math.Min(pageSize, items.Count - start);

        if (count <= 0)
            return [];

        List<T> page = new(count);
        for (int i = 0; i < count; i++)
            page.Add(items[start + i]);
        return page;
    }
}
