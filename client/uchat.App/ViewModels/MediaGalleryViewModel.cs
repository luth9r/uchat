using CommunityToolkit.Mvvm.ComponentModel;

namespace uchat.App.ViewModels;

public sealed partial class MediaGalleryViewModel : ObservableObject
{
    private readonly Func<IReadOnlyList<MessageItemViewModel>> _imageSource;
    private readonly Action<MessageItemViewModel> _ensurePreviewLoaded;

    public MediaGalleryViewModel(
        Func<IReadOnlyList<MessageItemViewModel>> imageSource,
        Action<MessageItemViewModel> ensurePreviewLoaded)
    {
        _imageSource = imageSource;
        _ensurePreviewLoaded = ensurePreviewLoaded;
    }

    [ObservableProperty]
    private MessageItemViewModel? _currentImage;

    public bool HasImage => CurrentImage?.AttachmentPreviewBitmap is not null;

    public bool CanNavigatePrevious => TryGetCurrentIndex(out var list, out var index) && index > 0 && list.Count > 0;

    public bool CanNavigateNext => TryGetCurrentIndex(out var list, out var index) && index >= 0 && index < list.Count - 1;

    partial void OnCurrentImageChanged(MessageItemViewModel? value)
    {
        OnPropertyChanged(nameof(HasImage));
        OnPropertyChanged(nameof(CanNavigatePrevious));
        OnPropertyChanged(nameof(CanNavigateNext));
    }

    public void Open(MessageItemViewModel? message)
    {
        if (message is { HasAttachmentPreview: true })
        {
            CurrentImage = message;
        }
    }

    public void Close() => CurrentImage = null;

    public void NavigatePrevious()
    {
        if (!TryGetCurrentIndex(out var list, out var index) || index <= 0)
        {
            return;
        }

        SelectImage(list[index - 1]);
    }

    public void NavigateNext()
    {
        if (!TryGetCurrentIndex(out var list, out var index) || index < 0 || index >= list.Count - 1)
        {
            return;
        }

        SelectImage(list[index + 1]);
    }

    private void SelectImage(MessageItemViewModel target)
    {
        if (!target.HasAttachmentPreview)
        {
            _ensurePreviewLoaded(target);
        }

        CurrentImage = target;
    }

    private bool TryGetCurrentIndex(out IReadOnlyList<MessageItemViewModel> list, out int index)
    {
        list = _imageSource();
        if (CurrentImage is null || list.Count == 0)
        {
            index = -1;
            return false;
        }

        for (var i = 0; i < list.Count; i++)
        {
            if (ReferenceEquals(list[i], CurrentImage))
            {
                index = i;
                return true;
            }
        }

        index = -1;
        return false;
    }
}
