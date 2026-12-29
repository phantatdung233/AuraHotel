using AuraHotel.Models;
using AuraHotel.Services;

namespace AuraHotel.Tests;

public class BookingRulesTests
{
    [Fact]
    public void ValidateDateRange_RejectsMissingOrNonAscendingDates()
    {
        Assert.NotNull(BookingRules.ValidateDateRange(null, new DateTime(2026, 10, 18)));
        Assert.NotNull(BookingRules.ValidateDateRange(new DateTime(2026, 10, 15), null));
        Assert.NotNull(BookingRules.ValidateDateRange(new DateTime(2026, 10, 15), new DateTime(2026, 10, 15)));
        Assert.NotNull(BookingRules.ValidateDateRange(new DateTime(2026, 10, 18), new DateTime(2026, 10, 15)));
        Assert.Null(BookingRules.ValidateDateRange(new DateTime(2026, 10, 15), new DateTime(2026, 10, 18)));
    }

    [Fact]
    public void HasDateOverlap_DetectsPartialFullAndExactOverlaps()
    {
        var existingIn = new DateTime(2026, 10, 15, 14, 0, 0);
        var existingOut = new DateTime(2026, 10, 18, 12, 0, 0);

        // Chồng đầu (13-16), chồng đuôi (17-20), bao trùm (14-19), trùng khít (15-18)
        Assert.True(BookingRules.HasDateOverlap(new DateTime(2026, 10, 13), new DateTime(2026, 10, 16), existingIn, existingOut));
        Assert.True(BookingRules.HasDateOverlap(new DateTime(2026, 10, 17), new DateTime(2026, 10, 20), existingIn, existingOut));
        Assert.True(BookingRules.HasDateOverlap(new DateTime(2026, 10, 14), new DateTime(2026, 10, 19), existingIn, existingOut));
        Assert.True(BookingRules.HasDateOverlap(new DateTime(2026, 10, 15), new DateTime(2026, 10, 18), existingIn, existingOut));
    }

    [Fact]
    public void HasDateOverlap_AllowsSameDayTurnoverCheckout15AndCheckin15()
    {
        var existingIn = new DateTime(2026, 10, 12, 14, 0, 0);
        var existingOut = new DateTime(2026, 10, 15, 12, 0, 0);

        var overlaps = BookingRules.HasDateOverlap(
            new DateTime(2026, 10, 15, 14, 0, 0),
            new DateTime(2026, 10, 18, 12, 0, 0),
            existingIn,
            existingOut);

        Assert.False(overlaps);
    }

    [Fact]
    public void FindConflictingBooking_IgnoresCancelledAndCompletedBookings()
    {
        Booking[] existing =
        [
            new()
            {
                BookingId = 1, RoomId = 1,
                CheckInDate = new DateTime(2026, 10, 15),
                CheckOutDate = new DateTime(2026, 10, 18),
                Status = Booking.StatusCancelled
            },
            new()
            {
                BookingId = 2, RoomId = 1,
                CheckInDate = new DateTime(2026, 10, 15),
                CheckOutDate = new DateTime(2026, 10, 18),
                Status = Booking.StatusCompleted
            }
        ];

        var conflict = BookingRules.FindConflictingBooking(
            1,
            new DateTime(2026, 10, 15),
            new DateTime(2026, 10, 18),
            existing);

        Assert.Null(conflict);
    }

    [Fact]
    public void CanBookRoom_AndChargeEstimation_WorkAsExpected()
    {
        Assert.False(BookingRules.CanBookRoom(Room.StatusMaintenance));
        Assert.True(BookingRules.CanBookRoom(Room.StatusAvailable));
        Assert.True(BookingRules.CanBookRoom(Room.StatusOccupied));

        Assert.True(BookingRules.IsPastCheckInDate(new DateTime(2026, 10, 12), new DateTime(2026, 10, 14)));
        Assert.False(BookingRules.IsPastCheckInDate(new DateTime(2026, 10, 15), new DateTime(2026, 10, 14)));

        Assert.Equal(3, BookingRules.CalculateNightCount(new DateTime(2026, 10, 15), new DateTime(2026, 10, 18)));
        Assert.Equal(1500000m, BookingRules.CalculateEstimatedRoomCharge(new DateTime(2026, 10, 15), new DateTime(2026, 10, 18), 500000m));
    }
}