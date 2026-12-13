using Microsoft.AspNetCore.Mvc;

namespace Norbit.Practice;

/// <summary>Настройки копилки и переводы между ней и основным счётом.</summary>
[ApiController, Route("api/savings")]
public sealed class SavingsController(FinanceContext db, WalletService wallet) : ControllerBase
{
    /// <summary>Создать копилку или изменить условия с сегодняшнего дня.</summary>
    [HttpPut("terms")]
    public IActionResult Configure(TermsInput input)
    {
        if (input.Rate is null or < 0 or > 100 || !InputRules.ValidMoney(input.Rate.Value)
            || input.Basis is not ("daily" or "minimum") || input.Frequency is not ("daily" or "monthly" or "yearly"))
            return BadRequest("Выберите ставку от 0 до 100%, способ расчёта и периодичность.");
        var terms = new SavingTerms { Date = WalletService.Today, Rate = input.Rate.Value,
            Frequency = input.Frequency, Basis = input.Basis };
        db.Terms.Add(terms);
        db.SaveChanges();
        return Ok(terms);
    }

    /// <summary>Закрыть предложение месяца. Ноль оставляет всю сумму на счёте.</summary>
    [HttpPost("remainder")]
    public IActionResult Decide(MoneyInput input)
    {
        using var tx = db.Database.BeginTransaction();
        var today = WalletService.Today;
        decimal offer = wallet.Offer(today);
        if (offer <= 0 || input.Amount < 0 || input.Amount > offer || !InputRules.ValidMoney(input.Amount))
            return Conflict("Остаток изменился или решение уже принято. Обновите страницу.");
        if (input.Amount > 0 && !db.Terms.Any()) return Conflict("Сначала настройте копилку.");
        if (input.Amount > 0)
            db.Movements.Add(new Movement { Kind = "deposit", Date = today, Amount = input.Amount, Note = "Остаток прошлого месяца" });
        db.Movements.Add(new Movement { Kind = "decision", Date = WalletService.Start(today) });
        db.SaveChanges();
        tx.Commit();
        return NoContent();
    }

    /// <summary>Пополнить копилку со счёта или снять доступную сумму.</summary>
    [HttpPost("transfers")]
    public IActionResult Transfer(TransferInput input)
    {
        if (input.Direction is not ("deposit" or "withdraw") || input.Amount <= 0 ||
            input.Amount > 999999999999.99m || !InputRules.ValidMoney(input.Amount))
            return BadRequest("Выберите направление и положительную сумму с точностью до копейки.");
        using var tx = db.Database.BeginTransaction();
        var today = WalletService.Today;

        var view = wallet.Read(WalletService.Start(today), today);
        if (view.Terms == null) return Conflict("Сначала настройте копилку.");
        if (input.Direction == "deposit" && input.Amount > view.Plan.Cash) return Conflict("Недостаточно денег на счёте.");
        if (input.Direction == "withdraw" && input.Amount > view.Savings.Available) return Conflict("Недостаточно денег в копилке.");
        var entry = new Movement { Kind = input.Direction, Date = today, Amount = input.Amount };
        db.Movements.Add(entry);
        db.SaveChanges();
        tx.Commit();
        return Ok(entry);
    }
}
