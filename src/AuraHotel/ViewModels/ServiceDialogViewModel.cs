using System.Globalization;
using AuraHotel.Models;
using AuraHotel.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.SqlClient;

namespace AuraHotel.ViewModels;

public sealed partial class ServiceDialogViewModel : ObservableObject
{
    private const string DefaultSubtitle = "Đơn giá cho phép bằng 0.";
    private const string InvalidPriceSubtitle = "Không chấp nhận đơn giá âm hoặc ký tự chữ.";

    private readonly Func<IReadOnlyList<Service>> _getExistingServices;
    private readonly Func<bool> _canMutate;
    private readonly Func<Service, bool, Task> _persistServiceAsync;

    public event Action? CloseRequested;

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private bool _isEditMode;

    [ObservableProperty]
    private int? _editingServiceId;

    [ObservableProperty]
    private string _title = "Thêm dịch vụ";

    [ObservableProperty]
    private string _subtitleText = DefaultSubtitle;

    [ObservableProperty]
    private string _saveButtonText = "Lưu";

    [ObservableProperty]
    private string _serviceName = string.Empty;

    [ObservableProperty]
    private string _priceInput = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasServiceNameError))]
    private string? _serviceNameError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPriceError))]
    private string? _priceError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotSaving))]
    private bool _isSaving;

    public bool HasServiceNameError => !string.IsNullOrWhiteSpace(ServiceNameError);

    public bool HasPriceError => !string.IsNullOrWhiteSpace(PriceError);

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool IsNotSaving => !IsSaving;

    public ServiceDialogViewModel(
        Func<IReadOnlyList<Service>> getExistingServices,
        Func<bool> canMutate,
        Func<Service, bool, Task> persistServiceAsync)
    {
        ArgumentNullException.ThrowIfNull(getExistingServices);
        ArgumentNullException.ThrowIfNull(canMutate);
        ArgumentNullException.ThrowIfNull(persistServiceAsync);

        _getExistingServices = getExistingServices;
        _canMutate = canMutate;
        _persistServiceAsync = persistServiceAsync;
    }

    partial void OnServiceNameChanged(string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            ServiceNameError = null;
        }

        ErrorMessage = null;
    }

    partial void OnPriceInputChanged(string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            PriceError = null;
            SubtitleText = DefaultSubtitle;
        }

        ErrorMessage = null;
    }

    partial void OnIsSavingChanged(bool value)
    {
        SaveCommand.NotifyCanExecuteChanged();
        CancelCommand.NotifyCanExecuteChanged();
    }

    public void OpenForCreate()
    {
        IsEditMode = false;
        EditingServiceId = null;
        Title = "Thêm dịch vụ";
        SubtitleText = DefaultSubtitle;
        SaveButtonText = "Lưu";
        ServiceName = string.Empty;
        PriceInput = "0";
        ClearErrors();
        IsOpen = true;
    }

    public void OpenForEdit(ServiceItemViewModel item)
    {
        ArgumentNullException.ThrowIfNull(item);

        IsEditMode = true;
        EditingServiceId = item.ServiceId;
        Title = "Sửa dịch vụ";
        SubtitleText = DefaultSubtitle;
        SaveButtonText = "Lưu";
        ServiceName = item.ServiceName;
        PriceInput = item.Price.ToString("0.##", CultureInfo.InvariantCulture);
        ClearErrors();
        IsOpen = true;
    }

    private bool CanSave() => !IsSaving && _canMutate();

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        if (IsSaving || !_canMutate())
        {
            return;
        }

        ErrorMessage = null;
        ServiceNameError = ValidationRules.ValidateServiceName(
            ServiceName,
            _getExistingServices(),
            IsEditMode ? EditingServiceId : null);
        PriceError = ValidationRules.ValidateServicePrice(PriceInput, out var parsedPrice);

        if (HasPriceError)
        {
            SubtitleText = InvalidPriceSubtitle;
        }

        if (HasServiceNameError || HasPriceError)
        {
            return;
        }

        var payload = new Service
        {
            ServiceId = EditingServiceId ?? 0,
            ServiceName = ServiceName.Trim(),
            Price = parsedPrice
        };

        IsSaving = true;
        try
        {
            await _persistServiceAsync(payload, IsEditMode);
            IsOpen = false;
            ClearErrors();
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            ServiceNameError = "Dịch vụ đã tồn tại.";
            return;
        }
        catch (KeyNotFoundException ex)
        {
            ErrorMessage = ex.Message;
            return;
        }
        catch (Exception)
        {
            ErrorMessage = "Không thể lưu thông tin dịch vụ. Vui lòng kiểm tra kết nối cơ sở dữ liệu và thử lại.";
            return;
        }
        finally
        {
            IsSaving = false;
        }

        CloseRequested?.Invoke();
    }

    [RelayCommand(CanExecute = nameof(IsNotSaving))]
    private void Cancel()
    {
        if (IsSaving)
        {
            return;
        }

        IsOpen = false;
        ClearErrors();
        CloseRequested?.Invoke();
    }

    public void CloseIfOpen()
    {
        if (IsSaving || !IsOpen)
        {
            return;
        }

        IsOpen = false;
        ClearErrors();
    }

    public void NotifyAccessChanged()
    {
        SaveCommand.NotifyCanExecuteChanged();
        CancelCommand.NotifyCanExecuteChanged();
    }

    private void ClearErrors()
    {
        ServiceNameError = null;
        PriceError = null;
        ErrorMessage = null;
        SubtitleText = DefaultSubtitle;
    }
}