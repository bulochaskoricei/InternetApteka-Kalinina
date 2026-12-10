using System.Collections;
using System.Reflection;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.Data.SqlClient;
namespace Apteka.Core;
public class Store
{
    public string ConnectionString { get; }
    public string LocalFile { get; }
    public bool IsSql => !string.IsNullOrWhiteSpace(ConnectionString);
    public Store(string? config = null, string? localFile = null)
    {
        config ??= Path.Combine(AppContext.BaseDirectory, "App.config");
        ConnectionString = File.Exists(config) ? XDocument.Load(config).Descendants("connectionStrings").Elements("add").FirstOrDefault(x => (string?)x.Attribute("name") == "ProjectDb")?.Attribute("connectionString")?.Value ?? "" : "";
        ConnectionString = Environment.GetEnvironmentVariable("APTEKA_CONNECTION") ?? ConnectionString;
        LocalFile = localFile ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "InternetApteka_Kalinina", "apteka.json");
    }
    public T Run<T>(Func<State, T> action)
    {
        if (IsSql)
        {
            using var c = new SqlConnection(ConnectionString); c.Open(); using var tx = c.BeginTransaction(System.Data.IsolationLevel.Serializable);
            using (var cmd = new SqlCommand("DECLARE @r int; EXEC @r=sp_getapplock @Resource='InternetApteka.State', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=15000; IF @r<0 THROW 51000,'Database is busy',1;", c, tx)) cmd.ExecuteNonQuery();
            var s = LoadSql(c, tx); var r = action(s); SaveSql(c, tx, s); tx.Commit(); return r;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(LocalFile))!);
        var lockname = "Local\\Apteka_" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(LocalFile).ToLowerInvariant())))[..24];
        using var mutex = new Mutex(false, lockname); bool held = false;
        try
        {
            try { held = mutex.WaitOne(TimeSpan.FromSeconds(20)); } catch (AbandonedMutexException) { held = true; }
            if (!held) throw new AppError("Хранилище занято. Повторите действие.", 409);
            var s = File.Exists(LocalFile) ? JsonSerializer.Deserialize<State>(File.ReadAllText(LocalFile)) ?? throw new IOException("Пустое хранилище") : State.Demo();
            var r = action(s); string tmp = LocalFile + "." + Guid.NewGuid() + ".tmp";
            try { using (var f = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { JsonSerializer.Serialize(f, s); f.Flush(true); } if (File.Exists(LocalFile)) File.Replace(tmp, LocalFile, LocalFile + ".bak"); else File.Move(tmp, LocalFile); } finally { if (File.Exists(tmp)) File.Delete(tmp); }
            return r;
        }
        finally { if (held) mutex.ReleaseMutex(); }
    }
    static PropertyInfo[] Lists => typeof(State).GetProperties();
    static State LoadSql(SqlConnection c, SqlTransaction tx)
    {
        var s = new State(); foreach (var list in Lists) { var type = list.PropertyType.GenericTypeArguments[0]; var rows = (IList)list.GetValue(s)!; using var cmd = new SqlCommand("SELECT * FROM dbo.[" + list.Name + "]", c, tx); using var reader = cmd.ExecuteReader(); while (reader.Read()) { var row = Activator.CreateInstance(type)!; foreach (var p in type.GetProperties()) { var v = reader[p.Name]; p.SetValue(row, v == DBNull.Value ? null : v); } rows.Add(row); } }
        return s;
    }
    static void SaveSql(SqlConnection c, SqlTransaction tx, State s)
    {
        foreach (var list in Lists.Reverse()) { using var cmd = new SqlCommand("DELETE FROM dbo.[" + list.Name + "]", c, tx); cmd.ExecuteNonQuery(); }
        foreach (var list in Lists) { var type = list.PropertyType.GenericTypeArguments[0]; var props = type.GetProperties(); foreach (var row in (IEnumerable)list.GetValue(s)!) { using var cmd = new SqlCommand("INSERT INTO dbo.[" + list.Name + "] (" + string.Join(",", props.Select(p => "[" + p.Name + "]")) + ") VALUES (" + string.Join(",", props.Select((p, i) => "@p" + i)) + ")", c, tx); for (int i = 0; i < props.Length; i++) cmd.Parameters.AddWithValue("@p" + i, props[i].GetValue(row) ?? DBNull.Value); cmd.ExecuteNonQuery(); } }
    }
    public static string Schema()
    {
        var b = new System.Text.StringBuilder(); foreach (var list in Lists)
        {
            var type = list.PropertyType.GenericTypeArguments[0]; b.Append("CREATE TABLE dbo.[" + list.Name + "] (\n"); b.Append(string.Join(",\n", type.GetProperties().Select(p =>
            {
                var t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType; var sql = t == typeof(int) ? "int" : t == typeof(bool) ? "bit" : t == typeof(decimal) ? "decimal(12,2)" : t == typeof(DateTime) ? "datetime2" : "nvarchar(" + (p.Name == "Description" || p.Name == "Action" ? "2000" : "250") + ")";
                return "[" + p.Name + "] " + sql + (Nullable.GetUnderlyingType(p.PropertyType) != null ? " NULL" : " NOT NULL") + (p.Name == "Id" ? " PRIMARY KEY" : "");
            }))); b.AppendLine("\n); ");
        }
        string[] fks = ["Preparat.ManufacturerId:Proizvoditel", "Preparat.CategoryId:Kategoriya", "Preparat.FormId:FormaVypuska", "Seriya.DrugId:Preparat", "Ostatok.PharmacyId:Apteka", "Ostatok.BatchId:Seriya", "Polzovatel.PharmacyId:Apteka", "Zayavka.UserId:Polzovatel", "Zayavka.PharmacyId:Apteka", "PoziciyaZayavki.ReservationId:Zayavka", "PoziciyaZayavki.DrugId:Preparat", "Raspredelenie.ItemId:PoziciyaZayavki", "Raspredelenie.StockId:Ostatok", "Zhurnal.UserId:Polzovatel"];
        foreach (var fk in fks) { var a = fk.Split(':'); var z = a[0].Split('.'); b.AppendLine($"ALTER TABLE dbo.[{z[0]}] ADD CONSTRAINT FK_{z[0]}_{z[1]} FOREIGN KEY([{z[1]}]) REFERENCES dbo.[{a[1]}](Id);"); }
        b.AppendLine("CREATE UNIQUE INDEX UX_Login ON dbo.Polzovatel(Login); CREATE UNIQUE INDEX UX_Stock ON dbo.Ostatok(PharmacyId,BatchId); CREATE UNIQUE INDEX UX_Operation ON dbo.Zayavka(UserId,OperationKey); CREATE UNIQUE INDEX UX_Item ON dbo.PoziciyaZayavki(ReservationId,DrugId); CREATE UNIQUE INDEX UX_Allocation ON dbo.Raspredelenie(ItemId,StockId);");
        b.AppendLine("ALTER TABLE dbo.Ostatok ADD CHECK(OnHand>=0 AND Reserved>=0 AND Reserved<=OnHand AND Price>=0); ALTER TABLE dbo.PoziciyaZayavki ADD CHECK(Quantity>0 AND UnitPrice>=0); ALTER TABLE dbo.Raspredelenie ADD CHECK(Quantity>0); ALTER TABLE dbo.Zayavka ADD CHECK(ExpiresAt>CreatedAt); ALTER TABLE dbo.Polzovatel ADD CHECK(Role IN ('Pokupatel','Sotrudnik','Administrator')); "); return b.ToString();
    }
    public void Initialize(bool includeDemoOrders = true)
    {
        if (!IsSql) { Run(s => includeDemoOrders && DemoOrders.Ensure(s)); return; }
        using var c = new SqlConnection(ConnectionString); c.Open(); using var tx = c.BeginTransaction();
        using (var gate = new SqlCommand("DECLARE @r int; EXEC @r=sp_getapplock @Resource='InternetApteka.State', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=15000; IF @r<0 THROW 51000,'Database is busy',1;", c, tx)) gate.ExecuteNonQuery();
        bool created;
        using (var cmd = new SqlCommand("SELECT OBJECT_ID('dbo.Polzovatel')", c, tx)) created = cmd.ExecuteScalar() == DBNull.Value;
        if (created) { using var schema = new SqlCommand(Schema(), c, tx); schema.ExecuteNonQuery(); SaveSql(c, tx, State.Demo()); }
        else { var existing = LoadSql(c, tx); if (Lists.All(p => ((IList)p.GetValue(existing)!).Count == 0)) SaveSql(c, tx, State.Demo()); }
        if (includeDemoOrders) { var state = LoadSql(c, tx); if (DemoOrders.Ensure(state)) SaveSql(c, tx, state); }
        tx.Commit();
    }
}
