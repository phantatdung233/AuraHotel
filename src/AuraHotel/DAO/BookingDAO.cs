using System.Data;
using System.Globalization;
using AuraHotel.Models;
using AuraHotel.Services;
using Microsoft.Data.SqlClient;

namespace AuraHotel.DAO;

public sealed class BookingDAO
{
    private const string GetAllBookingsQuery = """
        SELECT b.BookingId,
               b.CustomerId,
               b.RoomId,
               b.CheckInDate,
               b.CheckOutDate,
               b.Status,
               c.FullName AS CustomerName,
               r.RoomNumber,
               rt.PricePerDay
        FROM dbo.Bookings AS b
        INNER JOIN dbo.Customers AS c ON c.CustomerId = b.CustomerId
        INNER JOIN dbo.Rooms AS r ON r.RoomId = b.RoomId
        INNER JOIN dbo.RoomTypes AS rt ON rt.RoomTypeId = r.RoomTypeId
        ORDER BY b.BookingId DESC;
        """;

    private const string GetActiveBookingsQuery = """
        SELECT b.BookingId,
               b.CustomerId,
               b.RoomId,
               b.CheckInDate,
               b.CheckOutDate,
               b.Status,
               c.FullName AS CustomerName,
               r.RoomNumber,
               rt.PricePerDay
        FROM dbo.Bookings AS b
        INNER JOIN dbo.Customers AS c ON c.CustomerId = b.CustomerId
        INNER JOIN dbo.Rooms AS r ON r.RoomId = b.RoomId
        INNER JOIN dbo.RoomTypes AS rt ON rt.RoomTypeId = r.RoomTypeId
        WHERE b.Status IN (N'Đã đặt', N'Đang ở');
        """;

    private const string GetActiveByRoomQuery = """
        SELECT b.BookingId,
               b.CustomerId,
               b.RoomId,
               b.CheckInDate,
               b.CheckOutDate,
               b.Status,
               c.FullName AS CustomerName,
               r.RoomNumber,
               rt.PricePerDay
        FROM dbo.Bookings AS b
        INNER JOIN dbo.Customers AS c ON c.CustomerId = b.CustomerId
        INNER JOIN dbo.Rooms AS r ON r.RoomId = b.RoomId
        INNER JOIN dbo.RoomTypes AS rt ON rt.RoomTypeId = r.RoomTypeId
        WHERE b.RoomId = @RoomId
          AND b.Status IN (N'Đã đặt', N'Đang ở');
        """;

    private const string GetBookableRoomsQuery = """
        SELECT r.RoomId,
               r.RoomNumber,
               r.RoomTypeId,
               r.Status,
               rt.TypeName,
               rt.PricePerDay
        FROM dbo.Rooms AS r
        INNER JOIN dbo.RoomTypes AS rt ON rt.RoomTypeId = r.RoomTypeId
        WHERE r.Status <> N'Bảo trì'
        ORDER BY r.RoomNumber ASC;
        """;

    private const string GetAllCustomersQuery = """
        SELECT c.CustomerId,
               c.FullName,
               c.CitizenId,
               c.Phone,
               c.Email,
               COUNT(b.BookingId) AS BookingCount
        FROM dbo.Customers AS c
        LEFT JOIN dbo.Bookings AS b ON b.CustomerId = c.CustomerId
        GROUP BY c.CustomerId, c.FullName, c.CitizenId, c.Phone, c.Email
        ORDER BY c.FullName ASC;
        """;

    private static readonly Lazy<BookingDAO> LazyInstance = new(static () => new BookingDAO());
    private readonly Func<string, object?[]?, DataTable> _executeQuery;
    private readonly Func<Booking, int> _createBookingHandler;
    private readonly Func<int, bool> _cancelBookingHandler;

    public static BookingDAO Instance => LazyInstance.Value;

    public BookingDAO()
    {
        _executeQuery = DataProvider.Instance.ExecuteQuery;
        _createBookingHandler = CreateBookingInTransaction;
        _cancelBookingHandler = CancelBookingInTransaction;
    }

