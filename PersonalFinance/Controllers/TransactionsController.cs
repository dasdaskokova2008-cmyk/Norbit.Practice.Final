using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Norbit.Practice;

/// <summary>Операция в рублях для журнала расходов.</summary>
public sealed record TransactionView(int Id, DateOnly Date, decimal Amount, int ItemId, string Comment);

/// <summary>Учёт расходов по календарным дням.</summary>
[ApiController, Route("api/transactions")]
public sealed class TransactionsController(FinanceContext db) : ControllerBase
{
    private const decimal DailyLimit = 1_000_000m;

    /// <summary>Получить расходы за всё время, конкретный день или месяц.</summary>
    /// <param name="day">Дата в формате 2026-01-15.</param>
    /// <param name="month">Месяц в формате 2026-01. Выберите только один фильтр.</param>
    [HttpGet]
    public ActionResult<List<TransactionView>> GetAll(DateOnly? day = null, string? month = null)
    {
        IQueryable<Expense> query = db.Expenses.AsNoTracking();
        if (day.HasValue && month is not null)
            return BadRequest("Выберите день или месяц.");

        if (day.HasValue)
            query = query.Where(e => e.Date == day.Value);

        if (month is not null)
        {
            if (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var first))
                return BadRequest("Укажите месяц в формате ГГГГ-ММ.");

            var last = first.AddDays(DateTime.DaysInMonth(first.Year, first.Month) - 1);
            query = query.Where(e => e.Date >= first && e.Date <= last);
        }

        return query.OrderByDescending(e => e.Date).ThenByDescending(e => e.Id)
            .AsEnumerable().Select(ToView).ToList();
    }

    /// <summary>Получить одну операцию по коду.</summary>
    [HttpGet("{id:int}")]
    public ActionResult<TransactionView> Get(int id) =>
        db.Expenses.Find(id) is Expense expense ? Ok(ToView(expense)) : NotFound();

    /// <summary>Добавить расход по активной статье в пределах миллиона рублей за день.</summary>
    [HttpPost]
    [ProducesResponseType<TransactionView>(201), ProducesResponseType(400), ProducesResponseType(409)]
    public ActionResult<TransactionView> Create(ExpenseInput input) => Save(null, input);

    /// <summary>Изменить расход. Для отключённой статьи сохраняется прежняя ссылка.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType<TransactionView>(200), ProducesResponseType(400), ProducesResponseType(404), ProducesResponseType(409)]
    public ActionResult<TransactionView> Update(int id, ExpenseInput input) => Save(id, input);

    /// <summary>Проверяет статью и дневной лимит в одной транзакции с записью.</summary>
    private ActionResult<TransactionView> Save(int? id, ExpenseInput input)
    {
        if (input.Date == default || input.Amount <= 0 || !InputRules.ValidMoney(input.Amount))
            return BadRequest("Укажите дату и положительную сумму с точностью до копейки.");
        if (!InputRules.SingleLine(input.Comment ?? "", 250))
            return BadRequest("Комментарий должен занимать одну строку до 250 символов.");

        using var transaction = db.Database.BeginTransaction();
        var expense = id.HasValue ? db.Expenses.Include(e => e.Item)
            .SingleOrDefault(e => e.Id == id.Value) : new Expense();
        if (expense is null)
            return NotFound();

        if (!id.HasValue || expense.ItemId != input.ItemId)
        {
            if (id.HasValue && !expense.Item.IsActive)
                return Conflict("Этот вид расхода отключён. Заменить его нельзя.");
            if (!db.Items.Any(i => i.Id == input.ItemId && i.IsActive))
                return BadRequest("Выберите активный вид расхода.");
        }

        // При редактировании текущая запись заменяется новой суммой.
        long otherKopecks = db.Expenses.Where(e => e.Date == input.Date && e.Id != expense.Id)
            .Sum(e => e.Kopecks);
        if (input.Amount > DailyLimit - otherKopecks / 100m)
            return Conflict("Общая сумма расходов за день превышает 1 000 000 ₽.");

        expense.Date = input.Date;
        expense.Kopecks = (long)(input.Amount * 100);
        expense.ItemId = input.ItemId;
        expense.Comment = input.Comment?.Trim() ?? "";
        if (!id.HasValue)
            db.Expenses.Add(expense);

        db.SaveChanges();
        transaction.Commit();
        var result = ToView(expense);
        return id.HasValue ? Ok(result) : CreatedAtAction(nameof(Get), new { result.Id }, result);
    }

    /// <summary>Переводит копейки из базы в рубли для ответа API.</summary>
    private static TransactionView ToView(Expense expense) =>
        new(expense.Id, expense.Date, expense.Kopecks / 100m, expense.ItemId, expense.Comment);

    /// <summary>Удалить одну операцию.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(204), ProducesResponseType(404)]
    public IActionResult Delete(int id) =>
        db.Expenses.Where(e => e.Id == id).ExecuteDelete() == 1 ? NoContent() : NotFound();
}
