using AuraHotel.ViewModels;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using Wpf.Ui.Controls;

namespace AuraHotel.Views;

public partial class CustomerDialog : FluentWindow
{
    private readonly CustomerDialogViewModel _viewModel;
    private bool _isClosingFromViewModel;

    public CustomerDialog(CustomerDialogViewModel viewModel)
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
        FullNameInput.Focus();
        FullNameInput.CaretIndex = FullNameInput.Text?.Length ?? 0;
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