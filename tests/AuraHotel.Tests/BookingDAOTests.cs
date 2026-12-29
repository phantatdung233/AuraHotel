using System.Data;
using AuraHotel.DAO;
using AuraHotel.Models;

namespace AuraHotel.Tests;

public class BookingDAOTests
{
    [Fact]
    public void GetAll_ExecutesThreeTableJoinQueryAndMapsBookings()
    {
        var dao = new BookingDAO(executeQuery: (sql, parameters) =>
        {
            using var cmd = DataProvider.CreateCommand(sql, parameters);
            Assert.Contains("dbo.Customers", cmd.CommandText, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("dbo.Rooms", cmd.CommandText, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("dbo.RoomTypes", cmd.CommandText, StringComparison.OrdinalIgnoreCase);

            var table = new DataTable();
            table.Columns.Add("BookingId", typeof(int));
            table.Columns.Add("CustomerId", typeof(int));
            table.Columns.Add("RoomId", typeof(int));
            table.Columns.Add("CheckInDate", typeof(DateTime));
            table.Columns.Add("CheckOutDate", typeof(DateTime));
            table.Columns.Add("Status", typeof(string));
            table.Columns.Add("CustomerName", typeof(string));
            table.Columns.Add("RoomNumber", typeof(string));
            table.Columns.Add("PricePerDay", typeof(decimal));
            table.Rows.Add(5, 1, 3, new DateTime(2026, 10, 15), new DateTime(2026, 10, 18), "Đã đặt", "Nguyễn Văn An", "203", 500000m);
            return table;
        });

        var items = dao.GetAll();

        Assert.Single(items);
        Assert.Equal("203", items[0].RoomNumber);
        Assert.Equal("Nguyễn Văn An", items[0].CustomerName);
    }

    [Fact]
    public void CreateBooking_ThrowsOnInvalidPayloadBeforeHittingDatabase()
    {
        var called = 0;
        var dao = new BookingDAO(
            executeQuery: static (_, _) => new DataTable(),
            createBookingHandler: _ =>
            {
                called++;
                return 1;
            });

        Assert.ThrowsAny<ArgumentException>(() => dao.CreateBooking(new Booking
        {
            CustomerId = 1,
            RoomId = 1,
            CheckInDate = new DateTime(2026, 10, 18),
            CheckOutDate = new DateTime(2026, 10, 15)
        }));
        Assert.Equal(0, called);
    }
}