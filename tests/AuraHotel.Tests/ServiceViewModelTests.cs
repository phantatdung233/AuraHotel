using AuraHotel.Models;
using AuraHotel.ViewModels;

namespace AuraHotel.Tests;

public class ServiceViewModelTests
{
    [Fact]
    public async Task LoadServicesCommand_TransitionsThroughLoadingToSuccessWithFormattedCodesPricesAndDeleteLocks()
    {
        var loadTcs = new TaskCompletionSource<IReadOnlyList<Service>>();
        var backend = new FakeServiceBackend
        {
            OnGetAllAsync = () => loadTcs.Task
        };
        var viewModel = backend.CreateViewModel();

        var loadTask = viewModel.LoadServicesCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsLoading);
        Assert.False(viewModel.IsTableVisible);
        Assert.False(viewModel.OpenCreateDialogCommand.CanExecute(null));

        loadTcs.SetResult(
        [
            new Service { ServiceId = 1, ServiceName = "Nước suối Lavie", Price = 10000m, UsageCount = 0 },
            new Service { ServiceId = 3, ServiceName = "Giặt ủi", Price = 30000m, UsageCount = 2 }
        ]);
        await loadTask;

        Assert.False(viewModel.IsLoading);
        Assert.True(viewModel.IsTableVisible);
        Assert.Equal(2, viewModel.FilteredServices.Count);

        var freeToDelete = viewModel.FilteredServices[0];
        Assert.Equal("DV01", freeToDelete.ServiceCodeDisplay);
        Assert.Equal("10.000 đ", freeToDelete.PriceDisplay);
        Assert.True(freeToDelete.CanDelete);
        Assert.False(freeToDelete.IsDeleteLocked);

