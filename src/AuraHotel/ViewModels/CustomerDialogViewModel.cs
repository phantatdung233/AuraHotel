using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AuraHotel.Models;
using AuraHotel.Services;
using Microsoft.Data.SqlClient;

namespace AuraHotel.ViewModels;

public sealed partial class CustomerDialogViewModel : ObservableObject
{
    private readonly Func<IReadOnlyList<Customer>> _getExistingCustomers;
    private readonly Func<bool> _canMutate;
    private readonly Func<Customer, bool, Task> _persistCustomerAsync;

    public event Action? CloseRequested;

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private bool _isEditMode;

    [ObservableProperty]
    private int? _editingCustomerId;

    [ObservableProperty]
    private string _title = "Thêm khách hàng";

    [ObservableProperty]
    private string _saveButtonText = "Thêm khách hàng";

    [ObservableProperty]
    private string _fullName = string.Empty;

    [ObservableProperty]
    private string _citizenId = string.Empty;

    [ObservableProperty]
    private string _phone = string.Empty;

    [ObservableProperty]
    private string _email = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFullNameError))]
    private string? _fullNameError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCitizenIdError))]
    private string? _citizenIdError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPhoneError))]
    private string? _phoneError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEmailError))]
    private string? _emailError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotSaving))]
    private bool _isSaving;

    public bool HasFullNameError => !string.IsNullOrWhiteSpace(FullNameError);

    public bool HasCitizenIdError => !string.IsNullOrWhiteSpace(CitizenIdError);

    public bool HasPhoneError => !string.IsNullOrWhiteSpace(PhoneError);

    public bool HasEmailError => !string.IsNullOrWhiteSpace(EmailError);

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool IsNotSaving => !IsSaving;

    public CustomerDialogViewModel(
        Func<IReadOnlyList<Customer>> getExistingCustomers,
        Func<bool> canMutate,
        Func<Customer, bool, Task> persistCustomerAsync)
    {
        ArgumentNullException.ThrowIfNull(getExistingCustomers);
        ArgumentNullException.ThrowIfNull(canMutate);
        ArgumentNullException.ThrowIfNull(persistCustomerAsync);

        _getExistingCustomers = getExistingCustomers;
        _canMutate = canMutate;
        _persistCustomerAsync = persistCustomerAsync;
    }

    partial void OnFullNameChanged(string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            FullNameError = null;
        }

        ErrorMessage = null;
    }

    partial void OnCitizenIdChanged(string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            CitizenIdError = null;
        }

        ErrorMessage = null;
    }

    partial void OnPhoneChanged(string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            PhoneError = null;
        }

        ErrorMessage = null;
    }

    partial void OnEmailChanged(string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            EmailError = null;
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
        EditingCustomerId = null;
        Title = "Thêm khách hàng";
        SaveButtonText = "Thêm khách hàng";
        FullName = string.Empty;
        CitizenId = string.Empty;
        Phone = string.Empty;
        Email = string.Empty;
        ClearErrors();
        IsOpen = true;
    }

    public void OpenForEdit(CustomerItemViewModel item)
    {
        ArgumentNullException.ThrowIfNull(item);

        IsEditMode = true;
        EditingCustomerId = item.CustomerId;
        Title = "Cập nhật khách hàng";
        SaveButtonText = "Lưu thay đổi";
        FullName = item.FullName;
        CitizenId = item.CitizenId;
        Phone = item.Phone;
        Email = item.Model.Email ?? string.Empty;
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
        FullNameError = ValidationRules.ValidateCustomerFullName(FullName);
        CitizenIdError = ValidationRules.ValidateCitizenId(
            CitizenId,
            _getExistingCustomers(),
            IsEditMode ? EditingCustomerId : null);
        PhoneError = ValidationRules.ValidatePhone(Phone);
        EmailError = ValidationRules.ValidateEmail(Email);

        if (HasFullNameError || HasCitizenIdError || HasPhoneError || HasEmailError)
        {
            return;
        }

        var payload = new Customer
        {
            CustomerId = EditingCustomerId ?? 0,
            FullName = FullName.Trim(),
            CitizenId = CitizenId.Trim(),
            Phone = Phone.Trim(),
            Email = string.IsNullOrWhiteSpace(Email) ? null : Email.Trim()
        };

        IsSaving = true;
        try
        {
            await _persistCustomerAsync(payload, IsEditMode);
            IsOpen = false;
            ClearErrors();
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            CitizenIdError = "Số CCCD/CMND đã tồn tại trong hệ thống.";
            return;
        }
        catch (KeyNotFoundException ex)
        {
            ErrorMessage = ex.Message;
            return;
        }
        catch (Exception)
        {
            ErrorMessage = "Không thể lưu thông tin khách hàng. Vui lòng kiểm tra kết nối cơ sở dữ liệu và thử lại.";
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
        FullNameError = null;
        CitizenIdError = null;
        PhoneError = null;
        EmailError = null;
        ErrorMessage = null;
    }
}