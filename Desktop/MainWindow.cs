using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Xml.Linq;
using System.Windows.Threading;
using Apteka.Core;
using Microsoft.Win32;
namespace Apteka.Desktop;
public partial class MainWindow : Window
{
    Service service = null!; Session? user; readonly DockPanel root = new(); readonly TabControl tabs = new(); readonly TextBlock identity = new(); readonly TextBlock notice = new();
    readonly StackPanel auth = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
    readonly TextBlock workspaceTitle = new() { FontSize = 22, FontWeight = FontWeights.Bold, Margin = new Thickness(20) };
    readonly DockPanel top = new() { Margin = new Thickness(0, 0, 0, 12) };
    DataGrid? ordersGrid; TextBlock? orderCount; string orderFilter = "Все статусы"; bool refreshing;
    readonly DispatcherTimer orderTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    readonly List<BasketItem> cart = []; int pharmacy = 1; string operation = Guid.NewGuid().ToString("N"); string query = ""; int formId;
    public MainWindow()
    {
        FontSize = 14; FontFamily = new FontFamily("Segoe UI"); Background = new SolidColorBrush(Color.FromRgb(244, 247, 246)); Title = "Интернет - аптека | Калинина Д. А."; Width = 1380; Height = 820; MinWidth = 1000; MinHeight = 680; WindowStartupLocation = WindowStartupLocation.CenterScreen; Content = root;
        top.Background = new SolidColorBrush(Color.FromRgb(220, 235, 230)); DockPanel.SetDock(top, Dock.Top); root.Children.Add(top);
        workspaceTitle.Text = "ИНТЕРНЕТ - АПТЕКА"; top.Children.Add(workspaceTitle);
        DockPanel.SetDock(auth, Dock.Right); top.Children.Add(auth);
        notice.Margin = new Thickness(20, 8, 20, 8); notice.TextWrapping = TextWrapping.Wrap; DockPanel.SetDock(notice, Dock.Bottom); root.Children.Add(notice); tabs.Margin = new Thickness(16, 0, 16, 0); root.Children.Add(tabs);
        Loaded += (_, _) => Connect();
        tabs.SelectionChanged += (_, e) => { if (!refreshing && e.Source == tabs && tabs.SelectedItem is TabItem { Tag: "orders" }) ReloadOrders(); };
        orderTimer.Tick += (_, _) => { if (!refreshing && user != null && tabs.SelectedItem is TabItem { Tag: "orders" }) { try { ReloadOrders(); } catch (Exception ex) { notice.Text = "Не удалось обновить заявки: " + ex.Message; } } };
        orderTimer.Start(); Closed += (_, _) => orderTimer.Stop();
    }
    void Connect() { try { var store = new Store(); store.Initialize(); service = new(store); Refresh(); } catch (Exception e) { notice.Text = "Подключение не выполнено: " + e.Message; tabs.Items.Clear(); var p = new StackPanel(); p.Children.Add(new TextBlock { Text = "Не удалось открыть хранилище. Проверьте строку подключения.", Margin = new Thickness(20) }); p.Children.Add(Btn("Настройки подключения", Settings)); AddTab("Подключение", p); } }
    static Button Btn(string text, Action action) { var b = new Button { Content = text }; b.Click += (_, _) => { try { action(); } catch (Exception e) { MessageBox.Show(e.Message, "Интернет - аптека", MessageBoxButton.OK, MessageBoxImage.Information); } }; return b; }
    static TextBlock Label(string s) => new() { Text = s, Margin = new Thickness(5, 7, 5, 2), TextWrapping = TextWrapping.Wrap };
    static WrapPanel Row() => new() { Margin = new Thickness(0, 8, 0, 8) };
    static DockPanel Panel() => new() { LastChildFill = true };
    static DataGrid GridFor(object rows, params (string Header, string Path)[] cols) { var g = new DataGrid { ItemsSource = (System.Collections.IEnumerable)rows, IsReadOnly = true, AutoGenerateColumns = false, CanUserAddRows = false, SelectionMode = DataGridSelectionMode.Single, Margin = new Thickness(4) }; foreach (var (h, p) in cols) { var binding = new Binding(p) { Converter = new DisplayValueConverter(), ConverterCulture = System.Globalization.CultureInfo.GetCultureInfo("ru-RU") }; if (p is "CreatedAt" or "ExpiresAt") binding.StringFormat = "dd.MM.yyyy HH:mm"; if (p == "ExpiresOn") binding.StringFormat = "dd.MM.yyyy"; if (p is "Price" or "Total") binding.StringFormat = "N2"; g.Columns.Add(new DataGridTextColumn { Header = h, Binding = binding, Width = new DataGridLength(1, DataGridLengthUnitType.Star) }); } return g; }
    void AddTab(string title, object content, string? tag = null) => tabs.Items.Add(new TabItem { Header = title, Content = content, Tag = tag, Padding = new Thickness(15, 10, 15, 10) });
    void OpenTab(string tag) { var item = tabs.Items.Cast<TabItem>().FirstOrDefault(t => (string?)t.Tag == tag); if (item != null) tabs.SelectedItem = item; }
    void Refresh()
    {
        string? old = (tabs.SelectedItem as TabItem)?.Header?.ToString(); refreshing = true;
        try
        {
            identity.Text = user == null ? "Гость" : user.FullName + " | " + RoleName(user.Role); identity.VerticalAlignment = VerticalAlignment.Center; auth.Children.Clear(); auth.Children.Add(identity);
            if (user == null) { auth.Children.Add(Btn("Войти", Login)); auth.Children.Add(Btn("Регистрация", Register)); }
            else auth.Children.Add(Btn("Выйти", () => { user = null; cart.Clear(); orderFilter = "Все статусы"; Refresh(); }));
            bool admin = user?.Role == "Administrator"; bool staff = user?.Role == "Sotrudnik";
            workspaceTitle.Text = admin ? "УПРАВЛЕНИЕ АПТЕКОЙ" : staff ? "РАБОЧЕЕ МЕСТО АПТЕКИ" : "ИНТЕРНЕТ - АПТЕКА";
            top.Background = new SolidColorBrush(admin ? Color.FromRgb(222, 232, 248) : Color.FromRgb(220, 235, 230));
            Title = "Интернет - аптека | " + (user == null ? "Каталог" : RoleName(user.Role));
            tabs.Items.Clear(); ordersGrid = null; orderCount = null;
            if (admin) { OverviewTab(); AdminTab(); OrdersTab(); StockTab(); ReportsTab(); var settings = new StackPanel(); settings.Children.Add(Label("Параметры подключения доступны администратору.")); settings.Children.Add(Btn("Настроить подключение", Settings)); AddTab("Подключение", settings); }
            else if (staff) { OrdersTab(); StockTab(); CatalogTab(); ReportsTab(); }
            else { CatalogTab(); OrdersTab(); }
            var selected = tabs.Items.Cast<TabItem>().FirstOrDefault(t => t.Header?.ToString() == old); tabs.SelectedItem = selected ?? tabs.Items.Cast<TabItem>().FirstOrDefault();
            notice.Text = (service.Store.IsSql ? "SQL Server" : "Локальное хранилище") + " | " + (admin ? "Администратор: справочники, пользователи, цены и контроль всех аптек." : staff ? "Сотрудник: обработка заявок и учет товара своей аптеки." : cart.Count > 0 ? "В корзине " + cart.Sum(x => x.Quantity) + " уп. Откройте «Корзина» и нажмите «Создать заявку»." : "Учебные данные. Для заказа добавьте товар и подтвердите создание заявки.");
        }
        finally { refreshing = false; }
    }
    void OverviewTab()
    {
        var rows = service.Orders(user!); var data = service.AdminData(user!); var panel = new StackPanel { Margin = new Thickness(20) };
        panel.Children.Add(new TextBlock { Text = "Панель администратора", FontSize = 27, FontWeight = FontWeights.Bold, Margin = new Thickness(4, 8, 4, 12) });
        panel.Children.Add(Label("Управление справочниками, учетными записями, ценами и контроль всех аптечных пунктов. Подтверждение и выдачу заявок выполняет сотрудник."));
        var cards = Row(); foreach (var pair in new[] { ("Аптек", data.Apteka.Count), ("Препаратов", data.Preparat.Count), ("Пользователей", data.Polzovatel.Count), ("Заявок всего", rows.Count) })
        {
            var card = new StackPanel { Margin = new Thickness(18), MinWidth = 160 }; card.Children.Add(new TextBlock { Text = pair.Item2.ToString(), FontSize = 34, Foreground = new SolidColorBrush(Color.FromRgb(37, 75, 135)) }); card.Children.Add(Label(pair.Item1)); cards.Children.Add(new Border { Child = card, Background = Brushes.White, Margin = new Thickness(6) });
        }
        panel.Children.Add(cards);
        panel.Children.Add(Btn("Справочники и пользователи", () => OpenTab("admin"))); panel.Children.Add(Btn("Все заявки - просмотр", () => OpenTab("orders"))); panel.Children.Add(Btn("Управление ценами и остатками", () => OpenTab("stocks"))); AddTab("Обзор системы", panel, "overview");
    }

