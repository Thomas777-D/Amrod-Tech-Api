namespace Api.Application.Customers;

public record CreateCustomerRequest(
    string Name,
    string Email,
    string CountryCode
);

public record CustomerResponse(
    Guid Id,
    string Name,
    string Email,
    string CountryCode,
    DateTime CreatedAt
);

public record CustomerListResponse(
    IReadOnlyList<CustomerResponse> Items,
    int TotalCount,
    int Page,
    int PageSize
);