    public BookingDAO(
        Func<string, object?[]?, DataTable> executeQuery,
        Func<Booking, int>? createBookingHandler = null,
        Func<int, bool>? cancelBookingHandler = null)
    {
        ArgumentNullException.ThrowIfNull(executeQuery);
        _executeQuery = executeQuery;
        _createBookingHandler = createBookingHandler ?? CreateBookingInTransaction;
        _cancelBookingHandler = cancelBookingHandler ?? CancelBookingInTransaction;
    }

    public IReadOnlyList<Booking> GetAll() =>
        MapBookings(_executeQuery(GetAllBookingsQuery, null));

    public IReadOnlyList<Booking> GetActiveBookings() =>
        MapBookings(_executeQuery(GetActiveBookingsQuery, null));

    public IReadOnlyList<Booking> GetActiveByRoomId(int roomId)
    {
        if (roomId <= 0)
        {
            return [];
        }

        return MapBookings(_executeQuery(GetActiveByRoomQuery, [roomId]));
    }

    public IReadOnlyList<Room> GetBookableRooms()
    {
        var table = _executeQuery(GetBookableRoomsQuery, null);
        var rooms = new List<Room>(table.Rows.Count);
        foreach (DataRow row in table.Rows)
        {
            rooms.Add(new Room(row));
        }

        return rooms;
    }

    public IReadOnlyList<Customer> GetAllCustomers()
    {
        var table = _executeQuery(GetAllCustomersQuery, null);
        var customers = new List<Customer>(table.Rows.Count);
        foreach (DataRow row in table.Rows)
        {
            customers.Add(new Customer(row));
        }

        return customers;
    }

    public int CreateBooking(Booking booking)
    {
        ValidateBookingPayload(booking);
        return _createBookingHandler(booking);
    }

    public bool CancelBooking(int bookingId)
    {
        if (bookingId <= 0)
        {
            return false;
        }

        return _cancelBookingHandler(bookingId);
    }

