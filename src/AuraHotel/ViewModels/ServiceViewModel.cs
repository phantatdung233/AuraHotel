using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using AuraHotel.DAO;
using AuraHotel.Models;
using AuraHotel.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.SqlClient;

namespace AuraHotel.ViewModels;

public partial class ServiceViewModel : ViewModelBase
{
    private const string DefaultLoadingMessage = "Đang tải danh mục dịch vụ...";

    private readonly Func<Task<IReadOnlyList<Service>>> _getAllAsync;
    private readonly Func<Service, Task<int>> _insertAsync;
    private readonly Func<Service, Task<bool>> _updateAsync;
    private readonly Func<int, Task<bool>> _deleteAsync;
    private List<Service> _allServices = [];

    public event Action? DialogRequested;

    public override NavigationKey ModuleKey => NavigationKey.Service;

    public override string ModuleSubtitle =>
        "Quản lý danh mục dịch vụ đi kèm và đơn giá niêm yết tại khách sạn.";

    public ServiceDialogViewModel Dialog { get; }

    public ObservableCollection<ServiceItemViewModel> FilteredServices { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveSearch))]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _footerSummaryText = "Hiển thị 0 dịch vụ";

    public bool HasActiveSearch => !string.IsNullOrWhiteSpace(SearchText);

    public bool IsTableVisible => !IsLoading && FilteredServices.Count > 0;

    public bool IsBusy => IsLoading || Dialog.IsSaving;

    public bool IsNotBusy => !IsBusy;

    public ServiceViewModel()
        : this(
            getAllAsync: static () => Task.Run(ServiceDAO.Instance.GetAll),
            insertAsync: static service => Task.Run(() => ServiceDAO.Instance.Insert(service)),
            updateAsync: static service => Task.Run(() => ServiceDAO.Instance.Update(service)),
            deleteAsync: static serviceId => Task.Run(() => ServiceDAO.Instance.Delete(serviceId)))
    {
    }

    public ServiceViewModel(
        Func<Task<IReadOnlyList<Service>>> getAllAsync,
        Func<Service, Task<int>> insertAsync,
        Func<Service, Task<bool>> updateAsync,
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

        Dialog = new ServiceDialogViewModel(
            getExistingServices: () => _allServices,
            canMutate: () => !IsLoading,
            persistServiceAsync: PersistServiceAsync);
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
        if (e.PropertyName == nameof(ServiceDialogViewModel.IsSaving))
        {
            OnPropertyChanged(nameof(IsBusy));
            OnPropertyChanged(nameof(IsNotBusy));
            NotifyCommandStates();
        }
    }

    private bool CanLoadServices() => !IsBusy;

    private bool CanExecuteCatalogAction() => !IsBusy;

    private bool CanEditServiceRow(ServiceItemViewModel? item) =>
        !IsBusy && item is not null;

    private bool CanDeleteServiceRow(ServiceItemViewModel? item) =>
        !IsBusy && item is not null && item.CanDelete;

    [RelayCommand(CanExecute = nameof(CanLoadServices))]
    private async Task LoadServicesAsync()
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
            _allServices = items.ToList();
        }
        catch (Exception)
        {
            ErrorMessage = "Không thể tải danh mục dịch vụ. Vui lòng kiểm tra kết nối SQL Server và thử lại.";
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

    [RelayCommand(CanExecute = nameof(CanEditServiceRow))]
    private void OpenEditDialog(ServiceItemViewModel? item)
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

    private async Task PersistServiceAsync(Service payload, bool isEditMode)
    {
        ErrorMessage = null;
        SuccessMessage = null;

        if (isEditMode)
        {
            var updated = await _updateAsync(payload);
            if (!updated)
            {
                _allServices = (await _getAllAsync()).ToList();
                ApplyFilter();
                throw new KeyNotFoundException("Dịch vụ không còn tồn tại. Danh sách đã được làm mới.");
            }
        }
        else
        {
            payload.ServiceId = await _insertAsync(payload);
        }

        _allServices = (await _getAllAsync()).ToList();
        SuccessMessage = isEditMode
            ? $"Đã cập nhật dịch vụ \"{payload.ServiceName}\"."
            : $"Đã thêm dịch vụ \"{payload.ServiceName}\".";
        ApplyFilter();
    }

    [RelayCommand(CanExecute = nameof(CanDeleteServiceRow))]
    private async Task DeleteServiceAsync(ServiceItemViewModel? item)
    {
        if (item is null || IsBusy)
        {
            return;
        }

        ErrorMessage = null;
        SuccessMessage = null;

        if (!ValidationRules.CanDeleteService(item.UsageCount))
        {
            ErrorMessage = ValidationRules.GetServiceDeleteLockReason(item.UsageCount);
            ApplyFilter();
            return;
        }

        LoadingMessage = "Đang xóa dịch vụ...";
        IsLoading = true;
        try
        {
            var deleted = await _deleteAsync(item.ServiceId);
            _allServices = (await _getAllAsync()).ToList();

            if (!deleted)
            {
                var refreshed = _allServices.FirstOrDefault(s => s.ServiceId == item.ServiceId);
                ErrorMessage = refreshed is { UsageCount: > 0 }
                    ? ValidationRules.GetServiceDeleteLockReason(refreshed.UsageCount)
                    : $"Không thể xóa dịch vụ \"{item.ServiceName}\" vì dữ liệu đã thay đổi.";
            }
            else
            {
                SuccessMessage = $"Đã xóa dịch vụ \"{item.ServiceName}\".";
            }
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            ErrorMessage = $"Không thể xóa dịch vụ \"{item.ServiceName}\" vì đã được sử dụng trong lượt lưu trú.";
        }
        catch (Exception)
        {
            ErrorMessage = "Không thể xóa dịch vụ. Vui lòng kiểm tra kết nối cơ sở dữ liệu và thử lại.";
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
            ? _allServices
            : _allServices.Where(item => MatchesSearch(item, keyword)).ToList();

        FilteredServices.Clear();
        foreach (var service in matching)
        {
            FilteredServices.Add(new ServiceItemViewModel(service));
        }

        if (FilteredServices.Count == 0 && !HasError)
        {
            if (keyword.Length > 0)
            {
                EmptyStateTitle = "Không tìm thấy dịch vụ phù hợp";
                EmptyStateSubtitle = "Thử điều chỉnh bộ lọc hoặc xóa từ khóa để xem lại toàn bộ danh sách.";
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

        if (_allServices.Count == 0)
        {
            FooterSummaryText = "Hiển thị 0 dịch vụ";
        }
        else if (keyword.Length > 0 && FilteredServices.Count == 0)
        {
            FooterSummaryText = $"Hiển thị 0 / {_allServices.Count} dịch vụ · Đang tìm kiếm";
        }
        else
        {
            FooterSummaryText = $"Hiển thị {FilteredServices.Count} / {_allServices.Count} dịch vụ";
        }

        OnPropertyChanged(nameof(IsTableVisible));
        NotifyCommandStates();
    }

    private void ApplyEmptyCopyForFullCatalog()
    {
        EmptyStateTitle = "Chưa có dịch vụ nào";
        EmptyStateSubtitle = "Thêm dịch vụ đầu tiên để bắt đầu quản lý dữ liệu.";
    }

    private void NotifyCommandStates()
    {
        LoadServicesCommand.NotifyCanExecuteChanged();
        ClearSearchCommand.NotifyCanExecuteChanged();
        OpenCreateDialogCommand.NotifyCanExecuteChanged();
        OpenEditDialogCommand.NotifyCanExecuteChanged();
        DeleteServiceCommand.NotifyCanExecuteChanged();
        Dialog.NotifyAccessChanged();
    }

    private static bool MatchesSearch(Service service, string keyword) =>
        $"DV{service.ServiceId:D2}".Contains(keyword, StringComparison.OrdinalIgnoreCase)
        || service.ServiceId.ToString(CultureInfo.InvariantCulture)
            .Contains(keyword, StringComparison.OrdinalIgnoreCase)
        || service.ServiceName.Contains(keyword, StringComparison.OrdinalIgnoreCase);
}