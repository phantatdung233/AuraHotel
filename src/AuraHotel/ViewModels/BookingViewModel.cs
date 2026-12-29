using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using AuraHotel.DAO;
using AuraHotel.Models;
using AuraHotel.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AuraHotel.ViewModels;

public partial class BookingViewModel : ViewModelBase
{
    private const string DefaultLoadingMessage = "Đang tải danh sách đặt phòng...";
    private const string AllStatusOption = "Tất cả";
    private const string AllRoomOption = "Tất cả phòng";

    private readonly Func<Task<IReadOnlyList<Booking>>> _getAllBookingsAsync;
    private readonly Func<Task<IReadOnlyList<Room>>> _getBookableRoomsAsync;
    private readonly Func<Task<IReadOnlyList<Customer>>> _getAllCustomersAsync;
    private readonly Func<Booking, Task<int>> _createBookingAsync;
    private readonly Func<int, Task<bool>> _cancelBookingAsync;

    private List<Booking> _allBookings = [];

    public event Action? DialogRequested;

    public override NavigationKey ModuleKey => NavigationKey.Booking;

    public override string ModuleSubtitle =>
        "Quản lý đặt phòng chống trùng lịch và vận hành nhận — trả phòng.";

    public BookingDialogViewModel Dialog { get; }

    public ObservableCollection<BookingItemViewModel> FilteredBookings { get; } = [];

    public ObservableCollection<string> RoomFilterOptions { get; } = [AllRoomOption];

    public IReadOnlyList<string> StatusFilterOptions { get; } =
    [
        AllStatusOption,
        Booking.StatusReserved,
        Booking.StatusOccupied,
        Booking.StatusCompleted,
        Booking.StatusCancelled
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private string _selectedStatusFilter = AllStatusOption;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private string _selectedRoomFilter = AllRoomOption;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _footerSummaryText = "Hiển thị 0 đặt phòng";

    public bool HasActiveFilters =>
        !string.Equals(SelectedStatusFilter, AllStatusOption, StringComparison.Ordinal)
        || !string.Equals(SelectedRoomFilter, AllRoomOption, StringComparison.Ordinal)
        || !string.IsNullOrWhiteSpace(SearchText);

    public bool IsTableVisible => !IsLoading && FilteredBookings.Count > 0;

    public bool IsBusy => IsLoading || Dialog.IsSaving;

    public bool IsNotBusy => !IsBusy;

    public BookingViewModel()
        : this(
            getAllBookingsAsync: static () => Task.Run(BookingDAO.Instance.GetAll),
            getBookableRoomsAsync: static () => Task.Run(BookingDAO.Instance.GetBookableRooms),
            getAllCustomersAsync: static () => Task.Run(BookingDAO.Instance.GetAllCustomers),
            createBookingAsync: static booking => Task.Run(() => BookingDAO.Instance.CreateBooking(booking)),
            cancelBookingAsync: static bookingId => Task.Run(() => BookingDAO.Instance.CancelBooking(bookingId)))
    {
    }

    public BookingViewModel(
        Func<Task<IReadOnlyList<Booking>>> getAllBookingsAsync,
        Func<Task<IReadOnlyList<Room>>> getBookableRoomsAsync,
        Func<Task<IReadOnlyList<Customer>>> getAllCustomersAsync,
        Func<Booking, Task<int>> createBookingAsync,
        Func<int, Task<bool>> cancelBookingAsync)
    {
        ArgumentNullException.ThrowIfNull(getAllBookingsAsync);
        ArgumentNullException.ThrowIfNull(getBookableRoomsAsync);
        ArgumentNullException.ThrowIfNull(getAllCustomersAsync);
        ArgumentNullException.ThrowIfNull(createBookingAsync);
        ArgumentNullException.ThrowIfNull(cancelBookingAsync);

        _getAllBookingsAsync = getAllBookingsAsync;
        _getBookableRoomsAsync = getBookableRoomsAsync;
        _getAllCustomersAsync = getAllCustomersAsync;
        _createBookingAsync = createBookingAsync;
        _cancelBookingAsync = cancelBookingAsync;

        Dialog = new BookingDialogViewModel(
            canMutate: () => !IsLoading,
            createBookingAsync: PersistBookingAsync);
        Dialog.PropertyChanged += OnDialogPropertyChanged;

        LoadingMessage = DefaultLoadingMessage;
        ApplyEmptyCopyForFullList();
        IsEmpty = true;
    }

    partial void OnSelectedStatusFilterChanged(string value)
    {
        ClearFiltersCommand.NotifyCanExecuteChanged();
        ApplyFilter();
    }

    partial void OnSelectedRoomFilterChanged(string value)
    {
        ClearFiltersCommand.NotifyCanExecuteChanged();
        ApplyFilter();
    }

    partial void OnSearchTextChanged(string value)
    {
        ClearFiltersCommand.NotifyCanExecuteChanged();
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
        if (e.PropertyName == nameof(BookingDialogViewModel.IsSaving))
        {
            OnPropertyChanged(nameof(IsBusy));
            OnPropertyChanged(nameof(IsNotBusy));
            NotifyCommandStates();
        }
    }

    private bool CanExecuteAction() => !IsBusy;

    private bool CanCancelBookingRow(BookingItemViewModel? item) =>
        !IsBusy && item is not null && item.CanCancel;

    [RelayCommand(CanExecute = nameof(CanExecuteAction))]
    private async Task LoadBookingsAsync()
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
            var items = await _getAllBookingsAsync();
            _allBookings = items.ToList();
            RefreshRoomFilterOptions();
        }
        catch (Exception)
        {
            ErrorMessage = "Không thể tải danh sách đặt phòng. Vui lòng kiểm tra kết nối SQL Server và thử lại.";
        }
        finally
        {
            IsLoading = false;
        }

