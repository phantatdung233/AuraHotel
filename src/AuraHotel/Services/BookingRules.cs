using AuraHotel.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace AuraHotel.Services
{
    public static class BookingRules
    {
        public static string? ValidateDateRange(DateTime? checkIn, DateTime? checkOut)
        {
            if (checkIn == null)
            {
                return "Vui lòng chọn ngày nhận phòng.";
            }

            if (checkOut == null)
            {
                return "Vui lòng chọn ngày trả  phòng.";
            }

            if (checkOut.Value.Date <= checkIn.Value.Date)
            {
                return "Ngày trả phòng phải sau ngày nhận phòng ít nhất 1 ngày.";
            }

            return null;
        }

        public static bool IsPastCheckInDate(DateTime checkInDate, DateTime today)
            => checkInDate.Date < today.Date;

        public static bool CanBookRoom(string? roomStatus)
            => !string.Equals(roomStatus, Room.StatusMaintenance, StringComparison.Ordinal);

        public static bool IsActiveForConflictCheck(string? bookingStatus) 
            => bookingStatus is Booking.StatusReserved or Booking.StatusOccupied;

        public static bool HasDateOverlap(
            DateTime newCheckIn,
            DateTime newCheckOut,
            DateTime existingCheckIn,
            DateTime existingCheckOut) =>
            newCheckIn.Date < existingCheckOut.Date
            && existingCheckIn.Date < newCheckOut.Date;

        public static Booking? FindConflictingBooking(
            int roomId,
            DateTime newCheckIn,
            DateTime newCheckOut,
            IEnumerable<Booking> existingBookings,
            int? excludeBookingId = null)
        {
            ArgumentNullException.ThrowIfNull(existingBookings);
            return existingBookings.FirstOrDefault(booking =>
                booking.RoomId == roomId
                && booking.BookingId != excludeBookingId
                && IsActiveForConflictCheck(booking.Status)
                && HasDateOverlap(newCheckIn, newCheckOut, booking.CheckInDate, booking.CheckOutDate));
        }
        public static string FormatOverlapErrorMessage(Booking conflict, string roomNumber)
        {
            ArgumentNullException.ThrowIfNull(conflict);
            return $"Đã đặt {conflict.CheckInDate:dd/MM/yyyy}–{conflict.CheckOutDate:dd/MM/yyyy} cho phòng {roomNumber}. Chọn ngày hoặc phòng khác.";
        }
        public static int CalculateNightCount(DateTime checkInDate, DateTime checkOutDate) =>
            Math.Max(1, (checkOutDate.Date - checkInDate.Date).Days);
        public static decimal CalculateEstimatedRoomCharge(
            DateTime checkInDate,
            DateTime checkOutDate,
            decimal pricePerDay) =>
            CalculateNightCount(checkInDate, checkOutDate) * pricePerDay;
    }
}

