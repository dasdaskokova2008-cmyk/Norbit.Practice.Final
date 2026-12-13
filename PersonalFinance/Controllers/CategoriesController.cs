using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Norbit.Practice;

/// <summary>Управление месячными бюджетами.</summary>
[ApiController, Route("api/categories")]
public sealed class CategoriesController(FinanceContext db, WalletService wallet) : ControllerBase
{
    /// <summary>Получить все категории, включая неактивные.</summary>
    [HttpGet]
    public List<Category> GetAll() => db.Categories.AsNoTracking().OrderBy(c => c.Id).ToList();

    /// <summary>Получить категорию по коду.</summary>
    [HttpGet("{id:int}")]
    public ActionResult<Category> Get(int id) =>
        db.Categories.Find(id) is Category category ? Ok(category) : NotFound();

    /// <summary>Добавить категорию с неотрицательным месячным бюджетом.</summary>
    [HttpPost]
    [ProducesResponseType<Category>(201)]
    public ActionResult<Category> Create(CategoryInput input, DateOnly? month = null) => Save(null, input, month);

    /// <summary>Изменить название, бюджет и участие категории в плане.</summary>
    [HttpPut("{id:int}")]
    public ActionResult<Category> Update(int id, CategoryInput input, DateOnly? month = null) => Save(id, input, month);

    /// <summary>Проверяет данные и сохраняет категорию.</summary>
    private ActionResult<Category> Save(int? id, CategoryInput input, DateOnly? month)
    {
        if (!InputRules.ValidName(input.Name))
            return BadRequest("Введите название в одну строку до 100 символов.");
        if (input.Budget < 0 || !InputRules.ValidMoney(input.Budget))
            return BadRequest("Бюджет должен быть неотрицательным с точностью до копейки.");

        using var tx = db.Database.BeginTransaction();
        var category = id.HasValue ? db.Categories.Find(id.Value) : new Category { Name = input.Name };
        if (category is null)
            return NotFound();

        category.Name = input.Name.Trim();
        if (!month.HasValue) category.Budget = input.Budget;
        category.IsActive = input.IsActive;
        if (!id.HasValue)
            db.Categories.Add(category);

        db.SaveChanges();
        if (month.HasValue)
        {
            wallet.SetLimit(WalletService.Start(month.Value), category.Id, input.Budget);
            db.SaveChanges();
        }
        tx.Commit();
        category.Budget = input.Budget;
        return id.HasValue ? Ok(category) : CreatedAtAction(nameof(Get), new { category.Id }, category);
    }

    /// <summary>Удалить пустую категорию.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(204), ProducesResponseType(404), ProducesResponseType(409)]
    public IActionResult Delete(int id)
    {
        using var transaction = db.Database.BeginTransaction();
        if (db.Items.Any(item => item.CategoryId == id))
            return Conflict("В разделе есть виды расходов. Перенесите их или отключите раздел.");
        if (db.Categories.Where(c => c.Id == id).ExecuteDelete() == 0)
            return NotFound();

        transaction.Commit();
        return NoContent();
    }
}
