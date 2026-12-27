using CommunityToolkit.Mvvm.ComponentModel;

namespace SecretSanta_avalonia.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    [ObservableProperty]
    public partial string Greeting { get; set; } = "Welcome to Avalonia!";
}
