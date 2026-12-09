using AuraHotel.Models;
using AuraHotel.ViewModels;

namespace AuraHotel.Tests;

public class CustomerViewModelTests
{
    [Fact]
    public async Task LoadCustomersCommand_TransitionsThroughLoadingToSuccessWithDeleteLocksAndEmailFallback()
    {
        var loadTcs = new TaskCompletionSource<IReadOnlyList<Customer>>();
        var backend = new FakeCustomerBackend
        {
            OnGetAllAsync = () => loadTcs.Task
        };
        var viewModel = backend.CreateViewModel();

        var loadTask = viewModel.LoadCustomersCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsLoading);
        Assert.False(viewModel.IsTableVisible);
        Assert.False(viewModel.OpenCreateDialogCommand.CanExecute(null));

        loadTcs.SetResult(
        [
            new Customer
            {
                CustomerId = 1,
                FullName = "Nguyễn Văn An",
                CitizenId = "079201001234",
                Phone = "0901234567",
                Email = "an.nguyen@gmail.com",
                BookingCount = 2
            },
            new Customer
            {
                CustomerId = 3,
                FullName = "Lê Hoàng Nam",
                CitizenId = "079199009012",
                Phone = "0987654321",
                Email = null,
                BookingCount = 0
            }
        ]);
        await loadTask;

        Assert.False(viewModel.IsLoading);
        Assert.True(viewModel.IsTableVisible);
        Assert.Equal(2, viewModel.FilteredCustomers.Count);

        var bookedCustomer = viewModel.FilteredCustomers[0];
        Assert.False(bookedCustomer.CanDelete);
        Assert.False(viewModel.DeleteCustomerCommand.CanExecute(bookedCustomer));
        Assert.Contains("2", bookedCustomer.DeleteToolTip, StringComparison.Ordinal);

