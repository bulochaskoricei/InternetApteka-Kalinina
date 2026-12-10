using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

public class ApiDocumentation : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var path = context.ApiDescription.RelativePath ?? ""; var method = context.ApiDescription.HttpMethod ?? "GET";
        bool publicEndpoint = path == "health" || path.StartsWith("api/v1/auth/") || method == "GET" && (path.StartsWith("api/v1/drugs") || path == "api/v1/pharmacies" || path == "api/v1/forms");
        if (publicEndpoint) operation.Security = [];
        operation.Tags = [new OpenApiTag { Name = path.Contains("auth/") ? "Вход и регистрация" : path.Contains("reservations") ? (path.Contains("reports") ? "Отчеты" : "Заявки") : path.Contains("stocks") || path.Contains("receipts") ? "Товарные запасы" : path == "health" ? "Диагностика" : "Каталог и справочники" }];
        string action = method switch { "GET" => "Получение", "POST" => "Создание", "PUT" => "Изменение", "PATCH" => "Изменение статуса", "DELETE" => "Деактивация", _ => method };
        operation.Summary = path switch
        {
            "health" => "Проверка работы сервера",
            "api/v1/auth/login" => "Вход и получение Bearer-токена на 15 минут",
            "api/v1/auth/register" => "Регистрация покупателя",
            "api/v1/auth/logout" => "Выход и отзыв токена",
            "api/v1/pharmacies" => "Активные аптеки и адреса получения",
            "api/v1/forms" => "Активные формы выпуска",
            "api/v1/drugs" when method == "GET" => "Каталог с поиском, ценовым фильтром и сортировкой",
            "api/v1/reports/reservations" => "Заявки за период в пределах полномочий сотрудника или администратора",
            _ => action + " · " + path.Replace("api/v1/", "")
        };
        operation.Description = "Учебная система Интернет-аптека. Даты операций передаются в ISO 8601. Доступ определяется текущей учетной записью, а не полями тела запроса.";
        if (!publicEndpoint) { operation.Responses.TryAdd("401", new() { Description = "Токен отсутствует, истек, отозван или учетная запись отключена" }); operation.Responses.TryAdd("403", new() { Description = "Роль или аптечный пункт не разрешают операцию" }); }
        operation.Responses.TryAdd("400", new() { Description = "Неверный формат или недопустимые значения параметров" });
        operation.Responses.TryAdd("500", new() { Description = "Внутренняя ошибка. Ответ содержит code, message и traceId" });
        if (path.Contains('{')) operation.Responses.TryAdd("404", new() { Description = "Запись не найдена или недоступна пользователю" });
        if (method != "GET") operation.Responses.TryAdd("409", new() { Description = "Конфликт остатка, цены, версии записи или состояния заявки" });
        if (path == "api/v1/reservations" && method == "POST")
        {
            operation.Parameters ??= []; operation.Parameters.Add(new() { Name = "Idempotency-Key", In = ParameterLocation.Header, Required = true, Description = "Уникальный ключ длиной до 100 символов. Повтор с тем же составом возвращает прежний номер заявки. Другой состав с тем же ключом дает 409.", Schema = new() { Type = "string", MaxLength = 100 } });
            operation.Responses.Remove("200"); operation.Responses["201"] = new() { Description = "Заявка создана или возвращена при повторе. JSON: { id: номер }" };
        }
        if (path == "api/v1/drugs" && method == "GET") operation.Description += " sort: name, price, price-desc, available. availableOnly=true исключает нулевую доступность. minPrice и maxPrice задают включительный диапазон. Цена — максимальная цена действующих серий выбранной аптеки. Пагинация не реализована; API рассчитан на учебный объем данных.";
    }
}
