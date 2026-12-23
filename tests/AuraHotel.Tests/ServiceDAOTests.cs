using System.Data;
using AuraHotel.DAO;
using AuraHotel.Models;

namespace AuraHotel.Tests;

public class ServiceDAOTests
{
    [Fact]
    public void GetAll_ExecutesLeftJoinBookingServicesCountQueryAndMapsServices()
    {
        var dao = new ServiceDAO(
            executeQuery: (sql, parameters) =>
            {
                using var command = DataProvider.CreateCommand(sql, parameters);
                Assert.Empty(command.Parameters);
                Assert.Contains("LEFT JOIN", command.CommandText, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("dbo.BookingServices", command.CommandText, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("COUNT(", command.CommandText, StringComparison.OrdinalIgnoreCase);

                return CreateServicesDataTable(
                    (1, "Nước suối Lavie", 10000m, 2),
                    (6, "Khăn lạnh miễn phí", 0m, 0));
            },
            executeNonQuery: static (_, _) => 0,
            executeScalar: static (_, _) => null);

        var items = dao.GetAll();

        Assert.Equal(2, items.Count);
        Assert.Equal(1, items[0].ServiceId);
        Assert.Equal(2, items[0].UsageCount);
        Assert.Equal(0m, items[1].Price);
        Assert.Equal(0, items[1].UsageCount);
    }

    [Fact]
    public void Insert_AcceptsZeroPriceTrimsServiceNameAndReturnsInsertedId()
    {
        var dao = new ServiceDAO(
            executeQuery: static (_, _) => new DataTable(),
            executeNonQuery: static (_, _) => 0,
            executeScalar: (sql, parameters) =>
            {
                using var command = DataProvider.CreateCommand(sql, parameters);
                Assert.Equal(2, command.Parameters.Count);
                Assert.Equal("Trà chào mừng", command.Parameters["@ServiceName"].Value);
                Assert.Equal(0m, command.Parameters["@Price"].Value);
                return 6;
            });

        var newId = dao.Insert(new Service
        {
            ServiceName = "  Trà chào mừng  ",
            Price = 0m
        });

        Assert.Equal(6, newId);
    }

    [Theory]
    [InlineData("", 10000)]
    [InlineData("   ", 0)]
    [InlineData("Spa", -1000)]
    public void Insert_ThrowsForInvalidServiceWithoutCallingDatabase(string serviceName, int price)
    {
        var dbCalls = 0;
        var dao = new ServiceDAO(
            executeQuery: static (_, _) => new DataTable(),
            executeNonQuery: static (_, _) => 0,
            executeScalar: (_, _) =>
            {
                dbCalls++;
                return 1;
            });

        Assert.ThrowsAny<ArgumentException>(() =>
            _ = dao.Insert(new Service { ServiceName = serviceName, Price = price }));

        Assert.Equal(0, dbCalls);
    }

    [Fact]
    public void Update_OnlyUpdatesServicesTableWithoutTouchingBookingServicesSnapshots()
    {
        var dao = new ServiceDAO(
            executeQuery: static (_, _) => new DataTable(),
            executeNonQuery: (sql, parameters) =>
            {
                using var command = DataProvider.CreateCommand(sql, parameters);
                Assert.Equal(3, command.Parameters.Count);
                Assert.Contains("UPDATE dbo.Services", command.CommandText, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("BookingServices", command.CommandText, StringComparison.OrdinalIgnoreCase);
                Assert.Equal("Giặt ủi nhanh", command.Parameters["@ServiceName"].Value);
                Assert.Equal(45000m, command.Parameters["@Price"].Value);
                Assert.Equal(3, command.Parameters["@ServiceId"].Value);
                return 1;
            },
            executeScalar: static (_, _) => null);

        var updated = dao.Update(new Service
        {
            ServiceId = 3,
            ServiceName = "  Giặt ủi nhanh  ",
            Price = 45000m
        });

        Assert.True(updated);
    }

    [Theory]
    [InlineData(3, 0, false)]
    [InlineData(5, 1, true)]
    public void Delete_ExecutesSafeNotExistsBookingServicesParameterizedDelete(
        int serviceId,
        int affectedRows,
        bool expectedDeleted)
    {
        var dao = new ServiceDAO(
            executeQuery: static (_, _) => new DataTable(),
            executeNonQuery: (sql, parameters) =>
            {
                using var command = DataProvider.CreateCommand(sql, parameters);
                Assert.Single(command.Parameters);
                Assert.Contains("NOT EXISTS", command.CommandText, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("dbo.BookingServices", command.CommandText, StringComparison.OrdinalIgnoreCase);
                Assert.Equal(serviceId, command.Parameters["@ServiceId"].Value);
                return affectedRows;
            },
            executeScalar: static (_, _) => null);

        var deleted = dao.Delete(serviceId);

        Assert.Equal(expectedDeleted, deleted);
        Assert.False(dao.Delete(0));
    }

    private static DataTable CreateServicesDataTable(
        params (int ServiceId, string ServiceName, decimal Price, int UsageCount)[] rows)
    {
        var table = new DataTable();
        table.Columns.Add("ServiceId", typeof(int));
        table.Columns.Add("ServiceName", typeof(string));
        table.Columns.Add("Price", typeof(decimal));
        table.Columns.Add("UsageCount", typeof(int));

        foreach (var row in rows)
        {
            table.Rows.Add(row.ServiceId, row.ServiceName, row.Price, row.UsageCount);
        }

        return table;
    }
}