    void Login() { var d = new FormDialog(this, "Вход"); var l = d.Text("Логин"); var p = d.Password("Пароль"); d.Accept(() => { user = service.Login(l.Text, p.Password); cart.Clear(); Refresh(); }); d.ShowDialog(); }
    void Register() { var d = new FormDialog(this, "Регистрация покупателя"); var l = d.Text("Логин (3-50 символов)"); var n = d.Text("Фамилия и имя"); var ph = d.Text("Телефон"); var p = d.Password("Пароль (не менее 12 символов)"); d.Accept(() => { service.Register(l.Text, p.Password, n.Text, ph.Text); MessageBox.Show("Регистрация завершена. Теперь можно войти."); }); d.ShowDialog(); }
    void ReloadOrders()
    {
        if (user == null || ordersGrid == null) return; int? selected = (ordersGrid.SelectedItem as OrderRow)?.Id;
        var all = service.Orders(user); var shown = all.Where(x => orderFilter == "Все статусы" || x.Status == orderFilter).ToList(); ordersGrid.ItemsSource = shown;
        ordersGrid.SelectedItem = shown.FirstOrDefault(x => x.Id == selected);
        if (orderCount != null) orderCount.Text = all.Count == 0 ? "Сохраненных заявок пока нет. В каталоге выберите препарат и подтвердите кнопку «Создать заявку»." : "Всего заявок: " + all.Count + ". Показано: " + shown.Count + ". Список обновляется автоматически.";
    }
    void OrdersTab()
    {
        if (user == null) { AddTab("Мои заявки", Label("Для просмотра заявок выполните вход."), "orders"); return; }
        bool buyer = user.Role == "Pokupatel", admin = user.Role == "Administrator"; var panel = Panel(); var actions = Row(); DockPanel.SetDock(actions, Dock.Top); panel.Children.Add(actions);
        ordersGrid = GridFor(Array.Empty<OrderRow>(), ("№", "Id"), ("Покупатель", "Buyer"), ("Аптека", "Pharmacy"), ("Статус", "Status"), ("Создана", "CreatedAt"), ("До", "ExpiresAt"), ("Сумма", "Total")); var grid = ordersGrid;
        var filter = new ComboBox { ItemsSource = new[] { "Все статусы", "Новая", "Подтверждена", "Готова к выдаче", "Выдана", "Отменена", "Истек срок резерва" }, SelectedItem = orderFilter }; actions.Children.Add(filter); filter.SelectionChanged += (_, _) => { orderFilter = filter.SelectedItem?.ToString() ?? "Все статусы"; ReloadOrders(); };
        actions.Children.Add(Btn("Обновить список", ReloadOrders)); actions.Children.Add(Btn("Посмотреть состав", () => { if (grid.SelectedItem is not OrderRow z) throw new AppError("Выберите заявку."); ShowOrder(z); }));
        if (buyer) actions.Children.Add(Btn("Новая заявка", () => OpenTab("catalog")));
        var commands = new List<(Button Button, string Status)>();
        if (!admin) foreach (var pair in buyer ? new[] { ("Отменить заявку", "Отменена") } : new[] { ("Подтвердить заказ", "Подтверждена"), ("Заказ подготовлен", "Готова к выдаче"), ("Выдать заказ", "Выдана"), ("Отменить заказ", "Отменена") })
            {
                string target = pair.Item2; var button = Btn(pair.Item1, () => { if (grid.SelectedItem is not OrderRow z) throw new AppError("Выберите заявку."); if (MessageBox.Show("Заявка № " + z.Id + ": " + target + "?", "Подтвердить", MessageBoxButton.YesNo) == MessageBoxResult.Yes) { service.ChangeStatus(user, z.Id, target); ReloadOrders(); } }); actions.Children.Add(button); commands.Add((button, target));
            }
        void EnableCommands() { string? current = (grid.SelectedItem as OrderRow)?.Status; foreach (var c in commands) c.Button.IsEnabled = c.Status == "Отменена" ? current is "Новая" or "Подтверждена" or "Готова к выдаче" : (current == "Новая" && c.Status == "Подтверждена") || (current == "Подтверждена" && c.Status == "Готова к выдаче") || (current == "Готова к выдаче" && c.Status == "Выдана"); }
        grid.SelectionChanged += (_, _) => EnableCommands(); EnableCommands();
        orderCount = Label(admin ? "Администратор просматривает заявки всех аптек. Обработка и выдача - в рабочем месте сотрудника." : ""); DockPanel.SetDock(orderCount, Dock.Bottom); panel.Children.Add(orderCount); panel.Children.Add(grid);
        AddTab(buyer ? "Мои заявки" : admin ? "Все заявки (просмотр)" : "Заявки моей аптеки", panel, "orders"); ReloadOrders();
    }

