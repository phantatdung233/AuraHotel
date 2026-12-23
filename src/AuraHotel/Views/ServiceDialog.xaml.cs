using System.ComponentModel;
using System.Windows;
using AuraHotel.ViewModels;
using Wpf.Ui.Controls;

namespace AuraHotel.Views;

public partial class ServiceDialog : FluentWindow
{
    private readonly ServiceDialogViewModel _viewModel;
    private bool _isClosingFromViewModel;

    public ServiceDialog(ServiceDialogViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        _viewModel = viewModel;

        InitializeComponent();
        DataContext = _viewModel;

        _viewModel.CloseRequested += OnDialogCloseRequested;
        Loaded += OnLoaded;
        Closing += OnClosing;
        Closed += OnClosed;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ServiceNameInput.Focus();
        ServiceNameInput.CaretIndex = ServiceNameInput.Text?.Length ?? 0;
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!_isClosingFromViewModel && _viewModel.IsSaving)
        {
            e.Cancel = true;
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _viewModel.CloseRequested -= OnDialogCloseRequested;
        Loaded -= OnLoaded;
        Closing -= OnClosing;
        Closed -= OnClosed;
        _viewModel.CloseIfOpen();
    }

    private void OnDialogCloseRequested()
    {
        if (_isClosingFromViewModel)
        {
            return;
        }

        _isClosingFromViewModel = true;
        Close();
    }
}