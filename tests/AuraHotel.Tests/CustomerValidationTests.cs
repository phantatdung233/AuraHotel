using AuraHotel.Models;
using AuraHotel.Services;

namespace AuraHotel.Tests;

public class CustomerValidationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateCustomerFullName_RejectsBlankInput(string? fullName)
    {
        var error = ValidationRules.ValidateCustomerFullName(fullName);

        Assert.NotNull(error);
    }

    [Fact]
    public void ValidateCustomerFullName_RejectsNameExceedingOneHundredCharacters()
    {
        var tooLong = new string('A', 101);

        var error = ValidationRules.ValidateCustomerFullName(tooLong);

        Assert.NotNull(error);
    }

    [Fact]
    public void ValidateCustomerFullName_AcceptsValidVietnameseName()
    {
        var error = ValidationRules.ValidateCustomerFullName("  Nguyễn Văn An  ");

        Assert.Null(error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("12345678")]
    [InlineData("0123456789")]
    [InlineData("01234567890")]
    [InlineData("0123456789012")]
    [InlineData("07920100123A")]    
    [InlineData("02548912-")]
    public void ValidateCitizenId_RejectsInvalidLengthsAndNonDigitCharacters(string? citizenId)
    {
        var error = ValidationRules.ValidateCitizenId(citizenId, []);

        Assert.NotNull(error);
    }

    [Theory]
    [InlineData("025489123")]
    [InlineData("079201001234")]
    [InlineData("  079201001234  ")]
    public void ValidateCitizenId_AcceptsNineAndTwelveDigitIds(string citizenId)
    {
        var error = ValidationRules.ValidateCitizenId(citizenId, []);

        Assert.Null(error);
    }

    [Fact]
    public void ValidateCitizenId_RejectsDuplicateOnCreateAndAllowsKeepingOwnIdOnEdit()
    {
        Customer[] existing =
        [
            new() { CustomerId = 1, FullName = "Nguyễn Văn An", CitizenId = "079201001234", Phone = "0901234567" },
            new() { CustomerId = 2, FullName = "Trần Thị Bích", CitizenId = "038201005678", Phone = "0912345678" }
        ];

        var duplicateOnCreate = ValidationRules.ValidateCitizenId("079201001234", existing);
        var ownIdOnEdit = ValidationRules.ValidateCitizenId("  038201005678 ", existing, editingCustomerId: 2);
        var otherDuplicateOnEdit = ValidationRules.ValidateCitizenId("079201001234", existing, editingCustomerId: 2);

        Assert.Equal("Số CCCD/CMND đã tồn tại trong hệ thống.", duplicateOnCreate);
        Assert.Null(ownIdOnEdit);
        Assert.Equal("Số CCCD/CMND đã tồn tại trong hệ thống.", otherDuplicateOnEdit);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("901234567")]
    [InlineData("1234567890")]
    [InlineData("090123456")]
    [InlineData("09012345678")]
    [InlineData("090123456a")]
    public void ValidatePhone_RejectsInvalidVietnamesePhoneNumbers(string? phone)
    {
        var error = ValidationRules.ValidatePhone(phone);

        Assert.NotNull(error);
    }

    [Theory]
    [InlineData("0901234567")]
    [InlineData("  0987654321  ")]
    public void ValidatePhone_AcceptsTenDigitNumberStartingWithZero(string phone)
    {
        var error = ValidationRules.ValidatePhone(phone);

        Assert.Null(error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("an.nguyen@gmail.com")]
    [InlineData("  bao.hoang@aurahotel.vn  ")]
    public void ValidateEmail_AcceptsNullEmptyAndValidFormattedEmails(string? email)
    {
        var error = ValidationRules.ValidateEmail(email);

        Assert.Null(error);
    }

    [Theory]
    [InlineData("sai-email")]
    [InlineData("an.nguyen@")]
    [InlineData("@gmail.com")]
    [InlineData("an nguyen@gmail.com")]
    public void ValidateEmail_RejectsMalformedEmailAddresses(string email)
    {
        var error = ValidationRules.ValidateEmail(email);

        Assert.NotNull(error);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(3, false)]
    public void CanDeleteCustomer_LocksDeletionWheneverBookingCountExceedsZero(
        int bookingCount,
        bool expectedCanDelete)
    {
        Assert.Equal(expectedCanDelete, ValidationRules.CanDeleteCustomer(bookingCount));

        var lockReason = ValidationRules.GetCustomerDeleteLockReason(bookingCount);
        if (expectedCanDelete)
        {
            Assert.Null(lockReason);
        }
        else
        {
            Assert.NotNull(lockReason);
            Assert.Contains(bookingCount.ToString(), lockReason, StringComparison.Ordinal);
        }
    }
}