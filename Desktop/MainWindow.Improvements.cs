using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Apteka.Core;
using Microsoft.Win32;
namespace Apteka.Desktop;

public partial class MainWindow
{
    bool availableOnly; string minimum = "", maximum = "", sort = "name";
    static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
    static decimal? PriceFilter(string text) { if (string.IsNullOrWhiteSpace(text)) return null; if (!decimal.TryParse(text.Replace('.', ','), NumberStyles.Number, Ru, out var price)) throw new AppError("Цена должна быть числом."); return price; }
    static TextBlock Heading(string text, string subtitle) { var block = new TextBlock { FontSize = 24, FontWeight = FontWeights.SemiBold, Margin = new Thickness(8, 12, 8, 8), TextWrapping = TextWrapping.Wrap }; block.Inlines.Add(new Run(text)); block.Inlines.Add(new LineBreak()); block.Inlines.Add(new Run(subtitle) { FontSize = 14, FontWeight = FontWeights.Normal, Foreground = new SolidColorBrush(Color.FromRgb(85, 106, 98)) }); return block; }
    void CatalogTab()
    {
        var panel = Panel(); var head = new StackPanel(); DockPanel.SetDock(head, Dock.Top); panel.Children.Add(head);
        head.Children.Add(Heading("Каталог препаратов", "Поиск и резервирование с получением в выбранной аптеке"));
        var pharmacies = service.Pharmacies(); if (!pharmacies.Any(x => x.Id == pharmacy)) pharmacy = pharmacies.FirstOrDefault()?.Id ?? 0;
        var bar = Row(); head.Children.Add(bar);
        var combo = new ComboBox { ItemsSource = pharmacies, SelectedValuePath = "Id", DisplayMemberPath = "Name", SelectedValue = pharmacy, Width = 190 }; bar.Children.Add(combo);
        combo.SelectionChanged += (_, _) => { if (combo.SelectedValue is int id && id != pharmacy) { if (cart.Count > 0 && MessageBox.Show("При смене аптеки корзина будет очищена. Продолжить?", "Аптека", MessageBoxButton.YesNo) != MessageBoxResult.Yes) { combo.SelectedValue = pharmacy; return; } pharmacy = id; cart.Clear(); Refresh(); } };
        var search = new TextBox { Text = query, Width = 320, ToolTip = "Название или действующее вещество" }; bar.Children.Add(search);
        var forms = service.Forms(); forms.Insert(0, new() { Id = 0, Name = "Все формы выпуска" }); var form = new ComboBox { ItemsSource = forms, SelectedValuePath = "Id", DisplayMemberPath = "Name", SelectedValue = formId, Width = 210 }; bar.Children.Add(form);
        var filters = Row(); head.Children.Add(filters); var available = new CheckBox { Content = "Только в наличии", IsChecked = availableOnly, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8) }; filters.Children.Add(available);
        filters.Children.Add(Label("Цена от")); var min = new TextBox { Text = minimum, Width = 95 }; filters.Children.Add(min); filters.Children.Add(Label("до")); var max = new TextBox { Text = maximum, Width = 95 }; filters.Children.Add(max);
        var sorting = new ComboBox { ItemsSource = new Dictionary<string, string> { { "name", "По наименованию" }, { "price", "Сначала дешевле" }, { "price-desc", "Сначала дороже" }, { "available", "По наличию" } }, DisplayMemberPath = "Value", SelectedValuePath = "Key", SelectedValue = sort, Width = 200 }; filters.Children.Add(sorting);
        void Apply() { var lower = PriceFilter(min.Text); var upper = PriceFilter(max.Text); if (lower < 0 || upper < 0 || lower > upper) throw new AppError("Проверьте диапазон цен."); query = search.Text.Trim(); formId = (int?)form.SelectedValue ?? 0; availableOnly = available.IsChecked == true; minimum = min.Text; maximum = max.Text; sort = (string)sorting.SelectedValue; PriceFilter(minimum); PriceFilter(maximum); Refresh(); OpenTab("catalog"); }
        bar.Children.Add(Btn("Найти", Apply)); search.KeyDown += (_, e) => { if (e.Key == Key.Enter) { try { Apply(); } catch (AppError ex) { MessageBox.Show(ex.Message); } } };
        filters.Children.Add(Btn("Сбросить", () => { query = ""; formId = 0; availableOnly = false; minimum = maximum = ""; sort = "name"; Refresh(); }));
        var list = service.SearchCatalog(pharmacy, query, formId, availableOnly, PriceFilter(minimum), PriceFilter(maximum), sort);
        var address = pharmacies.FirstOrDefault(x => x.Id == pharmacy); head.Children.Add(Label(address == null ? "Нет активных аптек" : address.Name + " · " + address.Address + " · " + address.Hours));
        head.Children.Add(Label(list.Count == 0 ? "Ничего не найдено. Измените запрос или сбросьте фильтры." : "Найдено: " + list.Count + " · Цена за упаковку · Доступность без просроченных серий и резервов"));
        var grid = GridFor(list, ("Наименование", "Name"), ("Действующее вещество", "Ingredient"), ("Упаковка", "Dosage"), ("Форма", "Form"), ("Доступно, уп.", "Available"), ("Цена, руб.", "Price"));
        var actions = Row(); DockPanel.SetDock(actions, Dock.Bottom); panel.Children.Add(actions);
        void Details() { if (grid.SelectedItem is not CatalogItem item) throw new AppError("Выберите препарат."); var d = new FormDialog(this, item.Name); d.Body.Children.Add(Heading(item.Name, item.Ingredient)); d.Body.Children.Add(Label(item.Dosage + " · " + item.Form + "\nПроизводитель: " + item.Manufacturer)); d.Body.Children.Add(Label(item.Prescription ? "Рецептурный отпуск. При получении сотрудник проверяет рецепт." : "Безрецептурный отпуск")); d.Body.Children.Add(Label(item.Description)); d.Body.Children.Add(Label("Доступно: " + item.Available + " уп. · Цена: " + item.Price.ToString("N2") + " руб.")); d.Body.Children.Add(Btn("Закрыть", d.Close)); d.ShowDialog(); }
        actions.Children.Add(Btn("Карточка препарата", Details)); grid.MouseDoubleClick += (_, _) => { if (grid.SelectedItem != null) Details(); };
        var add = Btn("Добавить в корзину", () => { if (grid.SelectedItem is not CatalogItem item) throw new AppError("Выберите препарат."); var d = new FormDialog(this, "Добавить препарат"); d.Body.Children.Add(Label(item.Name + " · доступно " + item.Available + " уп.")); var q = d.Text("Количество упаковок", "1"); d.Accept(() => { if (!int.TryParse(q.Text, out int count) || count <= 0) throw new AppError("Введите положительное целое количество."); int previous = cart.Where(x => x.DrugId == item.Id).Sum(x => x.Quantity); if (previous + count > item.Available) throw new AppError("Недостаточно доступного товара."); cart.RemoveAll(x => x.DrugId == item.Id); cart.Add(new(item.Id, previous + count, item.Price)); operation = Guid.NewGuid().ToString("N"); }, "Добавить"); if (d.ShowDialog() == true) Refresh(); });
        add.IsEnabled = false; grid.SelectionChanged += (_, _) => add.IsEnabled = user?.Role == "Pokupatel" && grid.SelectedItem is CatalogItem { Available: > 0 }; actions.Children.Add(add);
        actions.Children.Add(Btn("Корзина · " + cart.Sum(x => x.Quantity) + " уп. · " + cart.Sum(x => x.Quantity * x.ExpectedPrice).ToString("N2") + " руб.", Basket));
        panel.Children.Add(grid); AddTab(user?.Role == "Sotrudnik" ? "Поиск препаратов" : "Каталог", panel, "catalog");
    }
    void Basket()
    {
        if (user?.Role != "Pokupatel") throw new AppError("Для резервирования войдите как покупатель.");
        if (cart.Count == 0) throw new AppError("Корзина пуста. Добавьте препарат из каталога.");
        var d = new FormDialog(this, "Оформление заявки") { Width = 800 }; var names = service.Catalog(pharmacy); var lines = new StackPanel(); var total = Label("");
        d.Body.Children.Add(Heading("Ваша корзина", "Измените количество или удалите ненужные позиции")); d.Body.Children.Add(lines); d.Body.Children.Add(total);
        void Populate() { lines.Children.Clear(); foreach (var item in cart.ToArray()) { var row = Row(); var drug = names.First(x => x.Id == item.DrugId); row.Children.Add(new TextBlock { Text = drug.Name, Width = 235, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap }); row.Children.Add(Label(item.ExpectedPrice.ToString("N2") + " руб.")); var q = new TextBox { Text = item.Quantity.ToString(), Width = 65, MinWidth = 60 }; row.Children.Add(q); row.Children.Add(Btn("Изменить", () => { if (!int.TryParse(q.Text, out int n) || n < 1 || n > drug.Available) throw new AppError("Количество: от 1 до " + drug.Available + "."); cart[cart.IndexOf(item)] = item with { Quantity = n }; operation = Guid.NewGuid().ToString("N"); Populate(); })); row.Children.Add(Btn("Удалить", () => { cart.Remove(item); operation = Guid.NewGuid().ToString("N"); Populate(); })); lines.Children.Add(row); } total.Text = "Итого: " + cart.Sum(x => x.Quantity * x.ExpectedPrice).ToString("N2") + " руб. · " + cart.Sum(x => x.Quantity) + " уп."; }
        Populate(); var ph = service.Pharmacies().Single(x => x.Id == pharmacy); d.Body.Children.Add(Label("Пункт получения: " + ph.Name + "\n" + ph.Address + " · " + ph.Hours + "\nРезерв действует 24 часа. Оплата и получение в аптеке.")); int created = 0;
        d.Accept(() => { created = service.Reserve(user!, pharmacy, cart, operation); cart.Clear(); operation = Guid.NewGuid().ToString("N"); }, "Создать заявку");
        if (d.ShowDialog() == true) { orderFilter = "Все статусы"; Refresh(); OpenTab("orders"); ReloadOrders(); MessageBox.Show("Заявка № " + created + " создана. Ее состояние доступно в разделе «Мои заявки».", "Заявка создана"); } else Refresh();
    }
    void ShowOrder(OrderRow z) { var d = new FormDialog(this, "Заявка № " + z.Id); d.Body.Children.Add(Heading("Заявка № " + z.Id, z.Status)); d.Body.Children.Add(Label(z.Pharmacy + "\nПокупатель: " + z.Buyer + "\nСоздана: " + z.CreatedAt.ToString("dd.MM.yyyy HH:mm") + "\nРезерв до: " + z.ExpiresAt.ToString("dd.MM.yyyy HH:mm"))); d.Body.Children.Add(Label(z.Items.Replace("; ", "\n"))); d.Body.Children.Add(Label("Итого: " + z.Total.ToString("N2") + " руб.")); d.Body.Children.Add(Btn("Печать подтверждения", () => Preview("Подтверждение заявки № " + z.Id, [z.Pharmacy, z.Buyer, "Статус: " + z.Status, "Резерв до: " + z.ExpiresAt.ToString("dd.MM.yyyy HH:mm"), z.Items, "Итого: " + z.Total.ToString("N2") + " руб."]))); d.Body.Children.Add(Btn("Закрыть", d.Close)); d.ShowDialog(); }
    static string CsvCell(string value) { if (value.Length > 0 && "=+-@\t\r".Contains(value[0])) value = "'" + value; return "\"" + value.Replace("\"", "\"\"") + "\""; }
    void StockControl() { var id = user!.Role == "Sotrudnik" ? user.PharmacyId!.Value : pharmacy; var rows = service.Stocks(user, id); var d = new FormDialog(this, "Контроль сроков и наличия") { Width = 1000 }; d.Body.Children.Add(Heading("Контроль товарных запасов", "Аптека № " + id + " · " + DateTime.Today.ToString("dd.MM.yyyy"))); d.Body.Children.Add(Label("Просрочено серий: " + rows.Count(x => x.ExpiresOn.Date <= DateTime.Today) + " · Истекает до 30 дней: " + rows.Count(x => x.ExpiresOn.Date > DateTime.Today && x.ExpiresOn.Date <= DateTime.Today.AddDays(30)) + " · Мало доступного товара: " + rows.Count(x => x.Available <= 5 && x.ExpiresOn.Date > DateTime.Today))); d.Body.Children.Add(GridFor(rows.OrderBy(x => x.ExpiresOn).ToList(), ("Препарат", "Drug"), ("Серия", "Batch"), ("Годен до", "ExpiresOn"), ("Доступно", "Available"), ("Состояние", "Condition"))); d.Body.Children.Add(Btn("Экспорт остатков CSV", () => SaveCsv("Остатки", new[] { "Препарат;Серия;Годен до;Остаток;Резерв;Доступно;Цена;Контроль" }.Concat(rows.Select(x => $"{CsvCell(x.Drug)};{CsvCell(x.Batch)};{x.ExpiresOn:dd.MM.yyyy};{x.OnHand};{x.Reserved};{x.Available};{x.Price.ToString(Ru)};{CsvCell(x.Condition)}"))))); d.Body.Children.Add(Btn("Закрыть", d.Close)); d.ShowDialog(); }
    void SaveCsv(string name, IEnumerable<string> lines) { var save = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = name + "_" + DateTime.Today.ToString("yyyy-MM-dd") + ".csv" }; if (save.ShowDialog() == true) { File.WriteAllLines(save.FileName, lines, new UTF8Encoding(true)); notice.Text = "Отчет сохранен: " + save.FileName; } }
    void ReportsTab()
    {
        var panel = Panel(); var topPanel = new StackPanel(); DockPanel.SetDock(topPanel, Dock.Top); panel.Children.Add(topPanel); topPanel.Children.Add(Heading("Отчет по заявкам", "Показатели рассчитываются по доступным вашей роли аптечным пунктам")); var bar = Row(); topPanel.Children.Add(bar); var start = new DatePicker { SelectedDate = DateTime.Today.AddMonths(-1), Width = 145 }; var end = new DatePicker { SelectedDate = DateTime.Today, Width = 145 }; bar.Children.Add(Label("С")); bar.Children.Add(start); bar.Children.Add(Label("по")); bar.Children.Add(end);
        var grid = GridFor(Array.Empty<OrderRow>(), ("№", "Id"), ("Аптека", "Pharmacy"), ("Статус", "Status"), ("Дата", "CreatedAt"), ("Сумма, руб.", "Total"), ("Состав", "Items")); var sum = Label(""); topPanel.Children.Add(sum); List<OrderRow> rows = [];
        void Generate() { if (start.SelectedDate == null || end.SelectedDate == null) throw new AppError("Укажите обе даты."); rows = service.ReportOrders(user!, start.SelectedDate.Value, end.SelectedDate.Value); grid.ItemsSource = rows; sum.Text = "Всего: " + rows.Count + " · Выдано: " + rows.Count(x => x.Status == "Выдана") + " · Сумма выданных заявок: " + rows.Where(x => x.Status == "Выдана").Sum(x => x.Total).ToString("N2") + " руб.\n" + string.Join(" · ", rows.GroupBy(x => x.Status).Select(x => x.Key + ": " + x.Count())) + "\nСуммы заявок не являются кассовой выручкой."; }
        bar.Children.Add(Btn("Сформировать", Generate));
        bar.Children.Add(Btn("Экспорт CSV", () =>
        {
            Generate();
            var lines = new[] { "Номер;Аптека;Статус;Дата;Сумма;Состав" }.Concat(rows.Select(x => $"{x.Id};{CsvCell(x.Pharmacy)};{CsvCell(x.Status)};{x.CreatedAt:dd.MM.yyyy HH:mm};{x.Total.ToString(Ru)};{CsvCell(x.Items)}"));
            SaveCsv("Заявки", lines);
        }));
        bar.Children.Add(Btn("Просмотр и печать", () =>
        {
            Generate();
            var lines = new[] { "Период: " + start.SelectedDate?.ToString("dd.MM.yyyy") + " — " + end.SelectedDate?.ToString("dd.MM.yyyy"), sum.Text }.Concat(rows.Select(x => $"№ {x.Id} · {x.CreatedAt:dd.MM.yyyy} · {x.Pharmacy} · {x.Status}\n{x.Items}\nСумма: {x.Total:N2} руб."));
            Preview("Отчет по заявкам", lines);
        }));
        panel.Children.Add(grid); AddTab(user!.Role == "Administrator" ? "Сводные отчеты" : "Отчет моей аптеки", panel, "reports"); Generate();
    }
    void Preview(string title, IEnumerable<string> lines) { var doc = new FlowDocument { Background = Brushes.White, FontFamily = new FontFamily("Segoe UI"), FontSize = 16, PagePadding = new Thickness(45), ColumnWidth = double.PositiveInfinity }; doc.Blocks.Add(new Paragraph(new Run("Интернет-аптека\n" + title)) { FontSize = 22, FontWeight = FontWeights.Bold }); foreach (var line in lines) doc.Blocks.Add(new Paragraph(new Run(line))); doc.Blocks.Add(new Paragraph(new Run("Сформировано: " + DateTime.Now.ToString("dd.MM.yyyy HH:mm"))) { FontSize = 11 }); var viewer = new FlowDocumentReader { Document = doc, ViewingMode = FlowDocumentReaderViewingMode.Scroll }; new Window { Owner = this, Title = title + " — просмотр и печать", Width = 950, Height = 740, Content = viewer, WindowStartupLocation = WindowStartupLocation.CenterOwner }.ShowDialog(); }
}
