using System.ComponentModel;
using System.Windows;
using AuraHotel.ViewModels;
using Wpf.Ui.Controls;

namespace AuraHotel.Views;

public partial class BookingDialog : FluentWindow
{
    private readonly BookingDialogViewModel _viewModel;
    private bool _isClosingFromViewModel;

    public BookingDialog(BookingDialogViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        _viewModel = viewModel;

        InitializeComponent();
        DataContext = _viewModel;

        _viewModel.CloseRequested += OnDialogCloseRequested;
        Closing += OnClosing;
        Closed += OnClosed;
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