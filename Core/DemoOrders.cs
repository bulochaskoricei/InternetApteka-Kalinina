namespace Apteka.Core;

/// <summary>One-time sample history for the existing educational buyer.</summary>
public static class DemoOrders
{
    public static bool Ensure(State state)
    {
        var buyer = state.Polzovatel.FirstOrDefault(x => x.Login.Equals("pokupatel", StringComparison.OrdinalIgnoreCase) && x.Role == "Pokupatel" && x.IsActive);
        if (buyer == null) return false;
        bool changed = false;
        string[] statuses = ["Новая", "Подтверждена", "Готова к выдаче", "Выдана"];
        for (int n = 0; n < statuses.Length; n++)
        {
            string key = "demo-history-v2-" + n;
            if (state.Zayavka.Any(x => x.UserId == buyer.Id && x.OperationKey == key)) continue;
            var stock = state.Ostatok.Where(x => x.PharmacyId == 1 && x.OnHand - x.Reserved >= 1 && state.Seriya.Any(b => b.Id == x.BatchId && b.ExpiresOn.Date > DateTime.Today && state.Preparat.Any(d => d.Id == b.DrugId && d.IsActive)))
             .OrderBy(x => Math.Abs(x.Id - (n + 2))).FirstOrDefault();
            if (stock == null) continue;
            var batch = state.Seriya.Single(x => x.Id == stock.BatchId);
            var order = new Zayavka { Id = State.Next(state.Zayavka), UserId = buyer.Id, PharmacyId = stock.PharmacyId, Status = statuses[n], CreatedAt = DateTime.UtcNow.AddMinutes(-(n + 1) * 20), ExpiresAt = DateTime.UtcNow.AddHours(24), OperationKey = key, Fingerprint = "Учебная заявка" };
            state.Zayavka.Add(order);
            var item = new PoziciyaZayavki { Id = State.Next(state.PoziciyaZayavki), ReservationId = order.Id, DrugId = batch.DrugId, Quantity = 1, UnitPrice = stock.Price }; state.PoziciyaZayavki.Add(item);
            state.Raspredelenie.Add(new() { Id = State.Next(state.Raspredelenie), ItemId = item.Id, StockId = stock.Id, Quantity = 1 });
            if (order.Status == "Выдана") stock.OnHand--; else stock.Reserved++;
            stock.Version++;
            state.Zhurnal.Add(new() { Id = State.Next(state.Zhurnal), UserId = buyer.Id, Action = "Добавлена учебная заявка № " + order.Id, CreatedAt = DateTime.UtcNow }); changed = true;
        }
        return changed;
    }
}
