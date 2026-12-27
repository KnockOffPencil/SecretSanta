using Avalonia.Controls;
using System;

namespace SecretSanta_avalonia.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    protected override async void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (DataContext is ViewModels.MainViewModel viewModel) {
            await viewModel.InitializeAsync();
        }
    }
}