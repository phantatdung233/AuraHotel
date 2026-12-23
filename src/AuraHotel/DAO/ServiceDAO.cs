using System.Data;
using System.Globalization;
using AuraHotel.Models;
using AuraHotel.Services;

namespace AuraHotel.DAO;

public sealed class ServiceDAO
{
    private const string GetAllWithUsageCountQuery = """
        SELECT s.ServiceId,
               s.ServiceName,
               s.Price,
               COUNT(bs.BookingServiceId) AS UsageCount
        FROM dbo.Services AS s
        LEFT JOIN dbo.BookingServices AS bs ON bs.ServiceId = s.ServiceId
        GROUP BY s.ServiceId, s.ServiceName, s.Price
        ORDER BY s.ServiceId ASC;
        """;

    private const string InsertQuery = """
        INSERT INTO dbo.Services (ServiceName, Price)
        OUTPUT INSERTED.ServiceId
        VALUES (@ServiceName, @Price);
        """;

    // Chỉ sửa bảng Services. Không đụng BookingServices.UnitPrice để giữ giá lịch sử.
    private const string UpdateQuery = """
        UPDATE dbo.Services
        SET ServiceName = @ServiceName,
            Price = @Price
        WHERE ServiceId = @ServiceId;
        """;

    private const string SafeDeleteQuery = """
        DELETE FROM dbo.Services
        WHERE ServiceId = @ServiceId
          AND NOT EXISTS (
              SELECT 1
              FROM dbo.BookingServices
              WHERE ServiceId = @ServiceId
          );
        """;

    private static readonly Lazy<ServiceDAO> LazyInstance = new(static () => new ServiceDAO());
    private readonly Func<string, object?[]?, DataTable> _executeQuery;
    private readonly Func<string, object?[]?, int> _executeNonQuery;
    private readonly Func<string, object?[]?, object?> _executeScalar;

    public static ServiceDAO Instance => LazyInstance.Value;

    public ServiceDAO()
        : this(
            DataProvider.Instance.ExecuteQuery,
            DataProvider.Instance.ExecuteNonQuery,
            DataProvider.Instance.ExecuteScalar)
    {
    }

    public ServiceDAO(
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

    public IReadOnlyList<Service> GetAll()
    {
        var table = _executeQuery(GetAllWithUsageCountQuery, null);
        var result = new List<Service>(table.Rows.Count);

        foreach (DataRow row in table.Rows)
        {
            result.Add(new Service(row));
        }

        return result;
    }

    public int Insert(Service service)
    {
        var normalizedName = ValidateServicePayload(service);
        var insertedId = _executeScalar(InsertQuery, [normalizedName, service.Price]);
        return Convert.ToInt32(insertedId, CultureInfo.InvariantCulture);
    }

    public bool Update(Service service)
    {
        var normalizedName = ValidateServicePayload(service);
        if (service.ServiceId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(service), "Mã dịch vụ không hợp lệ.");
        }

        return _executeNonQuery(
            UpdateQuery,
            [normalizedName, service.Price, service.ServiceId]) > 0;
    }

    public bool Delete(int serviceId)
    {
        if (serviceId <= 0)
        {
            return false;
        }

        return _executeNonQuery(SafeDeleteQuery, [serviceId]) > 0;
    }

    private static string ValidateServicePayload(Service service)
    {
        ArgumentNullException.ThrowIfNull(service);
        var nameError = ValidationRules.ValidateServiceName(service.ServiceName, []);
        if (nameError is not null)
        {
            throw new ArgumentException(nameError, nameof(service));
        }
        var priceError = ValidationRules.ValidateServiceUnitPrice(service.Price);
        if (priceError is not null)
        {
            throw new ArgumentOutOfRangeException(nameof(service), priceError);
        }
        return service.ServiceName.Trim();
    }
}