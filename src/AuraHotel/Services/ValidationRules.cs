using AuraHotel.Models;
using System.Text.RegularExpressions;
namespace AuraHotel.Services;

public static class ValidationRules
{
    public const int MaxRoomTypeNameLength = 100;
    public const decimal MaxRoomTypePricePerDay = 9_999_999_999_999_999m;

    public static string? ValidateRoomTypeName(
        string? typeName,
        IEnumerable<RoomType> existingRoomTypes,
        int? editingRoomTypeId = null)
    {
        ArgumentNullException.ThrowIfNull(existingRoomTypes);

        var normalized = typeName?.Trim() ?? string.Empty;
        if (normalized.Length == 0)
        {
            return "Vui lòng nhập tên loại phòng.";
        }

        if (normalized.Length > MaxRoomTypeNameLength)
        {
            return $"Tên loại phòng không được vượt quá {MaxRoomTypeNameLength} ký tự.";
        }

        var isDuplicate = existingRoomTypes.Any(item =>
            item.RoomTypeId != editingRoomTypeId
            && string.Equals(item.TypeName.Trim(), normalized, StringComparison.OrdinalIgnoreCase));

        return isDuplicate ? "Tên loại phòng đã tồn tại." : null;
    }

    public static string? ValidateRoomTypePrice(string? rawPrice, out decimal pricePerDay)
    {
        pricePerDay = 0m;
        if (string.IsNullOrWhiteSpace(rawPrice))
        {
            return "Vui lòng nhập đơn giá/đêm.";
        }

        if (!CurrencyFormatter.TryParseVndAmount(rawPrice, out pricePerDay))
        {
            return "Đơn giá/đêm không hợp lệ.";
        }

        return ValidateRoomTypePricePerDay(pricePerDay);
    }

    public static string? ValidateRoomTypePricePerDay(decimal pricePerDay)
    {
        if (pricePerDay <= 0m)
        {
            return "Đơn giá/đêm phải lớn hơn 0.";
        }

        if (decimal.Truncate(pricePerDay) != pricePerDay)
        {
            return "Đơn giá/đêm phải là số nguyên VNĐ.";
        }

        if (pricePerDay > MaxRoomTypePricePerDay)
        {
            return "Đơn giá/đêm vượt quá giới hạn cho phép.";
        }

        return null;
    }

    public static bool CanDeleteRoomType(int roomCount) => roomCount <= 0;

    public static string? GetRoomTypeDeleteLockReason(int roomCount) =>
        roomCount > 0
            ? $"Không thể xóa loại phòng đang có {roomCount} phòng trực thuộc."
            : null;

    public static string? ValidateCustomerFullName(string? fullName)
    {
        var normalized = fullName?.Trim() ?? string.Empty;
        if (normalized.Length == 0)
        {
            return "Vui lòng nhập họ và tên khách hàng.";
        }

        if (normalized.Length > 100)
        {
            return "Họ và tên không được vượt quá 100 ký tự.";
        }
        return null;
    }

    public static string? ValidateCitizenId(string? citizenId, IEnumerable<Customer> existingCustomers, int? editingCustomerId = null)
    {
        ArgumentNullException.ThrowIfNull(existingCustomers);
        var checkId = citizenId?.Trim() ?? string.Empty;
        if (checkId.Length == 0)
        {
            return "Vui lòng nhập số CCCD/CMND.";
        }
        if ((checkId.Length != 9 && checkId.Length != 12) || !checkId.All(char.IsAsciiDigit))
        {
            return "CCCD/CMND phải gồm đúng 9 hoặc 12 chữ số.";
        }
        var isDuplicate = existingCustomers.Any(item =>
            item.CustomerId != editingCustomerId
            && string.Equals(item.CitizenId.Trim(), checkId, StringComparison.Ordinal));
        return isDuplicate ? "Số CCCD/CMND đã tồn tại trong hệ thống." : null;
    }

    public static string? ValidatePhone(string? phone)
    {
        var checkPhone = phone?.Trim() ?? string.Empty;
        if (checkPhone.Length == 0)
        {
            return "Vui lòng nhập số điện thoại.";
        }

        if (checkPhone.Length != 10 || !checkPhone.All(char.IsAsciiDigit) || checkPhone[0] != '0')
        {
            return "Số điện thoại phải gồm 10 chữ số và bắt đầu bằng số 0.";
        }

        return null;
    }

    public const int MaxCustomerEmailLength = 100;
    public static string? ValidateEmail(string? email)
    {
        var checkEmail = email?.Trim() ?? string.Empty;
        if (checkEmail.Length == 0)
        {
            return null;
        }
        if (checkEmail.Length > MaxCustomerEmailLength)
        {
            return $"Email không được vượt quá {MaxCustomerEmailLength} ký tự.";
        }
        if (!Regex.IsMatch(checkEmail, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
        {
            return "Địa chỉ email không hợp lệ.";
        }
        return null;
    }

    public static bool CanDeleteCustomer(int bookingCount) => bookingCount <= 0;

    public static string? GetCustomerDeleteLockReason(int bookingCount) =>
        bookingCount > 0
            ? $"Không thể xóa khách hàng đã có {bookingCount} lượt đặt phòng."
            : null;
}
