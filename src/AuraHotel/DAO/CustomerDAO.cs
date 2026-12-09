using System.Data;
using System.Globalization;
using AuraHotel.Models;
using AuraHotel.Services;

namespace AuraHotel.DAO;

public sealed class CustomerDAO
{
    private const string GetAllWithBookingCountQuery = """
        SELECT c.CustomerId,
               c.FullName,
               c.CitizenId,
               c.Phone,
               c.Email,
               COUNT(b.BookingId) AS BookingCount
        FROM dbo.Customers AS c
        LEFT JOIN dbo.Bookings AS b ON b.CustomerId = c.CustomerId
        GROUP BY c.CustomerId, c.FullName, c.CitizenId, c.Phone, c.Email
        ORDER BY c.CustomerId ASC;
        """;

    private const string SearchWithBookingCountQuery = """
        SELECT c.CustomerId,
               c.FullName,
               c.CitizenId,
               c.Phone,
               c.Email,
               COUNT(b.BookingId) AS BookingCount
        FROM dbo.Customers AS c
        LEFT JOIN dbo.Bookings AS b ON b.CustomerId = c.CustomerId
        WHERE c.FullName LIKE @Keyword
           OR c.CitizenId LIKE @Keyword
           OR c.Phone LIKE @Keyword
        GROUP BY c.CustomerId, c.FullName, c.CitizenId, c.Phone, c.Email
        ORDER BY c.CustomerId ASC;
        """;

    private const string ExistsCitizenIdQuery = """
        SELECT COUNT(1)
        FROM dbo.Customers
        WHERE CitizenId = @CitizenId
          AND (@ExcludeCustomerId IS NULL OR CustomerId <> @ExcludeCustomerId);
        """;

    private const string InsertQuery = """
        INSERT INTO dbo.Customers (FullName, CitizenId, Phone, Email)
        OUTPUT INSERTED.CustomerId
        VALUES (@FullName, @CitizenId, @Phone, @Email);
        """;

    private const string UpdateQuery = """
        UPDATE dbo.Customers
        SET FullName = @FullName,
            CitizenId = @CitizenId,
            Phone = @Phone,
            Email = @Email
        WHERE CustomerId = @CustomerId;
        """;

    private const string SafeDeleteQuery = """
        DELETE FROM dbo.Customers
        WHERE CustomerId = @CustomerId
          AND NOT EXISTS (
              SELECT 1
              FROM dbo.Bookings
              WHERE CustomerId = @CustomerId
          );
        """;

    private static readonly Lazy<CustomerDAO> LazyInstance = new(static () => new CustomerDAO());
    private readonly Func<string, object?[]?, DataTable> _executeQuery;
    private readonly Func<string, object?[]?, int> _executeNonQuery;
    private readonly Func<string, object?[]?, object?> _executeScalar;

    public static CustomerDAO Instance => LazyInstance.Value;

    public CustomerDAO()
        : this(
            DataProvider.Instance.ExecuteQuery,
            DataProvider.Instance.ExecuteNonQuery,
            DataProvider.Instance.ExecuteScalar)
    {
    }

    public CustomerDAO(
        Func<string, object?[]?, DataTable> executeQuery,
        Func<string, object?[]?, int> executeNonQuery,
        Func<string, object?[]?, object?> executeScalar)
    {
        ArgumentNullException.ThrowIfNull(executeQuery);
        ArgumentNullException.ThrowIfNull(executeNonQuery);
        ArgumentNullException.ThrowIfNull(executeScalar);

        _executeQuery = executeQuery;
        _executeNonQuery = executeNonQuery;
        _executeScalar = executeScalar;
    }

    public IReadOnlyList<Customer> GetAll()
    {
        var table = _executeQuery(GetAllWithBookingCountQuery, null);
        return MapCustomers(table);
    }

    public IReadOnlyList<Customer> Search(string? keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            return GetAll();
        }

        var pattern = $"%{keyword.Trim()}%";
        var table = _executeQuery(SearchWithBookingCountQuery, [pattern]);
        return MapCustomers(table);
    }

    public bool ExistsCitizenId(string? citizenId, int? excludeCustomerId = null)
    {
        var normalized = citizenId?.Trim() ?? string.Empty;
        if (normalized.Length == 0)
        {
            return false;
        }

        var count = _executeScalar(ExistsCitizenIdQuery, [normalized, excludeCustomerId]);
        return Convert.ToInt32(count, CultureInfo.InvariantCulture) > 0;
    }

    public int Insert(Customer customer)
    {
        var (fullName, citizenId, phone, email) = ValidateCustomerPayload(customer);
        var insertedId = _executeScalar(InsertQuery, [fullName, citizenId, phone, email]);
        return Convert.ToInt32(insertedId, CultureInfo.InvariantCulture);
    }

    public bool Update(Customer customer)
    {
        var (fullName, citizenId, phone, email) = ValidateCustomerPayload(customer);
        if (customer.CustomerId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(customer), "Mã khách hàng không hợp lệ.");
        }

        return _executeNonQuery(
            UpdateQuery,
            [fullName, citizenId, phone, email, customer.CustomerId]) > 0;
    }

    public bool Delete(int customerId)
    {
        if (customerId <= 0)
        {
            return false;
        }

        return _executeNonQuery(SafeDeleteQuery, [customerId]) > 0;
    }

    private static IReadOnlyList<Customer> MapCustomers(DataTable table)
    {
        var result = new List<Customer>(table.Rows.Count);
        foreach (DataRow row in table.Rows)
        {
            result.Add(new Customer(row));
        }

        return result;
    }

    private static (string FullName, string CitizenId, string Phone, string? Email) ValidateCustomerPayload(
        Customer customer)
    {
        ArgumentNullException.ThrowIfNull(customer);

        var fullNameError = ValidationRules.ValidateCustomerFullName(customer.FullName);
        if (fullNameError is not null)
        {
            throw new ArgumentException(fullNameError, nameof(customer));
        }

        var citizenIdError = ValidationRules.ValidateCitizenId(customer.CitizenId, []);
        if (citizenIdError is not null)
        {
            throw new ArgumentException(citizenIdError, nameof(customer));
        }

        var phoneError = ValidationRules.ValidatePhone(customer.Phone);
        if (phoneError is not null)
        {
            throw new ArgumentException(phoneError, nameof(customer));
        }

        var emailError = ValidationRules.ValidateEmail(customer.Email);
        if (emailError is not null)
        {
            throw new ArgumentException(emailError, nameof(customer));
        }

        var normalizedEmail = string.IsNullOrWhiteSpace(customer.Email)
            ? null
            : customer.Email.Trim();

        return (
            customer.FullName.Trim(),
            customer.CitizenId.Trim(),
            customer.Phone.Trim(),
            normalizedEmail);
    }
}