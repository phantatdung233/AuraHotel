using AuraHotel.Models;
using AuraHotel.Services;

namespace AuraHotel.ViewModels;

public sealed class BookingItemViewModel
{
    public Booking Model { get; }

    public int BookingId => Model.BookingId;

    public int CustomerId => Model.CustomerId;

    public int RoomId => Model.RoomId;

    public string CustomerName => Model.CustomerName;

    public string RoomNumber => Model.RoomNumber;

    public DateTime CheckInDate => Model.CheckInDate;

    public DateTime CheckOutDate => Model.CheckOutDate;

    public string CheckInDisplay { get; }

    public string CheckOutDisplay { get; }

    public int NightCount { get; }

    public decimal EstimatedCharge { get; }

    public string EstimatedChargeDisplay { get; }

    public string Status => Model.Status;

    public bool CanCancel { get; }

    public BookingItemViewModel(Booking model)
    {
        ArgumentNullException.ThrowIfNull(model);
        Model = model;
        CheckInDisplay = model.CheckInDate.ToString("dd/MM/yyyy");
        CheckOutDisplay = model.CheckOutDate.ToString("dd/MM/yyyy");
        NightCount = BookingRules.CalculateNightCount(model.CheckInDate, model.CheckOutDate);
        EstimatedCharge = BookingRules.CalculateEstimatedRoomCharge(
            model.CheckInDate,
            model.CheckOutDate,
            model.PricePerDay);
        EstimatedChargeDisplay = CurrencyFormatter.FormatVnd(EstimatedCharge);
        CanCancel = string.Equals(model.Status, Booking.StatusReserved, StringComparison.Ordinal);
    }
}