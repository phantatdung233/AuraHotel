using AuraHotel.Models;

namespace AuraHotel.ViewModels;

public sealed class BookingRoomOptionViewModel
{
    public Room Room { get; }

    public int RoomId => Room.RoomId;

    public string RoomNumber => Room.RoomNumber;

    public string TypeName => Room.TypeName;

    public decimal PricePerDay => Room.PricePerDay;

    public Booking? ConflictingBooking { get; }

    public bool IsAvailable => ConflictingBooking is null;

    public string DisplayText { get; }

    public BookingRoomOptionViewModel(Room room, string statusTag, Booking? conflictingBooking = null)
    {
        ArgumentNullException.ThrowIfNull(room);
        Room = room;
        ConflictingBooking = conflictingBooking;
        DisplayText = $"{room.RoomNumber} — {room.TypeName} · {statusTag}";
    }
}