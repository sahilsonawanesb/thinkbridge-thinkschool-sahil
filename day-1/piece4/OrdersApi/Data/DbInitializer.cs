using Microsoft.EntityFrameworkCore;
using OrdersApi.Models;

namespace OrdersApi.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(OrdersDbContext db)
    {
        if (!await db.Customers.AnyAsync(c => c.Id == 1))
        {
            db.Customers.Add(new Customer
            {
                Id = 1,
                Name = "Test Customer",
                Email = "customer@example.com",
                State = "CA",
                Address = "123 Main Street, California",
                IsVip = false,
                IsBlocked = false,
                AllowInvoice = true,
                MarketingOptIn = false,
                TotalSpent = 0,
                OrderCount = 0
            });
        }

        if (!await db.Products.AnyAsync(p => p.Id == 1))
        {
            db.Products.Add(new Product
            {
                Id = 1,
                Name = "Laptop",
                Sku = "LAP-001",
                Price = 1000,
                Stock = 20,
                Weight = 5,
                IsActive = true
            });
        }

        if (!await db.Products.AnyAsync(p => p.Id == 2))
        {
            db.Products.Add(new Product
            {
                Id = 2,
                Name = "Keyboard",
                Sku = "KEY-001",
                Price = 50,
                Stock = 30,
                Weight = 1,
                IsActive = true
            });
        }

        if (!await db.Promotions.AnyAsync(p => p.Id == 1))
        {
            db.Promotions.Add(new Promotion
            {
                Id = 1,
                Code = "FREESHIP",
                Type = "FreeShipping",
                Value = 0,
                MinimumAmount = 0,
                ExpiryDate = DateTime.UtcNow.AddYears(1),
                IsActive = true
            });
        }

        await db.SaveChangesAsync();
    }
}