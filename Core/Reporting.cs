namespace Apteka.Core;

public partial class Service
{
    public List<CatalogItem> SearchCatalog(int pharmacy, string query = "", int form = 0, bool availableOnly = false, decimal? minPrice = null, decimal? maxPrice = null, string sort = "name")
    {
        if (minPrice < 0 || maxPrice < 0 || minPrice > maxPrice) throw new AppError("Проверьте диапазон цен.");
        var rows = Catalog(pharmacy, query.Trim(), form).Where(x => (!availableOnly || x.Available > 0) && (!minPrice.HasValue || x.Price >= minPrice) && (!maxPrice.HasValue || x.Price <= maxPrice));
        return (sort switch { "price" => rows.OrderBy(x => x.Price).ThenBy(x => x.Name), "price-desc" => rows.OrderByDescending(x => x.Price).ThenBy(x => x.Name), "available" => rows.OrderByDescending(x => x.Available).ThenBy(x => x.Name), _ => rows.OrderBy(x => x.Name) }).ToList();
    }
    public List<OrderRow> ReportOrders(Session actor, DateTime from, DateTime to)
    {
        store.Run(s => { Actor(s, actor, ["Administrator", "Sotrudnik"]); return true; });
        if (from.Date > to.Date) throw new AppError("Начало периода не может быть позже окончания.");
        return Orders(actor).Where(x => x.CreatedAt.Date >= from.Date && x.CreatedAt.Date <= to.Date).ToList();
    }
    public Session CurrentSession(Session actor) => store.Run(s => SessionOf(Actor(s, actor)));
}
