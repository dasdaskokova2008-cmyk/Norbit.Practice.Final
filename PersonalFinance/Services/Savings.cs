namespace Norbit.Practice;

public sealed record SavingsBalance(decimal Balance, decimal Available, decimal Pending, decimal Earned, List<Movement> Payments);

/// <summary>По истории переводов и ставок восстанавливает баланс на выбранный день.</summary>
public static class Savings
{
    /// <summary>Проценты за день становятся известны после его окончания.</summary>
    public static SavingsBalance Calculate(DateOnly today, List<Movement> entries, List<SavingTerms> terms)
    {
        if (terms.Count == 0)
            return new(0, 0, 0, 0, []);

        var rules = terms.OrderBy(t => t.Date).ThenBy(t => t.Id).ToLookup(t => t.Date);
        var flows = entries.ToLookup(m => m.Date);
        var payments = new List<Movement>();
        var rule = terms.MinBy(t => t.Date)!;
        var firstDay = rule.Date;
        decimal provisional = 0;
        decimal balance = 0, pending = 0, earned = 0, minimum = 0, monthlyFactor = 0, estimated = 0;

        for (var day = rule.Date; day <= today; day = day.AddDays(1))
        {
            rule = rules[day].LastOrDefault() ?? rule;
            foreach (var m in flows[day])
            {
                if (m.Kind == "deposit") balance += m.Amount;
                if (m.Kind == "withdraw") balance -= m.Amount;
            }
            if (day.Day == 1) provisional = 0;
            if (day == today) break;

            if (day.Day == 1 || day == firstDay)
            {
                minimum = balance;
                estimated = monthlyFactor = 0;
            }
            minimum = Math.Min(minimum, balance);
            decimal factor = rule.Rate / 100m / (DateTime.IsLeapYear(day.Year) ? 366 : 365);
            if (rule.Basis == "daily")
                pending += balance * factor;
            else
                monthlyFactor += factor;

            // Если минимум снизился, уточняем начисления за уже прошедшие дни месяца.
            decimal revised = minimum * monthlyFactor;
            pending += revised - estimated;
            estimated = revised;
            bool monthEnd = day.Day == DateTime.DaysInMonth(day.Year, day.Month);
            if (rule.Frequency == "daily" || monthEnd && (rule.Frequency == "monthly" || day.Month == 12))
            {
                decimal payment = Math.Round(pending, 2, MidpointRounding.AwayFromZero);
                if (payment == 0) continue;
                balance += payment;
                // До закрытия месяца уменьшение минимума может отозвать эту часть процентов.
                provisional = Math.Max(0, Math.Round(estimated, 2, MidpointRounding.AwayFromZero));
                earned += payment;
                pending -= payment;
                payments.Add(new Movement { Date = day, Kind = "interest", Amount = payment });
            }
        }
        return new(balance, Math.Max(0, balance - provisional), Math.Round(pending, 2, MidpointRounding.AwayFromZero), earned, payments);
    }
}
