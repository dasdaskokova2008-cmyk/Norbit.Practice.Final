using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;

namespace Norbit.Practice;

/// <summary>Категория с месячным бюджетом в рублях.</summary>
public sealed class Category
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public decimal Budget { get; set; }
    public bool IsActive { get; set; }
}

/// <summary>Статья, по которой можно зарегистрировать расход.</summary>
public sealed class ExpenseItem
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public int CategoryId { get; set; }
    public bool IsActive { get; set; }

    [JsonIgnore, DeleteBehavior(DeleteBehavior.Restrict)]
    public Category Category { get; set; } = null!;
}

/// <summary>Фактический расход за календарный день. Сумма хранится в копейках.</summary>
[Index(nameof(Date))]
public sealed class Expense
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public long Kopecks { get; set; }
    public string Comment { get; set; } = "";
    public int ItemId { get; set; }

    [JsonIgnore, DeleteBehavior(DeleteBehavior.Restrict)]
    public ExpenseItem Item { get; set; } = null!;
}

/// <summary>Параметры категории.</summary>
public sealed record CategoryInput(
    string Name,
    [property: JsonRequired] decimal Budget,
    bool IsActive = true);

/// <summary>Параметры статьи.</summary>
public sealed record ItemInput(string Name, int CategoryId, bool IsActive = true);

/// <summary>Данные операции. Дата передаётся в формате ГГГГ-ММ-ДД.</summary>
public sealed record ExpenseInput(DateOnly Date, decimal Amount, int ItemId, string? Comment = null);
