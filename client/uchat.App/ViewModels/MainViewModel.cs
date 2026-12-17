using CommunityToolkit.Mvvm.ComponentModel;
using uchat.App.Services;

namespace uchat.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    public MainViewModel(ClientConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        ServerBaseUrl = config.DefaultServerUrl;
    }

    public string Title { get; } = "uchat";

    [ObservableProperty]
    private string _serverBaseUrl;
}
