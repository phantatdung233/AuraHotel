using AuraHotel.Models;
using AuraHotel.Services;

namespace AuraHotel.Tests;

public class ServiceValidationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateServiceName_RejectsBlankInput(string? serviceName)
    {
        var error = ValidationRules.ValidateServiceName(serviceName, []);

        Assert.NotNull(error);
    }

    [Fact]
    public void ValidateServiceName_RejectsNameExceedingOneHundredCharacters()
    {
        var tooLong = new string('S', 101);

        var error = ValidationRules.ValidateServiceName(tooLong, []);

        Assert.NotNull(error);
    }

    [Fact]
    public void ValidateServiceName_RejectsDuplicateOnCreateAndAllowsOwnNameOnEdit()
    {
        Service[] existing =
        [
            new() { ServiceId = 1, ServiceName = "Nước suối Lavie", Price = 10000m },
            new() { ServiceId = 2, ServiceName = "Ăn sáng buffet", Price = 50000m }
        ];

        var duplicateOnCreate = ValidationRules.ValidateServiceName("  nước suối lavie ", existing);
        var ownNameOnEdit = ValidationRules.ValidateServiceName("  NƯỚC SUỐI LAVIE ", existing, editingServiceId: 1);
        var otherDuplicateOnEdit = ValidationRules.ValidateServiceName("Ăn sáng buffet", existing, editingServiceId: 1);

        Assert.Equal("Dịch vụ đã tồn tại.", duplicateOnCreate);
        Assert.Null(ownNameOnEdit);
        Assert.Equal("Dịch vụ đã tồn tại.", otherDuplicateOnEdit);
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("10000", 10000)]
    [InlineData("50.000", 50000)]
    [InlineData("150.000 đ", 150000)]
    public void ValidateServicePrice_AcceptsZeroAndPositiveIntegerAmounts(string rawPrice, int expectedPrice)
    {
        var error = ValidationRules.ValidateServicePrice(rawPrice, out var parsedPrice);

        Assert.Null(error);
        Assert.Equal((decimal)expectedPrice, parsedPrice);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-1")]
    [InlineData("-30.000")]
    [InlineData("0.5")]
    [InlineData("abc")]
    public void ValidateServicePrice_RejectsBlankNegativeFractionalAndNonNumericInputs(string? rawPrice)
    {
        var error = ValidationRules.ValidateServicePrice(rawPrice, out _);

        Assert.NotNull(error);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(4, false)]
    public void CanDeleteService_LocksDeletionWheneverUsageCountExceedsZero(
        int usageCount,
        bool expectedCanDelete)
    {
        Assert.Equal(expectedCanDelete, ValidationRules.CanDeleteService(usageCount));

        var lockReason = ValidationRules.GetServiceDeleteLockReason(usageCount);
        if (expectedCanDelete)
        {
            Assert.Null(lockReason);
        }
        else
        {
            Assert.NotNull(lockReason);
            Assert.Contains(usageCount.ToString(), lockReason, StringComparison.Ordinal);
        }
    }
}