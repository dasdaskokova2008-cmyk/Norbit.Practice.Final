using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Norbit.Practice;

/// <summary>Справочник статей расходов.</summary>
[ApiController, Route("api/items")]
public sealed class ItemsController(FinanceContext db) : ControllerBase
{
    /// <summary>Получить статьи, при необходимости только активные.</summary>
    [HttpGet]
    public List<ExpenseItem> GetAll(bool activeOnly = false) =>
        db.Items.AsNoTracking().Where(i => !activeOnly || i.IsActive).OrderBy(i => i.Id).ToList();

    /// <summary>Получить статью по коду.</summary>
    [HttpGet("{id:int}")]
    public ActionResult<ExpenseItem> Get(int id) =>
        db.Items.Find(id) is ExpenseItem item ? Ok(item) : NotFound();

    /// <summary>Создать статью в существующей категории.</summary>
    [HttpPost]
    [ProducesResponseType<ExpenseItem>(201)]
    public ActionResult<ExpenseItem> Create(ItemInput input) => Save(null, input);

    /// <summary>Изменить статью или её активность.</summary>
    [HttpPut("{id:int}")]
    public ActionResult<ExpenseItem> Update(int id, ItemInput input) => Save(id, input);

    /// <summary>Сохраняет статью после проверки категории.</summary>
    private ActionResult<ExpenseItem> Save(int? id, ItemInput input)
    {
        if (!InputRules.ValidName(input.Name))
            return BadRequest("Введите название в одну строку до 100 символов.");

        using var transaction = db.Database.BeginTransaction();
        if (!db.Categories.Any(c => c.Id == input.CategoryId))
            return BadRequest("Выберите существующий раздел бюджета.");

        var item = id.HasValue ? db.Items.Find(id.Value) : new ExpenseItem { Name = input.Name };
        if (item is null)
            return NotFound();

        item.Name = input.Name.Trim();
        item.CategoryId = input.CategoryId;
        item.IsActive = input.IsActive;
        if (!id.HasValue)
            db.Items.Add(item);

        db.SaveChanges();
        transaction.Commit();
        return id.HasValue ? Ok(item) : CreatedAtAction(nameof(Get), new { item.Id }, item);
    }

    /// <summary>Удалить статью без зарегистрированных расходов.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(204), ProducesResponseType(404), ProducesResponseType(409)]
    public IActionResult Delete(int id)
    {
        using var transaction = db.Database.BeginTransaction();
        if (db.Expenses.Any(e => e.ItemId == id))
            return Conflict("Этот вид расхода уже используется. Чтобы сохранить историю, отключите его.");
        if (db.Items.Where(i => i.Id == id).ExecuteDelete() == 0)
            return NotFound();

        transaction.Commit();
        return NoContent();
    }
}
