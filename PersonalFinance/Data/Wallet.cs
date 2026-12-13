using Microsoft.EntityFrameworkCore;

namespace Norbit.Practice;

/// <summary>Движение денег по счёту. Суммы задаются в рублях без знака.</summary>
public sealed class Movement
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public required string Kind { get; set; }
    public decimal Amount { get; set; }
    public string Note { get; set; } = "";
}

/// <summary>Условия копилки, действующие с указанного дня.</summary>
public sealed class SavingTerms
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public decimal Rate { get; set; }
    public required string Basis { get; set; }
    public required string Frequency { get; set; }
}

/// <summary>Сумма, запланированная для одного раздела в конкретном месяце.</summary>
[PrimaryKey(nameof(Month), nameof(CategoryId))]
public sealed class Allocation
{
    public DateOnly Month { get; set; }
    public int CategoryId { get; set; }
    public decimal Amount { get; set; }
    public Category Category { get; set; } = null!;
}

/// <summary>Добавляет таблицы к существующей базе без удаления старых расходов.</summary>
internal static class WalletSchema
{
    public static int Upgrade(FinanceContext db) => db.Database.ExecuteSqlRaw("""
        CREATE TABLE IF NOT EXISTS Movements (
            Id INTEGER PRIMARY KEY AUTOINCREMENT, Date TEXT NOT NULL, Kind TEXT NOT NULL,
            Amount TEXT NOT NULL, Note TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS Terms (
            Id INTEGER PRIMARY KEY AUTOINCREMENT, Date TEXT NOT NULL, Rate TEXT NOT NULL,
            Basis TEXT NOT NULL, Frequency TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS Allocations (
            Month TEXT NOT NULL, CategoryId INTEGER NOT NULL REFERENCES Categories(Id) ON DELETE CASCADE,
            Amount TEXT NOT NULL, PRIMARY KEY (Month, CategoryId));
        """);
}
