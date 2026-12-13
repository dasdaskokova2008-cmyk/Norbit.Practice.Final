using Microsoft.EntityFrameworkCore;

namespace Norbit.Practice;

/// <summary>Запускает веб-приложение и настраивает доступ к базе.</summary>
public class Program
{
    /// <summary>Регистрирует контроллеры, документацию и статические файлы Vue.</summary>
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddControllers();
        builder.Services.AddScoped<WalletService>();
        builder.Services.AddDbContext<FinanceContext>(options =>
            options.UseSqlite(builder.Configuration.GetConnectionString("Finance")));
        builder.Services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new() { Title = "Личные расходы", Version = "v1" });
            options.IncludeXmlComments(Path.ChangeExtension(typeof(Program).Assembly.Location, ".xml"));
        });

        var app = builder.Build();
        using (var scope = app.Services.CreateScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<FinanceContext>();
            if (database.Database.EnsureCreated())
                StarterData.AddTo(database);
            WalletSchema.Upgrade(database);
        }

        app.UseDefaultFiles();
        app.UseStaticFiles();
        app.UseSwagger();
        app.UseSwaggerUI();
        app.MapControllers();
        app.Run();
    }
}
