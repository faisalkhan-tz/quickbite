using Microsoft.EntityFrameworkCore;
using Npgsql;
using QuickBite.Api.Common;
using QuickBite.Api.Data;
using QuickBite.Api.Data.Configurations;

namespace QuickBite.Api.Customers;

public sealed class CustomerService(QuickBiteDbContext db, TimeProvider clock)
{
    /// <summary>US-09: create a customer. An email can be registered only once, in any mix of case.</summary>
    public async Task<CustomerResponse> SignUpAsync(SignUpRequest request, CancellationToken ct)
    {
        var normalizedEmail = Customer.Normalize(request.Email);
        if (await db.Customers.AnyAsync(c => c.NormalizedEmail == normalizedEmail, ct))
            throw DuplicateEmail();

        var customer = new Customer
        {
            FullName = request.FullName.Trim(),
            Email = request.Email.Trim(),
            NormalizedEmail = normalizedEmail,
            Phone = request.Phone,
            JoinedAt = clock.GetUtcNowForStorage(),
        };
        db.Customers.Add(customer);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: CustomerConfiguration.UniqueEmailIndex,
        })
        {
            // Another sign-up with the same email won the race between our check and our insert.
            throw DuplicateEmail();
        }

        return ToResponse(customer);
    }

    public async Task<CustomerResponse> GetAsync(int id, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("Customer", id);
        return ToResponse(customer);
    }

    private static ConflictException DuplicateEmail() =>
        new("A customer with this email address is already registered.");

    private static CustomerResponse ToResponse(Customer c) => new(c.Id, c.FullName, c.Email, c.Phone, c.JoinedAt);
}
