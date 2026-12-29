using AuraHotel.Models;
using AuraHotel.ViewModels;

namespace AuraHotel.Tests;

public class BookingViewModelTests
{
    [Fact]
    public async Task BookingDialog_ExcludesMaintenanceRoomsUpdatesLiveEstimateAndFlagsOverlap()
    {
        var backend = new FakeBookingBackend();
        backend.Bookings.Add(new Booking
        {
            BookingId = 10,
            CustomerId = 1,
            RoomId = 1,
            RoomNumber = "103",
            CustomerName = "Nguyễn Văn An",
            CheckInDate = new DateTime(2026, 10, 15),
            CheckOutDate = new DateTime(2026, 10, 18),
            Status = Booking.StatusReserved,
            PricePerDay = 500000m
        });

        var viewModel = backend.CreateViewModel();
        await viewModel.LoadBookingsCommand.ExecuteAsync(null);
        await viewModel.OpenCreateDialogCommand.ExecuteAsync(null);

        // Phòng 302 (Bảo trì) phải bị loại khỏi danh sách chọn
        Assert.DoesNotContain(viewModel.Dialog.RoomOptions, r => r.RoomNumber == "302");

        viewModel.Dialog.CustomerSearchText = "Nguyễn Văn An";
        viewModel.Dialog.CheckInDate = new DateTime(2026, 10, 15);
        viewModel.Dialog.CheckOutDate = new DateTime(2026, 10, 18);

        // Chọn phòng 103 bị trùng lịch
        viewModel.Dialog.SelectedRoomOption = viewModel.Dialog.RoomOptions.First(r => r.RoomNumber == "103");
        Assert.True(viewModel.Dialog.HasError);
        Assert.False(viewModel.Dialog.ConfirmCommand.CanExecute(null));

        // Đổi sang phòng 203 khả dụng -> cho phép xác nhận và tính 1.500.000 đ
        viewModel.Dialog.SelectedRoomOption = viewModel.Dialog.RoomOptions.First(r => r.RoomNumber == "203");
        Assert.False(viewModel.Dialog.HasError);
        Assert.Equal("1.500.000 đ", viewModel.Dialog.EstimatedChargeDisplay);
        Assert.True(viewModel.Dialog.ConfirmCommand.CanExecute(null));
    }

    [Fact]
    public async Task FiltersAndCancelBookingCommand_WorkTogetherCorrectly()
    {
        var backend = new FakeBookingBackend();
        backend.Bookings.Add(new Booking
        {
            BookingId = 1,
            CustomerId = 1,
            RoomId = 2,
            RoomNumber = "203",
            CustomerName = "Nguyễn Văn An",
            CheckInDate = DateTime.Today.AddDays(1),
            CheckOutDate = DateTime.Today.AddDays(3),
            Status = Booking.StatusReserved,
            PricePerDay = 500000m
        });

        var viewModel = backend.CreateViewModel();
        await viewModel.LoadBookingsCommand.ExecuteAsync(null);

        viewModel.SelectedStatusFilter = Booking.StatusOccupied;
        Assert.Empty(viewModel.FilteredBookings);
        Assert.True(viewModel.IsEmptyStateVisible);

        viewModel.ClearFiltersCommand.Execute(null);
        Assert.Single(viewModel.FilteredBookings);

        await viewModel.CancelBookingCommand.ExecuteAsync(viewModel.FilteredBookings[0]);
        Assert.True(viewModel.HasSuccessMessage);
        Assert.Equal(Booking.StatusCancelled, viewModel.FilteredBookings[0].Status);
        Assert.False(viewModel.FilteredBookings[0].CanCancel);
    }

    private sealed class FakeBookingBackend
    {
        public List<Booking> Bookings { get; } = [];
        private int _nextId = 100;

        private readonly List<Customer> _customers =
        [
            new() { CustomerId = 1, FullName = "Nguyễn Văn An", CitizenId = "079201001234", Phone = "0901234567" }
        ];

        private readonly List<Room> _rooms =
        [
            new() { RoomId = 1, RoomNumber = "103", TypeName = "Đơn", PricePerDay = 500000m, Status = Room.StatusReserved },
            new() { RoomId = 2, RoomNumber = "203", TypeName = "Đơn", PricePerDay = 500000m, Status = Room.StatusAvailable },
            new() { RoomId = 3, RoomNumber = "302", TypeName = "Gia đình", PricePerDay = 950000m, Status = Room.StatusMaintenance }
        ];

        public BookingViewModel CreateViewModel() =>
            new(
                getAllBookingsAsync: () => Task.FromResult<IReadOnlyList<Booking>>(Bookings.ToList()),
                getBookableRoomsAsync: () => Task.FromResult<IReadOnlyList<Room>>(_rooms.Where(r => r.Status != Room.StatusMaintenance).ToList()),
                getAllCustomersAsync: () => Task.FromResult<IReadOnlyList<Customer>>(_customers),
                createBookingAsync: b =>
                {
                    b.BookingId = _nextId++;
                    Bookings.Add(b);
                    return Task.FromResult(b.BookingId);
                },
                cancelBookingAsync: id =>
                {
                    var item = Bookings.FirstOrDefault(b => b.BookingId == id && b.Status == Booking.StatusReserved);
                    if (item is null) return Task.FromResult(false);
                    item.Status = Booking.StatusCancelled;
                    return Task.FromResult(true);
                });
    }
}