        ApplyFilter();
    }

    [RelayCommand(CanExecute = nameof(HasActiveFilters))]
    private void ClearFilters()
    {
        SelectedStatusFilter = AllStatusOption;
        SelectedRoomFilter = AllRoomOption;
        SearchText = string.Empty;
    }

    [RelayCommand(CanExecute = nameof(CanExecuteAction))]
    private async Task OpenCreateDialogAsync()
    {
        await OpenCreateDialogForRoomAsync(null);
    }

    public async Task OpenCreateDialogForRoomAsync(int? preselectedRoomId)
    {
        if (IsBusy)
        {
            return;
        }

        ErrorMessage = null;
        SuccessMessage = null;
        LoadingMessage = "Đang chuẩn bị dữ liệu đặt phòng...";
        IsLoading = true;
        IReadOnlyList<Customer> customers;
        IReadOnlyList<Room> rooms;
        try
        {
            customers = await _getAllCustomersAsync();
            rooms = await _getBookableRoomsAsync();
            if (_allBookings.Count == 0)
            {
                _allBookings = (await _getAllBookingsAsync()).ToList();
                RefreshRoomFilterOptions();
            }
        }
        catch (Exception)
        {
            ErrorMessage = "Không thể tải dữ liệu khách hàng hoặc phòng để đặt phòng.";
            return;
        }
        finally
        {
            LoadingMessage = DefaultLoadingMessage;
            IsLoading = false;
        }

        var activeBookings = _allBookings
            .Where(b => BookingRules.IsActiveForConflictCheck(b.Status))
            .ToList();

        Dialog.OpenForCreate(customers, rooms, activeBookings, preselectedRoomId);
        DialogRequested?.Invoke();
    }

    private async Task<int> PersistBookingAsync(Booking payload)
    {
        var newId = await _createBookingAsync(payload);
        _allBookings = (await _getAllBookingsAsync()).ToList();
        RefreshRoomFilterOptions();
        SuccessMessage = $"Đã tạo đơn đặt phòng #{newId} thành công.";
        ApplyFilter();
        return newId;
    }

    [RelayCommand(CanExecute = nameof(CanCancelBookingRow))]
    private async Task CancelBookingAsync(BookingItemViewModel? item)
    {
        if (item is null || IsBusy || !item.CanCancel)
        {
            return;
        }

        ErrorMessage = null;
        SuccessMessage = null;
        LoadingMessage = "Đang hủy đơn đặt phòng...";
        IsLoading = true;
        try
        {
            var cancelled = await _cancelBookingAsync(item.BookingId);
            _allBookings = (await _getAllBookingsAsync()).ToList();
            RefreshRoomFilterOptions();

            if (!cancelled)
            {
                ErrorMessage = $"Không thể hủy đơn đặt phòng #{item.BookingId} vì trạng thái đã thay đổi.";
            }
            else
            {
                SuccessMessage = $"Đã hủy đơn đặt phòng #{item.BookingId} (Phòng {item.RoomNumber}).";
            }
        }
        catch (Exception)
        {
            ErrorMessage = "Không thể hủy đơn đặt phòng. Vui lòng thử lại.";
        }
        finally
        {
            LoadingMessage = DefaultLoadingMessage;
            IsLoading = false;
        }

        ApplyFilter();
    }

    private void RefreshRoomFilterOptions()
    {
        var previous = SelectedRoomFilter;
        var roomNumbers = _allBookings
            .Select(b => b.RoomNumber)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();

        RoomFilterOptions.Clear();
        RoomFilterOptions.Add(AllRoomOption);
        foreach (var number in roomNumbers)
        {
            RoomFilterOptions.Add(number);
        }

        SelectedRoomFilter = RoomFilterOptions.Contains(previous) ? previous : AllRoomOption;
    }

    private void ApplyFilter()
    {
        var keyword = SearchText?.Trim() ?? string.Empty;
        var matching = _allBookings.Where(b =>
            (string.Equals(SelectedStatusFilter, AllStatusOption, StringComparison.Ordinal) ||
             string.Equals(b.Status, SelectedStatusFilter, StringComparison.Ordinal))
            && (string.Equals(SelectedRoomFilter, AllRoomOption, StringComparison.Ordinal) ||
                string.Equals(b.RoomNumber, SelectedRoomFilter, StringComparison.OrdinalIgnoreCase))
            && (keyword.Length == 0 ||
                b.BookingId.ToString(CultureInfo.InvariantCulture).Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                b.CustomerName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                b.RoomNumber.Contains(keyword, StringComparison.OrdinalIgnoreCase))).ToList();

        FilteredBookings.Clear();
        foreach (var booking in matching)
        {
            FilteredBookings.Add(new BookingItemViewModel(booking));
        }

        if (FilteredBookings.Count == 0 && !HasError)
        {
            if (HasActiveFilters)
            {
                EmptyStateTitle = "Không tìm thấy đặt phòng phù hợp";
                EmptyStateSubtitle = "Thử thay đổi bộ lọc trạng thái, phòng hoặc từ khóa tìm kiếm.";
            }
            else
            {
                ApplyEmptyCopyForFullList();
            }

            IsEmpty = true;
        }
        else
        {
            IsEmpty = false;
        }

        FooterSummaryText = _allBookings.Count == 0
            ? "Hiển thị 0 đặt phòng"
            : $"Hiển thị {FilteredBookings.Count} / {_allBookings.Count} lượt đặt phòng";

        OnPropertyChanged(nameof(IsTableVisible));
        NotifyCommandStates();
    }

    private void ApplyEmptyCopyForFullList()
    {
        EmptyStateTitle = "Chưa có lượt đặt phòng nào";
        EmptyStateSubtitle = "Nhấn \"Đặt phòng\" để tạo đơn đặt phòng mới và kiểm tra lịch trống.";
    }

    private void NotifyCommandStates()
    {
        LoadBookingsCommand.NotifyCanExecuteChanged();
        ClearFiltersCommand.NotifyCanExecuteChanged();
        OpenCreateDialogCommand.NotifyCanExecuteChanged();
        CancelBookingCommand.NotifyCanExecuteChanged();
    }
}