    private static int CreateBookingInTransaction(Booking booking)
    {
        var checkIn = booking.CheckInDate.Date.AddHours(14);
        var checkOut = booking.CheckOutDate.Date.AddHours(12);

        using var connection = new SqlConnection(DataProvider.Instance.ConnectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction();

        try
        {
            string roomNumber;
            string roomStatus;
            using (var roomCmd = DataProvider.CreateCommand(
                "SELECT RoomNumber, Status FROM dbo.Rooms WITH (UPDLOCK, ROWLOCK) WHERE RoomId = @RoomId;",
                [booking.RoomId],
                connection))
            {
                roomCmd.Transaction = transaction;
                using var reader = roomCmd.ExecuteReader();
                if (!reader.Read())
                {
                    throw new KeyNotFoundException("Không tìm thấy phòng đã chọn.");
                }

                roomNumber = reader.GetString(0);
                roomStatus = reader.GetString(1);
            }

            if (!BookingRules.CanBookRoom(roomStatus))
            {
                throw new InvalidOperationException($"Phòng {roomNumber} đang bảo trì, không thể đặt phòng.");
            }

            var activeBookings = new List<Booking>();
            using (var conflictCmd = DataProvider.CreateCommand(
                """
                SELECT BookingId, CustomerId, RoomId, CheckInDate, CheckOutDate, Status
                FROM dbo.Bookings WITH (UPDLOCK, ROWLOCK)
                WHERE RoomId = @RoomId AND Status IN (N'Đã đặt', N'Đang ở');
                """,
                [booking.RoomId],
                connection))
            {
                conflictCmd.Transaction = transaction;
                using var adapter = new SqlDataAdapter(conflictCmd);
                var table = new DataTable();
                adapter.Fill(table);
                foreach (DataRow row in table.Rows)
                {
                    activeBookings.Add(new Booking(row));
                }
            }

            var conflict = BookingRules.FindConflictingBooking(
                booking.RoomId,
                checkIn,
                checkOut,
                activeBookings);
            if (conflict is not null)
            {
                throw new InvalidOperationException(
                    BookingRules.FormatOverlapErrorMessage(conflict, roomNumber));
            }

            int bookingId;
            using (var insertCmd = DataProvider.CreateCommand(
                """
                INSERT INTO dbo.Bookings (CustomerId, RoomId, CheckInDate, CheckOutDate, Status)
                OUTPUT INSERTED.BookingId
                VALUES (@CustomerId, @RoomId, @CheckInDate, @CheckOutDate, N'Đã đặt');
                """,
                [booking.CustomerId, booking.RoomId, checkIn, checkOut],
                connection))
            {
                insertCmd.Transaction = transaction;
                bookingId = Convert.ToInt32(insertCmd.ExecuteScalar(), CultureInfo.InvariantCulture);
            }

            using (var updateRoomCmd = DataProvider.CreateCommand(
                """
                UPDATE dbo.Rooms
                SET Status = N'Đã đặt'
                WHERE RoomId = @RoomId AND Status = N'Trống';
                """,
                [booking.RoomId],
                connection))
            {
                updateRoomCmd.Transaction = transaction;
                updateRoomCmd.ExecuteNonQuery();
            }

            transaction.Commit();
            return bookingId;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private static bool CancelBookingInTransaction(int bookingId)
    {
        using var connection = new SqlConnection(DataProvider.Instance.ConnectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction();

        try
        {
            int roomId;
            using (var selectCmd = DataProvider.CreateCommand(
                "SELECT RoomId, Status FROM dbo.Bookings WITH (UPDLOCK, ROWLOCK) WHERE BookingId = @BookingId;",
                [bookingId],
                connection))
            {
                selectCmd.Transaction = transaction;
                using var reader = selectCmd.ExecuteReader();
                if (!reader.Read())
                {
                    transaction.Rollback();
                    return false;
                }

                roomId = reader.GetInt32(0);
                var currentStatus = reader.GetString(1);
                if (!string.Equals(currentStatus, Booking.StatusReserved, StringComparison.Ordinal))
                {
                    transaction.Rollback();
                    return false;
                }
            }

            using (var cancelCmd = DataProvider.CreateCommand(
                """
                UPDATE dbo.Bookings
                SET Status = N'Đã hủy'
                WHERE BookingId = @BookingId AND Status = N'Đã đặt';
                """,
                [bookingId],
                connection))
            {
                cancelCmd.Transaction = transaction;
                if (cancelCmd.ExecuteNonQuery() == 0)
                {
                    transaction.Rollback();
                    return false;
                }
            }

            using (var syncRoomCmd = DataProvider.CreateCommand(
                """
                UPDATE dbo.Rooms
                SET Status = CASE
                    WHEN EXISTS (SELECT 1 FROM dbo.Bookings WHERE RoomId = @RoomId AND Status = N'Đang ở') THEN N'Đang ở'
                    WHEN EXISTS (SELECT 1 FROM dbo.Bookings WHERE RoomId = @RoomId AND Status = N'Đã đặt') THEN N'Đã đặt'
                    ELSE N'Trống'
                END
                WHERE RoomId = @RoomId AND Status <> N'Bảo trì';
                """,
                [roomId],
                connection))
            {
                syncRoomCmd.Transaction = transaction;
                syncRoomCmd.ExecuteNonQuery();
            }

            transaction.Commit();
            return true;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private static void ValidateBookingPayload(Booking booking)
    {
        ArgumentNullException.ThrowIfNull(booking);

        if (booking.CustomerId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(booking), "Vui lòng chọn khách hàng hợp lệ.");
        }

        if (booking.RoomId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(booking), "Vui lòng chọn phòng hợp lệ.");
        }

        var dateError = BookingRules.ValidateDateRange(booking.CheckInDate, booking.CheckOutDate);
        if (dateError is not null)
        {
            throw new ArgumentException(dateError, nameof(booking));
        }
    }

    private static IReadOnlyList<Booking> MapBookings(DataTable table)
    {
        var list = new List<Booking>(table.Rows.Count);
        foreach (DataRow row in table.Rows)
        {
            list.Add(new Booking(row));
        }

        return list;
    }
}