    void StockTab() { var panel = Panel(); var actions = Row(); DockPanel.SetDock(actions, Dock.Top); panel.Children.Add(actions); int id = user!.Role == "Sotrudnik" ? user.PharmacyId!.Value : pharmacy; var grid = GridFor(service.Stocks(user, id), ("Препарат", "Drug"), ("Серия", "Batch"), ("Годен до", "ExpiresOn"), ("Остаток", "OnHand"), ("Резерв", "Reserved"), ("Цена", "Price"), ("Контроль", "Condition")); if (user.Role == "Administrator") { var pharmacyChoice = new ComboBox { ItemsSource = service.Pharmacies(), DisplayMemberPath = "Name", SelectedValuePath = "Id", SelectedValue = id }; actions.Children.Add(pharmacyChoice); pharmacyChoice.SelectionChanged += (_, _) => { if (pharmacyChoice.SelectedValue is int value && value != pharmacy) { pharmacy = value; Refresh(); } }; } else actions.Children.Add(Label("Рабочий пункт: аптека № " + id)); actions.Children.Add(Btn("Обновить", Refresh)); actions.Children.Add(Btn("Изменить остаток и цену", () => { if (grid.SelectedItem is not StockRow s) throw new AppError("Выберите серию."); var d = new FormDialog(this, "Остаток: " + s.Drug); var count = d.Text("Фактическое количество", s.OnHand.ToString()); var price = d.Text("Цена", s.Price.ToString()); d.Accept(() => { service.UpdateStock(user, s.Id, int.Parse(count.Text), decimal.Parse(price.Text.Replace('.', ','), System.Globalization.CultureInfo.GetCultureInfo("ru-RU")), s.Version); Refresh(); }); d.ShowDialog(); })); actions.Children.Add(Btn("Поступление", () => { var d = new FormDialog(this, "Новое поступление"); var drugs = service.Catalog(id); var drug = d.Choice("Препарат", drugs, "Name", "Id"); var num = d.Text("Номер серии"); var date = d.Date("Срок годности", DateTime.Today.AddYears(1)); var count = d.Text("Количество", "10"); var price = d.Text("Цена", "100"); d.Accept(() => { if (drug.SelectedValue is not int did) throw new AppError("Выберите препарат."); service.AddBatch(user, did, id, num.Text, date.SelectedDate ?? DateTime.Today, int.Parse(count.Text), decimal.Parse(price.Text.Replace('.', ','), System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))); Refresh(); }); d.ShowDialog(); })); actions.Children.Add(Btn("Контроль сроков и наличия", StockControl)); panel.Children.Add(grid); AddTab(user.Role == "Administrator" ? "Цены и остатки" : "Остатки моей аптеки", panel, "stocks"); }
    void AdminTab()
    {
        var panel = Panel(); var bar = Row(); DockPanel.SetDock(bar, Dock.Top); panel.Children.Add(bar); var data = service.AdminData(user!); var types = new Dictionary<string, string> { { "Preparat", "Препараты" }, { "Apteka", "Аптеки" }, { "Proizvoditel", "Производители" }, { "Kategoriya", "Категории" }, { "FormaVypuska", "Формы выпуска" }, { "Polzovatel", "Пользователи" }, { "Zhurnal", "Журнал" } }; var select = new ComboBox { ItemsSource = types, DisplayMemberPath = "Value", SelectedValuePath = "Key", SelectedIndex = 0 }; bar.Children.Add(select); var grid = GridFor(data.Preparat, ("Код", "Id"), ("Название / логин", "Name"));
        void Populate() { var key = (string)select.SelectedValue; grid.Columns.Clear(); foreach (var (h, path) in key == "Polzovatel" ? new[] { ("Код", "Id"), ("Логин", "Login"), ("Имя", "FullName"), ("Роль", "Role"), ("Активен", "IsActive") } : key == "Zhurnal" ? new[] { ("Время UTC", "CreatedAt"), ("Пользователь", "UserId"), ("Действие", "Action") } : new[] { ("Код", "Id"), ("Название", "Name"), ("Активен", "IsActive") }) grid.Columns.Add(new DataGridTextColumn { Header = h, Binding = new Binding(path) { Converter = new DisplayValueConverter() }, Width = new DataGridLength(1, DataGridLengthUnitType.Star) }); grid.ItemsSource = (System.Collections.IEnumerable)typeof(State).GetProperty(key)!.GetValue(service.AdminData(user!))!; }
        select.SelectionChanged += (_, _) => Populate(); bar.Children.Add(Btn("Добавить", () => { var name = (string)select.SelectedValue; if (name is "Polzovatel" or "Zhurnal") throw new AppError("Покупатели регистрируются через форму регистрации. Затем назначьте роль."); var type = typeof(State).GetProperty(name)!.PropertyType.GenericTypeArguments[0]; EditEntity(name, (Entity)Activator.CreateInstance(type)!); Populate(); })); bar.Children.Add(Btn("Изменить", () => { if (grid.SelectedItem is not Entity e) throw new AppError("Выберите запись."); string name = (string)select.SelectedValue; if (e is Polzovatel u) { var d = new FormDialog(this, "Права: " + u.Login); var role = d.Choice("Роль", new Dictionary<string,string> { { "Pokupatel", "Покупатель" }, { "Sotrudnik", "Сотрудник" }, { "Administrator", "Администратор" } }, "Value", "Key"); role.SelectedValue = u.Role; var ph = d.Choice("Аптека сотрудника", data.Apteka, "Name", "Id"); ph.SelectedValue = u.PharmacyId; var active = d.Check("Учетная запись активна", u.IsActive); d.Accept(() => { service.SetUser(user!, u.Id, (string)role.SelectedValue, (int?)ph.SelectedValue, active.IsChecked == true); Populate(); }); d.ShowDialog(); } else if (name != "Zhurnal") { EditEntity(name, e); Populate(); } })); bar.Children.Add(Btn("Обновить", Populate)); panel.Children.Add(grid); Populate(); AddTab("Справочники и пользователи", panel, "admin");
    }
    void EditEntity(string table, Entity entity) { var clone = (Entity)JsonSerializer.Deserialize(JsonSerializer.Serialize(entity, entity.GetType()), entity.GetType())!; var d = new FormDialog(this, "Карточка: " + table); var controls = new Dictionary<System.Reflection.PropertyInfo, Control>(); var data = service.AdminData(user!); foreach (var prop in clone.GetType().GetProperties().Where(x => x.Name != "Id")) { string label = FieldName(prop.Name); Control c; if (prop.PropertyType == typeof(bool)) c = d.Check(label, (bool)prop.GetValue(clone)!); else if (prop.PropertyType == typeof(int)) { var rows = prop.Name == "ManufacturerId" ? (object)data.Proizvoditel : prop.Name == "CategoryId" ? data.Kategoriya : data.FormaVypuska; var combo = d.Choice(label, (System.Collections.IEnumerable)rows, "Name", "Id"); combo.SelectedValue = prop.GetValue(clone); c = combo; } else c = d.Text(label, prop.GetValue(clone)?.ToString() ?? ""); controls[prop] = c; } d.Accept(() => { foreach (var (prop, c) in controls) prop.SetValue(clone, c is CheckBox ch ? ch.IsChecked == true : c is ComboBox cb ? cb.SelectedValue ?? throw new AppError("Выберите " + FieldName(prop.Name)) : ((TextBox)c).Text); service.SaveEntity(user!, table, clone); }); d.ShowDialog(); }
    void Settings() { var d = new FormDialog(this, "Подключение к базе данных"); var box = d.Text("ProjectDb (пусто = локальный режим)", service?.Store.ConnectionString ?? ""); box.Width = 580; d.Body.Children.Add(Label("Пример: Server=(localdb)\\MSSQLLocalDB;Database=InternetApteka_Kalinina;Integrated Security=True;TrustServerCertificate=True")); d.Body.Children.Add(Btn("Проверить SQL Server", () => { using var c = new Microsoft.Data.SqlClient.SqlConnection(box.Text); c.Open(); MessageBox.Show("Соединение установлено."); })); d.Accept(() => { var path = Path.Combine(AppContext.BaseDirectory, "App.config"); var xml = XDocument.Load(path); xml.Descendants("add").Single(x => (string?)x.Attribute("name") == "ProjectDb").SetAttributeValue("connectionString", box.Text.Trim()); xml.Save(path); user = null; cart.Clear(); Connect(); }); d.ShowDialog(); }
    static string RoleName(string s) => s == "Administrator" ? "Администратор" : s == "Sotrudnik" ? "Сотрудник" : "Покупатель";
    static string FieldName(string s) => new Dictionary<string, string> { { "Name", "Название" }, { "IsActive", "Активна" }, { "Address", "Адрес" }, { "Phone", "Телефон" }, { "Hours", "Режим работы" }, { "Ingredient", "Действующее вещество" }, { "Dosage", "Дозировка и упаковка" }, { "Description", "Описание" }, { "Prescription", "Рецептурный отпуск" }, { "ManufacturerId", "Производитель" }, { "CategoryId", "Категория" }, { "FormId", "Форма выпуска" } }.GetValueOrDefault(s, s);
}
public class FormDialog : Window
{
    public StackPanel Body { get; } = new() { Margin = new Thickness(18) };
    public FormDialog(Window owner, string title) { FontSize = 14; FontFamily = new FontFamily("Segoe UI"); Background = new SolidColorBrush(Color.FromRgb(244, 247, 246)); Owner = owner; Title = title; Width = 650; MaxHeight = 760; SizeToContent = SizeToContent.Height; WindowStartupLocation = WindowStartupLocation.CenterOwner; Content = new ScrollViewer { Content = Body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; }
    public TextBox Text(string label, string value = "") { Body.Children.Add(new TextBlock { Text = label, Margin = new Thickness(4, 8, 4, 0) }); var c = new TextBox { Text = value }; Body.Children.Add(c); return c; }
    public PasswordBox Password(string label) { Body.Children.Add(new TextBlock { Text = label, Margin = new Thickness(4, 8, 4, 0) }); var c = new PasswordBox(); Body.Children.Add(c); return c; }
    public ComboBox Choice(string label, System.Collections.IEnumerable rows, string display = "", string value = "") { Body.Children.Add(new TextBlock { Text = label, Margin = new Thickness(4, 8, 4, 0) }); var c = new ComboBox { ItemsSource = rows, DisplayMemberPath = display, SelectedValuePath = value, SelectedIndex = 0 }; Body.Children.Add(c); return c; }
    public CheckBox Check(string label, bool value) { var c = new CheckBox { Content = label, IsChecked = value, Margin = new Thickness(4, 10, 4, 10) }; Body.Children.Add(c); return c; }
    public DatePicker Date(string label, DateTime value) { Body.Children.Add(new TextBlock { Text = label }); var c = new DatePicker { SelectedDate = value, Margin = new Thickness(4) }; Body.Children.Add(c); return c; }
    public void Accept(Action action, string caption = "Сохранить / подтвердить") { var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) }; var ok = new Button { Content = caption, IsDefault = true }; ok.Click += (_, _) => { try { action(); DialogResult = true; } catch (Exception e) { MessageBox.Show(e.Message, "Проверьте данные"); } }; row.Children.Add(ok); var cancel = new Button { Content = "Отмена", IsCancel = true }; row.Children.Add(cancel); Body.Children.Add(row); }
}
