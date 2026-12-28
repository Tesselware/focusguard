using System.Windows;
using System.Windows.Media;

namespace Tesselware.FocusGuard;

public static class ThemeManager
{
    public static bool IsDark { get; private set; }

    public static void Toggle()
    {
        Apply(!IsDark);
    }

    public static void Apply(bool isDark)
    {
        IsDark = isDark;
        var resources = System.Windows.Application.Current.Resources;

        if (isDark)
        {
            SetBrush(resources, "WindowBackgroundBrush", "#11161D");
            SetBrush(resources, "ShellBackgroundBrush", "#171D26");
            SetBrush(resources, "CardBackgroundBrush", "#1C2430");
            SetBrush(resources, "BorderBrush", "#2B3747");
            SetBrush(resources, "TextPrimaryBrush", "#F4F7FB");
            SetBrush(resources, "TextSecondaryBrush", "#A9B6C5");
            SetBrush(resources, "TextMutedBrush", "#8190A1");
            SetBrush(resources, "AccentBrush", "#6EA0FF");
            SetBrush(resources, "AccentSubtleBrush", "#243B63");
            SetBrush(resources, "NavButtonBrush", "#171D26");
            SetBrush(resources, "NavSelectedBrush", "#243B63");
            SetBrush(resources, "NavHoverBrush", "#202A38");
            SetBrush(resources, "MutedSurfaceBrush", "#202A35");
            SetBrush(resources, "SuccessBrush", "#68C697");
            SetBrush(resources, "WarningBrush", "#E6A34A");
            SetBrush(resources, "ErrorBrush", "#F08070");
            SetBrush(resources, "AccentForegroundBrush", "#10151C");
        }
        else
        {
            SetBrush(resources, "WindowBackgroundBrush", "#F6F8FB");
            SetBrush(resources, "ShellBackgroundBrush", "#FFFFFF");
            SetBrush(resources, "CardBackgroundBrush", "#FFFFFF");
            SetBrush(resources, "BorderBrush", "#E1E7EF");
            SetBrush(resources, "TextPrimaryBrush", "#17202B");
            SetBrush(resources, "TextSecondaryBrush", "#5E6A78");
            SetBrush(resources, "TextMutedBrush", "#8290A1");
            SetBrush(resources, "AccentBrush", "#216CFF");
            SetBrush(resources, "AccentSubtleBrush", "#EAF1FF");
            SetBrush(resources, "NavButtonBrush", "#F6F8FB");
            SetBrush(resources, "NavSelectedBrush", "#EAF1FF");
            SetBrush(resources, "NavHoverBrush", "#F0F4FA");
            SetBrush(resources, "MutedSurfaceBrush", "#F3F6FA");
            SetBrush(resources, "SuccessBrush", "#2E8B57");
            SetBrush(resources, "WarningBrush", "#B86B00");
            SetBrush(resources, "ErrorBrush", "#C44536");
            SetBrush(resources, "AccentForegroundBrush", "#FFFFFF");
        }
    }

    private static void SetBrush(ResourceDictionary resources, string key, string hex)
    {
        var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex)!;
        resources[key] = new System.Windows.Media.SolidColorBrush(color);
    }
}
