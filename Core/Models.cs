using System.Security.Cryptography;
namespace Apteka.Core;
public class Entity { public int Id { get; set; } }
public class Spravochnik : Entity { public string Name { get; set; } = ""; public bool IsActive { get; set; } = true; public override string ToString() => Name; }
public class Proizvoditel : Spravochnik { }
public class Kategoriya : Spravochnik { }
public class FormaVypuska : Spravochnik { }
public class Apteka : Spravochnik { public string Address { get; set; } = ""; public string Phone { get; set; } = ""; public string Hours { get; set; } = "09:00 - 21:00"; }
public class Preparat : Spravochnik { public int ManufacturerId { get; set; } public int CategoryId { get; set; } public int FormId { get; set; } public string Ingredient { get; set; } = ""; public string Dosage { get; set; } = ""; public string Description { get; set; } = ""; public bool Prescription { get; set; } }
public class Seriya : Entity { public int DrugId { get; set; } public string Number { get; set; } = ""; public DateTime ExpiresOn { get; set; } }
public class Ostatok : Entity { public int PharmacyId { get; set; } public int BatchId { get; set; } public decimal Price { get; set; } public int OnHand { get; set; } public int Reserved { get; set; } public int Version { get; set; } }
public class Polzovatel : Entity { public string Login { get; set; } = ""; public string PasswordHash { get; set; } = ""; public string FullName { get; set; } = ""; public string Phone { get; set; } = ""; public string Role { get; set; } = "Pokupatel"; public int? PharmacyId { get; set; } public bool IsActive { get; set; } = true; }
public class Zayavka : Entity { public int UserId { get; set; } public int PharmacyId { get; set; } public string Status { get; set; } = "Новая"; public DateTime CreatedAt { get; set; } public DateTime ExpiresAt { get; set; } public string OperationKey { get; set; } = ""; public string Fingerprint { get; set; } = ""; }
public class PoziciyaZayavki : Entity { public int ReservationId { get; set; } public int DrugId { get; set; } public int Quantity { get; set; } public decimal UnitPrice { get; set; } }
public class Raspredelenie : Entity { public int ItemId { get; set; } public int StockId { get; set; } public int Quantity { get; set; } }
public class Zhurnal : Entity { public int? UserId { get; set; } public string Action { get; set; } = ""; public DateTime CreatedAt { get; set; } }
public record Session(int Id, string Login, string FullName, string Role, int? PharmacyId);
public record BasketItem(int DrugId, int Quantity, decimal ExpectedPrice);
public record CatalogItem(int Id, string Name, string Ingredient, string Dosage, string Form, string Manufacturer, bool Prescription, int Available, decimal Price, string Description);
public record OrderRow(int Id, string Buyer, string Pharmacy, string Status, DateTime CreatedAt, DateTime ExpiresAt, decimal Total, string Items);
public record StockRow(int Id, string Drug, string Batch, DateTime ExpiresOn, int OnHand, int Reserved, decimal Price, int Version) { public int Available => ExpiresOn.Date > DateTime.Today ? OnHand - Reserved : 0; public string Condition => ExpiresOn.Date <= DateTime.Today ? "Срок истек" : ExpiresOn.Date <= DateTime.Today.AddDays(30) ? "Истекает до 30 дней" : Available <= 5 ? "Мало товара" : "В норме"; }
public class AppError(string message, int status = 400) : Exception(message) { public int Status { get; } = status; }
public static class Passwords
{
    public static string Hash(string password) { var salt = RandomNumberGenerator.GetBytes(16); return "210000." + Convert.ToBase64String(salt) + "." + Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(password, salt, 210000, HashAlgorithmName.SHA256, 32)); }
    public static bool Verify(string p, string hash) { try { var a = hash.Split('.'); return CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(a[2]), Rfc2898DeriveBytes.Pbkdf2(p, Convert.FromBase64String(a[1]), int.Parse(a[0]), HashAlgorithmName.SHA256, 32)); } catch { return false; } }
}
public class State
{
    public List<Proizvoditel> Proizvoditel { get; set; } = [];
    public List<Kategoriya> Kategoriya { get; set; } = [];
    public List<FormaVypuska> FormaVypuska { get; set; } = [];
    public List<Apteka> Apteka { get; set; } = [];
    public List<Preparat> Preparat { get; set; } = [];
    public List<Seriya> Seriya { get; set; } = [];
    public List<Ostatok> Ostatok { get; set; } = [];
    public List<Polzovatel> Polzovatel { get; set; } = [];
    public List<Zayavka> Zayavka { get; set; } = [];
    public List<PoziciyaZayavki> PoziciyaZayavki { get; set; } = [];
    public List<Raspredelenie> Raspredelenie { get; set; } = [];
    public List<Zhurnal> Zhurnal { get; set; } = [];
    public static int Next<T>(IEnumerable<T> rows) where T : Entity => rows.Select(x => x.Id).DefaultIfEmpty().Max() + 1;
    public static State Demo()
    {
        var s = new State(); s.Proizvoditel.Add(new() { Id = 1, Name = "Учебный производитель" }); s.Kategoriya.Add(new() { Id = 1, Name = "Учебный ассортимент" }); s.FormaVypuska.Add(new() { Id = 1, Name = "Таблетки" });
        s.Apteka.Add(new() { Id = 1, Name = "Аптека № 1", Address = "Ярославль, учебный пункт 1", Phone = "+7 000 000-00-01" }); s.Apteka.Add(new() { Id = 2, Name = "Аптека № 2", Address = "Ярославль, учебный пункт 2" });
        for (int i = 1; i <= 8; i++) { s.Preparat.Add(new() { Id = i, Name = "Учебный препарат " + (char)(64 + i), Ingredient = "Учебное вещество " + i, Dosage = "10 мг, 20 шт.", ManufacturerId = 1, CategoryId = 1, FormId = 1, Prescription = i % 3 == 0, Description = "Демонстрационная запись. Не является медицинской рекомендацией." }); s.Seriya.Add(new() { Id = i, DrugId = i, Number = "DEMO-" + i, ExpiresOn = DateTime.Today.AddYears(1) }); s.Ostatok.Add(new() { Id = i, PharmacyId = 1, BatchId = i, Price = 100 + i * 15, OnHand = i == 1 ? 5 : 10 + i }); s.Ostatok.Add(new() { Id = 100 + i, PharmacyId = 2, BatchId = i, Price = 110 + i * 15, OnHand = 4 + i }); }
        s.Seriya.Add(new() { Id = 99, DrugId = 1, Number = "EXPIRED", ExpiresOn = DateTime.Today.AddDays(-1) }); s.Ostatok.Add(new() { Id = 99, PharmacyId = 1, BatchId = 99, Price = 115, OnHand = 3 });
        s.Polzovatel.Add(new() { Id = 1, Login = "admin", FullName = "Администратор", Role = "Administrator", PasswordHash = Passwords.Hash("AptekaAdmin2026!") });
        s.Polzovatel.Add(new() { Id = 2, Login = "sotrudnik", FullName = "Сотрудник аптеки № 1", Role = "Sotrudnik", PharmacyId = 1, PasswordHash = Passwords.Hash("AptekaStaff2026!") });
        s.Polzovatel.Add(new() { Id = 3, Login = "pokupatel", FullName = "Учебный покупатель", PasswordHash = Passwords.Hash("AptekaBuyer2026!") }); return s;
    }
}
