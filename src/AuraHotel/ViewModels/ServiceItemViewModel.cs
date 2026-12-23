using AuraHotel.Models;
using AuraHotel.Services;

namespace AuraHotel.ViewModels;

public sealed class ServiceItemViewModel
{
    public Service Model { get; }

    public int ServiceId => Model.ServiceId;

    public string ServiceCodeDisplay { get; }

    public string ServiceName => Model.ServiceName;

    public decimal Price => Model.Price;

    public string PriceDisplay { get; }

    public int UsageCount => Model.UsageCount;

    public bool CanDelete { get; }

    public bool IsDeleteLocked => !CanDelete;

    public string DeleteToolTip { get; }

    public ServiceItemViewModel(Service model)
    {
        ArgumentNullException.ThrowIfNull(model);
        Model = model;
        ServiceCodeDisplay = $"DV{model.ServiceId:D2}";
        PriceDisplay = CurrencyFormatter.FormatVnd(model.Price);
        CanDelete = ValidationRules.CanDeleteService(model.UsageCount);
        DeleteToolTip = ValidationRules.GetServiceDeleteLockReason(model.UsageCount) ?? "Xóa dịch vụ";
    }
}