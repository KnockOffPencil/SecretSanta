using Avalonia.Controls;
using Avalonia.Platform.Storage;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using SecretSanta_avalonia.ViewModels;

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
        if (DataContext is MainViewModel viewModel) {
            viewModel.ConfirmAsync = ShowConfirmationAsync;
            await viewModel.InitializeAsync();
        }
    }

    private async void BrowseOutputFolder_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel) {
            return;
        }

        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions {
            Title = "Choose output folder",
            AllowMultiple = false,
            SuggestedStartLocation = string.IsNullOrWhiteSpace(viewModel.OutputDirectory)
                ? null
                : await StorageProvider.TryGetFolderFromPathAsync(viewModel.OutputDirectory)
        });
        if (folders.Count == 1) {
            viewModel.OutputDirectory = folders[0].Path.LocalPath;
        }
    }

    private async void ParticipantActive_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel
            || sender is not CheckBox { DataContext: Participant participant }) {
            return;
        }

        await viewModel.ToggleParticipantCommand.ExecuteAsync(participant);
    }

    private Task<bool> ShowConfirmationAsync(string title, string message)
    {
        var yes = new Button { Content = "Yes", MinWidth = 90, IsDefault = true };
        var no = new Button { Content = "Cancel", MinWidth = 90, IsCancel = true };
        var actions = new StackPanel {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Spacing = 8
        };
        actions.Children.Add(no);
        actions.Children.Add(yes);
        var dialog = new Window {
            Title = title,
            Width = 520,
            Height = 220,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel {
                Margin = new Avalonia.Thickness(20),
                Spacing = 20,
                Children = {
                    new TextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    actions
                }
            }
        };
        yes.Click += (_, _) => dialog.Close(true);
        no.Click += (_, _) => dialog.Close(false);
        return dialog.ShowDialog<bool>(this);
    }
}