        var usedService = viewModel.FilteredServices[1];
        Assert.Equal("DV03", usedService.ServiceCodeDisplay);
        Assert.Equal("30.000 đ", usedService.PriceDisplay);
        Assert.False(usedService.CanDelete);
        Assert.True(usedService.IsDeleteLocked);
        Assert.False(viewModel.DeleteServiceCommand.CanExecute(usedService));
    }

    [Fact]
    public async Task SearchText_FiltersInRealTimeByCodeAndNameAndDistinguishesEmptyStates()
    {
        var backend = new FakeServiceBackend();
        var viewModel = backend.CreateViewModel();

        await viewModel.LoadServicesCommand.ExecuteAsync(null);
        Assert.True(viewModel.IsEmptyStateVisible);
        Assert.Equal("Chưa có dịch vụ nào", viewModel.EmptyStateTitle);
        Assert.Equal("Hiển thị 0 dịch vụ", viewModel.FooterSummaryText);

        backend.Seed(
            new Service { ServiceId = 1, ServiceName = "Nước suối Lavie", Price = 10000m },
            new Service { ServiceId = 2, ServiceName = "Ăn sáng buffet", Price = 50000m });
        await viewModel.LoadServicesCommand.ExecuteAsync(null);

        viewModel.SearchText = "DV02";
        Assert.Single(viewModel.FilteredServices);
        Assert.Equal("Ăn sáng buffet", viewModel.FilteredServices[0].ServiceName);

        viewModel.SearchText = "Spa";
        Assert.Empty(viewModel.FilteredServices);
        Assert.True(viewModel.IsEmptyStateVisible);
        Assert.Equal("Không tìm thấy dịch vụ phù hợp", viewModel.EmptyStateTitle);
        Assert.Equal("Hiển thị 0 / 2 dịch vụ · Đang tìm kiếm", viewModel.FooterSummaryText);

        viewModel.ClearSearchCommand.Execute(null);
        Assert.Equal(2, viewModel.FilteredServices.Count);
        Assert.False(viewModel.IsEmpty);
    }

    [Fact]
    public async Task DialogSaveCommand_ValidatesErrorsAndAllowsZeroPriceServiceCreation()
    {
        var backend = new FakeServiceBackend();
        backend.Seed(new Service { ServiceId = 1, ServiceName = "Giặt ủi", Price = 30000m });

        var viewModel = backend.CreateViewModel();
        await viewModel.LoadServicesCommand.ExecuteAsync(null);

        viewModel.OpenCreateDialogCommand.Execute(null);
        viewModel.Dialog.ServiceName = "Giặt ủi";
        viewModel.Dialog.PriceInput = "-30.000";

        await viewModel.Dialog.SaveCommand.ExecuteAsync(null);

        Assert.True(viewModel.Dialog.IsOpen);
        Assert.True(viewModel.Dialog.HasServiceNameError);
        Assert.True(viewModel.Dialog.HasPriceError);
        Assert.Equal(0, backend.InsertCalls);

        viewModel.Dialog.ServiceName = "Khăn lạnh miễn phí";
        viewModel.Dialog.PriceInput = "0";

        await viewModel.Dialog.SaveCommand.ExecuteAsync(null);

        Assert.False(viewModel.Dialog.IsOpen);
        Assert.Equal(1, backend.InsertCalls);
        Assert.Equal(2, viewModel.FilteredServices.Count);
        Assert.Equal("0 đ", viewModel.FilteredServices[1].PriceDisplay);
    }

    [Fact]
    public async Task DeleteServiceCommand_BlocksUsedServiceAndDeletesUnusedService()
    {
        var backend = new FakeServiceBackend();
        backend.Seed(
            new Service { ServiceId = 1, ServiceName = "Giặt ủi", Price = 30000m, UsageCount = 3 },
            new Service { ServiceId = 2, ServiceName = "Nước ngọt", Price = 15000m, UsageCount = 0 });

        var viewModel = backend.CreateViewModel();
        await viewModel.LoadServicesCommand.ExecuteAsync(null);

        await viewModel.DeleteServiceCommand.ExecuteAsync(viewModel.FilteredServices[0]);
        Assert.True(viewModel.HasError);
        Assert.Equal(0, backend.DeleteCalls);

        await viewModel.DeleteServiceCommand.ExecuteAsync(viewModel.FilteredServices[1]);
        Assert.False(viewModel.HasError);
        Assert.True(viewModel.HasSuccessMessage);
        Assert.Equal(1, backend.DeleteCalls);
        Assert.Single(viewModel.FilteredServices);
    }

    private sealed class FakeServiceBackend
    {
        private readonly List<Service> _items = [];
        private int _nextId = 1;

        public Func<Task<IReadOnlyList<Service>>>? OnGetAllAsync { get; set; }

        public int InsertCalls { get; private set; }

        public int UpdateCalls { get; private set; }

        public int DeleteCalls { get; private set; }

        public void Seed(params Service[] services)
        {
            _items.Clear();
            _items.AddRange(services);
            _nextId = services.Length == 0 ? 1 : services.Max(s => s.ServiceId) + 1;
        }

        public ServiceViewModel CreateViewModel() =>
            new(
                getAllAsync: () => OnGetAllAsync is not null
                    ? OnGetAllAsync()
                    : Task.FromResult<IReadOnlyList<Service>>(_items.Select(Clone).ToList()),
                insertAsync: service =>
                {
                    InsertCalls++;
                    var copy = Clone(service);
                    copy.ServiceId = _nextId++;
                    _items.Add(copy);
                    return Task.FromResult(copy.ServiceId);
                },
                updateAsync: service =>
                {
                    UpdateCalls++;
                    var index = _items.FindIndex(item => item.ServiceId == service.ServiceId);
                    if (index < 0)
                    {
                        return Task.FromResult(false);
                    }

                    service.UsageCount = _items[index].UsageCount;
                    _items[index] = Clone(service);
                    return Task.FromResult(true);
                },
                deleteAsync: serviceId =>
                {
                    DeleteCalls++;
                    var target = _items.FirstOrDefault(item => item.ServiceId == serviceId);
                    if (target is null || target.UsageCount > 0)
                    {
                        return Task.FromResult(false);
                    }

                    _items.Remove(target);
                    return Task.FromResult(true);
                });

        private static Service Clone(Service source) =>
            new()
            {
                ServiceId = source.ServiceId,
                ServiceName = source.ServiceName,
                Price = source.Price,
                UsageCount = source.UsageCount
            };
    }
}