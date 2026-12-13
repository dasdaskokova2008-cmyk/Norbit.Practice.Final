using Microsoft.EntityFrameworkCore;

namespace Norbit.Practice;

public sealed record PlanLine(int Id, string Name, decimal Amount, decimal Spent, decimal Proposed);
public sealed record MonthPlan(decimal? Initial, decimal Income, decimal Opening, decimal Funds,
    decimal Cash, decimal Unallocated, decimal Shortage, Dictionary<int, decimal> Limits, List<PlanLine> Lines);
public sealed record WalletView(MonthPlan Plan, SavingsBalance Savings, SavingTerms? Terms, List<Movement> History, decimal Offer);

/// <summary>Сводит бюджет месяца, движения по счёту и фактические расходы.</summary>
public sealed class WalletService(FinanceContext db)
{
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);
    public static DateOnly Start(DateOnly date) => new(date.Year, date.Month, 1);

    /// <summary>Предлагает остаток прошлого месяца до первого решения пользователя.</summary>
    public decimal Offer(DateOnly today)
    {
        var month = Start(today);
        if (db.Movements.Any(m => m.Kind == "decision" && m.Date == month)) return 0;
        var previous = Plan(month.AddMonths(-1));
        return Math.Max(0, Math.Min(previous.Cash, Plan(month).Cash));
    }

    /// <summary>Считает доступный остаток и предлагает новый план без изменения базы.</summary>
    public MonthPlan Plan(DateOnly month, string method = "proportional")
    {
        var end = month.AddMonths(1);
        var entries = db.Movements.AsNoTracking().Where(m => m.Date < end).ToList();
        var current = entries.Where(m => m.Date >= month).ToList();
        decimal Signed(Movement m) => m.Kind == "deposit" ? -m.Amount : m.Amount;
        var first = entries.Where(m => m.Kind is "initial" or "income")
            .Select(m => Start(m.Date)).DefaultIfEmpty(month).Min();
        decimal opening = entries.Where(m => m.Date < month).Sum(Signed)
            - db.Expenses.Where(e => e.Date >= first && e.Date < month).Sum(e => e.Kopecks) / 100m;
        decimal funds = opening + current.Sum(Signed);
        var expenses = db.Expenses.Where(e => e.Date >= month && e.Date < end)
            .GroupBy(e => e.Item.CategoryId).Select(g => new { Id = g.Key, Total = g.Sum(e => e.Kopecks) })
            .ToDictionary(g => g.Id, g => g.Total / 100m);
        decimal cash = funds - expenses.Values.Sum();
        var limits = db.Allocations.Where(a => a.Month == month).ToDictionary(a => a.CategoryId, a => a.Amount);
        var lines = new List<PlanLine>();
        foreach (var category in db.Categories.Where(c => c.IsActive).OrderBy(c => c.Id))
        {
            decimal limit = limits.GetValueOrDefault(category.Id, category.Budget);
            decimal spent = expenses.GetValueOrDefault(category.Id);
            lines.Add(new(category.Id, category.Name, limit, spent, Math.Max(limit, spent)));
        }

        // Доступная сумма уже учитывает траты и в отключённых разделах.
        decimal free = lines.Sum(line => line.Proposed - line.Spent);
        decimal cut = Math.Min(free, Math.Max(0, free - cash));
        if (cut > 0) lines = Redistribute(lines, cut, method);
        return new(current.FirstOrDefault(m => m.Kind == "initial")?.Amount,
            current.Where(m => m.Kind == "income").Sum(m => m.Amount), opening, funds, cash,
            cash + lines.Sum(line => line.Spent - line.Amount), Math.Max(0, -cash), limits, lines);
    }

    /// <summary>Сокращает лимиты разделов с учётом уже потраченных сумм.</summary>
    private static List<PlanLine> Redistribute(List<PlanLine> lines, decimal cut, string method)
    {
        var donors = lines.Where(line => line.Amount > line.Spent).ToList();
        while (cut > 0 && donors.Count > 0)
        {
            decimal total = donors.Sum(line => line.Amount);
            decimal target = total - cut;
            decimal Proposed(PlanLine line) => method == "equal"
                ? line.Amount - cut / donors.Count
                : target * line.Amount / total;
            var capped = donors.Where(line => Proposed(line) <= line.Spent).ToList();
            if (capped.Count == 0)
            {
                // Распределяем целые копейки и остаток округления по наибольшим дробным частям.
                var ordered = donors.OrderByDescending(line => Proposed(line) * 100 % 1).ToList();
                decimal Floor(PlanLine line) => Math.Floor(Proposed(line) * 100) / 100;
                int extra = (int)((target - ordered.Sum(Floor)) * 100);
                foreach (var line in ordered)
                    lines[lines.IndexOf(line)] = line with { Proposed = Floor(line) + (extra-- > 0 ? 0.01m : 0m) };
                break;
            }
            foreach (var line in capped)
            {
                lines[lines.IndexOf(line)] = line with { Proposed = line.Spent };
                cut -= line.Amount - line.Spent;
                donors.Remove(line);
            }
        }
        return lines;
    }

    /// <summary>Возвращает состояние копилки на сегодня и выбранный месячный план.</summary>
    public WalletView Read(DateOnly month, DateOnly today)
    {
        var entries = db.Movements.AsNoTracking().Where(m => m.Date <= today).OrderBy(m => m.Id).ToList();
        var terms = db.Terms.AsNoTracking().OrderBy(t => t.Date).ThenBy(t => t.Id).ToList();
        var savings = Savings.Calculate(today, entries, terms);
        var history = entries.Concat(savings.Payments).Where(m => m.Amount != 0)
            .OrderByDescending(m => m.Date).ThenByDescending(m => m.Id).ToList();
        return new(Plan(month), savings, terms.LastOrDefault(), history, Offer(today));
    }

    /// <summary>Сохраняет лимит только для выбранного месяца.</summary>
    public Allocation SetLimit(DateOnly month, int categoryId, decimal amount)
    {
        var limit = db.Allocations.Find(month, categoryId);
        if (limit == null)
        {
            limit = new Allocation { Month = month, CategoryId = categoryId };
            db.Allocations.Add(limit);
        }
        limit.Amount = amount;
        return limit;
    }
}
