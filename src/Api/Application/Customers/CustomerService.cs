using Api.Application.Exceptions;
using Api.Data;
using Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Shared.Constants;

namespace Api.Application.Customers;

public interface ICustomerService
{
    Task<CustomerResponse> CreateAsync(CreateCustomerRequest request, CancellationToken ct = default);
    Task<CustomerResponse?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<CustomerListResponse> ListAsync(string? search, int page, int pageSize, CancellationToken ct = default);
}

public class CustomerService(AppDbContext db, ILogger<CustomerService> logger) : ICustomerService
{
    public async Task<CustomerResponse> CreateAsync(CreateCustomerRequest request, CancellationToken ct = default)
    {
        if (!SadcCountryCurrency.AcceptedCurrencies.ContainsKey(request.CountryCode))
            throw new ValidationException($"Country '{request.CountryCode}' is not a SADC member state.");

        var customer = new Customer
        {
            Name        = request.Name,
            Email       = request.Email,
            CountryCode = request.CountryCode.ToUpperInvariant()
        };

        db.Customers.Add(customer);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Customer {CustomerId} created for country {CountryCode}",
            customer.Id, customer.CountryCode);

        return MapToResponse(customer);
    }

    public async Task<CustomerResponse?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var customer = await db.Customers
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        return customer is null ? null : MapToResponse(customer);
    }

    public async Task<CustomerListResponse> ListAsync(
        string? search, int page, int pageSize, CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        page     = Math.Max(1, page);

        var query = db.Customers.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(c =>
                c.Name.ToLower().Contains(term) ||
                c.Email.ToLower().Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(c => c.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => MapToResponse(c))
            .ToListAsync(ct);

        return new CustomerListResponse(items, total, page, pageSize);
    }

    private static CustomerResponse MapToResponse(Customer c) =>
        new(c.Id, c.Name, c.Email, c.CountryCode, c.CreatedAt);
}
