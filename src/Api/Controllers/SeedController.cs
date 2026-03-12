using Api.Data;
using Api.Domain.Entities;
using Api.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Constants;

namespace Api.Controllers;

/// <summary>Development-only seed endpoint — generates 1,000+ orders across all countries.</summary>
[ApiController]
[Route("api/seed")]
public class SeedController(AppDbContext db, IWebHostEnvironment env) : ControllerBase
{
    private static readonly string[] ProductSkus =
        ["SKU-001", "SKU-002", "SKU-003", "SKU-004", "SKU-005", "SKU-PROMO"];

    [HttpPost]
    public async Task<IActionResult> Seed(CancellationToken ct)
    {
        if (!env.IsDevelopment())
            return Forbid();

        if (await db.Customers.AnyAsync(ct))
            return Ok(new { message = "Already seeded." });

        var rng = new Random(42);
        var countries = SadcCountryCurrency.PrimaryMapping.ToList();

        var customers = countries.Select(pair => new Customer
        {
            Name = $"Customer {pair.Key}",
            Email = $"customer.{pair.Key.ToLower()}@amrod.test",
            CountryCode = pair.Key
        }).ToList();

        db.Customers.AddRange(customers);
        await db.SaveChangesAsync(ct);

        var orders = new List<Order>();
        int ordersPerCustomer = (int)Math.Ceiling(1000.0 / customers.Count);

        foreach (var customer in customers)
        {
            var currency = SadcCountryCurrency.PrimaryMapping[customer.CountryCode];

            for (int i = 0; i < ordersPerCustomer; i++)
            {
                var lineItems = Enumerable.Range(1, rng.Next(1, 5)).Select(_ => new OrderLineItem
                {
                    ProductSku = ProductSkus[rng.Next(ProductSkus.Length)],
                    Quantity = rng.Next(1, 10),
                    UnitPrice = Math.Round((decimal)(rng.NextDouble() * 500 + 10), 2)
                }).ToList();

                var statusValues = Enum.GetValues<OrderStatus>();
                var status = statusValues[rng.Next(statusValues.Length)];

                var order = new Order
                {
                    CustomerId = customer.Id,
                    CurrencyCode = currency,
                    Status = status,
                    CreatedAt = DateTime.UtcNow.AddDays(-rng.Next(0, 365)),
                    LineItems = lineItems
                };
                order.RecalculateTotal();
                orders.Add(order);
            }
        }

        db.Orders.AddRange(orders);
        await db.SaveChangesAsync(ct);

        return Ok(new
        {
            customersCreated = customers.Count,
            ordersCreated = orders.Count
        });
    }
}
