namespace Norbit.Practice;

/// <summary>Редактируемые примеры справочников при первом запуске.</summary>
internal static class StarterData
{
    /// <summary>Создаёт стартовые категории и статьи в новой базе.</summary>
    internal static int AddTo(FinanceContext db)
    {
        var food = new Category { Name = "Питание", Budget = 18000, IsActive = true };
        var travel = new Category { Name = "Транспорт", Budget = 4000, IsActive = true };
        var leisure = new Category { Name = "Досуг", Budget = 6000, IsActive = true };
        db.Items.AddRange(
            new ExpenseItem { Category = food, Name = "Продукты", IsActive = true },
            new ExpenseItem { Category = food, Name = "Кафе и рестораны", IsActive = true },
            new ExpenseItem { Category = travel, Name = "Проезд", IsActive = true },
            new ExpenseItem { Category = travel, Name = "Такси", IsActive = true },
            new ExpenseItem { Category = leisure, Name = "Кино", IsActive = true });
        return db.SaveChanges();
    }
}
