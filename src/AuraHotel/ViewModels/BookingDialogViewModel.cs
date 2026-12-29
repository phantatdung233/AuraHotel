using System.Collections.ObjectModel;
using AuraHotel.Models;
using AuraHotel.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AuraHotel.ViewModels;

public sealed partial class BookingDialogViewModel : ObservableObject
{
    private readonly Func<bool> _canMutate;
    private readonly Func<Booking, Task<int>> _createBookingAsync;

    private IReadOnlyList<Customer> _allCustomers = [];
    private IReadOnlyList<Room> _allRooms = [];
    private IReadOnlyList<Booking> _activeBookings = [];

    public event Action? CloseRequested;
    public event Action? QuickCreateCustomerRequested;

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private string _title = "Đặt phòng mới";

    [ObservableProperty]
    private bool _showSummaryPanel = true;

    [ObservableProperty]
    private string _roomHeaderContext = string.Empty;

    [ObservableProperty]
    private string _customerSearchText = string.Empty;

    [ObservableProperty]
    private Customer? _selectedCustomer;

    [ObservableProperty]
    private BookingRoomOptionViewModel? _selectedRoomOption;

    [ObservableProperty]
    private DateTime? _checkInDate = DateTime.Today;

    [ObservableProperty]
    private DateTime? _checkOutDate = DateTime.Today.AddDays(1);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCustomerError))]
    private string? _customerError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRoomError))]
    private string? _roomError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDateRangeError))]
    private string? _dateRangeError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorTitle = string.Empty;

    [ObservableProperty]
    private bool _showPastDateWarning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotSaving))]
    private bool _isSaving;

    public ObservableCollection<Customer> FilteredCustomers { get; } = [];

    public ObservableCollection<BookingRoomOptionViewModel> RoomOptions { get; } = [];

    public bool HasCustomerError => !string.IsNullOrWhiteSpace(CustomerError);

    public bool HasRoomError => !string.IsNullOrWhiteSpace(RoomError);

    public bool HasDateRangeError => !string.IsNullOrWhiteSpace(DateRangeError);

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool HasCustomerSearchNoMatch =>
        !string.IsNullOrWhiteSpace(CustomerSearchText)
        && FilteredCustomers.Count == 0
        && SelectedCustomer is null;

    public bool HasSelectedCustomer => SelectedCustomer is not null;

    public bool ShowRoomHeaderContext => !string.IsNullOrWhiteSpace(RoomHeaderContext);

    public bool IsNotSaving => !IsSaving;

    public string SelectedCustomerHint => SelectedCustomer is { } c
        ? $"Đã chọn: {c.FullName} · {c.CitizenId} · {c.Phone}"
        : (HasCustomerSearchNoMatch
            ? $"Không tìm thấy khách theo \"{CustomerSearchText.Trim()}\"."
            : string.Empty);

    public string SummaryCustomerText => SelectedCustomer is { } c
        ? c.FullName
        : (HasCustomerSearchNoMatch ? "Không có kết quả tìm kiếm" : "Chưa chọn khách");

    public string SummaryRoomText => SelectedRoomOption is { } r
        ? $"{r.RoomNumber} · {r.TypeName}"
        : "Chưa chọn phòng";

    public string SummaryStayRangeText
    {
        get
        {
            if (CheckInDate is null || CheckOutDate is null)
            {
                return "Chưa chọn ngày";
            }

            if (BookingRules.ValidateDateRange(CheckInDate, CheckOutDate) is not null)
            {
                return $"{CheckInDate.Value:dd/MM} → {CheckOutDate.Value:dd/MM/yyyy} (Ngày chưa hợp lệ)";
            }

            var nights = BookingRules.CalculateNightCount(CheckInDate.Value, CheckOutDate.Value);
            return $"{CheckInDate.Value:dd/MM} → {CheckOutDate.Value:dd/MM/yyyy} · {nights} đêm";
        }
    }

    public string RoomAvailabilityHint
    {
        get
        {
            if (SelectedCustomer is null && SelectedRoomOption is null)
            {
                return "Chọn khách hàng để tiếp tục.";
            }

            if (CheckInDate is null || CheckOutDate is null ||
                BookingRules.ValidateDateRange(CheckInDate, CheckOutDate) is not null)
            {
                return "Chọn khoảng ngày hợp lệ trước khi kiểm tra phòng.";
            }

            if (SelectedRoomOption is { IsAvailable: false })
            {
                return "Không khả dụng trong khoảng ngày đã chọn";
            }

            if (SelectedRoomOption is not null)
            {
                var nights = BookingRules.CalculateNightCount(CheckInDate.Value, CheckOutDate.Value);
                return ShowPastDateWarning
                    ? $"Kiểm tra lại ngày lưu trú {CheckInDate.Value:dd}–{CheckOutDate.Value:dd/MM/yyyy}."
                    : $"Khả dụng theo khoảng ngày đã chọn · {nights} đêm";
            }

            return string.Empty;
        }
    }

    public string EstimateDetailText
    {
        get
        {
            if (CheckInDate is null || CheckOutDate is null ||
                BookingRules.ValidateDateRange(CheckInDate, CheckOutDate) is not null)
            {
                return "Chọn khoảng ngày hợp lệ để tính tiền";
            }

            if (SelectedCustomer is null || SelectedRoomOption is null)
            {
                return "Chọn khách hàng và phòng để tiếp tục";
            }

            var nights = BookingRules.CalculateNightCount(CheckInDate.Value, CheckOutDate.Value);
            return $"{nights} đêm × {CurrencyFormatter.FormatVnd(SelectedRoomOption.PricePerDay)}";
        }
    }

    public string EstimatedChargeDisplay
    {
        get
        {
            if (SelectedRoomOption is null || CheckInDate is null || CheckOutDate is null ||
                BookingRules.ValidateDateRange(CheckInDate, CheckOutDate) is not null)
            {
                return "—";
            }

            var amount = BookingRules.CalculateEstimatedRoomCharge(
                CheckInDate.Value,
                CheckOutDate.Value,
                SelectedRoomOption.PricePerDay);
            return CurrencyFormatter.FormatVnd(amount);
        }
    }

    public string SummaryReadinessText
    {
        get
        {
            if (SelectedCustomer is null || SelectedRoomOption is null || HasDateRangeError)
            {
                return "Chưa đủ điều kiện xác nhận";
            }

            if (!SelectedRoomOption.IsAvailable)
            {
                return "Trùng lịch · Chưa thể xác nhận";
            }

            return ShowPastDateWarning
                ? "Cảnh báo · Có thể xác nhận"
                : "Sẵn sàng xác nhận";
        }
    }

    public BookingDialogViewModel(
        Func<bool> canMutate,
        Func<Booking, Task<int>> createBookingAsync)
    {
        ArgumentNullException.ThrowIfNull(canMutate);
        ArgumentNullException.ThrowIfNull(createBookingAsync);
        _canMutate = canMutate;
        _createBookingAsync = createBookingAsync;
    }

    public void OpenForCreate(
        IReadOnlyList<Customer> customers,
        IReadOnlyList<Room> bookableRooms,
        IReadOnlyList<Booking> activeBookings,
        int? preselectedRoomId = null)
    {
        _allCustomers = customers;
        _allRooms = bookableRooms.Where(r => BookingRules.CanBookRoom(r.Status)).ToList();
        _activeBookings = activeBookings;

        ShowSummaryPanel = preselectedRoomId is null;
        Title = "Đặt phòng mới";

        var preselectedRoom = preselectedRoomId is int targetId
            ? _allRooms.FirstOrDefault(r => r.RoomId == targetId)
            : null;
        RoomHeaderContext = preselectedRoom is not null
            ? $"Đặt phòng · Mở từ phòng {preselectedRoom.RoomNumber}"
            : string.Empty;

        CustomerSearchText = string.Empty;
        SelectedCustomer = null;
        CheckInDate = DateTime.Today;
        CheckOutDate = DateTime.Today.AddDays(1);
        ClearErrors();

        RefreshFilteredCustomers();
        RefreshRoomOptions(preselectedRoomId);
        RecalculateState();
        IsOpen = true;
    }

    public void SelectQuickCreatedCustomer(Customer newCustomer)
    {
        ArgumentNullException.ThrowIfNull(newCustomer);

        _allCustomers = _allCustomers
            .Where(c => c.CustomerId != newCustomer.CustomerId)
            .Prepend(newCustomer)
            .ToList();

        CustomerSearchText = newCustomer.FullName;
        RefreshFilteredCustomers();
        SelectedCustomer = FilteredCustomers.FirstOrDefault(c => c.CustomerId == newCustomer.CustomerId)
            ?? newCustomer;
        CustomerError = null;
        RecalculateState();
    }

    partial void OnCustomerSearchTextChanged(string value)
    {
        if (SelectedCustomer is not null &&
            !string.Equals(SelectedCustomer.FullName, value?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            SelectedCustomer = null;
        }

        RefreshFilteredCustomers();

        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length > 0 && FilteredCustomers.Count == 1)
        {
            SelectedCustomer = FilteredCustomers[0];
        }

        RecalculateState();
    }

    partial void OnSelectedCustomerChanged(Customer? value)
    {
        if (value is not null)
        {
            CustomerError = null;
        }

        RecalculateState();
    }

    partial void OnSelectedRoomOptionChanged(BookingRoomOptionViewModel? value)
    {
        if (value is not null)
        {
            RoomError = null;
        }

        RecalculateState();
    }

    partial void OnCheckInDateChanged(DateTime? value)
    {
        RefreshRoomOptions(SelectedRoomOption?.RoomId);
        RecalculateState();
    }

    partial void OnCheckOutDateChanged(DateTime? value)
    {
        RefreshRoomOptions(SelectedRoomOption?.RoomId);
        RecalculateState();
    }

    partial void OnIsSavingChanged(bool value)
    {
        ConfirmCommand.NotifyCanExecuteChanged();
        CancelCommand.NotifyCanExecuteChanged();
    }

    private void RefreshFilteredCustomers()
    {
        var keyword = CustomerSearchText?.Trim() ?? string.Empty;
        var matches = keyword.Length == 0
            ? _allCustomers
            : _allCustomers.Where(c =>
                c.FullName.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || c.CitizenId.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || c.Phone.Contains(keyword, StringComparison.OrdinalIgnoreCase)).ToList();

        FilteredCustomers.Clear();
        foreach (var customer in matches)
        {
            FilteredCustomers.Add(customer);
        }
    }

    private void RefreshRoomOptions(int? keepSelectedRoomId)
    {
        var dateValid = CheckInDate is not null
            && CheckOutDate is not null
            && BookingRules.ValidateDateRange(CheckInDate, CheckOutDate) is null;

        RoomOptions.Clear();
        foreach (var room in _allRooms)
        {
            if (!dateValid)
            {
                RoomOptions.Add(new BookingRoomOptionViewModel(room, "Chưa kiểm tra lịch"));
                continue;
            }

            var conflict = BookingRules.FindConflictingBooking(
                room.RoomId,
                CheckInDate!.Value,
                CheckOutDate!.Value,
                _activeBookings);

            var tag = conflict is not null
                ? $"Trùng {conflict.CheckInDate:dd}–{conflict.CheckOutDate:dd/MM}"
                : ShowPastDateWarningFallback(CheckInDate.Value)
                    ? "Kiểm tra ngày quá khứ"
                    : $"Khả dụng {CheckInDate.Value:dd}–{CheckOutDate.Value:dd/MM}";

            RoomOptions.Add(new BookingRoomOptionViewModel(room, tag, conflict));
        }

        if (keepSelectedRoomId is int id)
        {
            SelectedRoomOption = RoomOptions.FirstOrDefault(o => o.RoomId == id);
        }
    }

    private static bool ShowPastDateWarningFallback(DateTime checkIn) =>
        BookingRules.IsPastCheckInDate(checkIn, DateTime.Today);

    private void RecalculateState()
    {
        DateRangeError = (CheckInDate is not null && CheckOutDate is not null)
            ? BookingRules.ValidateDateRange(CheckInDate, CheckOutDate)
            : null;

        ShowPastDateWarning = DateRangeError is null
            && CheckInDate is not null
            && BookingRules.IsPastCheckInDate(CheckInDate.Value, DateTime.Today);

        if (DateRangeError is not null)
        {
            ErrorTitle = "Ngày không hợp lệ";
            ErrorMessage = DateRangeError;
        }
        else if (SelectedRoomOption is { ConflictingBooking: { } conflict })
        {
            ErrorTitle = $"Phòng {SelectedRoomOption.RoomNumber} đã có lịch đặt";
            ErrorMessage = BookingRules.FormatOverlapErrorMessage(conflict, SelectedRoomOption.RoomNumber);
        }
        else
        {
            ErrorTitle = string.Empty;
            ErrorMessage = null;
        }

        OnPropertyChanged(nameof(HasCustomerSearchNoMatch));
        OnPropertyChanged(nameof(HasSelectedCustomer));
        OnPropertyChanged(nameof(ShowRoomHeaderContext));
        OnPropertyChanged(nameof(SelectedCustomerHint));
        OnPropertyChanged(nameof(SummaryCustomerText));
        OnPropertyChanged(nameof(SummaryRoomText));
        OnPropertyChanged(nameof(SummaryStayRangeText));
        OnPropertyChanged(nameof(RoomAvailabilityHint));
        OnPropertyChanged(nameof(EstimateDetailText));
        OnPropertyChanged(nameof(EstimatedChargeDisplay));
        OnPropertyChanged(nameof(SummaryReadinessText));
        ConfirmCommand.NotifyCanExecuteChanged();
    }

    private bool CanConfirm() =>
        !IsSaving
        && _canMutate()
        && SelectedCustomer is not null
        && SelectedRoomOption is { IsAvailable: true }
        && CheckInDate is not null
        && CheckOutDate is not null
        && BookingRules.ValidateDateRange(CheckInDate, CheckOutDate) is null;

    [RelayCommand(CanExecute = nameof(CanConfirm))]
    private async Task ConfirmAsync()
    {
        if (IsSaving || !_canMutate())
        {
            return;
        }

        CustomerError = SelectedCustomer is null ? "Vui lòng chọn khách hàng" : null;
        RoomError = SelectedRoomOption is null ? "Vui lòng chọn phòng" : null;
        DateRangeError = BookingRules.ValidateDateRange(CheckInDate, CheckOutDate);

        if (HasCustomerError || HasRoomError || HasDateRangeError)
        {
            RecalculateState();
            return;
        }

        if (SelectedRoomOption!.ConflictingBooking is { } existingConflict)
        {
            ErrorTitle = $"Phòng {SelectedRoomOption.RoomNumber} đã có lịch đặt";
            ErrorMessage = BookingRules.FormatOverlapErrorMessage(existingConflict, SelectedRoomOption.RoomNumber);
            return;
        }

        var payload = new Booking
        {
            CustomerId = SelectedCustomer!.CustomerId,
            RoomId = SelectedRoomOption.RoomId,
            CheckInDate = CheckInDate!.Value.Date,
            CheckOutDate = CheckOutDate!.Value.Date,
            Status = Booking.StatusReserved
        };

        IsSaving = true;
        try
        {
            await _createBookingAsync(payload);
            IsOpen = false;
            ClearErrors();
        }
        catch (InvalidOperationException ex)
        {
            ErrorTitle = "Không thể đặt phòng";
            ErrorMessage = ex.Message;
            return;
        }
        catch (Exception)
        {
            ErrorTitle = "Lỗi kết nối";
            ErrorMessage = "Không thể lưu đơn đặt phòng. Vui lòng kiểm tra kết nối cơ sở dữ liệu và thử lại.";
            return;
        }
        finally
        {
            IsSaving = false;
        }

        CloseRequested?.Invoke();
    }

    [RelayCommand]
    private void RequestQuickCreateCustomer()
    {
        QuickCreateCustomerRequested?.Invoke();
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

    private void ClearErrors()
    {
        CustomerError = null;
        RoomError = null;
        DateRangeError = null;
        ErrorTitle = string.Empty;
        ErrorMessage = null;
        ShowPastDateWarning = false;
    }
}