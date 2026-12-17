using Avalonia.Controls;
using uchat.App.ViewModels;

namespace uchat.App.Views;

internal static class UiBreakpoints
{
    public const double CompactThreshold = 600;
    public const double WideThreshold = 860;
}

internal readonly record struct ColumnLayoutSpec(double MinWidth, double MaxWidth, GridLength Width);

internal readonly record struct WorkspaceLayoutInput(
    double Width,
    double SavedLeftWidth,
    double SavedRightWidth,
    bool IsSidebarOpen,
    bool IsContactInfoOpen,
    bool HasSelectedChat,
    string? ChangedProperty);

internal readonly record struct WorkspaceLayoutResult(
    ColumnLayoutSpec Left,
    ColumnLayoutSpec Center,
    ColumnLayoutSpec Right,
    bool LeftSplitterVisible,
    bool RightSplitterVisible,
    bool? NextIsSidebarOpen = null,
    bool? NextIsContactInfoOpen = null);

internal static class WorkspaceLayoutCalculator
{
    public const double MinPanelWidth = 220;
    public const double MaxLeftPanelWidth = 380;
    public const double MaxRightPanelWidth = 360;

    private static readonly GridLength ZeroLength = new(0, GridUnitType.Pixel);
    private static readonly GridLength StarLength = new(1, GridUnitType.Star);

    public static WorkspaceLayoutResult Calculate(WorkspaceLayoutInput input)
    {
        if (input.Width > 0 && input.Width < UiBreakpoints.CompactThreshold)
        {
            return CalculateCompact(input);
        }

        if (input.Width >= UiBreakpoints.CompactThreshold && input.Width < UiBreakpoints.WideThreshold)
        {
            return CalculateMedium(input);
        }

        return CalculateWide(input);
    }

    private static WorkspaceLayoutResult CalculateCompact(WorkspaceLayoutInput input)
    {
        var isSidebarOpen = input.IsSidebarOpen;
        bool? nextSidebar = null;

        if (input.ChangedProperty == nameof(MainViewModel.SelectedChat) && input.HasSelectedChat)
        {
            isSidebarOpen = false;
            nextSidebar = false;
        }

        GridLength leftWidth;
        GridLength centerWidth;
        GridLength rightWidth;

        if (input.IsContactInfoOpen)
        {
            leftWidth = ZeroLength;
            centerWidth = ZeroLength;
            rightWidth = StarLength;
        }
        else if (isSidebarOpen || !input.HasSelectedChat)
        {
            leftWidth = StarLength;
            centerWidth = ZeroLength;
            rightWidth = ZeroLength;
        }
        else
        {
            leftWidth = ZeroLength;
            centerWidth = StarLength;
            rightWidth = ZeroLength;
        }

        return new WorkspaceLayoutResult(
            Left: new ColumnLayoutSpec(0, double.PositiveInfinity, leftWidth),
            Center: new ColumnLayoutSpec(0, double.PositiveInfinity, centerWidth),
            Right: new ColumnLayoutSpec(0, double.PositiveInfinity, rightWidth),
            LeftSplitterVisible: false,
            RightSplitterVisible: false,
            NextIsSidebarOpen: nextSidebar);
    }

    private static WorkspaceLayoutResult CalculateMedium(WorkspaceLayoutInput input)
    {
        var isSidebarOpen = input.IsSidebarOpen;
        var isContactInfoOpen = input.IsContactInfoOpen;
        bool? nextSidebar = null;
        bool? nextContactInfo = null;

        if (isSidebarOpen && isContactInfoOpen)
        {
            if (input.ChangedProperty == nameof(MainViewModel.IsContactInfoOpen))
            {
                isSidebarOpen = false;
                nextSidebar = false;
            }
            else
            {
                isContactInfoOpen = false;
                nextContactInfo = false;
            }
        }

        var clampedMax = Math.Max(MinPanelWidth, input.Width * 0.45);
        var clampedLeft = Math.Min(input.SavedLeftWidth, Math.Max(200, input.Width * 0.40));
        var clampedRight = Math.Min(input.SavedRightWidth, Math.Max(200, input.Width * 0.40));

        return new WorkspaceLayoutResult(
            Left: new ColumnLayoutSpec(0, clampedMax, isSidebarOpen ? new GridLength(clampedLeft, GridUnitType.Pixel) : ZeroLength),
            Center: new ColumnLayoutSpec(0, double.PositiveInfinity, StarLength),
            Right: new ColumnLayoutSpec(0, clampedMax, isContactInfoOpen ? new GridLength(clampedRight, GridUnitType.Pixel) : ZeroLength),
            LeftSplitterVisible: isSidebarOpen,
            RightSplitterVisible: isContactInfoOpen,
            NextIsSidebarOpen: nextSidebar,
            NextIsContactInfoOpen: nextContactInfo);
    }

    private static WorkspaceLayoutResult CalculateWide(WorkspaceLayoutInput input)
    {
        var left = input.IsSidebarOpen
            ? new ColumnLayoutSpec(
                MinPanelWidth,
                MaxLeftPanelWidth,
                new GridLength(Math.Clamp(input.SavedLeftWidth, MinPanelWidth, MaxLeftPanelWidth), GridUnitType.Pixel))
            : new ColumnLayoutSpec(0, MaxLeftPanelWidth, ZeroLength);

        var right = input.IsContactInfoOpen
            ? new ColumnLayoutSpec(
                MinPanelWidth,
                MaxRightPanelWidth,
                new GridLength(Math.Clamp(input.SavedRightWidth, MinPanelWidth, MaxRightPanelWidth), GridUnitType.Pixel))
            : new ColumnLayoutSpec(0, MaxRightPanelWidth, ZeroLength);

        return new WorkspaceLayoutResult(
            Left: left,
            Center: new ColumnLayoutSpec(0, double.PositiveInfinity, StarLength),
            Right: right,
            LeftSplitterVisible: input.IsSidebarOpen,
            RightSplitterVisible: input.IsContactInfoOpen);
    }
}
