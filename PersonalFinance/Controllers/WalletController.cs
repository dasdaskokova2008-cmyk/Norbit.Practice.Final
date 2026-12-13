using Microsoft.AspNetCore.Mvc;

namespace Norbit.Practice;

public sealed record MoneyInput(decimal Amount, string? Note = null);
public sealed record TransferInput(string Direction, decimal Amount);
public sealed record TermsInput(decimal? Rate, string Frequency, string Basis);
public sealed record Approval(DateOnly Month, string Method, List<PlanLine> Lines);

/// <summary>Счёт и распределение денег по месяцам.</summary>
[ApiController, Route("api/wallet")]
public class WalletController(FinanceContext db, WalletService wallet) : ControllerBase
{
    /// <summary>Получить план выбранного месяца, историю и баланс копилки.</summary>
    [HttpGet]
    public ActionResult<WalletView> Get(DateOnly? month = null)
    {
        var today = WalletService.Today;
        var date = WalletService.Start(month ?? today);
        if (date.Year == 9999) return BadRequest("Выберите другой год.");
        using var tx = db.Database.BeginTransaction();
        var result = wallet.Read(date, today);
        tx.Commit();
        return result;
    }

    /// <summary>Установить или исправить стартовую сумму выбранного месяца.</summary>
    [HttpPut("months/{month}")]
    public IActionResult SetBudget(DateOnly month, MoneyInput input)
    {
        if (month.Day != 1 || month.Year is < 1900 or > 9998 || input.Amount < 0 ||
            input.Amount > 999999999999.99m || !InputRules.ValidMoney(input.Amount))
            return BadRequest("Укажите начало месяца и сумму с точностью до копейки.");
        using var tx = db.Database.BeginTransaction();
        var entry = db.Movements.SingleOrDefault(m => m.Kind == "initial" && m.Date == month);
        if (entry == null)
        {
            entry = new Movement { Kind = "initial", Date = month };
            db.Movements.Add(entry);
        }
        entry.Amount = input.Amount;
        db.SaveChanges();
        tx.Commit();
        return Ok(entry);
    }

    /// <summary>Добавить сегодняшнее поступление на счёт.</summary>
    [HttpPost("income")]
    public IActionResult Income(MoneyInput input)
    {
        if (input.Amount <= 0 || input.Amount > 999999999999.99m || !InputRules.ValidMoney(input.Amount)
            || !InputRules.SingleLine(input.Note ?? "", 100))
            return BadRequest("Введите положительную сумму и пояснение до 100 символов.");
        var entry = new Movement { Date = WalletService.Today, Kind = "income", Amount = input.Amount, Note = input.Note?.Trim() ?? "" };
        db.Movements.Add(entry);
        db.SaveChanges();
        return Ok(entry);
    }

    /// <summary>Предварительный расчёт без сохранения изменений.</summary>
    [HttpGet("preview")]
    public ActionResult<MonthPlan> Preview(DateOnly month, string method)
    {
        if (month.Day != 1 || month.Year is < 1900 or > 9998 || method is not ("equal" or "proportional"))
            return BadRequest("Проверьте месяц и способ расчёта.");
        return wallet.Plan(month, method);
    }

    /// <summary>Подтвердить предложенное распределение. Проверяет, что план не устарел.</summary>
    [HttpPost("rebalance")]
    public IActionResult Confirm(Approval input)
    {
        if (input.Method is not ("equal" or "proportional") || input.Month.Day != 1 || input.Month.Year is < 1900 or > 9998) return BadRequest("Проверьте месяц.");
        using var tx = db.Database.BeginTransaction();
        var plan = wallet.Plan(input.Month, input.Method);
        if (plan.Shortage > 0) return Conflict("На счёте не хватает денег. Пополните его или снимите деньги из копилки.");
        if (!plan.Lines.SequenceEqual(input.Lines)) return Conflict("Суммы изменились. Обновите страницу и повторите расчёт.");
        foreach (var line in plan.Lines)
            wallet.SetLimit(input.Month, line.Id, line.Proposed);
        db.SaveChanges();
        tx.Commit();
        return Ok(wallet.Plan(input.Month));
    }
}
