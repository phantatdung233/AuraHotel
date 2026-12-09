using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AuraHotel.DAO;
using AuraHotel.Models;
using AuraHotel.Services;
using Microsoft.Data.SqlClient;

namespace AuraHotel.ViewModels;

public partial class CustomerViewModel : ViewModelBase
{
    private const string DefaultLoadingMessage = "Đang tải danh sách khách hàng...";

    private readonly Func<Task<IReadOnlyList<Customer>>> _getAllAsync;
    private readonly Func<Customer, Task<int>> _insertAsync;
    private readonly Func<Customer, Task<bool>> _updateAsync;
    private readonly Func<int, Task<bool>> _deleteAsync;
    private List<Customer> _allCustomers = [];

    public event Action? DialogRequested;

    public override NavigationKey ModuleKey => NavigationKey.Customer;

    public override string ModuleSubtitle =>
        "Lưu trữ và tìm kiếm hồ sơ khách lưu trú theo họ tên, CCCD/CMND hoặc số điện thoại.";

    public CustomerDialogViewModel Dialog { get; }

    public ObservableCollection<CustomerItemViewModel> FilteredCustomers { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveSearch))]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _footerSummaryText = "Chưa có khách hàng nào trong danh sách.";

    public bool HasActiveSearch => !string.IsNullOrWhiteSpace(SearchText);

    public bool IsTableVisible => !IsLoading && FilteredCustomers.Count > 0;

    public bool IsBusy => IsLoading || Dialog.IsSaving;

    public bool IsNotBusy => !IsBusy;

    public CustomerViewModel()
        : this(
            getAllAsync: static () => Task.Run(CustomerDAO.Instance.GetAll),
            insertAsync: static customer => Task.Run(() => CustomerDAO.Instance.Insert(customer)),
            updateAsync: static customer => Task.Run(() => CustomerDAO.Instance.Update(customer)),
            deleteAsync: static customerId => Task.Run(() => CustomerDAO.Instance.Delete(customerId)))
    {
    }

    public CustomerViewModel(
        Func<Task<IReadOnlyList<Customer>>> getAllAsync,
        Func<Customer, Task<int>> insertAsync,
        Func<Customer, Task<bool>> updateAsync,
        Func<int, Task<bool>> deleteAsync)
    {
        ArgumentNullException.ThrowIfNull(getAllAsync);
        ArgumentNullException.ThrowIfNull(insertAsync);
        ArgumentNullException.ThrowIfNull(updateAsync);
        ArgumentNullException.ThrowIfNull(deleteAsync);

        _getAllAsync = getAllAsync;
        _insertAsync = insertAsync;
        _updateAsync = updateAsync;
        _deleteAsync = deleteAsync;

        Dialog = new CustomerDialogViewModel(
            getExistingCustomers: () => _allCustomers,
            canMutate: () => !IsLoading,
            persistCustomerAsync: PersistCustomerAsync);
        Dialog.PropertyChanged += OnDialogPropertyChanged;

        LoadingMessage = DefaultLoadingMessage;
        ApplyEmptyCopyForFullCatalog();
        IsEmpty = true;
    }

    partial void OnSearchTextChanged(string value)
    {
        ClearSearchCommand.NotifyCanExecuteChanged();
        ErrorMessage = null;
        SuccessMessage = null;
        ApplyFilter();
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);

        if (e.PropertyName == nameof(IsLoading))
        {
            OnPropertyChanged(nameof(IsBusy));
            OnPropertyChanged(nameof(IsNotBusy));
            OnPropertyChanged(nameof(IsTableVisible));
            NotifyCommandStates();
        }
    }

    private void OnDialogPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CustomerDialogViewModel.IsSaving))
        {
            OnPropertyChanged(nameof(IsBusy));
            OnPropertyChanged(nameof(IsNotBusy));
            NotifyCommandStates();
        }
    }

    private bool CanLoadCustomers() => !IsBusy;

    private bool CanExecuteCatalogAction() => !IsBusy;

    private bool CanEditCustomerRow(CustomerItemViewModel? item) =>
        !IsBusy && item is not null;

    private bool CanDeleteCustomerRow(CustomerItemViewModel? item) =>
        !IsBusy && item is not null && item.CanDelete;

    [RelayCommand(CanExecute = nameof(CanLoadCustomers))]
    private async Task LoadCustomersAsync()
    {
        if (IsBusy)
        {
            return;
        }

        ErrorMessage = null;
        SuccessMessage = null;
        LoadingMessage = DefaultLoadingMessage;
        IsLoading = true;
        try
        {
            var items = await _getAllAsync();
            _allCustomers = items.ToList();
        }
        catch (Exception)
        {
            ErrorMessage = "Không thể tải danh sách khách hàng. Vui lòng kiểm tra kết nối SQL Server và thử lại.";
        }
        finally
        {
            IsLoading = false;
        }

        ApplyFilter();
    }

    [RelayCommand(CanExecute = nameof(HasActiveSearch))]
    private void ClearSearch()
    {
        SearchText = string.Empty;
    }

    [RelayCommand(CanExecute = nameof(CanExecuteCatalogAction))]
    private void OpenCreateDialog()
    {
        ErrorMessage = null;
        SuccessMessage = null;
        Dialog.OpenForCreate();
        DialogRequested?.Invoke();
    }

    [RelayCommand(CanExecute = nameof(CanEditCustomerRow))]
    private void OpenEditDialog(CustomerItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        ErrorMessage = null;
        SuccessMessage = null;
        Dialog.OpenForEdit(item);
        DialogRequested?.Invoke();
    }

    private async Task PersistCustomerAsync(Customer payload, bool isEditMode)
    {
        ErrorMessage = null;
        SuccessMessage = null;

        if (isEditMode)
        {
            var updated = await _updateAsync(payload);
            if (!updated)
            {
                _allCustomers = (await _getAllAsync()).ToList();
                ApplyFilter();
                throw new KeyNotFoundException("Hồ sơ khách hàng không còn tồn tại. Danh sách đã được làm mới.");
            }
        }
        else
        {
            payload.CustomerId = await _insertAsync(payload);
        }

        _allCustomers = (await _getAllAsync()).ToList();
        SuccessMessage = isEditMode
            ? $"Đã cập nhật khách hàng \"{payload.FullName}\"."
            : $"Đã thêm khách hàng \"{payload.FullName}\".";
        ApplyFilter();
    }

    [RelayCommand(CanExecute = nameof(CanDeleteCustomerRow))]
    private async Task DeleteCustomerAsync(CustomerItemViewModel? item)
    {
        if (item is null || IsBusy)
        {
            return;
        }

        ErrorMessage = null;
        SuccessMessage = null;

        if (!ValidationRules.CanDeleteCustomer(item.BookingCount))
        {
            ErrorMessage = ValidationRules.GetCustomerDeleteLockReason(item.BookingCount);
            ApplyFilter();
            return;
        }

        LoadingMessage = "Đang xóa khách hàng...";
        IsLoading = true;
        try
        {
            var deleted = await _deleteAsync(item.CustomerId);
            _allCustomers = (await _getAllAsync()).ToList();

            if (!deleted)
            {
                var refreshed = _allCustomers.FirstOrDefault(c => c.CustomerId == item.CustomerId);
                ErrorMessage = refreshed is { BookingCount: > 0 }
                    ? ValidationRules.GetCustomerDeleteLockReason(refreshed.BookingCount)
                    : $"Không thể xóa khách hàng \"{item.FullName}\" vì dữ liệu đã thay đổi.";
            }
            else
            {
                SuccessMessage = $"Đã xóa khách hàng \"{item.FullName}\".";
            }
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            ErrorMessage = $"Không thể xóa khách hàng \"{item.FullName}\" vì đã có lượt đặt phòng.";
        }
        catch (Exception)
        {
            ErrorMessage = "Không thể xóa khách hàng. Vui lòng kiểm tra kết nối cơ sở dữ liệu và thử lại.";
        }
        finally
        {
            LoadingMessage = DefaultLoadingMessage;
            IsLoading = false;
        }

        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var keyword = SearchText?.Trim() ?? string.Empty;
        var matching = keyword.Length == 0
            ? _allCustomers
            : _allCustomers.Where(item => MatchesSearch(item, keyword)).ToList();

        FilteredCustomers.Clear();
        foreach (var customer in matching)
        {
            FilteredCustomers.Add(new CustomerItemViewModel(customer));
        }

        if (FilteredCustomers.Count == 0 && !HasError)
        {
            if (keyword.Length > 0)
            {
                EmptyStateTitle = "Không tìm thấy khách hàng phù hợp";
                EmptyStateSubtitle = $"Không có khách hàng nào khớp với từ khóa \"{keyword}\".";
            }
            else
            {
                ApplyEmptyCopyForFullCatalog();
            }

            IsEmpty = true;
        }
        else
        {
            IsEmpty = false;
        }

        FooterSummaryText = _allCustomers.Count == 0
            ? "Chưa có khách hàng nào trong danh sách."
            : $"Hiển thị {FilteredCustomers.Count} / {_allCustomers.Count} khách hàng";

        OnPropertyChanged(nameof(IsTableVisible));
        NotifyCommandStates();
    }

    private void ApplyEmptyCopyForFullCatalog()
    {
        EmptyStateTitle = "Chưa có khách hàng nào";
        EmptyStateSubtitle = "Nhấn \"Thêm khách hàng\" để tạo hồ sơ khách lưu trú đầu tiên.";
    }

    private void NotifyCommandStates()
    {
        LoadCustomersCommand.NotifyCanExecuteChanged();
        ClearSearchCommand.NotifyCanExecuteChanged();
        OpenCreateDialogCommand.NotifyCanExecuteChanged();
        OpenEditDialogCommand.NotifyCanExecuteChanged();
        DeleteCustomerCommand.NotifyCanExecuteChanged();
        Dialog.NotifyAccessChanged();
    }

    private static bool MatchesSearch(Customer customer, string keyword) =>
        customer.FullName.Contains(keyword, StringComparison.OrdinalIgnoreCase)
        || customer.CitizenId.Contains(keyword, StringComparison.OrdinalIgnoreCase)
        || customer.Phone.Contains(keyword, StringComparison.OrdinalIgnoreCase);
}