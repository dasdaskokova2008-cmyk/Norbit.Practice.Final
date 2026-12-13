using Microsoft.EntityFrameworkCore;

namespace Norbit.Practice;

/// <summary>Общий контекст SQLite для связанных таблиц.</summary>
public sealed class FinanceContext(DbContextOptions<FinanceContext> options) : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<ExpenseItem> Items => Set<ExpenseItem>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<Movement> Movements => Set<Movement>();
    public DbSet<SavingTerms> Terms => Set<SavingTerms>();
    public DbSet<Allocation> Allocations => Set<Allocation>();
}

/// <summary>Общие правила для текста и денежных значений.</summary>
internal static class InputRules
{
    /// <summary>Разрешает однострочные названия до 100 символов.</summary>
    internal static bool ValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && SingleLine(name, 100);

    /// <summary>Проверяет длину строки и отсутствие переносов.</summary>
    internal static bool SingleLine(string text, int limit) =>
        text.Length <= limit && text.IndexOfAny(['\r', '\n', '\u0085', '\u2028', '\u2029']) < 0;

    /// <summary>Проверяет точность суммы до копейки.</summary>
    internal static bool ValidMoney(decimal value) => decimal.Round(value, 2) == value;
}
