using Microsoft.EntityFrameworkCore;
using OrdersApi.Data;
using OrdersApi.Repositories;
using OrdersApi.Services;
using OrdersApi.Services.Promotions;

var builder = WebApplication.CreateBuilder(args);

// Register controllers
builder.Services.AddControllers();

// Register SQLite database
builder.Services.AddDbContext<OrdersDbContext>(options =>
    options.UseSqlite(
        builder.Configuration.GetConnectionString("DefaultConnection")
    )
);

builder.Services.AddScoped<IOrderRepository, OrderRepository>();

// Promotion strategies are stateless, so one instance of each is shared.
// To add a promotion type, register its strategy here.
builder.Services.AddSingleton<IPromotionStrategy, PercentPromotionStrategy>();
builder.Services.AddSingleton<IPromotionStrategy, AmountPromotionStrategy>();
builder.Services.AddSingleton<IPromotionStrategy, FreeShippingPromotionStrategy>();

builder.Services.AddScoped<IOrderService, OrderService>();

// Register Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Configure HTTP pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.MapControllers();

// Apply database migrations and insert sample data.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider
        .GetRequiredService<OrdersDbContext>();

    await db.Database.MigrateAsync();

    await DbInitializer.SeedAsync(db);
}

app.Run();

public partial class Program { }