        var freeCustomer = viewModel.FilteredCustomers[1];
        Assert.True(freeCustomer.EmailDisplay is "—" or "-");
        Assert.True(freeCustomer.CanDelete);
        Assert.True(viewModel.DeleteCustomerCommand.CanExecute(freeCustomer));
    }

    [Fact]
    public async Task SearchText_FiltersInRealTimeByNameCitizenIdAndPhoneAndShowsNoResultsState()
    {
        var backend = new FakeCustomerBackend();
        backend.Seed(
            new Customer { CustomerId = 1, FullName = "Nguyễn Văn An", CitizenId = "079201001234", Phone = "0901234567" },
            new Customer { CustomerId = 2, FullName = "Trần Thị Bích", CitizenId = "038201005678", Phone = "0912345678" },
            new Customer { CustomerId = 5, FullName = "Hoàng Quốc Bảo", CitizenId = "025489123", Phone = "0977556688" });

        var viewModel = backend.CreateViewModel();
        await viewModel.LoadCustomersCommand.ExecuteAsync(null);

        viewModel.SearchText = "Bích";
        Assert.Single(viewModel.FilteredCustomers);
        Assert.Equal(2, viewModel.FilteredCustomers[0].CustomerId);

        viewModel.SearchText = "025489123";
        Assert.Single(viewModel.FilteredCustomers);
        Assert.Equal(5, viewModel.FilteredCustomers[0].CustomerId);

        viewModel.SearchText = "090123";
        Assert.Single(viewModel.FilteredCustomers);
        Assert.Equal(1, viewModel.FilteredCustomers[0].CustomerId);

        viewModel.SearchText = "999999999";
        Assert.Empty(viewModel.FilteredCustomers);
        Assert.True(viewModel.IsEmptyStateVisible);
        Assert.Equal("Không tìm thấy khách hàng phù hợp", viewModel.EmptyStateTitle);

        viewModel.ClearSearchCommand.Execute(null);
        Assert.Equal(3, viewModel.FilteredCustomers.Count);
        Assert.False(viewModel.IsEmpty);
    }

    [Fact]
    public async Task DialogSaveCommand_ValidatesInlineErrorsAndPersistsCreateAndEdit()
    {
        var backend = new FakeCustomerBackend();
        backend.Seed(
            new Customer { CustomerId = 1, FullName = "Nguyễn Văn An", CitizenId = "079201001234", Phone = "0901234567" });

        var viewModel = backend.CreateViewModel();
        await viewModel.LoadCustomersCommand.ExecuteAsync(null);

        viewModel.OpenCreateDialogCommand.Execute(null);
        viewModel.Dialog.FullName = "";
        viewModel.Dialog.CitizenId = "079201001234";
        viewModel.Dialog.Phone = "912345678";
        viewModel.Dialog.Email = "invalid@";

        await viewModel.Dialog.SaveCommand.ExecuteAsync(null);

        Assert.True(viewModel.Dialog.IsOpen);
        Assert.True(viewModel.Dialog.HasFullNameError);
        Assert.True(viewModel.Dialog.HasCitizenIdError);
        Assert.True(viewModel.Dialog.HasPhoneError);
        Assert.True(viewModel.Dialog.HasEmailError);
        Assert.Equal(0, backend.InsertCalls);

        viewModel.Dialog.FullName = "Phạm Thu Hà";
        viewModel.Dialog.CitizenId = "001202006135";
        viewModel.Dialog.Phone = "0934567890";
        viewModel.Dialog.Email = "   ";

        await viewModel.Dialog.SaveCommand.ExecuteAsync(null);

        Assert.False(viewModel.Dialog.IsOpen);
        Assert.Equal(1, backend.InsertCalls);
        Assert.Equal(2, viewModel.FilteredCustomers.Count);
        Assert.Null(viewModel.FilteredCustomers[1].Model.Email);

        viewModel.OpenEditDialogCommand.Execute(viewModel.FilteredCustomers[1]);
        viewModel.Dialog.FullName = "Phạm Thu Hà (VIP)";
        await viewModel.Dialog.SaveCommand.ExecuteAsync(null);

        Assert.False(viewModel.Dialog.IsOpen);
        Assert.Equal(1, backend.UpdateCalls);
        Assert.Equal("Phạm Thu Hà (VIP)", viewModel.FilteredCustomers[1].FullName);
    }

    [Fact]
    public async Task DeleteCustomerCommand_BlocksCustomerWithBookingsAndDeletesEligibleCustomer()
    {
        var backend = new FakeCustomerBackend();
        backend.Seed(
            new Customer { CustomerId = 1, FullName = "Nguyễn Văn An", CitizenId = "079201001234", Phone = "0901234567", BookingCount = 2 },
            new Customer { CustomerId = 2, FullName = "Lê Hoàng Nam", CitizenId = "079199009012", Phone = "0987654321", BookingCount = 0 });

        var viewModel = backend.CreateViewModel();
        await viewModel.LoadCustomersCommand.ExecuteAsync(null);

        await viewModel.DeleteCustomerCommand.ExecuteAsync(viewModel.FilteredCustomers[0]);
        Assert.True(viewModel.HasError);
        Assert.Equal(0, backend.DeleteCalls);
        Assert.Equal(2, viewModel.FilteredCustomers.Count);

        await viewModel.DeleteCustomerCommand.ExecuteAsync(viewModel.FilteredCustomers[1]);
        Assert.False(viewModel.HasError);
        Assert.True(viewModel.HasSuccessMessage);
        Assert.Equal(1, backend.DeleteCalls);
        Assert.Single(viewModel.FilteredCustomers);
    }

    private sealed class FakeCustomerBackend
    {
        private readonly List<Customer> _items = [];
        private int _nextId = 1;

        public Func<Task<IReadOnlyList<Customer>>>? OnGetAllAsync { get; set; }

        public int InsertCalls { get; private set; }

        public int UpdateCalls { get; private set; }

        public int DeleteCalls { get; private set; }

        public void Seed(params Customer[] customers)
        {
            _items.Clear();
            _items.AddRange(customers);
            _nextId = customers.Length == 0 ? 1 : customers.Max(c => c.CustomerId) + 1;
        }

        public CustomerViewModel CreateViewModel() =>
            new(
                getAllAsync: () => OnGetAllAsync is not null
                    ? OnGetAllAsync()
                    : Task.FromResult<IReadOnlyList<Customer>>(_items.Select(Clone).ToList()),
                insertAsync: customer =>
                {
                    InsertCalls++;
                    var copy = Clone(customer);
                    copy.CustomerId = _nextId++;
                    _items.Add(copy);
                    return Task.FromResult(copy.CustomerId);
                },
                updateAsync: customer =>
                {
                    UpdateCalls++;
                    var index = _items.FindIndex(item => item.CustomerId == customer.CustomerId);
                    if (index < 0)
                    {
                        return Task.FromResult(false);
                    }

                    customer.BookingCount = _items[index].BookingCount;
                    _items[index] = Clone(customer);
                    return Task.FromResult(true);
                },
                deleteAsync: customerId =>
                {
                    DeleteCalls++;
                    var target = _items.FirstOrDefault(item => item.CustomerId == customerId);
                    if (target is null || target.BookingCount > 0)
                    {
                        return Task.FromResult(false);
                    }

                    _items.Remove(target);
                    return Task.FromResult(true);
                });

        private static Customer Clone(Customer source) =>
            new()
            {
                CustomerId = source.CustomerId,
                FullName = source.FullName,
                CitizenId = source.CitizenId,
                Phone = source.Phone,
                Email = source.Email,
                BookingCount = source.BookingCount
            };
    }
}