using System.Data;
using AuraHotel.DAO;
using AuraHotel.Models;

namespace AuraHotel.Tests;

public class CustomerDAOTests
{
    [Fact]
    public void GetAll_ExecutesLeftJoinBookingsCountQueryAndMapsCustomers()
    {
        var dao = new CustomerDAO(
            executeQuery: (sql, parameters) =>
            {
                using var command = DataProvider.CreateCommand(sql, parameters);
                Assert.Empty(command.Parameters);
                Assert.Contains("LEFT JOIN", command.CommandText, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("dbo.Bookings", command.CommandText, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("COUNT(", command.CommandText, StringComparison.OrdinalIgnoreCase);

                return CreateCustomersDataTable(
                    (1, "Nguyễn Văn An", "079201001234", "0901234567", "an.nguyen@gmail.com", 2),
                    (3, "Lê Hoàng Nam", "079199009012", "0987654321", null, 0));
            },
            executeNonQuery: static (_, _) => 0,
            executeScalar: static (_, _) => null);

        var items = dao.GetAll();

        Assert.Equal(2, items.Count);
        Assert.Equal(1, items[0].CustomerId);
        Assert.Equal("Nguyễn Văn An", items[0].FullName);
        Assert.Equal(2, items[0].BookingCount);
        Assert.Equal(3, items[1].CustomerId);
        Assert.Null(items[1].Email);
        Assert.Equal(0, items[1].BookingCount);
    }

    [Fact]
    public void Search_BindsParameterizedWildcardKeywordAndRedirectsBlankKeywordToGetAll()
    {
        var searchCalls = 0;
        var getAllCalls = 0;

        var dao = new CustomerDAO(
            executeQuery: (sql, parameters) =>
            {
                using var command = DataProvider.CreateCommand(sql, parameters);
                if (command.Parameters.Count == 0)
                {
                    getAllCalls++;
                }
                else
                {
                    searchCalls++;
                    Assert.Single(command.Parameters);
                    Assert.Equal("%0792%", command.Parameters["@Keyword"].Value);
                }

                return CreateCustomersDataTable(
                    (1, "Nguyễn Văn An", "079201001234", "0901234567", "an@gmail.com", 1));
            },
            executeNonQuery: static (_, _) => 0,
            executeScalar: static (_, _) => null);

        _ = dao.Search("  0792  ");
        _ = dao.Search("   ");

        Assert.Equal(1, searchCalls);
        Assert.Equal(1, getAllCalls);
    }

    [Fact]
    public void ExistsCitizenId_BindsCitizenIdAndOptionalExcludeCustomerId()
    {
        var dao = new CustomerDAO(
            executeQuery: static (_, _) => new DataTable(),
            executeNonQuery: static (_, _) => 0,
            executeScalar: (sql, parameters) =>
            {
                using var command = DataProvider.CreateCommand(sql, parameters);
                Assert.Equal(2, command.Parameters.Count);
                Assert.Equal("079201001234", command.Parameters["@CitizenId"].Value);
                Assert.Equal(2, command.Parameters["@ExcludeCustomerId"].Value);
                return 1;
            });

        var exists = dao.ExistsCitizenId("  079201001234  ", excludeCustomerId: 2);

        Assert.True(exists);
        Assert.False(dao.ExistsCitizenId("   "));
    }

    [Fact]
    public void Insert_NormalizesBlankEmailToDbNullAndReturnsInsertedCustomerId()
    {
        var dao = new CustomerDAO(
            executeQuery: static (_, _) => new DataTable(),
            executeNonQuery: static (_, _) => 0,
            executeScalar: (sql, parameters) =>
            {
                using var command = DataProvider.CreateCommand(sql, parameters);
                Assert.Equal(4, command.Parameters.Count);
                Assert.Equal("Lê Hoàng Nam", command.Parameters["@FullName"].Value);
                Assert.Equal("079199009012", command.Parameters["@CitizenId"].Value);
                Assert.Equal("0987654321", command.Parameters["@Phone"].Value);
                Assert.Equal(DBNull.Value, command.Parameters["@Email"].Value);
                return 6;
            });

        var newId = dao.Insert(new Customer
        {
            FullName = "  Lê Hoàng Nam  ",
            CitizenId = " 079199009012 ",
            Phone = " 0987654321 ",
            Email = "   "
        });

        Assert.Equal(6, newId);
    }

    [Fact]
    public void Update_BindsParameterizedValuesAndReturnsAffectedState()
    {
        var dao = new CustomerDAO(
            executeQuery: static (_, _) => new DataTable(),
            executeNonQuery: (sql, parameters) =>
            {
                using var command = DataProvider.CreateCommand(sql, parameters);
                Assert.Equal(5, command.Parameters.Count);
                Assert.Equal("Phạm Minh Châu", command.Parameters["@FullName"].Value);
                Assert.Equal("079203003456", command.Parameters["@CitizenId"].Value);
                Assert.Equal("0938112233", command.Parameters["@Phone"].Value);
                Assert.Equal("chau@outlook.com", command.Parameters["@Email"].Value);
                Assert.Equal(4, command.Parameters["@CustomerId"].Value);
                return 1;
            },
            executeScalar: static (_, _) => null);

        var updated = dao.Update(new Customer
        {
            CustomerId = 4,
            FullName = "  Phạm Minh Châu ",
            CitizenId = "079203003456",
            Phone = "0938112233",
            Email = " chau@outlook.com "
        });

        Assert.True(updated);
    }

    [Theory]
    [InlineData(1, 0, false)]
    [InlineData(5, 1, true)]
    public void Delete_ExecutesSafeNotExistsBookingsParameterizedDelete(
        int customerId,
        int affectedRows,
        bool expectedDeleted)
    {
        var dao = new CustomerDAO(
            executeQuery: static (_, _) => new DataTable(),
            executeNonQuery: (sql, parameters) =>
            {
                using var command = DataProvider.CreateCommand(sql, parameters);
                Assert.Single(command.Parameters);
                Assert.Contains("NOT EXISTS", command.CommandText, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("dbo.Bookings", command.CommandText, StringComparison.OrdinalIgnoreCase);
                Assert.Equal(customerId, command.Parameters["@CustomerId"].Value);
                return affectedRows;
            },
            executeScalar: static (_, _) => null);

        var deleted = dao.Delete(customerId);

        Assert.Equal(expectedDeleted, deleted);
        Assert.False(dao.Delete(0));
    }

    private static DataTable CreateCustomersDataTable(
        params (int CustomerId, string FullName, string CitizenId, string Phone, string? Email, int BookingCount)[] rows)
    {
        var table = new DataTable();
        table.Columns.Add("CustomerId", typeof(int));
        table.Columns.Add("FullName", typeof(string));
        table.Columns.Add("CitizenId", typeof(string));
        table.Columns.Add("Phone", typeof(string));
        table.Columns.Add("Email", typeof(string));
        table.Columns.Add("BookingCount", typeof(int));

        foreach (var row in rows)
        {
            table.Rows.Add(
                row.CustomerId,
                row.FullName,
                row.CitizenId,
                row.Phone,
                (object?)row.Email ?? DBNull.Value,
                row.BookingCount);
        }

        return table;
    }
}