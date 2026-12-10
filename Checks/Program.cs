using Apteka.Core;
using Microsoft.Data.SqlClient;
if (args.Contains("--http")) { await HttpChecks.Run(); return; }
if (args.Contains("--schema")) { Console.Write(Store.Schema()); return; }
if (args.Contains("--init")) { new Store().Initialize(); Console.WriteLine("Схема создана, учебные данные загружены."); return; }
if (!args.Contains("--sql") && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("APTEKA_CONNECTION"))) throw new Exception("Remove APTEKA_CONNECTION for local checks, or pass --sql with an isolated empty test database.");
var folder = Path.Combine(Path.GetTempPath(), "AptekaChecks_" + Guid.NewGuid()); Directory.CreateDirectory(folder);
var store = new Store(Path.Combine(folder, "none.config"), Path.Combine(folder, "state.json"));
if (args.Contains("--sql"))
{
    var cs = Environment.GetEnvironmentVariable("APTEKA_CONNECTION"); if (string.IsNullOrEmpty(cs)) throw new Exception("APTEKA_CONNECTION must point to an isolated test database");
    using var safetyConnection = new SqlConnection(cs); safetyConnection.Open(); using var safetyCommand = new SqlCommand("SELECT COUNT(*) FROM sys.tables", safetyConnection); if ((int)safetyCommand.ExecuteScalar()! > 0) throw new Exception("SQL checks require an empty database. Existing tables are protected.");
}
store.Initialize(false); var svc = new Service(store); var buyer = svc.Login("pokupatel", "AptekaBuyer2026!"); var admin = svc.Login("admin", "AptekaAdmin2026!"); var staff = svc.Login("sotrudnik", "AptekaStaff2026!");
int passed = 0; void Check(bool ok, string name) { if (!ok) throw new Exception("FAILED: " + name); Console.WriteLine("PASS: " + name); passed++; }
void Fails(Action action, int status, string name) { try { action(); throw new Exception("Expected rejection: " + name); } catch (AppError e) { Check(e.Status == status, name); } }
Check(svc.Catalog(1).Single(x => x.Id == 1).Available == 5, "expired series excluded");
Fails(() => svc.Reserve(buyer, 1, [new(1, 0, 115)], "bad"), 400, "zero quantity rejected");
Fails(() => svc.Reserve(buyer, 1, [new(1, 1, 999)], "price"), 409, "price change rejected");
Check(svc.Orders(buyer).Count == 0, "failed order rolled back");
var outcomes = new System.Collections.Concurrent.ConcurrentBag<int>(); Parallel.For(0, 2, i => { try { svc.Reserve(buyer, 1, [new(1, 4, 115)], "race" + i); outcomes.Add(201); } catch (AppError e) { outcomes.Add(e.Status); } });
Check(outcomes.OrderBy(x => x).SequenceEqual(new[] { 201, 409 }), "concurrent reservations cannot oversell");
var z = svc.Orders(buyer).Single(); string key = store.Run(s => s.Zayavka.Single().OperationKey); Check(svc.Reserve(buyer, 1, [new(1, 4, 115)], key) == z.Id, "idempotent reserve");
Check(svc.Stocks(staff, 1).Single(x => x.Id == 1).Reserved == 4, "reserve changed once");
svc.Register("buyer_two", "BuyerTwoPassword!", "Второй покупатель", ""); var other = svc.Login("buyer_two", "BuyerTwoPassword!");
Check(svc.Orders(other).Count == 0, "foreign orders hidden"); Fails(() => svc.ChangeStatus(other, z.Id, "Отменена"), 404, "foreign cancel blocked");
Fails(() => svc.ChangeStatus(buyer, z.Id, "Выдана"), 403, "customer cannot issue");
Fails(() => svc.Stocks(buyer, 1), 403, "customer cannot access stock");
Fails(() => svc.Stocks(staff, 2), 403, "staff isolated by pharmacy");
var st = svc.Stocks(staff, 1).Single(x => x.Id == 1); Fails(() => svc.UpdateStock(staff, st.Id, 0, st.Price, st.Version), 400, "stock cannot fall below reserved");
svc.ChangeStatus(buyer, z.Id, "Отменена"); svc.ChangeStatus(buyer, z.Id, "Отменена"); Check(svc.Stocks(staff, 1).Single(x => x.Id == 1).Reserved == 0, "cancel is idempotent");
int issued = svc.Reserve(buyer, 1, [new(1, 2, 115)], "issue"); svc.ChangeStatus(staff, issued, "Подтверждена"); svc.ChangeStatus(staff, issued, "Готова к выдаче"); svc.ChangeStatus(staff, issued, "Выдана"); svc.ChangeStatus(staff, issued, "Выдана");
Check(svc.Stocks(staff, 1).Single(x => x.Id == 1).OnHand == 3, "issue decrements once");
Fails(() => svc.ChangeStatus(staff, issued, "Отменена"), 409, "terminal status protected");
int expired = svc.Reserve(buyer, 1, [new(1, 1, 115)], "expire"); store.Run(s => { var o = s.Zayavka.Single(x => x.Id == expired); o.CreatedAt = DateTime.UtcNow.AddDays(-2); o.ExpiresAt = DateTime.UtcNow.AddDays(-1); return true; });
Check(svc.Orders(buyer).Single(x => x.Id == expired).Status == "Истек срок резерва", "expired reservation released");
var current = svc.Stocks(staff, 1).Single(x => x.Id == 1); Check(current.Reserved == 0 && current.OnHand == 3, "expiry preserves on-hand"); svc.UpdateStock(staff, current.Id, 3, 115, current.Version); Fails(() => svc.UpdateStock(staff, current.Id, 4, 115, current.Version), 409, "stale stock version rejected");
Check(new Service(new Store(Path.Combine(folder, "none.config"), store.LocalFile)).Orders(buyer).Count == 3, "persistence survives reload");
Check(store.Run(s => s.Polzovatel.All(x => !x.PasswordHash.Contains("Apteka"))), "passwords stored as PBKDF2 hashes");
Fails(() => svc.ChangeStatus(admin, z.Id, "Подтверждена"), 403, "admin cannot process pharmacy orders");
Fails(() => svc.AdminData(staff), 403, "staff cannot administer users and dictionaries");
var beforeDemo = svc.Orders(buyer).Select(x => x.Id).ToHashSet();
store.Run(s => DemoOrders.Ensure(s));
var demoRows = svc.Orders(buyer).Where(x => !beforeDemo.Contains(x.Id)).ToList();
Check(demoRows.Count == 4 && demoRows.Select(x => x.Status).Distinct().Count() == 4, "four sample orders created with different statuses");
var stockSnapshot = svc.Stocks(staff, 1).Select(x => (x.Id, x.OnHand, x.Reserved)).ToArray();
store.Initialize();
Check(svc.Orders(buyer).Count == beforeDemo.Count + 4, "sample history is not duplicated on restart");
Check(svc.Stocks(staff, 1).Select(x => (x.Id, x.OnHand, x.Reserved)).SequenceEqual(stockSnapshot), "sample initialization does not reserve stock twice");
int added = svc.Reserve(buyer, 1, [new(8, 1, 220)], "after-demo");
Check(svc.Orders(buyer).Any(x => x.Id == added) && svc.Orders(staff).Any(x => x.Id == added), "new order appears immediately for buyer and pharmacy");
Check(new Service(new Store(Path.Combine(folder, "none.config"), store.LocalFile)).Orders(buyer).Any(x => x.Id == added), "new order remains visible after service restart");
Check(svc.SearchCatalog(1, "вещество 3").Single().Id == 3, "ingredient search finds exact record");
Check(svc.SearchCatalog(1, minPrice: 130, maxPrice: 160).All(x => x.Price >= 130 && x.Price <= 160), "price interval respected");
var sorted = svc.SearchCatalog(1, sort: "price-desc"); Check(sorted.Select(x => x.Price).SequenceEqual(sorted.Select(x => x.Price).OrderDescending()), "descending price sort");
Fails(() => svc.SearchCatalog(1, minPrice: 200, maxPrice: 100), 400, "reversed price range rejected");
Check(svc.SearchCatalog(1, "нет такого препарата").Count == 0, "empty search result");
Fails(() => svc.ReportOrders(buyer, DateTime.Today.AddDays(-1), DateTime.Today), 403, "buyer cannot use staff report");
Fails(() => svc.ReportOrders(staff, DateTime.Today, DateTime.Today.AddDays(-1)), 400, "reversed report dates rejected");
Check(svc.ReportOrders(staff, DateTime.Today.AddYears(-1), DateTime.Today).All(x => x.Pharmacy == "Аптека № 1"), "report limited to employee pharmacy");
Check(svc.Stocks(staff, 1).Single(x => x.Id == 99).Available == 0 && svc.Stocks(staff, 1).Single(x => x.Id == 99).Condition == "Срок истек", "expired stock flagged and unavailable");
svc.SetUser(admin, other.Id, "Pokupatel", null, false); Fails(() => svc.CurrentSession(other), 401, "disabled account invalidates existing session");
int expiryOrder = svc.Reserve(buyer, 1, [new(7, 1, 205)], "expired-at-issue"); svc.ChangeStatus(staff, expiryOrder, "Подтверждена"); svc.ChangeStatus(staff, expiryOrder, "Готова к выдаче");
store.Run(s => { s.Seriya.Single(x => x.Id == 7).ExpiresOn = DateTime.Today; return true; });
Fails(() => svc.ChangeStatus(staff, expiryOrder, "Выдана"), 409, "batch expired after reservation cannot be issued");
svc.ChangeStatus(buyer, expiryOrder, "Отменена"); Check(svc.Stocks(staff, 1).Single(x => x.Id == 7).Reserved == 0, "expired batch reservation can be cancelled");
Console.WriteLine($"{passed} checks passed ({(store.IsSql ? "SQL Server" : "local")}). Test data: {folder}");
