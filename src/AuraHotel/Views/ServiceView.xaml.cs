using System.Windows;
using System.Windows.Controls;
using AuraHotel.ViewModels;

namespace AuraHotel.Views;

public partial class ServiceView : UserControl
{
    private ServiceViewModel? _subscribedViewModel;
    private bool _isDialogShowing;

    public ServiceView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        DataContextChanged += OnDataContextChanged;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        AttachViewModel(DataContext as ServiceViewModel);

        if (_subscribedViewModel is { } viewModel && viewModel.LoadServicesCommand.CanExecute(null))
        {
            await viewModel.LoadServicesCommand.ExecuteAsync(null);
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        DetachViewModel();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsLoaded)
        {
            AttachViewModel(e.NewValue as ServiceViewModel);
        }
    }

    private void AttachViewModel(ServiceViewModel? viewModel)
    {
        if (ReferenceEquals(_subscribedViewModel, viewModel))
        {
            return;
        }

        DetachViewModel();
        _subscribedViewModel = viewModel;
        if (_subscribedViewModel is not null)
        {
            _subscribedViewModel.DialogRequested += OnDialogRequested;
        }
    }

    private void DetachViewModel()
    {
        if (_subscribedViewModel is null)
        {
            return;
        }

        _subscribedViewModel.DialogRequested -= OnDialogRequested;
        _subscribedViewModel = null;
    }

    private void OnDialogRequested()
    {
        if (_isDialogShowing || _subscribedViewModel is not { } viewModel)
        {
            return;
        }

        _isDialogShowing = true;
        try
        {
            var owner = Window.GetWindow(this);
            var dialog = new ServiceDialog(viewModel.Dialog);
            if (owner is not null)
            {
                dialog.Owner = owner;
            }
            else
            {
                dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }

            dialog.ShowDialog();
        }
        finally
        {
            _isDialogShowing = false;
        }
    }
}