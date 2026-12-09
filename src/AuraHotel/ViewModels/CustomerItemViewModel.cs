using AuraHotel.Models;
using AuraHotel.Services;

namespace AuraHotel.ViewModels;

public sealed class CustomerItemViewModel
{
    public Customer Model { get; }

    public int CustomerId => Model.CustomerId;

    public string FullName => Model.FullName;

    public string CitizenId => Model.CitizenId;

    public string Phone => Model.Phone;

    public string EmailDisplay { get; }

    public int BookingCount => Model.BookingCount;

    public bool CanDelete { get; }

    public string DeleteToolTip { get; }

    public CustomerItemViewModel(Customer model)
    {
        ArgumentNullException.ThrowIfNull(model);
        Model = model;
        EmailDisplay = string.IsNullOrWhiteSpace(model.Email) ? "-" : model.Email;
        CanDelete = ValidationRules.CanDeleteCustomer(model.BookingCount);
        DeleteToolTip = ValidationRules.GetCustomerDeleteLockReason(model.BookingCount) ?? "Xóa khách hàng";
    }
}